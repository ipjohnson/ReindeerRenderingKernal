// SPDX-License-Identifier: MIT
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ReindeerRenderingKernel.Transpile;

/// <summary>
/// The front end: reads C# with Roslyn's semantic model and lowers it to the tree of Ir.cs. A construct it has no
/// lowering for becomes a <see cref="Problem"/>, so what it accepts is the subset of docs/transpile/subset.md.
/// </summary>
internal sealed partial class Lowerer(CSharpCompilation compilation, IReadOnlyList<Unit> units, List<Problem> problems)
{
	private static readonly Literal Zero = new(0, IrType.Int);

	// Words one of the targets reserves and C# does not.
	private static readonly HashSet<string> Reserved =
	[
		"function", "var", "let", "final", "late", "dynamic", "extends", "implements", "import", "export", "package", "native", "super", "with",
		"arguments", "eval", "delete", "typeof", "instanceof", "boolean", "byte", "short", "transient", "synchronized", "strictfp", "covariant",
		"factory", "library", "mixin", "part", "show", "hide", "rethrow", "assert", "num", "required", "await", "yield", "async",

		// Names the runtimes and the Dart header bring into every file.
		"chars", "stack", "math", "arrayCopy",
	];

	private readonly Dictionary<ISymbol, Root> _roots = new(SymbolEqualityComparer.Default);
	private readonly Dictionary<ILocalSymbol, bool> _nullableLocals = new(SymbolEqualityComparer.Default);
	private readonly Dictionary<string, string> _unitOfPath = units.SelectMany(unit => unit.Sources.Select(source => (source.Path, unit.Name)))
		.ToDictionary(pair => pair.Path, pair => pair.Name, StringComparer.Ordinal);
	private readonly Dictionary<string, SortedSet<(string Unit, string Type, bool IsDelegate)>> _imports = [];
	private Unit _unit = null!;
	private string _declaring = null!;
	private bool _staticInitializer;
	private SemanticModel _model = null!;
	private INamedTypeSymbol _type = null!;
	private bool _returnsSpan;
	private int _unchecked;
	private int _temporaries;
	private bool _arrayData;

	private enum RootKind
	{
		Any,
		Parameter,
		Field,
		Unknown,
	}

	/// <summary>Whose array a returned span views: one span parameter's, or one span field's of <c>this</c>.</summary>
	private readonly record struct Root(RootKind Kind, int Index = -1, string? Field = null);

	private readonly record struct Triple(Expr Array, Expr Offset, Expr Count);

	public List<LoweredUnit> Lower() => [.. units.Select(LowerUnit)];

	private LoweredUnit LowerUnit(Unit unit)
	{
		_unit = unit;
		_imports.Clear();
		var classes = new List<ClassDecl>();
		var delegates = new List<DelegateDecl>();
		var merged = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
		foreach (var tree in compilation.SyntaxTrees.Where(tree => _unitOfPath.GetValueOrDefault(tree.FilePath) == unit.Name))
		{
			_model = compilation.GetSemanticModel(tree);
			foreach (var node in tree.GetRoot().DescendantNodes())
			{
				switch (node)
				{
					case BaseTypeDeclarationSyntax type when type.Parent is TypeDeclarationSyntax:
						Report(type, "type", "A nested type has no lowering.");
						break;
					case TypeDeclarationSyntax type:
						// A partial type is lowered once, from all its parts, where its first part is.
						var symbol = _model.GetDeclaredSymbol(type)!;
						_declaring = symbol.Name;
						if (merged.Add(symbol) && LowerType(symbol) is { } lowered)
							classes.Add(lowered);
						break;
					case DelegateDeclarationSyntax declaration:
						_declaring = declaration.Identifier.Text;
						var invoke = _model.GetDeclaredSymbol(declaration)!.DelegateInvokeMethod!;
						delegates.Add(new DelegateDecl(declaration.Identifier.Text, Parameters(invoke, declaration), Map(invoke.ReturnType, declaration)));
						break;
					case EnumDeclarationSyntax declaration:
						_declaring = declaration.Identifier.Text;
						if (LowerEnum(declaration) is { } constants)
							classes.Add(constants);
						break;
				}
			}
		}

		var imports = classes.Select(declaration => declaration.Identifier).Concat(delegates.Select(declaration => declaration.Identifier)).Distinct().ToDictionary(
			name => name,
			name => (IReadOnlyList<Import>)[.. _imports.GetValueOrDefault(name, []).GroupBy(import => import.Unit).Select(group =>
				new Import(group.Key, [.. group.Select(import => import.Type)], [.. group.Where(import => import.IsDelegate).Select(import => import.Type)]))]);
		return new LoweredUnit(unit.Name, classes, delegates, imports);
	}

