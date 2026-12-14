// SPDX-License-Identifier: MIT
namespace ReindeerRenderingKernel.Transpile;

/// <summary>
/// Writes TypeScript that Node runs with its types stripped, so it uses no enum, namespace or parameter property. An
/// int is a number: division truncates, and arithmetic inside <c>unchecked</c> wraps with <c>| 0</c> and
/// <c>Math.imul</c>.
/// </summary>
internal sealed class TypeScriptEmitter : Emitter
{
	private string _emptyReturn = "return;";

	private const string Written = "// Written by tools/Transpile from C#. Do not edit.";

	/// <summary>
	/// A unit's module, <c>ts/&lt;unit&gt;.ts</c>, which exports each type from its file <c>ts/&lt;unit&gt;/&lt;type&gt;.ts</c>
	/// and everything each hand-written file of <paramref name="platform"/> exports.
	/// </summary>
	public static string Index(LoweredUnit unit, IEnumerable<string> platform) => string.Join('\n', [
		Written,
		.. unit.Files().Select(file => $"export {(file.Delegates.Count > 0 ? "type " : "")}{{ {file.Identifier} }} from './{unit.Unit}/{file.Identifier}.ts';"),
		.. platform.Select(name => $"export * from './{unit.Unit}/{name}';"),
		""]);

	protected override void Header(Module module)
	{
		Line(Written);
		Line("import { Stack, arrayCopy, chars, emptyF64, emptyI32, emptyU16 } from '../stm_runtime.ts';");
		foreach (var import in module.Imports)
		{
			var folder = import.Unit == module.Unit ? "." : "../" + import.Unit;
			foreach (var type in import.Types)
				Line($"import {{ {(import.Delegates.Contains(type) ? "type " : "")}{type} }} from '{folder}/{type}.ts';");
		}
	}

	protected override string TypeName(IrType type)
	{
		var name = type.Kind switch
		{
			Kind.Void => "void",
			Kind.Bool => "boolean",
			Kind.String => "string",
			Kind.Array => ArrayName(type),
			Kind.Object or Kind.Delegate => type.Name!,
			_ => "number",
		};
		return type.Nullable ? name + " | null" : name;
	}

	private static string ArrayName(IrType array) => array.Element == Kind.Object ? $"({array.Name} | null)[]" : ArrayName(array.Element);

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

		// A type with several constructors is made by one of its methods, which writes the fields that are readonly in C#.
		var isNamed = declaration.Constructors is [{ Name: not null }, ..];
		foreach (var field in declaration.Fields)
		{
			var isReadOnly = field.IsReadOnly && (field.IsStatic || !isNamed);
			var modifiers = (field.IsPrivate ? "private " : "") + (field.IsStatic ? "static " : "") + (isReadOnly ? "readonly " : "");
			var value = field.Initializer is null ? Default(field.Type) : Expression(field.Initializer);
			Line(value is null ? $"{modifiers}{field.Identifier}!: {TypeName(field.Type)};" : $"{modifiers}{field.Identifier}: {TypeName(field.Type)} = {value};");
		}

		foreach (var constructor in declaration.Constructors)
		{
			Line();
			if (constructor.Name is null)
			{
				Open($"constructor({Parameters(constructor.Parameters)})");
				Statements(constructor.Body);
				Close();
				continue;
			}

			Open($"{constructor.Name}({Parameters(constructor.Parameters)}): {declaration.Identifier}");
			_emptyReturn = "return this;";
			Statements(constructor.Body);
			_emptyReturn = "return;";
			if (constructor.Body is not [.., ReturnValue or Throw])
				Line("return this;");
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
		_ when type.Nullable => "null",
		_ => null,
	};

	protected override string EmptyReturn => _emptyReturn;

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
			// JavaScript's bitwise operators give a number. A unary plus is the one numeric operator TypeScript allows on a boolean.
			BinaryOp.BitAnd or BinaryOp.BitOr or BinaryOp.BitXor when binary.Type.Kind == Kind.Bool => $"(+{left} {Symbol(binary.Op)} +{right}) !== 0",
			BinaryOp.Equal => $"{left} === {right}",
			BinaryOp.NotEqual => $"{left} !== {right}",
			_ => base.BinaryText(binary),
		};
	}

	protected override string UnaryText(Unary unary) =>
		unary is { Op: UnaryOp.Negate, Wrap: true } ? $"(-{Operand(unary.Operand)}) | 0" : base.UnaryText(unary);

	protected override string NewArrayText(NewArray creation) => creation.Type.Element switch
	{
		Kind.Bool => $"new Array<boolean>({Expression(creation.Count)}).fill(false)",
		Kind.Object => $"new Array<{creation.Type.Name} | null>({Expression(creation.Count)}).fill(null)",
		_ => $"new {ArrayName(creation.Type.Element)}({Expression(creation.Count)})",
	};

	protected override string ArrayLiteralText(ArrayLiteral literal) => literal.Type.Element == Kind.Bool
		? $"[{List(literal.Elements)}]"
		: $"new {ArrayName(literal.Type.Element)}([{List(literal.Elements)}])";

	protected override string NewText(New creation) => creation.Constructor is { } name
		? $"new {creation.Owner}().{name}({List(creation.Arguments)})"
		: base.NewText(creation);

	// bind and not an arrow, so the object is read once, where C# makes the delegate.
	protected override string MethodReferenceText(MethodReference reference) => reference.Target is { } target
		? $"{Operand(target)}.{Camel(reference.Method)}.bind({Expression(target)})"
		: base.MethodReferenceText(reference);

	protected override string LambdaText(Lambda lambda)
	{
		var emptyReturn = _emptyReturn;
		_emptyReturn = "return;";
		var body = LambdaBody(lambda, out _);
		_emptyReturn = emptyReturn;
		return $"({Parameters(lambda.Parameters)}): {TypeName(lambda.ReturnType)} => {body}";
	}

	protected override string NonFiniteText(double value) => double.IsNaN(value) ? "NaN" : value > 0 ? "Infinity" : "-Infinity";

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
			IntrinsicKind.Ceiling => $"Math.ceil({arguments})",
			IntrinsicKind.Sign => $"Math.sign({arguments})",
			IntrinsicKind.IsNaN => $"Number.isNaN({arguments})",
			IntrinsicKind.Fill when IsWhole(intrinsic.Arguments[0], intrinsic.Arguments[1], intrinsic.Arguments[2]) =>
				$"{Operand(intrinsic.Arguments[0])}.fill({Expression(intrinsic.Arguments[3])})",
			IntrinsicKind.Fill =>
				$"{Operand(intrinsic.Arguments[0])}.fill({Expression(intrinsic.Arguments[3])}, {Expression(intrinsic.Arguments[1])}, {End(intrinsic.Arguments[1], intrinsic.Arguments[2])})",
			IntrinsicKind.Copy => $"arrayCopy({arguments})",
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
