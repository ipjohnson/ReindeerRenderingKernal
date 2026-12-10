using System.Globalization;
using System.Text;

namespace SplashTheMusical.Transpile;

/// <summary>What the three emitters share: statements, and the expressions every target writes the same way.</summary>
internal abstract class Emitter
{
	/// <summary>A packed span is its offset times this plus its length. Both stay under 2^53, which a double holds.</summary>
	protected const string PackFactor = "67108864";

	private readonly StringBuilder _text = new();
	private int _depth;

	public string Emit(Module module)
	{
		Header(module);
		foreach (var declaration in module.Delegates)
		{
			Line();
			Delegate(declaration);
		}

		foreach (var declaration in module.Classes)
		{
			Line();
			Class(declaration);
		}

		return _text.ToString();
	}

	protected abstract void Header(Module module);

	protected abstract void Delegate(DelegateDecl declaration);

	protected abstract void Class(ClassDecl declaration);

	protected abstract string TypeName(IrType type);

	protected abstract string Declaration(Declare declaration);

	protected abstract void Stack(StackAllocate allocation);

	protected abstract string ThrowText(string message);

	protected abstract string CharText(char value);

	protected abstract string NewArrayText(NewArray creation);

	protected abstract string ConvertText(Convert conversion);

	protected abstract string IntrinsicText(Intrinsic intrinsic);

	protected void Line(string text = "")
	{
		if (text.Length > 0)
			_text.Append('\t', _depth).Append(text);
		_text.Append('\n');
	}

	protected void Open(string header)
	{
		Line(header.Length == 0 ? "{" : header + " {");
		_depth++;
	}

	protected void Close(string trailer = "")
	{
		_depth--;
		Line("}" + trailer);
	}

	protected static string Camel(string name)
	{
		var camel = char.ToLowerInvariant(name[0]) + name[1..];
		return camel is "new" or "default" or "switch" or "is" or "in" or "do" or "for" or "if" ? camel + "_" : camel;
	}

	protected static string Suffix(Kind element) => element switch
	{
		Kind.Char => "U16",
		Kind.Double => "F64",
		_ => "I32",
	};

	protected void Statements(IReadOnlyList<Stmt> statements)
	{
		foreach (var statement in statements)
			Statement(statement);
	}

	protected void Statement(Stmt statement)
	{
		switch (statement)
		{
			case Declare declaration:
				Line(Declaration(declaration) + ";");
				break;
			case Evaluate evaluate:
				Line(Expression(evaluate.Expression) + ";");
				break;
			case IfElse branch:
				Open($"if ({Expression(branch.Test)})");
				Body(branch.Then);
				if (branch.Else is not null)
				{
					_depth--;
					Line("} else {");
					_depth++;
					Body(branch.Else);
				}

				Close();
				break;
			case WhileLoop loop:
				Open($"while ({Expression(loop.Test)})");
				Body(loop.Body);
				Close();
				break;
			case DoLoop loop:
				Open("do");
				Body(loop.Body);
				Close($" while ({Expression(loop.Test)});");
				break;
			case ForLoop loop:
				var first = loop.Declarations.Count > 0 ? ForDeclarations(loop.Declarations) : string.Join(", ", loop.Initializers.Select(Expression));
				var test = loop.Test is null ? "" : Expression(loop.Test);
				Open($"for ({first}; {test}; {string.Join(", ", loop.Incrementors.Select(Expression))})");
				Body(loop.Body);
				Close();
				break;
			case ReturnValue { Value: null }:
				Line("return;");
				break;
			case ReturnValue { Value: { } value }:
				Line($"return {Expression(value)};");
				break;
			case BreakLoop:
				Line("break;");
				break;
			case ContinueLoop:
				Line("continue;");
				break;
			case Block block:
				Open("");
				Statements(block.Statements);
				Close();
				break;
			case Throw thrown:
				Line(ThrowText(thrown.Message) + ";");
				break;
			case StackAllocate allocation:
				Stack(allocation);
				break;
		}
	}

	/// <summary>The locals a for statement declares, which C# gives one type.</summary>
	protected virtual string ForDeclarations(IReadOnlyList<Declare> declarations) =>
		TypeName(declarations[0].Type) + " " + string.Join(", ", declarations.Select(declaration => $"{declaration.Identifier} = {Expression(declaration.Value!)}"));

	protected string Expression(Expr expression) => expression switch
	{
		Literal literal => LiteralText(literal),
		Name name => name.Identifier,
		ThisRef => "this",
		FieldRef { Target: null } field => $"{field.Owner}.{field.Field}",
		FieldRef { Target: { } target } field => $"{Operand(target)}.{field.Field}",
		Binary binary => BinaryText(binary),
		Unary unary => UnaryText(unary),
		Step { Prefix: true } step => (step.Increment ? "++" : "--") + Expression(step.Target),
		Step step => Expression(step.Target) + (step.Increment ? "++" : "--"),
		Assign assign => $"{Expression(assign.Target)} = {Expression(assign.Value)}",
		CompoundAssign assign => $"{Expression(assign.Target)} {Symbol(assign.Op)}= {Expression(assign.Value)}",
		Conditional conditional => $"{Operand(conditional.Test)} ? {Operand(conditional.WhenTrue)} : {Operand(conditional.WhenFalse)}",
		Call call => CallText(call),
		Invoke invoke => InvokeText(invoke),
		MethodReference reference => MethodReferenceText(reference),
		New creation => NewText(creation),
		NewArray creation => NewArrayText(creation),
		Element element => $"{Operand(element.Array)}[{Expression(element.Index)}]",
		Length length => LengthText(length),
		CharAt at => CharAtText(at),
		Convert conversion => ConvertText(conversion),
		Intrinsic intrinsic => IntrinsicText(intrinsic),
		_ => throw new InvalidOperationException(expression.GetType().Name),
	};

