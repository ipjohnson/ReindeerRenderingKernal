namespace SplashTheMusical.Transpile;

/// <summary>
/// Writes Java. Its int wraps and its char is a UTF-16 unit, as C#'s are, so arithmetic is written as it stands. A
/// packed span is a long, and <c>stackalloc</c> is a new array, which the JVM's allocator makes cheap. A unit is a
/// package, so what C# leaves internal is public here.
/// </summary>
internal sealed class JavaEmitter : Emitter
{
	protected override void Header(Module module)
	{
		Line("// Written by tools/SplashTheMusical.Transpile from C#. Do not edit.");
		Line($"package stm.{module.Unit};");
		Line();
		Line("import stm.runtime.StmRuntime;");
		foreach (var import in module.Imports)
		{
			foreach (var type in import.Types)
				Line($"import stm.{import.Unit}.{type};");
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
		Kind.Array => ElementName(type.Element) + "[]",
		_ => type.Name!,
	};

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
		else if (declaration.Constructor is { } constructor)
		{
			Line();
			Open($"public {declaration.Identifier}({Parameters(constructor.Parameters)})");
			Statements(constructor.Body);
			Close();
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

	protected override string MethodReferenceText(MethodReference reference) => $"{reference.Owner}::{Camel(reference.Method)}";

	protected override string LengthText(Length length) =>
		Operand(length.Operand) + (length.Operand.Type.Kind == Kind.String ? ".length()" : ".length");

	protected override string CharAtText(CharAt at) => $"{Operand(at.Text)}.charAt({Expression(at.Index)})";

	protected override string NewArrayText(NewArray creation) => $"new {ElementName(creation.Type.Element)}[{Expression(creation.Count)}]";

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
