// SPDX-License-Identifier: MIT
namespace ReindeerRenderingKernel.Transpile;

/// <summary>
/// Writes Java. Its int wraps and its char is a UTF-16 unit, as C#'s are, so arithmetic is written as it stands. A
/// packed span is a long, and <c>stackalloc</c> is a new array, which the JVM's allocator makes cheap. A unit is a
/// package, so what C# leaves internal is public here.
/// </summary>
internal sealed class JavaEmitter : Emitter
{
	protected override void Header(Module module)
	{
		Line("// Written by tools/Transpile from C#. Do not edit.");
		Line($"package {module.Unit};");
		Line();
		Line("import runtime.StmRuntime;");
		foreach (var import in module.Imports.Where(import => import.Unit != module.Unit))
		{
			foreach (var type in import.Types)
				Line($"import {import.Unit}.{type};");
		}
	}

	protected override string TypeName(IrType type) => type.Kind switch
	{
		Kind.Void => "void",
		Kind.Bool => "boolean",
		Kind.Int => "int",
		Kind.Double => "double",
		Kind.Char => "char",
		Kind.String => "String",
		Kind.Packed => "long",
		Kind.Array => ElementName(type) + "[]",
		_ => type.Name!,
	};

	private static string ElementName(IrType array) => array.Element == Kind.Object ? array.Name! : ElementName(array.Element);

	private static string ElementName(Kind element) => element switch
	{
		Kind.Char => "char",
		Kind.Int => "int",
		Kind.Double => "double",
		_ => "boolean",
	};

	protected override void Delegate(DelegateDecl declaration)
	{
		Line("@FunctionalInterface");
		Open($"public interface {declaration.Identifier}");
		Line($"{TypeName(declaration.ReturnType)} invoke({Parameters(declaration.Parameters)});");
		Close();
	}

	protected override void Class(ClassDecl declaration)
	{
		Open($"public final class {declaration.Identifier}");
		foreach (var field in declaration.Fields)
		{
			var modifiers = (field.IsPrivate ? "private " : "public ") + (field.IsStatic ? "static " : "") + (field.IsStatic && field.IsReadOnly ? "final " : "");
			var value = field.Initializer is null ? "" : " = " + Expression(field.Initializer);
			Line($"{modifiers}{TypeName(field.Type)} {field.Identifier}{value};");
		}

		if (declaration.IsStatic)
		{
			Line();
			Open($"private {declaration.Identifier}()");
			Close();
		}
		else
		{
			// Java has overloads, so the constructors keep C#'s, and their names are not written.
			foreach (var constructor in declaration.Constructors)
			{
				Line();
				Open($"public {declaration.Identifier}({Parameters(constructor.Parameters)})");
				Statements(constructor.Body);
				Close();
			}
		}

		foreach (var method in declaration.Methods)
		{
			var modifiers = (method.IsPrivate ? "private " : "public ") + (method.IsStatic ? "static " : "");
			Line();
			Open($"{modifiers}{TypeName(method.ReturnType)} {Camel(method.Identifier)}({Parameters(method.Parameters)})");
			Statements(method.Body);
			Close();
		}

		Close();
	}

	private string Parameters(IReadOnlyList<Parameter> parameters) =>
		ParameterList(parameters, parameter => $"{TypeName(parameter.Type)} {parameter.Identifier}");

	protected override string Declaration(Declare declaration) => declaration.Value is null
		? $"{TypeName(declaration.Type)} {declaration.Identifier}"
		: $"{TypeName(declaration.Type)} {declaration.Identifier} = {Expression(declaration.Value)}";

	protected override void Stack(StackAllocate allocation)
	{
		var name = allocation.Identifier;
		Line($"int {name}_n = {Expression(allocation.Count)};");
		Line($"{ElementName(allocation.Element)}[] {name}_a = new {ElementName(allocation.Element)}[{name}_n];");
		Line($"int {name}_o = 0;");
		Statements(allocation.Body);
	}

	protected override string ThrowText(string message) => $"throw new IllegalStateException({Quote(message)})";

	// A cast and not a literal, because Java reads \u escapes before it reads the literal.
	protected override string CharText(char value) => $"(char) {(int)value}";

	protected override string CallText(Call call)
	{
		var target = call.Target is null ? call.Owner : Operand(call.Target);
		return $"{target}.{Camel(call.Method)}({List(call.Arguments)})";
	}

