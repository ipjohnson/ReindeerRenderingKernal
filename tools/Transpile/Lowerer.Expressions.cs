// SPDX-License-Identifier: MIT
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ReindeerRenderingKernel.Transpile;

internal sealed partial class Lowerer
{
	// Spans

	/// <summary>
	/// The array, offset and length of a span expression. Each part may be written more than once in the output, so the
	/// expression is made of names, fields and slices whose arguments have no side effect.
	/// </summary>
	private Triple SpanOf(ExpressionSyntax syntax)
	{
		syntax = Unwrap(syntax);
		var type = _model.GetTypeInfo(syntax).Type;
		if (type is IArrayTypeSymbol array)
		{
			if (!IsPure(syntax))
				Report(syntax, "span", "An array that becomes a span is a name, because the output writes it twice.");
			var lowered = LowerValue(syntax);
			return new Triple(lowered, Zero, new Length(lowered));
		}

		if (type?.SpecialType == SpecialType.System_String)
		{
			Report(syntax, "span", "A string becomes a span in a local's declaration, where the one copy is made.");
			return Empty(Kind.Char);
		}

		if (!IsSpan(type))
		{
			Report(syntax, "span", $"{syntax.Kind()} is not a span.");
			return Empty(Kind.Int);
		}

		var element = SpanElement(type!, syntax);
		if (syntax.IsKind(SyntaxKind.DefaultLiteralExpression) || syntax is DefaultExpressionSyntax)
			return Empty(element);
		if (syntax is ElementAccessExpressionSyntax { ArgumentList.Arguments: [{ Expression: RangeExpressionSyntax range }] } ranged)
			return Slice(SpanOf(ranged.Expression), range.LeftOperand, range.RightOperand, isEnd: true);
		var symbol = _model.GetSymbolInfo(syntax).Symbol;
		switch (symbol)
		{
			case ILocalSymbol or IParameterSymbol:
				var name = Rename(symbol.Name);
				return new Triple(new Name(name + "_a", IrType.ArrayOf(element)), new Name(name + "_o", IrType.Int), new Name(name + "_n", IrType.Int));
			case IFieldSymbol { IsStatic: false } field:
				var target = Receiver(syntax);
				var owner = Owner(field.ContainingType, syntax);
				return new Triple(
					new FieldRef(target, owner, ArrayField(field.Name), IrType.ArrayOf(element)), new FieldRef(target, owner, field.Name + "_o", IrType.Int),
					new FieldRef(target, owner, field.Name + "_n", IrType.Int));
			case IMethodSymbol { Name: "Slice" } method when IsSpan(method.ContainingType)
				&& syntax is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access, ArgumentList.Arguments: { Count: 1 or 2 } arguments }:
				return Slice(SpanOf(access.Expression), arguments[0].Expression, arguments.Count == 2 ? arguments[1].Expression : null, isEnd: false);
			case IMethodSymbol { Name: "AsSpan" } when syntax is InvocationExpressionSyntax { ArgumentList.Arguments.Count: 0, Expression: MemberAccessExpressionSyntax access }:
				return SpanOf(access.Expression);
			case IMethodSymbol { Name: "AsSpan" } when syntax is InvocationExpressionSyntax
			{
				ArgumentList.Arguments: { Count: 1 or 2 } arguments, Expression: MemberAccessExpressionSyntax access,
			} && _model.GetTypeInfo(access.Expression).Type is IArrayTypeSymbol:
				return Slice(SpanOf(access.Expression), arguments[0].Expression, arguments.Count == 2 ? arguments[1].Expression : null, isEnd: false);
			case IMethodSymbol or IPropertySymbol when IsSource(symbol):
				Report(syntax, "span-return", "A call that returns a span is the whole right side of a declaration, an assignment or a return.");
				return Empty(element);
		}