	/// <summary>An expression inside another, in brackets unless it is one term.</summary>
	protected string Operand(Expr expression)
	{
		var text = Expression(expression);
		var isTerm = expression is Name or ThisRef or FieldRef or Call or Invoke or Element or Length or CharAt or MethodReference
			|| (expression is Literal && !text.StartsWith('-'))
			|| expression is Intrinsic { Function: IntrinsicKind.Floor or IntrinsicKind.Sqrt or IntrinsicKind.Abs or IntrinsicKind.Min or IntrinsicKind.Max or IntrinsicKind.Chars or IntrinsicKind.EmptyArray };
		return isTerm ? text : $"({text})";
	}

	protected string List(IReadOnlyList<Expr> arguments) => string.Join(", ", arguments.Select(Expression));

	protected virtual string LiteralText(Literal literal) => literal.Value switch
	{
		int value => value.ToString(CultureInfo.InvariantCulture),
		double value => DoubleText(value),
		bool value => value ? "true" : "false",
		char value => CharText(value),
		string value => Quote(value),
		_ => throw new InvalidOperationException(literal.Value.GetType().Name),
	};

	protected static string DoubleText(double value)
	{
		var text = value.ToString("R", CultureInfo.InvariantCulture);
		return text.Contains('.') || text.Contains('E') ? text : text + ".0";
	}

	/// <summary>A string literal with the escapes all three targets read alike.</summary>
	protected virtual string Quote(string value)
	{
		var text = new StringBuilder("\"");
		foreach (var c in value)
		{
			switch (c)
			{
				case '"':
					text.Append("\\\"");
					break;
				case '\\':
					text.Append("\\\\");
					break;
				case '\n':
					text.Append("\\n");
					break;
				case '\r':
					text.Append("\\r");
					break;
				case '\t':
					text.Append("\\t");
					break;
				case '$':
					text.Append(DollarText);
					break;
				default:
					if (c is < ' ' or > '~')
						text.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
					else
						text.Append(c);
					break;
			}
		}

		return text.Append('"').ToString();
	}

	protected virtual string DollarText => "$";

	protected virtual string BinaryText(Binary binary) => $"{Operand(binary.Left)} {Symbol(binary.Op)} {Operand(binary.Right)}";

	protected virtual string UnaryText(Unary unary) => unary.Op switch
	{
		UnaryOp.Negate => "-" + Operand(unary.Operand),
		UnaryOp.Not => "!" + Operand(unary.Operand),
		_ => "~" + Operand(unary.Operand),
	};

	protected virtual string CallText(Call call)
	{
		var target = call.Target is null ? call.Owner : Operand(call.Target);
		return call.IsGetter ? $"{target}.{Camel(call.Method)}" : $"{target}.{Camel(call.Method)}({List(call.Arguments)})";
	}

	protected virtual string InvokeText(Invoke invoke) => $"{Operand(invoke.Delegate)}({List(invoke.Arguments)})";

	protected virtual string MethodReferenceText(MethodReference reference) => $"{reference.Owner}.{Camel(reference.Method)}";

	protected virtual string NewText(New creation) => $"new {creation.Owner}({List(creation.Arguments)})";

	protected virtual string LengthText(Length length) => Operand(length.Operand) + ".length";

	protected virtual string CharAtText(CharAt at) => $"{Operand(at.Text)}.charCodeAt({Expression(at.Index)})";

	protected static string Symbol(BinaryOp op) => op switch
	{
		BinaryOp.Add => "+",
		BinaryOp.Subtract => "-",
		BinaryOp.Multiply => "*",
		BinaryOp.Divide => "/",
		BinaryOp.Remainder => "%",
		BinaryOp.ShiftLeft => "<<",
		BinaryOp.ShiftRight => ">>",
		BinaryOp.BitAnd => "&",
		BinaryOp.BitOr => "|",
		BinaryOp.BitXor => "^",
		BinaryOp.And => "&&",
		BinaryOp.Or => "||",
		BinaryOp.Equal => "==",
		BinaryOp.NotEqual => "!=",
		BinaryOp.Less => "<",
		BinaryOp.LessOrEqual => "<=",
		BinaryOp.Greater => ">",
		_ => ">=",
	};

	protected string ParameterList(IReadOnlyList<Parameter> parameters, Func<Parameter, string> one) => string.Join(", ", parameters.Select(one));

	private void Body(Stmt statement)
	{
		if (statement is Block block)
			Statements(block.Statements);
		else
			Statement(statement);
	}
}