	/// <summary>The name of a type of the sources, which the type being lowered takes from the type's unit.</summary>
	private string Owner(INamedTypeSymbol type, SyntaxNode at)
	{
		var path = type.DeclaringSyntaxReferences.FirstOrDefault()?.SyntaxTree.FilePath;
		if (path is null || !_unitOfPath.TryGetValue(path, out var owner) || type.Name == _declaring)
			return type.Name;
		if (owner != _unit.Name && !_unit.Uses.Contains(owner))
			Report(at, "unit", $"{type.Name} is in the unit {owner}, which the unit {_unit.Name} does not use.");
		if (_staticInitializer && owner == _unit.Name)
			Report(at, "load", $"A static field's value names {type.Name}, which TypeScript may not have loaded yet.");
		if (!_imports.TryGetValue(_declaring, out var imports))
			_imports[_declaring] = imports = [];
		imports.Add((owner, type.Name, type.TypeKind == TypeKind.Delegate));
		return type.Name;
	}

	private void Report(SyntaxNode node, string rule, string text)
	{
		var span = node.GetLocation().GetLineSpan();
		problems.Add(new Problem(span.Path, span.StartLinePosition.Line + 1, rule, text));
	}

	private static string Rename(string name) => Reserved.Contains(name) ? name + "_" : name;

	/// <summary>
	/// The array of a span field. Another type reads it to rebuild a span this type returns, so it has no leading
	/// underscore, which makes a name private to its library in Dart.
	/// </summary>
	private static string ArrayField(string field) => field.TrimStart('_') + "_a";

	private string Fresh(string suffix) => $"t{++_temporaries}_{suffix}";

	private static bool IsSource(ISymbol symbol) => symbol.DeclaringSyntaxReferences.Length > 0;

