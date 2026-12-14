// SPDX-License-Identifier: MIT
namespace ReindeerRenderingKernel.Transpile;

/// <summary>
/// The tree the front end lowers C# into and the three emitters print. A span is already three values here, an array,
/// an offset and a length, so no emitter knows what a span is.
/// </summary>
internal enum Kind
{
	Void,
	Bool,
	Int,
	Double,
	Char,
	String,

	/// <summary>A returned span: its offset and its length in one number. docs/transpile/subset.md gives the packing.</summary>
	Packed,
	Array,
	Object,
	Delegate,
}

/// <summary>
/// <see cref="Name"/> is the class or delegate of an object, a delegate, or an array of objects. <see cref="Nullable"/>
/// is a reference that may be null, which TypeScript and Dart write in the type.
/// </summary>
internal readonly record struct IrType(Kind Kind, Kind Element = Kind.Void, string? Name = null, bool Nullable = false)
{
	public static readonly IrType Void = new(Kind.Void);
	public static readonly IrType Bool = new(Kind.Bool);
	public static readonly IrType Int = new(Kind.Int);
	public static readonly IrType Double = new(Kind.Double);
	public static readonly IrType Char = new(Kind.Char);
	public static readonly IrType String = new(Kind.String);
	public static readonly IrType Packed = new(Kind.Packed);

	public static IrType ArrayOf(Kind element) => new(Kind.Array, element);

	/// <summary>What an element of an array holds. An array of objects holds null until it is written, in every target.</summary>
	public IrType ElementType() => Element == Kind.Object ? new IrType(Kind.Object, Name: Name, Nullable: true) : new IrType(Element);
}

internal enum BinaryOp
{
	Add,
	Subtract,
	Multiply,
	Divide,
	Remainder,
	ShiftLeft,
	ShiftRight,
	BitAnd,
	BitOr,
	BitXor,
	And,
	Or,
	Equal,
	NotEqual,
	Less,
	LessOrEqual,
	Greater,
	GreaterOrEqual,
}

internal enum UnaryOp
{
	Negate,
	Not,
	BitNot,
}

internal enum Conversion
{
	IntToDouble,
	DoubleToInt,
	IntToChar,
}

internal enum IntrinsicKind
{
	Floor,
	Ceiling,
	Sqrt,
	Abs,
	Min,
	Max,

	/// <summary>Math.Sign, an int, of an int or a double.</summary>
	Sign,
	IsNaN,

	/// <summary>Writes a value to a run of an array: the array, the offset, the length and the value.</summary>
	Fill,

	/// <summary>Copies a run of an array, as memmove does: the source, its offset, the target, its offset and the length.</summary>
	Copy,

	/// <summary>The UTF-16 units of a string as an array, which is one copy.</summary>
	Chars,
	EmptyArray,
	Pack,
	PackedOffset,
	PackedLength,
}

internal abstract record Expr(IrType Type);

internal sealed record Literal(object Value, IrType Type) : Expr(Type);

internal sealed record NullLiteral(IrType Type) : Expr(Type);

/// <summary>A reference C# knows is not null here, which TypeScript and Dart assert with <c>!</c>.</summary>
internal sealed record NonNull(Expr Operand, IrType Type) : Expr(Type);

internal sealed record Name(string Identifier, IrType Type) : Expr(Type);

internal sealed record ThisRef(IrType Type) : Expr(Type);

/// <summary>A field. A static one has no <see cref="Target"/>.</summary>
internal sealed record FieldRef(Expr? Target, string Owner, string Field, IrType Type) : Expr(Type);

/// <summary><see cref="Wrap"/> is int arithmetic inside <c>unchecked</c>, which a target must wrap to 32 bits.</summary>
internal sealed record Binary(BinaryOp Op, Expr Left, Expr Right, bool Wrap, IrType Type) : Expr(Type);

internal sealed record Unary(UnaryOp Op, Expr Operand, bool Wrap, IrType Type) : Expr(Type);

internal sealed record Step(Expr Target, bool Increment, bool Prefix, IrType Type) : Expr(Type);

internal sealed record Assign(Expr Target, Expr Value, IrType Type) : Expr(Type);

internal sealed record CompoundAssign(BinaryOp Op, Expr Target, Expr Value, IrType Type) : Expr(Type);

internal sealed record Conditional(Expr Test, Expr WhenTrue, Expr WhenFalse, IrType Type) : Expr(Type);

/// <summary>A call of a method or of a getter. A static one has no <see cref="Target"/>.</summary>
internal sealed record Call(Expr? Target, string Owner, string Method, IReadOnlyList<Expr> Arguments, bool IsGetter, IrType Type) : Expr(Type);

internal sealed record Invoke(Expr Delegate, IReadOnlyList<Expr> Arguments, IrType Type) : Expr(Type);

/// <summary>A method as a delegate. A static one has no <see cref="Target"/>.</summary>
internal sealed record MethodReference(Expr? Target, string Owner, string Method, IrType Type) : Expr(Type);

/// <summary>A lambda, which captures nothing but <c>this</c>.</summary>
internal sealed record Lambda(IReadOnlyList<Parameter> Parameters, IrType ReturnType, IReadOnlyList<Stmt> Body, IrType Type) : Expr(Type);

