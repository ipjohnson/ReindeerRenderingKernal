namespace SplashTheMusical.Transpile;

/// <summary>
/// Writes TypeScript that Node runs with its types stripped, so it uses no enum, namespace or parameter property. An
/// int is a number: division truncates, and arithmetic inside <c>unchecked</c> wraps with <c>| 0</c> and
/// <c>Math.imul</c>.
/// </summary>
internal sealed class TypeScriptEmitter : Emitter
{
	protected override void Header(Module module)
	{
		Line("// Written by tools/SplashTheMusical.Transpile from C#. Do not edit.");
		Line("import { Stack, chars, emptyF64, emptyI32, emptyU16 } from './stm_runtime.ts';");
		foreach (var import in module.Imports)
			Line($"import {{ {string.Join(", ", import.Types.Select(type => import.Delegates.Contains(type) ? "type " + type : type))} }} from './{import.Unit}.ts';");
	}

	protected override string TypeName(IrType type) => type.Kind switch
	{
		Kind.Void => "void",
		Kind.Bool => "boolean",
		Kind.String => "string",
		Kind.Array => ArrayName(type.Element),
		Kind.Object or Kind.Delegate => type.Name!,
		_ => "number",
	};

	private static string ArrayName(Kind element) => element switch
	{
		Kind.Char => "Uint16Array",
		Kind.Int => "Int32Array",
		Kind.Double => "Float64Array",
		_ => "boolean[]",
	};

	protected override void Delegate(DelegateDecl declaration) =>
		Line($"export type {declaration.Identifier} = ({Parameters(declaration.Parameters)}) => {TypeName(declaration.ReturnType)};");

	protected override void Class(ClassDecl declaration)
	{
		Open($"export class {declaration.Identifier}");
		foreach (var field in declaration.Fields)
		{
			var modifiers = (field.IsPrivate ? "private " : "") + (field.IsStatic ? "static " : "") + (field.IsReadOnly ? "readonly " : "");
			var value = field.Initializer is null ? Default(field.Type) : Expression(field.Initializer);
			Line(value is null ? $"{modifiers}{field.Identifier}!: {TypeName(field.Type)};" : $"{modifiers}{field.Identifier}: {TypeName(field.Type)} = {value};");
		}

		if (declaration.Constructor is { } constructor)
		{
			Line();
			Open($"constructor({Parameters(constructor.Parameters)})");
			Statements(constructor.Body);
			Close();
		}

		foreach (var method in declaration.Methods)
		{
			var modifiers = (method.IsPrivate ? "private " : "") + (method.IsStatic ? "static " : "") + (method.IsGetter ? "get " : "");
			Line();
			Open($"{modifiers}{Camel(method.Identifier)}({Parameters(method.Parameters)}): {TypeName(method.ReturnType)}");
			Statements(method.Body);
			Close();
		}

		Close();
	}

	private string Parameters(IReadOnlyList<Parameter> parameters) =>
		ParameterList(parameters, parameter => $"{parameter.Identifier}: {TypeName(parameter.Type)}");

	private static string? Default(IrType type) => type.Kind switch
	{
		Kind.Int or Kind.Double or Kind.Char or Kind.Packed => "0",
		Kind.Bool => "false",
		_ => null,
	};

	protected override string Declaration(Declare declaration) => declaration.Value is null
		? $"let {declaration.Identifier}: {TypeName(declaration.Type)}"
		: $"let {declaration.Identifier}: {TypeName(declaration.Type)} = {Expression(declaration.Value)}";

	protected override string ForDeclarations(IReadOnlyList<Declare> declarations) =>
		"let " + string.Join(", ", declarations.Select(declaration => $"{declaration.Identifier}: {TypeName(declaration.Type)} = {Expression(declaration.Value!)}"));

	protected override void Stack(StackAllocate allocation)
	{
		// The arena's array is read after the allocation, which may have replaced it with a longer one.
		var name = allocation.Identifier;
		var suffix = Suffix(allocation.Element);
		Line($"let {name}_n: number = {Expression(allocation.Count)};");
		Line($"let {name}_o: number = Stack.alloc{suffix}({name}_n);");
		Line($"let {name}_a: {ArrayName(allocation.Element)} = Stack.{suffix.ToLowerInvariant()};");
		Line($"const {name}_ma = {name}_a, {name}_mo = {name}_o;");
		Open("try");
		Statements(allocation.Body);
		Close(" finally {");
		Line($"\tStack.free{suffix}({name}_ma, {name}_mo);");
		Line("}");
	}

	protected override string ThrowText(string message) => $"throw new Error({Quote(message)})";

	protected override string CharText(char value) => ((int)value).ToString(System.Globalization.CultureInfo.InvariantCulture);

	protected override string BinaryText(Binary binary)
	{
		var left = Operand(binary.Left);
		var right = Operand(binary.Right);
		return binary.Op switch
		{
			BinaryOp.Multiply when binary.Wrap => $"Math.imul({Expression(binary.Left)}, {Expression(binary.Right)})",
			BinaryOp.Add or BinaryOp.Subtract when binary.Wrap => $"({left} {Symbol(binary.Op)} {right}) | 0",
			BinaryOp.Divide when binary.Type.Kind == Kind.Int => $"Math.trunc({left} / {right})",
			BinaryOp.Equal => $"{left} === {right}",
			BinaryOp.NotEqual => $"{left} !== {right}",
			_ => base.BinaryText(binary),
		};
	}

	protected override string UnaryText(Unary unary) =>
		unary is { Op: UnaryOp.Negate, Wrap: true } ? $"(-{Operand(unary.Operand)}) | 0" : base.UnaryText(unary);

	protected override string NewArrayText(NewArray creation) => creation.Type.Element == Kind.Bool
		? $"new Array<boolean>({Expression(creation.Count)}).fill(false)"
		: $"new {ArrayName(creation.Type.Element)}({Expression(creation.Count)})";

	protected override string ConvertText(Convert conversion) => conversion.Conversion switch
	{
		Conversion.DoubleToInt => $"Math.trunc({Expression(conversion.Operand)})",
		Conversion.IntToChar => $"{Operand(conversion.Operand)} & 0xFFFF",
		_ => Expression(conversion.Operand),
	};

	protected override string IntrinsicText(Intrinsic intrinsic)
	{
		var arguments = List(intrinsic.Arguments);
		return intrinsic.Function switch
		{
			IntrinsicKind.Floor => $"Math.floor({arguments})",
			IntrinsicKind.Sqrt => $"Math.sqrt({arguments})",
			IntrinsicKind.Abs => $"Math.abs({arguments})",
			IntrinsicKind.Min => $"Math.min({arguments})",
			IntrinsicKind.Max => $"Math.max({arguments})",
			IntrinsicKind.Chars => $"chars({arguments})",
			IntrinsicKind.EmptyArray => "empty" + Suffix(intrinsic.Type.Element),
			IntrinsicKind.Pack => $"{Operand(intrinsic.Arguments[0])} * {PackFactor} + {Operand(intrinsic.Arguments[1])}",
			IntrinsicKind.PackedOffset => $"Math.floor({arguments} / {PackFactor})",
			_ => $"{Operand(intrinsic.Arguments[0])} % {PackFactor}",
		};
	}
}