	private static bool IsSpan(ITypeSymbol? type) =>
		type is INamedTypeSymbol { Name: "Span" or "ReadOnlySpan", IsGenericType: true, ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } };

	private static bool IsSourceStruct(ITypeSymbol? type) => type is INamedTypeSymbol { TypeKind: TypeKind.Struct } named && IsSource(named);

	private static ExpressionSyntax Unwrap(ExpressionSyntax syntax)
	{
		while (syntax is ParenthesizedExpressionSyntax parenthesized)
			syntax = parenthesized.Expression;
		return syntax;
	}

	private static Kind Primitive(ITypeSymbol? type) => type is INamedTypeSymbol { TypeKind: TypeKind.Enum } ? Kind.Int : type?.SpecialType switch
	{
		SpecialType.System_Int32 => Kind.Int,
		SpecialType.System_Double => Kind.Double,
		SpecialType.System_Boolean => Kind.Bool,
		SpecialType.System_Char => Kind.Char,
		SpecialType.System_String => Kind.String,
		SpecialType.System_Void => Kind.Void,
		_ => Kind.Object,
	};

	private IrType Map(ITypeSymbol? type, SyntaxNode at)
	{
		var primitive = Primitive(type);
		var nullable = type is { IsReferenceType: true, NullableAnnotation: NullableAnnotation.Annotated };
		if (primitive == Kind.String)
			return new IrType(Kind.String, Nullable: nullable);
		if (primitive != Kind.Object)
			return new IrType(primitive);
		if (type is IArrayTypeSymbol { Rank: 1 } array && Primitive(array.ElementType) is Kind.Int or Kind.Double or Kind.Char or Kind.Bool)
			return new IrType(Kind.Array, Primitive(array.ElementType), Nullable: nullable);
		if (type is IArrayTypeSymbol { Rank: 1, ElementType: INamedTypeSymbol { TypeKind: TypeKind.Class } element } && IsSource(element))
			return new IrType(Kind.Array, Kind.Object, Owner(element, at), nullable);
		if (type is INamedTypeSymbol { TypeKind: TypeKind.Delegate } function && IsSource(function))
			return new IrType(Kind.Delegate, Name: Owner(function, at), Nullable: nullable);
		if (type is INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Struct } named && IsSource(named))
			return new IrType(Kind.Object, Name: Owner(named, at), Nullable: nullable);
		if (IsSpan(type))
			Report(at, "span", "A span is a local, a parameter, a field of a ref struct or a return value.");
		else
			Report(at, "type", $"The type {type?.ToDisplayString() ?? "?"} has no lowering.");
		return IrType.Int;
	}

	private Kind SpanElement(ITypeSymbol type, SyntaxNode at)
	{
		var element = ((INamedTypeSymbol)type).TypeArguments[0];
		var kind = Primitive(element);
		if (kind is Kind.Int or Kind.Double or Kind.Char)
			return kind;
		Report(at, "span", $"A span of {element.ToDisplayString()} has no lowering. A span holds int, double or char.");
		return Kind.Int;
	}

	// Types and members

	private ClassDecl? LowerType(INamedTypeSymbol symbol)
	{
		var outer = _model;
		_type = symbol;
		var fields = new List<FieldDecl>();
		var methods = new List<MethodDecl>();
		var constructors = new List<(IMethodSymbol Symbol, ConstructorDecl Declaration)>();
		var parts = symbol.DeclaringSyntaxReferences.Select(reference => (TypeDeclarationSyntax)reference.GetSyntax()).ToList();
		foreach (var type in parts)
		{
			if (_unitOfPath.GetValueOrDefault(type.SyntaxTree.FilePath) != _unit.Name)
			{
				Report(type, "unit", $"A part of {symbol.Name} is in another unit. A partial type's parts are in one unit.");
				continue;
			}

			var isRefStruct = type is StructDeclarationSyntax && type.Modifiers.Any(SyntaxKind.RefKeyword);
			if (type is not ClassDeclarationSyntax && !isRefStruct)
			{
				Report(type, "type", $"A {type.Keyword.Text} that is not a ref struct is allowed by the subset and not emitted yet.");
				return null;
			}

			if (type.BaseList is not null)
				Report(type.BaseList, "type", "Inheritance and interfaces have no lowering.");
			if (type.TypeParameterList is not null)
				Report(type.TypeParameterList, "type", "A generic type has no lowering.");
			_model = compilation.GetSemanticModel(type.SyntaxTree);
			foreach (var member in type.Members)
			{
				switch (member)
				{
					case FieldDeclarationSyntax field:
						LowerFields(field, fields);
						break;
					case ConstructorDeclarationSyntax declaration:
						if (declaration.Modifiers.Any(SyntaxKind.StaticKeyword) || declaration.Initializer is not null)
							Report(declaration, "overload", "A constructor calls no other, and a type has no static constructor.");
						var constructor = _model.GetDeclaredSymbol(declaration)!;
						_returnsSpan = false;
						constructors.Add((constructor, new ConstructorDecl(
							ConstructorName(constructor), Parameters(constructor, declaration), Body(declaration.Body, declaration.ExpressionBody, isVoid: true))));
						break;
					case MethodDeclarationSyntax declaration:
						methods.Add(LowerMethod(declaration));
						break;
					case PropertyDeclarationSyntax declaration:
						if (LowerGetter(declaration) is { } getter)
							methods.Add(getter);
						break;
					case BaseTypeDeclarationSyntax:
						break;
					default:
						Report(member, "member", $"{member.Kind()} has no lowering.");
						break;
				}
			}
		}

		_model = outer;
		CheckConstructors(constructors, methods);
		return new ClassDecl(symbol.Name, symbol.IsStatic, fields, [.. constructors.Select(constructor => constructor.Declaration)], methods);
	}

	/// <summary>
	/// The name of a constructor of a type with several: <c>of</c> and the name of each parameter's type, such as
	/// <c>ofIntArrayInt</c>. TypeScript and Dart have one constructor, and C# has a signature per constructor.
	/// </summary>
	private static string? ConstructorName(IMethodSymbol constructor)
	{
		if (constructor.ContainingType.InstanceConstructors.Count(other => !other.IsImplicitlyDeclared) < 2)
			return null;
		return "of" + string.Concat(constructor.Parameters.Select(parameter => TypeWord(parameter.Type)));
	}

	private static string TypeWord(ITypeSymbol type) => type switch
	{
		IArrayTypeSymbol array => TypeWord(array.ElementType) + "Array",
		INamedTypeSymbol { IsGenericType: true } span when IsSpan(span) => TypeWord(span.TypeArguments[0]) + "Span",
		_ => type.SpecialType switch
		{
			SpecialType.System_Int32 => "Int",
			SpecialType.System_Double => "Double",
			SpecialType.System_Char => "Char",
			SpecialType.System_Boolean => "Bool",
			SpecialType.System_String => "String",
			_ => type.Name,
		},
	};

	/// <summary>Java keeps C#'s constructors as overloads, so two of them may not have one signature in the output.</summary>
	private void CheckConstructors(List<(IMethodSymbol Symbol, ConstructorDecl Declaration)> constructors, List<MethodDecl> methods)
	{
		var signatures = new HashSet<string>();
		foreach (var (symbol, declaration) in constructors)
		{
			var at = symbol.DeclaringSyntaxReferences[0].GetSyntax();
			var signature = string.Join(",", declaration.Parameters.Select(parameter => parameter.Type with { Nullable = false }));
			if (!signatures.Add(signature))
				Report(at, "overload", $"Two constructors of {symbol.ContainingType.Name} take the same types in the output, where an enum is an int.");
			if (declaration.Name is { } name && methods.Any(method => method.Identifier.Length > 0 && char.ToLowerInvariant(method.Identifier[0]) + method.Identifier[1..] == name))
				Report(at, "overload", $"The constructor {name} has the name of a method of {symbol.ContainingType.Name}.");
		}
	}

	/// <summary>An enum is a class of int constants. The values it names are folded where they are used.</summary>
	private ClassDecl? LowerEnum(EnumDeclarationSyntax declaration)
	{
		var symbol = _model.GetDeclaredSymbol(declaration)!;
		if (symbol.EnumUnderlyingType?.SpecialType != SpecialType.System_Int32)
		{
			Report(declaration, "type", "An enum is of int, which every target holds it as.");
			return null;
		}

		var constants = symbol.GetMembers().OfType<IFieldSymbol>().Where(field => field.HasConstantValue)
			.Select(field => new FieldDecl(field.Name, IrType.Int, true, true, false, new Literal((int)field.ConstantValue!, IrType.Int)));
		return new ClassDecl(symbol.Name, true, [.. constants], [], []);
	}

	private void LowerFields(FieldDeclarationSyntax declaration, List<FieldDecl> fields)
	{
		foreach (var variable in declaration.Declaration.Variables)
		{
			var field = (IFieldSymbol)_model.GetDeclaredSymbol(variable)!;
			var isPrivate = field.DeclaredAccessibility == Accessibility.Private;
			var initializer = variable.Initializer?.Value;
			if (field.IsStatic && !field.IsConst && !field.IsReadOnly)
			{
				Report(variable, "static-state", "A static field that changes is global mutable state.");
				continue;
			}

			if (IsSpan(field.Type))
			{
				var element = SpanElement(field.Type, variable);
				if (initializer is not null)
					Report(initializer, "span", "A span field is assigned in the constructor.");

				// The array is not private, because a caller reads it to rebuild a span this type returns.
				fields.Add(new FieldDecl(ArrayField(field.Name), IrType.ArrayOf(element), false, field.IsReadOnly, false, null));
				fields.Add(new FieldDecl(field.Name + "_o", IrType.Int, false, field.IsReadOnly, isPrivate, null));
				fields.Add(new FieldDecl(field.Name + "_n", IrType.Int, false, field.IsReadOnly, isPrivate, null));
				continue;
			}

			_arrayData = field.IsStatic && field.IsReadOnly;
			var type = Map(field.Type, variable);
			_staticInitializer = field.IsStatic;
			var value = initializer is null ? null : LowerValue(initializer);
			_staticInitializer = false;
			fields.Add(new FieldDecl(field.Name, type, field.IsStatic || field.IsConst, field.IsReadOnly || field.IsConst, isPrivate, value));
			_arrayData = false;
		}
	}

	private MethodDecl LowerMethod(MethodDeclarationSyntax declaration)
	{
		var method = _model.GetDeclaredSymbol(declaration)!;
		if (declaration.TypeParameterList is not null)
			Report(declaration.TypeParameterList, "member", "A generic method has no lowering.");
		if (declaration.Modifiers.Any(SyntaxKind.PartialKeyword))
			Report(declaration, "member", "A partial method has no lowering.");
		if (method.ContainingType.GetMembers(method.Name).Length > 1)
			Report(declaration, "overload", $"{method.Name} is overloaded, and TypeScript and Dart have no overloads.");
		if (method.IsExtensionMethod || method.IsAsync || method.IsVirtual || method.IsOverride || method.IsAbstract)
			Report(declaration, "member", "Extension, async, virtual, override and abstract methods have no lowering.");
		_returnsSpan = IsSpan(method.ReturnType);
		if (_returnsSpan)
			RootOf(method);
		var returnType = _returnsSpan ? IrType.Packed : Map(method.ReturnType, declaration.ReturnType);
		return new MethodDecl(
			method.Name, Parameters(method, declaration), returnType, method.IsStatic, method.DeclaredAccessibility == Accessibility.Private, false,
			Body(declaration.Body, declaration.ExpressionBody, method.ReturnsVoid));
	}

	private MethodDecl? LowerGetter(PropertyDeclarationSyntax declaration)
	{
		var property = _model.GetDeclaredSymbol(declaration)!;
		var accessor = declaration.AccessorList is { Accessors: [{ RawKind: (int)SyntaxKind.GetAccessorDeclaration } single] } ? single : null;
		var arrow = declaration.ExpressionBody ?? accessor?.ExpressionBody;
		if (arrow is null && accessor?.Body is null)
		{
			Report(declaration, "member", "A property is a getter with a body. Auto-properties and setters are not emitted yet.");
			return null;
		}

		_returnsSpan = IsSpan(property.Type);
		if (_returnsSpan)
			RootOf(property);
		var type = _returnsSpan ? IrType.Packed : Map(property.Type, declaration.Type);
		return new MethodDecl(
			property.Name, [], type, property.IsStatic, property.DeclaredAccessibility == Accessibility.Private, true,
			Body(accessor?.Body, arrow, isVoid: false));
	}

	private List<Parameter> Parameters(IMethodSymbol method, SyntaxNode at)
	{
		var parameters = new List<Parameter>();
		foreach (var parameter in method.Parameters)
		{
			var name = Rename(parameter.Name);
			if (parameter.IsParams || parameter.HasExplicitDefaultValue)
				Report(at, "member", $"The parameter {parameter.Name} is params or has a default, which has no lowering.");
			if (IsSpan(parameter.Type))
			{
				var element = SpanElement(parameter.Type, at);
				parameters.Add(new Parameter(name + "_a", IrType.ArrayOf(element)));
				parameters.Add(new Parameter(name + "_o", IrType.Int));
				parameters.Add(new Parameter(name + "_n", IrType.Int));
				continue;
			}

			if (IsSourceStruct(parameter.Type) && parameter.RefKind == RefKind.None)
				Report(at, "struct-copy", $"The parameter {parameter.Name} copies a struct, and the targets share one object. Pass it by ref.");
			else if (parameter.RefKind != RefKind.None && !(parameter.RefKind == RefKind.Ref && IsSourceStruct(parameter.Type)))
				Report(at, "member", $"The parameter {parameter.Name} is {parameter.RefKind.ToString().ToLowerInvariant()}, which is allowed by the subset and not emitted yet.");
			parameters.Add(new Parameter(name, Map(parameter.Type, at)));
		}

		return parameters;
	}

	private List<Stmt> Body(BlockSyntax? block, ArrowExpressionClauseSyntax? arrow, bool isVoid)
	{
		if (block is not null)
			return LowerBlock(block.Statements, 0);
		var statements = new List<Stmt>();
		if (arrow is null)
			return statements;
		if (_returnsSpan)
			statements.Add(SpanReturn(arrow.Expression));
		else if (isVoid)
			statements.Add(new Evaluate(LowerValue(arrow.Expression)));
		else
			statements.Add(new ReturnValue(LowerValue(arrow.Expression)));
		return statements;
	}

	// Statements

	private List<Stmt> LowerBlock(IReadOnlyList<StatementSyntax> statements, int start)
	{
		var into = new List<Stmt>();
		for (var i = start; i < statements.Count; i++)
		{
			if (StackAllocation(statements[i]) is { } allocation)
			{
				var (local, creation) = allocation;
				var element = SpanElement(local.Type, creation);
				var count = creation.Type is ArrayTypeSyntax { RankSpecifiers: [{ Sizes: [{ } size] }] } && creation.Initializer is null ? LowerValue(size) : Zero;
				if (ReferenceEquals(count, Zero))
					Report(creation, "span", "stackalloc gives one length and no initializer.");
				into.Add(new StackAllocate(Rename(local.Name), element, count, LowerBlock(statements, i + 1)));
				return into;
			}

			LowerStatement(statements[i], into);
		}

		return into;
	}

	private (ILocalSymbol Local, StackAllocArrayCreationExpressionSyntax Creation)? StackAllocation(StatementSyntax statement)
	{
		if (statement is not LocalDeclarationStatementSyntax { Declaration.Variables: [{ Initializer.Value: { } value } variable] }
			|| Unwrap(value) is not StackAllocArrayCreationExpressionSyntax creation)
			return null;
		var local = (ILocalSymbol)_model.GetDeclaredSymbol(variable)!;
		if (IsSpan(local.Type))
			return (local, creation);
		Report(creation, "span", "stackalloc is the initializer of a span local.");
		return null;
	}

	private Stmt Single(StatementSyntax statement)
	{
		var into = new List<Stmt>();
		LowerStatement(statement, into);
		return into is [var only] ? only : new Block(into);
	}

	private void LowerStatement(StatementSyntax statement, List<Stmt> into)
	{
		switch (statement)
		{
			case LocalDeclarationStatementSyntax local:
				foreach (var variable in local.Declaration.Variables)
					LowerLocal(variable, into);
				break;
			case ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression } assignment }
				when IsSpan(_model.GetTypeInfo(assignment.Left).Type):
				AssignSpan(SpanOf(assignment.Left), assignment.Right, into);
				break;
			case ExpressionStatementSyntax expression:
				into.Add(new Evaluate(LowerValue(expression.Expression)));
				break;
			case IfStatementSyntax branch:
				into.Add(new IfElse(LowerValue(branch.Condition), Single(branch.Statement), branch.Else is null ? null : Single(branch.Else.Statement)));
				break;
			case WhileStatementSyntax loop:
				into.Add(new WhileLoop(LowerValue(loop.Condition), Single(loop.Statement)));
				break;
			case DoStatementSyntax loop:
				into.Add(new DoLoop(Single(loop.Statement), LowerValue(loop.Condition)));
				break;
			case ForStatementSyntax loop:
				LowerFor(loop, into);
				break;
			case ForEachStatementSyntax loop:
				LowerForEach(loop, into);
				break;
			case SwitchStatementSyntax switching:
				LowerSwitch(switching, into);
				break;
			case ReturnStatementSyntax { Expression: null }:
				into.Add(new ReturnValue(null));
				break;
			case ReturnStatementSyntax { Expression: { } value }:
				into.Add(_returnsSpan ? SpanReturn(value) : new ReturnValue(LowerValue(value)));
				break;
			case BreakStatementSyntax:
				into.Add(new BreakLoop());
				break;
			case ContinueStatementSyntax:
				into.Add(new ContinueLoop());
				break;
			case BlockSyntax block:
				into.Add(new Block(LowerBlock(block.Statements, 0)));
				break;
			case CheckedStatementSyntax { RawKind: (int)SyntaxKind.UncheckedStatement } block:
				_unchecked++;
				into.Add(new Block(LowerBlock(block.Block.Statements, 0)));
				_unchecked--;
				break;
			case ThrowStatementSyntax { Expression: ObjectCreationExpressionSyntax creation }:
				var message = _model.GetTypeInfo(creation).Type?.Name ?? "Exception";
				if (creation.ArgumentList is { Arguments: [{ Expression: { } first }, ..] } && _model.GetConstantValue(first) is { HasValue: true, Value: string text })
					message += ": " + text;
				into.Add(new Throw(message));
				break;
			case EmptyStatementSyntax:
				break;
			default:
				Report(statement, "statement", $"{statement.Kind()} has no lowering.");
				break;
		}
	}

	private void LowerLocal(VariableDeclaratorSyntax variable, List<Stmt> into)
	{
		var local = (ILocalSymbol)_model.GetDeclaredSymbol(variable)!;
		var name = Rename(local.Name);
		var value = variable.Initializer?.Value;
		if (!IsSpan(local.Type))
		{
			if (value is not null)
				RefuseCopy(value);
			into.Add(new Declare(name, LocalType(local, variable), value is null ? null : LowerValue(value)));
			return;
		}

		var element = SpanElement(local.Type, variable);
		var arrayType = IrType.ArrayOf(element);
		if (value is null)
		{
			Report(variable, "span", "A span local has an initializer.");
			return;
		}

		if (SpanCall(value) is { } call)
		{
			var packed = new Name(name + "_p", IrType.Packed);
			into.Add(new Declare(packed.Identifier, IrType.Packed, call.Packed));
			into.Add(new Declare(name + "_a", arrayType, call.Array));
			into.Add(new Declare(name + "_o", IrType.Int, new Intrinsic(IntrinsicKind.PackedOffset, [packed], IrType.Int)));
			into.Add(new Declare(name + "_n", IrType.Int, new Intrinsic(IntrinsicKind.PackedLength, [packed], IrType.Int)));
			return;
		}

		if (StringOf(value) is { } text)
		{
			into.Add(new Declare(name + "_a", arrayType, new Intrinsic(IntrinsicKind.Chars, [LowerValue(text)], arrayType)));
			into.Add(new Declare(name + "_o", IrType.Int, Zero));
			into.Add(new Declare(name + "_n", IrType.Int, new Length(new Name(name + "_a", arrayType))));
			return;
		}

		var span = SpanOf(value);
		into.Add(new Declare(name + "_a", arrayType, span.Array));
		into.Add(new Declare(name + "_o", IrType.Int, span.Offset));
		into.Add(new Declare(name + "_n", IrType.Int, span.Count));
	}

	/// <summary>The string a span is made from, as <c>text</c> or <c>text.AsSpan()</c>.</summary>
	private ExpressionSyntax? StringOf(ExpressionSyntax syntax)
	{
		syntax = Unwrap(syntax);
		if (_model.GetTypeInfo(syntax).Type?.SpecialType == SpecialType.System_String)
			return syntax;
		return syntax is InvocationExpressionSyntax { ArgumentList.Arguments.Count: 0, Expression: MemberAccessExpressionSyntax { Name.Identifier.Text: "AsSpan" } access }
			&& _model.GetTypeInfo(access.Expression).Type?.SpecialType == SpecialType.System_String
			? access.Expression
			: null;
	}

	private void AssignSpan(Triple target, ExpressionSyntax value, List<Stmt> into)
	{
		if (SpanCall(value) is { } call)
		{
			var packed = new Name(Fresh("p"), IrType.Packed);
			into.Add(new Declare(packed.Identifier, IrType.Packed, call.Packed));
			into.Add(new Evaluate(new Assign(target.Array, call.Array, target.Array.Type)));
			into.Add(new Evaluate(new Assign(target.Offset, new Intrinsic(IntrinsicKind.PackedOffset, [packed], IrType.Int), IrType.Int)));
			into.Add(new Evaluate(new Assign(target.Count, new Intrinsic(IntrinsicKind.PackedLength, [packed], IrType.Int), IrType.Int)));
			return;
		}

		// The new offset and length are read before any part is written, because the value may be a slice of the target.
		var span = SpanOf(value);
		var offset = new Name(Fresh("o"), IrType.Int);
		var count = new Name(Fresh("n"), IrType.Int);
		into.Add(new Declare(offset.Identifier, IrType.Int, span.Offset));
		into.Add(new Declare(count.Identifier, IrType.Int, span.Count));
		into.Add(new Evaluate(new Assign(target.Array, span.Array, target.Array.Type)));
		into.Add(new Evaluate(new Assign(target.Offset, offset, IrType.Int)));
		into.Add(new Evaluate(new Assign(target.Count, count, IrType.Int)));
	}

	private Stmt SpanReturn(ExpressionSyntax value)
	{
		if (SpanCall(value) is { } call)
			return new ReturnValue(call.Packed);
		var span = SpanOf(value);
		if (span is { Offset: Literal { Value: 0 }, Count: Literal { Value: 0 } })
			return new ReturnValue(new Literal(0, IrType.Packed));
		return new ReturnValue(new Intrinsic(IntrinsicKind.Pack, [span.Offset, span.Count], IrType.Packed));
	}

	private void LowerFor(ForStatementSyntax loop, List<Stmt> into)
	{
		var declarations = new List<Declare>();
		foreach (var variable in loop.Declaration?.Variables ?? [])
		{
			var local = (ILocalSymbol)_model.GetDeclaredSymbol(variable)!;
			if (IsSpan(local.Type) || variable.Initializer is null)
				Report(variable, "statement", "A for statement declares locals that are not spans and have initializers.");
			else
				declarations.Add(new Declare(Rename(local.Name), LocalType(local, variable), LowerValue(variable.Initializer.Value)));
		}

		into.Add(new ForLoop(
			declarations, [.. loop.Initializers.Select(LowerValue)], loop.Condition is null ? null : LowerValue(loop.Condition),
			[.. loop.Incrementors.Select(LowerValue)], Single(loop.Statement)));
	}

	private void LowerForEach(ForEachStatementSyntax loop, List<Stmt> into)
	{
		var type = _model.GetTypeInfo(loop.Expression).Type;
		var item = _model.GetDeclaredSymbol(loop)!;
		if (!IsSpan(type) && type is not IArrayTypeSymbol)
		{
			Report(loop, "statement", "foreach runs over a span or an array.");
			return;
		}

		// The collection is read once, as C# reads it, so a body that assigns the span does not move the loop.
		var span = SpanOf(loop.Expression);
		var array = new Name(Fresh("a"), span.Array.Type);
		var offset = new Name(Fresh("o"), IrType.Int);
		var count = new Name(Fresh("n"), IrType.Int);
		var index = new Name(Fresh("i"), IrType.Int);
		into.Add(new Declare(array.Identifier, array.Type, span.Array));
		into.Add(new Declare(offset.Identifier, IrType.Int, span.Offset));
		into.Add(new Declare(count.Identifier, IrType.Int, span.Count));
		var elementType = span.Array.Type.ElementType();
		var itemType = LocalType(item, loop);
		Expr element = new Element(array, Add(offset, index), elementType);
		if (elementType.Nullable && !itemType.Nullable)
			element = new NonNull(element, itemType);
		var body = new List<Stmt> { new Declare(Rename(item.Name), itemType, element) };
		LowerStatement(loop.Statement, body);
		into.Add(new ForLoop(
			[new Declare(index.Identifier, IrType.Int, Zero)], [], new Binary(BinaryOp.Less, index, count, false, IrType.Bool),
			[new Step(index, true, false, IrType.Int)], new Block(body)));
	}

	/// <summary>
	/// The type of a local. C# gives a reference local declared with <c>var</c> a type that may be null, so it may be
	/// null in the output only when a value that may be null is assigned to it, or it runs over such an array.
	/// </summary>
	private IrType LocalType(ILocalSymbol local, SyntaxNode at)
	{
		var type = Map(local.Type, at);
		if (!type.Nullable)
			return type;
		var declaration = local.DeclaringSyntaxReferences[0].GetSyntax();
		var isVar = declaration switch
		{
			VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax { Type.IsVar: true } } => true,
			ForEachStatementSyntax { Type.IsVar: true } => true,
			_ => false,
		};
		if (!isVar)
			return type;
		if (!_nullableLocals.TryGetValue(local, out var nullable))
		{
			nullable = declaration switch
			{
				ForEachStatementSyntax loop => _model.GetTypeInfo(loop.Expression).Type is IArrayTypeSymbol { ElementNullableAnnotation: NullableAnnotation.Annotated },
				VariableDeclaratorSyntax { Initializer.Value: { } value } => MaybeNull(value),
				_ => true,
			};
			var member = declaration.Ancestors().FirstOrDefault(node => node is MemberDeclarationSyntax or AnonymousFunctionExpressionSyntax) ?? declaration;
			nullable = nullable || member.DescendantNodes().OfType<AssignmentExpressionSyntax>()
				.Any(assignment => SymbolEqualityComparer.Default.Equals(_model.GetSymbolInfo(assignment.Left).Symbol, local) && MaybeNull(assignment.Right));
			_nullableLocals[local] = nullable;
		}

		return type with { Nullable = nullable };
	}

	private bool MaybeNull(ExpressionSyntax value) => _model.GetTypeInfo(value).Nullability.FlowState != NullableFlowState.NotNull;

	// Switch

	private static bool IsSwitchable(ITypeSymbol? type) => Primitive(type) is Kind.Int or Kind.Char;

	/// <summary>
	/// A switch statement as an if chain. The value is read once, and each section's test runs before any body, so a
	/// section that changes the value does not change which section runs.
	/// </summary>
	private void LowerSwitch(SwitchStatementSyntax statement, List<Stmt> into)
	{
		if (!IsSwitchable(_model.GetTypeInfo(statement.Expression).Type))
		{
			Report(statement.Expression, "switch", "A switch tests an int, a char or an enum.");
			return;
		}

		var value = LowerValue(statement.Expression);
		if (value is not (Name or Literal))
		{
			var held = new Name(Fresh("s"), value.Type);
			into.Add(new Declare(held.Identifier, value.Type, value));
			value = held;
		}

		CheckSectionLocals(statement);
		Stmt? otherwise = null;
		var branches = new List<(Expr Test, Stmt Body)>();
		foreach (var section in statement.Sections)
		{
			Expr? test = null;
			var isDefault = false;
			foreach (var label in section.Labels)
			{
				switch (label)
				{
					case DefaultSwitchLabelSyntax:
						isDefault = true;
						break;
					case CaseSwitchLabelSyntax { Value: var constant }:
						test = Or(test, Equal(value, LowerValue(constant)));
						break;
					case CasePatternSwitchLabelSyntax { WhenClause: null, Pattern: var pattern }:
						test = Or(test, PatternTest(value, pattern));
						break;
					default:
						Report(label, "switch", "A case is a constant, constants joined by or, or default, without when.");
						break;
				}
			}

			var body = SectionBody(section, statement);
			if (isDefault)
				otherwise = body;
			else if (test is not null)
				branches.Add((test, body));
		}

		var chain = otherwise;
		for (var i = branches.Count - 1; i >= 0; i--)
			chain = new IfElse(branches[i].Test, branches[i].Body, chain);
		if (chain is not null)
			into.Add(chain);
	}

	/// <summary>A section's statements without the break that ends it, which leaves the switch as the end of an if's branch does.</summary>
	private Block SectionBody(SwitchSectionSyntax section, SwitchStatementSyntax statement)
	{
		var statements = section.Statements.ToList();
		if (statements is [.., BreakStatementSyntax])
			statements.RemoveAt(statements.Count - 1);
		else if (statements is [.., BlockSyntax { Statements: [.., BreakStatementSyntax] } last])
			statements = [.. statements.Take(statements.Count - 1), .. last.Statements.Take(last.Statements.Count - 1)];
		foreach (var exit in statements.SelectMany(kept => kept.DescendantNodesAndSelf().OfType<BreakStatementSyntax>()))
		{
			var target = exit.Ancestors().First(node => node is WhileStatementSyntax or DoStatementSyntax or ForStatementSyntax or ForEachStatementSyntax or SwitchStatementSyntax);
			if (target == statement)
				Report(exit, "switch", "A break leaves a switch only as the last statement of its section.");
		}

		return new Block(LowerBlock(statements, 0));
	}

	/// <summary>C# scopes a local of a section to the whole switch, and the output scopes it to its section.</summary>
	private void CheckSectionLocals(SwitchStatementSyntax statement)
	{
		foreach (var section in statement.Sections)
		{
			var locals = section.Statements.OfType<LocalDeclarationStatementSyntax>().SelectMany(local => local.Declaration.Variables)
				.Select(variable => _model.GetDeclaredSymbol(variable)).ToHashSet(SymbolEqualityComparer.Default);
			foreach (var other in statement.Sections.Where(other => other != section))
			{
				foreach (var use in other.DescendantNodes().OfType<IdentifierNameSyntax>().Where(use => locals.Contains(_model.GetSymbolInfo(use).Symbol)))
					Report(use, "switch", $"{use.Identifier.Text} is declared in another section of the switch.");
			}
		}
	}

	/// <summary>A switch expression as conditionals. Its last arm is <c>_</c>, which the output takes when no other arm matches.</summary>
	private Expr LowerSwitchExpression(SwitchExpressionSyntax switching)
	{
		var type = TypeOf(switching);
		if (!IsSwitchable(_model.GetTypeInfo(switching.GoverningExpression).Type))
		{
			Report(switching.GoverningExpression, "switch", "A switch tests an int, a char or an enum.");
			return Zero;
		}

		if (!IsPure(switching.GoverningExpression))
			Report(switching.GoverningExpression, "switch", "The value a switch expression tests is written once per arm in the output, so it has no side effect.");
		if (switching.Arms is not [.., { Pattern: DiscardPatternSyntax, WhenClause: null } last])
		{
			Report(switching, "switch", "A switch expression ends with the arm _, which the output takes when no other arm matches.");
			return Zero;
		}

		var value = LowerValue(switching.GoverningExpression);
		var result = LowerValue(last.Expression);
		for (var i = switching.Arms.Count - 2; i >= 0; i--)
		{
			var arm = switching.Arms[i];
			if (arm.WhenClause is not null)
				Report(arm.WhenClause, "switch", "An arm has no when.");
			result = new Conditional(PatternTest(value, arm.Pattern), LowerValue(arm.Expression), result, type);
		}

		return result;
	}

	private Expr PatternTest(Expr value, PatternSyntax pattern)
	{
		switch (pattern)
		{
			case ConstantPatternSyntax constant:
				return Equal(value, LowerValue(constant.Expression));
			case BinaryPatternSyntax { RawKind: (int)SyntaxKind.OrPattern } either:
				return Or(PatternTest(value, either.Left), PatternTest(value, either.Right));
			case ParenthesizedPatternSyntax inner:
				return PatternTest(value, inner.Pattern);
		}

		Report(pattern, "switch", "A pattern of a switch is a constant or constants joined by or.");
		return new Literal(false, IrType.Bool);
	}

	private static Binary Equal(Expr left, Expr right) => new(BinaryOp.Equal, left, right, false, IrType.Bool);

	private static Expr Or(Expr? left, Expr right) => left is null ? right : new Binary(BinaryOp.Or, left, right, false, IrType.Bool);

	private void RefuseCopy(ExpressionSyntax value)
	{
		if (IsSourceStruct(_model.GetTypeInfo(value).Type) && Unwrap(value) is not (ObjectCreationExpressionSyntax or ImplicitObjectCreationExpressionSyntax))
			Report(value, "struct-copy", "This copies a struct, and the targets share one object.");
	}
}