/// <summary><see cref="Constructor"/> names the constructor of a type that has several.</summary>
internal sealed record New(string Owner, string? Constructor, IReadOnlyList<Expr> Arguments, IrType Type) : Expr(Type);

internal sealed record NewArray(Expr Count, IrType Type) : Expr(Type);

/// <summary>An array of constants, the initializer of a static readonly field.</summary>
internal sealed record ArrayLiteral(IReadOnlyList<Expr> Elements, IrType Type) : Expr(Type);

internal sealed record Element(Expr Array, Expr Index, IrType Type) : Expr(Type);

/// <summary>The length of an array or of a string.</summary>
internal sealed record Length(Expr Operand) : Expr(IrType.Int);

internal sealed record CharAt(Expr Text, Expr Index) : Expr(IrType.Char);

internal sealed record Convert(Conversion Conversion, Expr Operand, IrType Type) : Expr(Type);

internal sealed record Intrinsic(IntrinsicKind Function, IReadOnlyList<Expr> Arguments, IrType Type) : Expr(Type);

internal abstract record Stmt;

internal sealed record Declare(string Identifier, IrType Type, Expr? Value) : Stmt;

internal sealed record Evaluate(Expr Expression) : Stmt;

internal sealed record IfElse(Expr Test, Stmt Then, Stmt? Else) : Stmt;

internal sealed record WhileLoop(Expr Test, Stmt Body) : Stmt;

internal sealed record DoLoop(Stmt Body, Expr Test) : Stmt;

internal sealed record ForLoop(IReadOnlyList<Declare> Declarations, IReadOnlyList<Expr> Initializers, Expr? Test, IReadOnlyList<Expr> Incrementors, Stmt Body) : Stmt;

internal sealed record ReturnValue(Expr? Value) : Stmt;

internal sealed record BreakLoop : Stmt;

internal sealed record ContinueLoop : Stmt;

internal sealed record Block(IReadOnlyList<Stmt> Statements) : Stmt;

internal sealed record Throw(string Message) : Stmt;

/// <summary>
/// <c>stackalloc</c>: the span <see cref="Identifier"/> of <see cref="Count"/> zeroed elements, which lives for
/// <see cref="Body"/>, the rest of the block that declares it.
/// </summary>
internal sealed record StackAllocate(string Identifier, Kind Element, Expr Count, IReadOnlyList<Stmt> Body) : Stmt;

internal sealed record Parameter(string Identifier, IrType Type);

internal sealed record FieldDecl(string Identifier, IrType Type, bool IsStatic, bool IsReadOnly, bool IsPrivate, Expr? Initializer);

internal sealed record MethodDecl(
	string Identifier, IReadOnlyList<Parameter> Parameters, IrType ReturnType, bool IsStatic, bool IsPrivate, bool IsGetter, IReadOnlyList<Stmt> Body);

/// <summary><see cref="Name"/> is the name of one of a type's several constructors, and null for a type's one.</summary>
internal sealed record ConstructorDecl(string? Name, IReadOnlyList<Parameter> Parameters, IReadOnlyList<Stmt> Body);

internal sealed record ClassDecl(
	string Identifier, bool IsStatic, IReadOnlyList<FieldDecl> Fields, IReadOnlyList<ConstructorDecl> Constructors, IReadOnlyList<MethodDecl> Methods);

internal sealed record DelegateDecl(string Identifier, IReadOnlyList<Parameter> Parameters, IrType ReturnType);

/// <summary>
/// The types one type takes from a unit, its own or one its unit uses. <see cref="Delegates"/> are those of them that
/// are delegates, which TypeScript imports as types only.
/// </summary>
internal sealed record Import(string Unit, IReadOnlyList<string> Types, IReadOnlyList<string> Delegates);

/// <summary>What one unit declares, and the imports of each of its types by the type's name.</summary>
internal sealed record LoweredUnit(
	string Unit, IReadOnlyList<ClassDecl> Classes, IReadOnlyList<DelegateDecl> Delegates, IReadOnlyDictionary<string, IReadOnlyList<Import>> Imports)
{
	/// <summary>Each type as the one declaration of a file, delegates first.</summary>
	public IEnumerable<Module> Files() =>
		Delegates.Select(declaration => new Module(Unit, [], [declaration], Imports[declaration.Identifier]))
			.Concat(Classes.Select(declaration => new Module(Unit, [declaration], [], Imports[declaration.Identifier])));

	/// <summary>The units other than this one that its types import from, in order.</summary>
	public IEnumerable<string> UsedUnits() =>
		Imports.Values.SelectMany(imports => imports).Select(import => import.Unit).Where(unit => unit != Unit).Distinct().Order(StringComparer.Ordinal);
}

/// <summary>What one file holds: one type of a unit, and the types it imports.</summary>
internal sealed record Module(string Unit, IReadOnlyList<ClassDecl> Classes, IReadOnlyList<DelegateDecl> Delegates, IReadOnlyList<Import> Imports)
{
	public string Identifier => Delegates is [var declaration] ? declaration.Identifier : Classes[0].Identifier;
}

/// <summary>A construct the transpiler does not lower, with the place and the rule of docs/transpile/subset.md.</summary>
public sealed record Problem(string File, int Line, string Rule, string Text)
{
	public override string ToString() => $"{File}:{Line}: {Rule}: {Text}";
}