	protected override string InvokeText(Invoke invoke) => $"{Operand(invoke.Delegate)}.invoke({List(invoke.Arguments)})";

	protected override string MethodReferenceText(MethodReference reference) =>
		$"{(reference.Target is null ? reference.Owner : Operand(reference.Target))}::{Camel(reference.Method)}";

	protected override string NonNullText(NonNull nonNull) => Expression(nonNull.Operand);

	protected override string LambdaText(Lambda lambda) => $"({Parameters(lambda.Parameters)}) -> {LambdaBody(lambda, out _)}";

	protected override string NonFiniteText(double value) =>
		double.IsNaN(value) ? "Double.NaN" : value > 0 ? "Double.POSITIVE_INFINITY" : "Double.NEGATIVE_INFINITY";

	protected override string ArrayLiteralText(ArrayLiteral literal) => $"new {ElementName(literal.Type)}[] {{{List(literal.Elements)}}}";

	// A string's == in C# compares its characters, and Java's compares references.
	protected override string BinaryText(Binary binary)
	{
		var isText = binary.Left.Type.Kind == Kind.String || binary.Right.Type.Kind == Kind.String;
		if (!isText || binary.Op is not (BinaryOp.Equal or BinaryOp.NotEqual) || binary.Left is NullLiteral || binary.Right is NullLiteral)
			return base.BinaryText(binary);
		var equals = $"java.util.Objects.equals({Expression(binary.Left)}, {Expression(binary.Right)})";
		return binary.Op == BinaryOp.Equal ? equals : "!" + equals;
	}

	protected override string LengthText(Length length) =>
		Operand(length.Operand) + (length.Operand.Type.Kind == Kind.String ? ".length()" : ".length");

	protected override string CharAtText(CharAt at) => $"{Operand(at.Text)}.charAt({Expression(at.Index)})";

	protected override string NewArrayText(NewArray creation) => $"new {ElementName(creation.Type)}[{Expression(creation.Count)}]";

	protected override string ConvertText(Convert conversion) => conversion.Conversion switch
	{
		Conversion.IntToDouble => "(double) " + Operand(conversion.Operand),
		Conversion.DoubleToInt => "(int) " + Operand(conversion.Operand),
		_ => "(char) " + Operand(conversion.Operand),
	};

	protected override string IntrinsicText(Intrinsic intrinsic)
	{
		var arguments = List(intrinsic.Arguments);
		return intrinsic.Function switch
		{
			IntrinsicKind.Floor => $"Math.floor({arguments})",
			IntrinsicKind.Ceiling => $"Math.ceil({arguments})",
			IntrinsicKind.Sign when intrinsic.Arguments[0].Type.Kind == Kind.Double => $"(int) Math.signum({arguments})",
			IntrinsicKind.Sign => $"Integer.signum({arguments})",
			IntrinsicKind.IsNaN => $"Double.isNaN({arguments})",
			IntrinsicKind.Fill when IsWhole(intrinsic.Arguments[0], intrinsic.Arguments[1], intrinsic.Arguments[2]) =>
				$"java.util.Arrays.fill({Expression(intrinsic.Arguments[0])}, {Expression(intrinsic.Arguments[3])})",
			IntrinsicKind.Fill =>
				$"java.util.Arrays.fill({Expression(intrinsic.Arguments[0])}, {Expression(intrinsic.Arguments[1])}, {End(intrinsic.Arguments[1], intrinsic.Arguments[2])}, {Expression(intrinsic.Arguments[3])})",
			IntrinsicKind.Copy => $"System.arraycopy({arguments})",
			IntrinsicKind.Sqrt => $"Math.sqrt({arguments})",
			IntrinsicKind.Abs => $"Math.abs({arguments})",
			IntrinsicKind.Min => $"Math.min({arguments})",
			IntrinsicKind.Max => $"Math.max({arguments})",
			IntrinsicKind.Chars => Operand(intrinsic.Arguments[0]) + ".toCharArray()",
			IntrinsicKind.EmptyArray => "StmRuntime.EMPTY_" + Suffix(intrinsic.Type.Element),
			IntrinsicKind.Pack => $"(long) {Operand(intrinsic.Arguments[0])} * {PackFactor}L + {Operand(intrinsic.Arguments[1])}",
			IntrinsicKind.PackedOffset => $"(int) ({Operand(intrinsic.Arguments[0])} / {PackFactor}L)",
			_ => $"(int) ({Operand(intrinsic.Arguments[0])} % {PackFactor}L)",
		};
	}
}