		Report(syntax, "span", $"This span expression has no lowering: {syntax.Kind()}.");
		return Empty(element);
	}

	private static Triple Empty(Kind element) =>
		new(new Intrinsic(IntrinsicKind.EmptyArray, [], IrType.ArrayOf(element)), Zero, Zero);

	/// <summary><paramref name="second"/> is a length for <c>Slice</c> and an end for a range.</summary>
	private Triple Slice(Triple span, ExpressionSyntax? first, ExpressionSyntax? second, bool isEnd)
	{
		var start = first is null ? Zero : SliceArgument(first);
		Expr count;
		if (second is null)
			count = Subtract(span.Count, start);
		else if (isEnd)
			count = Subtract(SliceArgument(second), start);
		else
			count = SliceArgument(second);
		return new Triple(span.Array, Add(span.Offset, start), count);
	}

	private Expr SliceArgument(ExpressionSyntax syntax)
	{
		if (syntax is PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.IndexExpression })
			Report(syntax, "span", "An index from the end has no lowering.");
		else if (!IsPure(syntax))
			Report(syntax, "span", "The argument of a slice is written twice in the output, so it has no side effect.");
		return LowerValue(syntax);
	}

	private static bool IsPure(ExpressionSyntax syntax) => syntax switch
	{
		LiteralExpressionSyntax or IdentifierNameSyntax or ThisExpressionSyntax => true,
		ParenthesizedExpressionSyntax inner => IsPure(inner.Expression),
		MemberAccessExpressionSyntax access => IsPure(access.Expression),
		CastExpressionSyntax cast => IsPure(cast.Expression),
		CheckedExpressionSyntax inner => IsPure(inner.Expression),
		BinaryExpressionSyntax binary => IsPure(binary.Left) && IsPure(binary.Right),
		PrefixUnaryExpressionSyntax unary => !unary.IsKind(SyntaxKind.PreIncrementExpression) && !unary.IsKind(SyntaxKind.PreDecrementExpression) && IsPure(unary.Operand),
		ElementAccessExpressionSyntax element => IsPure(element.Expression) && element.ArgumentList.Arguments.All(argument => IsPure(argument.Expression)),
		_ => false,
	};

	private static Expr Add(Expr left, Expr right)
	{
		if (left is Literal { Value: 0 })
			return right;
		if (right is Literal { Value: 0 })
			return left;
		return new Binary(BinaryOp.Add, left, right, false, IrType.Int);
	}

	private static Expr Subtract(Expr left, Expr right) =>
		right is Literal { Value: 0 } ? left : new Binary(BinaryOp.Subtract, left, right, false, IrType.Int);

	/// <summary>A call of a method or a getter of the sources that returns a span: the packed value and the array it views.</summary>
	private (Expr Packed, Expr Array)? SpanCall(ExpressionSyntax syntax)
	{
		syntax = Unwrap(syntax);
		var symbol = _model.GetSymbolInfo(syntax).Symbol;
		if (symbol is null || !IsSource(symbol))
			return null;
		if (syntax is InvocationExpressionSyntax invocation && symbol is IMethodSymbol { MethodKind: MethodKind.Ordinary } method && IsSpan(method.ReturnType))
		{
			var arrayType = IrType.ArrayOf(SpanElement(method.ReturnType, syntax));
			var root = RootOf(method);
			Expr array = root.Kind switch
			{
				RootKind.Parameter => SpanOf(invocation.ArgumentList.Arguments[root.Index].Expression).Array,
				RootKind.Field => new FieldRef(Receiver(invocation.Expression), Owner(method.ContainingType, syntax), ArrayField(root.Field!), arrayType),
				_ => new Intrinsic(IntrinsicKind.EmptyArray, [], arrayType),
			};
			return (CallOf(invocation, method, IrType.Packed), array);
		}

		if (syntax is IdentifierNameSyntax or MemberAccessExpressionSyntax && symbol is IPropertySymbol property && IsSpan(property.Type))
		{
			var arrayType = IrType.ArrayOf(SpanElement(property.Type, syntax));
			var root = RootOf(property);
			var target = property.IsStatic ? null : Receiver(syntax);
			Expr array = root.Kind == RootKind.Field
				? new FieldRef(target, Owner(property.ContainingType, syntax), ArrayField(root.Field!), arrayType)
				: new Intrinsic(IntrinsicKind.EmptyArray, [], arrayType);
			return (new Call(target, Owner(property.ContainingType, syntax), property.Name, [], true, IrType.Packed), array);
		}

		return null;
	}

	private Root RootOf(ISymbol member)
	{
		if (_roots.TryGetValue(member, out var known))
			return known;
		_roots[member] = new Root(RootKind.Any);
		var syntax = member.DeclaringSyntaxReferences[0].GetSyntax();
		var model = compilation.GetSemanticModel(syntax.SyntaxTree);
		var root = new Root(RootKind.Any);
		var returned = syntax.DescendantNodes().OfType<ArrowExpressionClauseSyntax>().Select(arrow => arrow.Expression)
			.Concat(syntax.DescendantNodes().OfType<ReturnStatementSyntax>().Where(statement => statement.Expression is not null).Select(statement => statement.Expression!));
		foreach (var value in returned)
			root = Merge(root, RootOfExpression(value, model, syntax, new HashSet<ISymbol>(SymbolEqualityComparer.Default)));
		if (root.Kind == RootKind.Unknown)
			Report(syntax, "span-return", $"{member.Name} returns a span that is not a slice of one span parameter or of one span field of this.");
		_roots[member] = root;
		return root;
	}

	private Root RootOfExpression(ExpressionSyntax syntax, SemanticModel model, SyntaxNode member, HashSet<ISymbol> visiting)
	{
		syntax = Unwrap(syntax);
		if (syntax.IsKind(SyntaxKind.DefaultLiteralExpression) || syntax is DefaultExpressionSyntax)
			return new Root(RootKind.Any);
		if (syntax is ElementAccessExpressionSyntax element)
			return RootOfExpression(element.Expression, model, member, visiting);
		var symbol = model.GetSymbolInfo(syntax).Symbol;
		switch (symbol)
		{
			case IParameterSymbol parameter when IsSpan(parameter.Type):
				return new Root(RootKind.Parameter, parameter.Ordinal);
			case IFieldSymbol { IsStatic: false } field when IsSpan(field.Type) && IsOnThis(syntax):
				return new Root(RootKind.Field, Field: field.Name);
			case ILocalSymbol local when IsSpan(local.Type):
				if (!visiting.Add(local))
					return new Root(RootKind.Any);
				var root = new Root(RootKind.Any);
				if (local.DeclaringSyntaxReferences[0].GetSyntax() is VariableDeclaratorSyntax { Initializer.Value: { } initializer })
					root = Merge(root, RootOfExpression(initializer, model, member, visiting));
				foreach (var assignment in member.DescendantNodes().OfType<AssignmentExpressionSyntax>())
				{
					if (SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(assignment.Left).Symbol, local))
						root = Merge(root, RootOfExpression(assignment.Right, model, member, visiting));
				}

				visiting.Remove(local);
				return root;
			case IMethodSymbol { Name: "Slice" } method when IsSpan(method.ContainingType)
				&& syntax is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access }:
				return RootOfExpression(access.Expression, model, member, visiting);
			case IMethodSymbol method when IsSource(method) && IsSpan(method.ReturnType) && syntax is InvocationExpressionSyntax call:
				var callee = RootOf(method);
				return callee.Kind switch
				{
					RootKind.Parameter => RootOfExpression(call.ArgumentList.Arguments[callee.Index].Expression, model, member, visiting),
					RootKind.Field when IsOnThis(call.Expression) => callee,
					RootKind.Any => callee,
					_ => new Root(RootKind.Unknown),
				};
			case IPropertySymbol property when IsSource(property) && IsSpan(property.Type):
				var getter = RootOf(property);
				return getter.Kind == RootKind.Any || (getter.Kind == RootKind.Field && IsOnThis(syntax)) ? getter : new Root(RootKind.Unknown);
		}

		return new Root(RootKind.Unknown);
	}

	private static bool IsOnThis(ExpressionSyntax syntax) =>
		syntax is IdentifierNameSyntax or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax };

	private static Root Merge(Root left, Root right)
	{
		if (left.Kind == RootKind.Any)
			return right;
		if (right.Kind == RootKind.Any || left == right)
			return left;
		return new Root(RootKind.Unknown);
	}

	// Values

	private Expr LowerValue(ExpressionSyntax syntax)
	{
		var info = _model.GetTypeInfo(syntax);
		Expr result = _model.GetConstantValue(syntax) switch
		{
			{ HasValue: true, Value: int value } => new Literal(value, IrType.Int),
			{ HasValue: true, Value: double value } => new Literal(value, IrType.Double),
			{ HasValue: true, Value: bool value } => new Literal(value, IrType.Bool),
			{ HasValue: true, Value: char value } => new Literal(value, IrType.Char),
			{ HasValue: true, Value: string value } => new Literal(value, IrType.String),
			{ HasValue: true, Value: null } => new NullLiteral(new IrType(Kind.Object, Nullable: true)),
			_ => LowerCore(syntax),
		};

		// C# knows this reference is not null here, and its type in the output may be null.
		if (result is Name or FieldRef or Call or Element or Invoke && result.Type.Nullable && info.Nullability.FlowState == NullableFlowState.NotNull)
			result = new NonNull(result, result.Type with { Nullable = false });
		if (info.ConvertedType?.SpecialType != SpecialType.System_Double || result.Type.Kind is not (Kind.Int or Kind.Char))
			return result;
		return result switch
		{
			Literal { Value: int value } => new Literal((double)value, IrType.Double),
			Literal { Value: char value } => new Literal((double)value, IrType.Double),
			_ => new Convert(Conversion.IntToDouble, result, IrType.Double),
		};
	}

	private IrType TypeOf(ExpressionSyntax syntax) => Map(_model.GetTypeInfo(syntax).Type, syntax);

	private Expr LowerCore(ExpressionSyntax syntax)
	{
		switch (syntax)
		{
			case ParenthesizedExpressionSyntax inner:
				return LowerValue(inner.Expression);
			case CheckedExpressionSyntax { RawKind: (int)SyntaxKind.UncheckedExpression } inner:
				_unchecked++;
				var wrapped = LowerValue(inner.Expression);
				_unchecked--;
				return wrapped;
			case ThisExpressionSyntax:
				return new ThisRef(TypeOf(syntax));
			case IdentifierNameSyntax or MemberAccessExpressionSyntax:
				return LowerName(syntax);
			case ElementAccessExpressionSyntax element:
				return LowerElement(element);
			case InvocationExpressionSyntax invocation:
				return LowerInvocation(invocation);
			case BaseObjectCreationExpressionSyntax { Initializer: null, ArgumentList: { } arguments } creation
				when _model.GetSymbolInfo(creation).Symbol is IMethodSymbol constructor && IsSource(constructor.ContainingType):
				return new New(Owner(constructor.ContainingType, creation), ConstructorName(constructor), Arguments(arguments, constructor), TypeOf(creation));
			case ArrayCreationExpressionSyntax { Initializer: null, Type.RankSpecifiers: [{ Sizes: [{ } size] }] } creation:
				return new NewArray(LowerValue(size), TypeOf(creation));
			case ArrayCreationExpressionSyntax { Initializer: { } initializer }:
				return LowerArrayData(syntax, initializer.Expressions);
			case ImplicitArrayCreationExpressionSyntax creation:
				return LowerArrayData(syntax, creation.Initializer.Expressions);
			case InitializerExpressionSyntax { RawKind: (int)SyntaxKind.ArrayInitializerExpression } initializer:
				return LowerArrayData(syntax, initializer.Expressions);
			case CollectionExpressionSyntax collection when collection.Elements.All(element => element is ExpressionElementSyntax):
				return LowerArrayData(syntax, [.. collection.Elements.Cast<ExpressionElementSyntax>().Select(element => element.Expression)]);
			case SwitchExpressionSyntax switching:
				return LowerSwitchExpression(switching);
			case LambdaExpressionSyntax lambda:
				return LowerLambda(lambda);
			case IsPatternExpressionSyntax { Pattern: ConstantPatternSyntax { Expression: var constant } } test when constant.IsKind(SyntaxKind.NullLiteralExpression):
				return new Binary(BinaryOp.Equal, LowerValue(test.Expression), new NullLiteral(new IrType(Kind.Object, Nullable: true)), false, IrType.Bool);
			case IsPatternExpressionSyntax { Pattern: UnaryPatternSyntax { Pattern: ConstantPatternSyntax { Expression: var constant } } } test
				when constant.IsKind(SyntaxKind.NullLiteralExpression):
				return new Binary(BinaryOp.NotEqual, LowerValue(test.Expression), new NullLiteral(new IrType(Kind.Object, Nullable: true)), false, IrType.Bool);
			case BinaryExpressionSyntax binary:
				return LowerBinary(binary);
			case PrefixUnaryExpressionSyntax unary:
				return LowerUnary(unary, unary.Operand, isPrefix: true);
			case PostfixUnaryExpressionSyntax unary:
				return LowerUnary(unary, unary.Operand, isPrefix: false);
			case AssignmentExpressionSyntax assignment:
				return LowerAssignment(assignment);
			case ConditionalExpressionSyntax conditional when !IsSpan(_model.GetTypeInfo(conditional).Type):
				return new Conditional(LowerValue(conditional.Condition), LowerValue(conditional.WhenTrue), LowerValue(conditional.WhenFalse), TypeOf(conditional));
			case CastExpressionSyntax cast:
				return LowerCast(cast);
			case StackAllocArrayCreationExpressionSyntax:
				Report(syntax, "span", "stackalloc is the initializer of a span local.");
				return Zero;
		}

		Report(syntax, "expression", $"{syntax.Kind()} has no lowering.");
		return Zero;
	}

	private Expr Receiver(ExpressionSyntax syntax) =>
		Unwrap(syntax) is MemberAccessExpressionSyntax access ? LowerValue(access.Expression) : new ThisRef(new IrType(Kind.Object, Name: _type.Name));

	private Expr LowerName(ExpressionSyntax syntax)
	{
		if (syntax is MemberAccessExpressionSyntax { Name.Identifier.Text: var member } access)
		{
			var receiver = _model.GetTypeInfo(access.Expression).Type;
			if (IsSpan(receiver) && member == "Length")
				return SpanOf(access.Expression).Count;
			if (IsSpan(receiver) && member == "IsEmpty")
				return new Binary(BinaryOp.Equal, SpanOf(access.Expression).Count, Zero, false, IrType.Bool);
			if ((receiver is IArrayTypeSymbol || receiver?.SpecialType == SpecialType.System_String) && member == "Length")
				return new Length(LowerValue(access.Expression));
		}

		var symbol = _model.GetSymbolInfo(syntax).Symbol;
		switch (symbol)
		{
			case ILocalSymbol local:
				return new Name(Rename(symbol.Name), LocalType(local, syntax));
			case IParameterSymbol { Type: var type }:
				return new Name(Rename(symbol.Name), Map(type, syntax));
			case IFieldSymbol field when IsSource(field):
				return new FieldRef(field.IsStatic ? null : Receiver(syntax), Owner(field.ContainingType, syntax), field.Name, Map(field.Type, syntax));
			case IPropertySymbol property when IsSource(property):
				if (IsSpan(property.Type))
					break;
				return new Call(property.IsStatic ? null : Receiver(syntax), Owner(property.ContainingType, syntax), property.Name, [], true, Map(property.Type, syntax));
			case IMethodSymbol { MethodKind: MethodKind.Ordinary } method when IsSource(method):
				if (!method.IsStatic && syntax is MemberAccessExpressionSyntax { Expression: var receiver } && !IsPure(receiver))
					Report(syntax, "expression", "TypeScript writes the object of a method that becomes a delegate twice, so it has no side effect.");
				return new MethodReference(
					method.IsStatic ? null : Receiver(syntax), Owner(method.ContainingType, syntax), method.Name, Map(_model.GetTypeInfo(syntax).ConvertedType, syntax));
		}

		if (symbol is IPropertySymbol)
			Report(syntax, "span-return", "A call that returns a span is the whole right side of a declaration, an assignment or a return.");
		else
			Report(syntax, "member", $"{symbol?.ToDisplayString() ?? syntax.ToString()} has no lowering.");
		return Zero;
	}

	private Expr LowerElement(ElementAccessExpressionSyntax element)
	{
		var receiver = _model.GetTypeInfo(element.Expression).Type;
		if (element.ArgumentList.Arguments is not [{ Expression: { } index }] || index is RangeExpressionSyntax)
		{
			Report(element, "expression", "An element access has one index, and a range gives a span.");
			return Zero;
		}

		if (IsSpan(receiver))
		{
			var span = SpanOf(element.Expression);
			return new Element(span.Array, Add(span.Offset, LowerValue(index)), new IrType(span.Array.Type.Element));
		}

		if (receiver is IArrayTypeSymbol)
		{
			var lowered = LowerValue(element.Expression);
			return new Element(lowered, LowerValue(index), lowered.Type.ElementType());
		}
		if (receiver?.SpecialType == SpecialType.System_String)
			return new CharAt(LowerValue(element.Expression), LowerValue(index));
		Report(element, "expression", $"An index into {receiver?.ToDisplayString() ?? "?"} has no lowering.");
		return Zero;
	}

	private Expr LowerInvocation(InvocationExpressionSyntax invocation)
	{
		if (_model.GetSymbolInfo(invocation).Symbol is not IMethodSymbol method)
		{
			Report(invocation, "call", "This call does not bind to a method.");
			return Zero;
		}

		if (method.MethodKind == MethodKind.DelegateInvoke)
			return new Invoke(LowerValue(invocation.Expression), Arguments(invocation.ArgumentList, method), Map(method.ReturnType, invocation));
		if (Bulk(invocation, method) is { } bulk)
			return bulk;
		if (method is { Name: "IsNaN", ContainingType.SpecialType: SpecialType.System_Double } && method.Parameters is [{ Type.SpecialType: SpecialType.System_Double }])
			return new Intrinsic(IntrinsicKind.IsNaN, Arguments(invocation.ArgumentList, method), IrType.Bool);
		if (method.ContainingType is { Name: "Math", ContainingNamespace.Name: "System" } && MathIntrinsic(method.Name) is { } intrinsic
			&& method.Parameters.All(parameter => Primitive(parameter.Type) is Kind.Int or Kind.Double))
			return new Intrinsic(intrinsic, Arguments(invocation.ArgumentList, method), Map(method.ReturnType, invocation));
		if (IsSource(method) && method.MethodKind == MethodKind.Ordinary)
		{
			if (!IsSpan(method.ReturnType))
				return CallOf(invocation, method, Map(method.ReturnType, invocation));
			Report(invocation, "span-return", "A call that returns a span is the whole right side of a declaration, an assignment or a return.");
			return Zero;
		}

		Report(invocation, "call", $"{method.ContainingType.ToDisplayString()}.{method.Name} has no lowering.");
		return Zero;
	}

	// The functions every target computes to the same bits. Sine, cosine and powers are not among them.
	private static IntrinsicKind? MathIntrinsic(string name) => name switch
	{
		"Floor" => IntrinsicKind.Floor,
		"Ceiling" => IntrinsicKind.Ceiling,
		"Sign" => IntrinsicKind.Sign,
		"Sqrt" => IntrinsicKind.Sqrt,
		"Abs" => IntrinsicKind.Abs,
		"Min" => IntrinsicKind.Min,
		"Max" => IntrinsicKind.Max,
		_ => null,
	};

	private Call CallOf(InvocationExpressionSyntax invocation, IMethodSymbol method, IrType type) =>
		new(method.IsStatic ? null : Receiver(invocation.Expression), Owner(method.ContainingType, invocation), method.Name, Arguments(invocation.ArgumentList, method), false, type);

	private List<Expr> Arguments(ArgumentListSyntax list, IMethodSymbol method)
	{
		var arguments = new List<Expr>();
		if (list.Arguments.Count != method.Parameters.Length || list.Arguments.Any(argument => argument.NameColon is not null))
		{
			Report(list, "call", "A call gives every argument in order, without names.");
			return arguments;
		}

		for (var i = 0; i < list.Arguments.Count; i++)
		{
			var value = list.Arguments[i].Expression;
			var parameter = method.Parameters[i];
			if (IsSpan(parameter.Type))
			{
				var span = SpanOf(value);
				arguments.Add(span.Array);
				arguments.Add(span.Offset);
				arguments.Add(span.Count);
				continue;
			}

			if (parameter.RefKind == RefKind.None)
				RefuseCopy(value);
			arguments.Add(LowerValue(value));
		}

		return arguments;
	}

	/// <summary>Fill, Clear and CopyTo of a span or an array, and Array's Fill, Clear and Copy, none of which allocates.</summary>
	private Expr? Bulk(InvocationExpressionSyntax invocation, IMethodSymbol method)
	{
		var arguments = invocation.ArgumentList.Arguments.Select(argument => argument.Expression).ToList();
		var receiver = invocation.Expression is MemberAccessExpressionSyntax access ? access.Expression : null;
		var receiverType = receiver is null ? null : _model.GetTypeInfo(receiver).Type;
		var isArrayClass = method.ContainingType is { Name: "Array", ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } };
		// The methods of a span, Array's CopyTo, and MemoryExtensions' CopyTo of an array to a span.
		if (receiver is not null && (IsSpan(receiverType) || receiverType is IArrayTypeSymbol))
		{
			switch (method.Name, arguments.Count)
			{
				case ("Fill", 1) when IsSpan(receiverType):
					return Fill(SpanOf(receiver), arguments[0]);
				case ("Clear", 0) when IsSpan(receiverType):
					return Fill(SpanOf(receiver), null);
				case ("CopyTo", 1):
					return Copy(SpanOf(receiver), SpanOf(arguments[0]));
				case ("CopyTo", 2) when receiverType is IArrayTypeSymbol:
					return Copy(SpanOf(receiver), Slice(SpanOf(arguments[0]), arguments[1], null, isEnd: false));
			}
		}

		if (!isArrayClass)
			return null;
		switch (method.Name, arguments.Count)
		{
			case ("Fill", 2):
				return Fill(SpanOf(arguments[0]), arguments[1]);
			case ("Fill", 4):
				return Fill(Slice(SpanOf(arguments[0]), arguments[2], arguments[3], isEnd: false), arguments[1]);
			case ("Clear", 1):
				return Fill(SpanOf(arguments[0]), null);
			case ("Clear", 3):
				return Fill(Slice(SpanOf(arguments[0]), arguments[1], arguments[2], isEnd: false), null);
			case ("Copy", 3):
				return Copy(Slice(SpanOf(arguments[0]), null, arguments[2], isEnd: false), SpanOf(arguments[1]));
			case ("Copy", 5):
				return Copy(Slice(SpanOf(arguments[0]), arguments[1], arguments[4], isEnd: false), Slice(SpanOf(arguments[2]), arguments[3], null, isEnd: false));
		}

		return null;
	}

	/// <summary>Writes <paramref name="value"/> to each element of a span, or the element's zero when it is null, as Clear does.</summary>
	private Intrinsic Fill(Triple target, ExpressionSyntax? value)
	{
		var element = target.Array.Type.Element;
		Expr written = value is not null ? LowerValue(value) : element switch
		{
			Kind.Double => new Literal(0.0, IrType.Double),
			Kind.Char => new Literal('\0', IrType.Char),
			Kind.Bool => new Literal(false, IrType.Bool),
			Kind.Object => new NullLiteral(new IrType(Kind.Object, Nullable: true)),
			_ => Zero,
		};
		return new Intrinsic(IntrinsicKind.Fill, [target.Array, target.Offset, target.Count, written], IrType.Void);
	}

	/// <summary>Copies the whole source to the start of the target.</summary>
	private static Intrinsic Copy(Triple source, Triple target) =>
		new(IntrinsicKind.Copy, [source.Array, source.Offset, target.Array, target.Offset, source.Count], IrType.Void);

	/// <summary>An array of constants, which a static readonly field holds as a table.</summary>
	private Expr LowerArrayData(ExpressionSyntax syntax, IReadOnlyList<ExpressionSyntax> elements)
	{
		var type = Map(_model.GetTypeInfo(syntax).ConvertedType, syntax);
		if (!_arrayData)
			Report(syntax, "expression", "An array with elements is the initializer of a static readonly field.");
		else if (type.Kind != Kind.Array || type.Element == Kind.Object)
			Report(syntax, "expression", "An array with elements holds ints, doubles, chars or bools.");
		foreach (var element in elements.Where(element => !_model.GetConstantValue(element).HasValue))
			Report(element, "expression", "An element of an array with elements is a constant.");
		return new ArrayLiteral([.. elements.Select(LowerValue)], type);
	}

	/// <summary>A lambda, which every target writes as a function of its own. It captures <c>this</c> only.</summary>
	private Expr LowerLambda(LambdaExpressionSyntax lambda)
	{
		if (_model.GetSymbolInfo(lambda).Symbol is not IMethodSymbol symbol)
		{
			Report(lambda, "lambda", "This lambda does not bind to a delegate.");
			return Zero;
		}

		var type = Map(_model.GetTypeInfo(lambda).ConvertedType, lambda);
		foreach (var name in lambda.DescendantNodes().OfType<IdentifierNameSyntax>())
		{
			if (_model.GetSymbolInfo(name).Symbol is { Kind: SymbolKind.Local or SymbolKind.Parameter } captured
				&& !captured.DeclaringSyntaxReferences.Any(reference => reference.SyntaxTree == lambda.SyntaxTree && lambda.Span.Contains(reference.Span)))
				Report(name, "lambda", $"The lambda captures {captured.Name}. A lambda captures this only: Java captures no local that changes.");
		}

		var returnsSpan = _returnsSpan;
		_returnsSpan = false;
		var parameters = Parameters(symbol, lambda);
		var returnType = Map(symbol.ReturnType, lambda);
		List<Stmt> body;
		if (lambda.Block is { } block)
			body = LowerBlock(block.Statements, 0);
		else if (symbol.ReturnsVoid)
			body = [new Evaluate(LowerValue(lambda.ExpressionBody!))];
		else
			body = [new ReturnValue(LowerValue(lambda.ExpressionBody!))];
		_returnsSpan = returnsSpan;
		return new Lambda(parameters, returnType, body, type);
	}

	private Expr LowerBinary(BinaryExpressionSyntax binary)
	{
		BinaryOp? found = binary.Kind() switch
		{
			SyntaxKind.AddExpression => BinaryOp.Add,
			SyntaxKind.SubtractExpression => BinaryOp.Subtract,
			SyntaxKind.MultiplyExpression => BinaryOp.Multiply,
			SyntaxKind.DivideExpression => BinaryOp.Divide,
			SyntaxKind.ModuloExpression => BinaryOp.Remainder,
			SyntaxKind.LeftShiftExpression => BinaryOp.ShiftLeft,
			SyntaxKind.RightShiftExpression => BinaryOp.ShiftRight,
			SyntaxKind.BitwiseAndExpression => BinaryOp.BitAnd,
			SyntaxKind.BitwiseOrExpression => BinaryOp.BitOr,
			SyntaxKind.ExclusiveOrExpression => BinaryOp.BitXor,
			SyntaxKind.LogicalAndExpression => BinaryOp.And,
			SyntaxKind.LogicalOrExpression => BinaryOp.Or,
			SyntaxKind.EqualsExpression => BinaryOp.Equal,
			SyntaxKind.NotEqualsExpression => BinaryOp.NotEqual,
			SyntaxKind.LessThanExpression => BinaryOp.Less,
			SyntaxKind.LessThanOrEqualExpression => BinaryOp.LessOrEqual,
			SyntaxKind.GreaterThanExpression => BinaryOp.Greater,
			SyntaxKind.GreaterThanOrEqualExpression => BinaryOp.GreaterOrEqual,
			_ => null,
		};
		if (found is not { } op)
		{
			Report(binary, "expression", $"{binary.Kind()} has no lowering.");
			return Zero;
		}

		var left = LowerValue(binary.Left);
		var right = LowerValue(binary.Right);
		var type = TypeOf(binary);
		if ((left.Type.Kind == Kind.String || right.Type.Kind == Kind.String) && op is not (BinaryOp.Equal or BinaryOp.NotEqual))
			Report(binary, "expression", "An operator on strings other than == and != has no lowering yet.");
		if (left.Type.Kind == Kind.Bool && op is BinaryOp.BitAnd or BinaryOp.BitOr or BinaryOp.BitXor)
			Report(binary, "expression", "A bitwise operator on bools has no lowering. Write && or ||.");
		return new Binary(op, left, right, Wraps(op, type), type);
	}

	private bool Wraps(BinaryOp op, IrType type) =>
		_unchecked > 0 && type.Kind == Kind.Int && op is BinaryOp.Add or BinaryOp.Subtract or BinaryOp.Multiply or BinaryOp.ShiftLeft;

	private Expr LowerUnary(ExpressionSyntax unary, ExpressionSyntax operand, bool isPrefix)
	{
		var type = TypeOf(unary);
		switch (unary.Kind())
		{
			case SyntaxKind.UnaryMinusExpression:
				return new Unary(UnaryOp.Negate, LowerValue(operand), _unchecked > 0 && type.Kind == Kind.Int, type);
			case SyntaxKind.UnaryPlusExpression or SyntaxKind.SuppressNullableWarningExpression:
				return LowerValue(operand);
			case SyntaxKind.LogicalNotExpression:
				return new Unary(UnaryOp.Not, LowerValue(operand), false, type);
			case SyntaxKind.BitwiseNotExpression:
				return new Unary(UnaryOp.BitNot, LowerValue(operand), false, type);
			case SyntaxKind.PreIncrementExpression or SyntaxKind.PostIncrementExpression or SyntaxKind.PreDecrementExpression or SyntaxKind.PostDecrementExpression:
				if (_unchecked > 0)
					Report(unary, "expression", "++ and -- are not wrapped to 32 bits, so they stay outside unchecked.");
				return new Step(LowerTarget(operand), unary.Kind() is SyntaxKind.PreIncrementExpression or SyntaxKind.PostIncrementExpression, isPrefix, type);
		}

		Report(unary, "expression", $"{unary.Kind()} has no lowering.");
		return Zero;
	}

	private Expr LowerTarget(ExpressionSyntax syntax)
	{
		syntax = Unwrap(syntax);
		var target = syntax is ElementAccessExpressionSyntax element ? LowerElement(element) : LowerName(syntax);
		if (target is not (Name or FieldRef or Element))
			Report(syntax, "expression", "An assignment writes a local, a parameter, a field or an element.");
		return target;
	}

	private Expr LowerAssignment(AssignmentExpressionSyntax assignment)
	{
		if (IsSpan(_model.GetTypeInfo(assignment.Left).Type))
		{
			Report(assignment, "span", "A span is assigned in a statement of its own.");
			return Zero;
		}

		var target = LowerTarget(assignment.Left);
		var value = LowerValue(assignment.Right);
		if (assignment.IsKind(SyntaxKind.SimpleAssignmentExpression))
		{
			RefuseCopy(assignment.Right);
			return new Assign(target, value, target.Type);
		}

		BinaryOp? found = assignment.Kind() switch
		{
			SyntaxKind.AddAssignmentExpression => BinaryOp.Add,
			SyntaxKind.SubtractAssignmentExpression => BinaryOp.Subtract,
			SyntaxKind.MultiplyAssignmentExpression => BinaryOp.Multiply,
			SyntaxKind.DivideAssignmentExpression => BinaryOp.Divide,
			SyntaxKind.ModuloAssignmentExpression => BinaryOp.Remainder,
			SyntaxKind.LeftShiftAssignmentExpression => BinaryOp.ShiftLeft,
			SyntaxKind.RightShiftAssignmentExpression => BinaryOp.ShiftRight,
			SyntaxKind.AndAssignmentExpression => BinaryOp.BitAnd,
			SyntaxKind.OrAssignmentExpression => BinaryOp.BitOr,
			SyntaxKind.ExclusiveOrAssignmentExpression => BinaryOp.BitXor,
			_ => null,
		};
		if (found is not { } op)
		{
			Report(assignment, "expression", $"{assignment.Kind()} has no lowering.");
			return Zero;
		}

		// A target writes these differently from the operator alone, so the assignment is written out in full.
		var wraps = Wraps(op, target.Type);
		if (!wraps && op != BinaryOp.Remainder && !(op == BinaryOp.Divide && target.Type.Kind == Kind.Int) && target.Type.Kind != Kind.Bool)
			return new CompoundAssign(op, target, value, target.Type);
		if (!IsPure(assignment.Left))
			Report(assignment.Left, "expression", "The target of this assignment is written twice in the output, so it has no side effect.");
		return new Assign(target, new Binary(op, target, value, wraps, target.Type), target.Type);
	}

	private Expr LowerCast(CastExpressionSyntax cast)
	{
		var operand = LowerValue(cast.Expression);
		var target = Primitive(_model.GetTypeInfo(cast).Type);
		switch (operand.Type.Kind, target)
		{
			case (Kind.Int, Kind.Int) or (Kind.Double, Kind.Double) or (Kind.Char, Kind.Char) or (Kind.Char, Kind.Int):
				return operand;
			case (Kind.Int or Kind.Char, Kind.Double):
				return new Convert(Conversion.IntToDouble, operand, IrType.Double);
			case (Kind.Double, Kind.Int):
				return new Convert(Conversion.DoubleToInt, operand, IrType.Int);
			case (Kind.Int, Kind.Char):
				return new Convert(Conversion.IntToChar, operand, IrType.Char);
		}

		Report(cast, "expression", $"A cast to {cast.Type} has no lowering.");
		return Zero;
	}
}
