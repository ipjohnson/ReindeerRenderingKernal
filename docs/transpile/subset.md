# The transpiled subset of C#

RRK's C# is the one source of a TypeScript, a Dart and a Java RRK. `tools/Transpile` reads C# with
Roslyn and writes the three. This document is the rule for what that C# may use, and it gives the lowering of each
construct. The owner set the direction on 2026-12-10: C# stays the source and keeps its speed, and `Span` and
`stackalloc` are in the subset.

`src/ReindeerRenderingKernel/Common` holds the helpers of the layered engine of
[the ELK port's design](../layered-layout/elk-port-design.md): `JavaRandom` with `JavaLong` and the log of its draws,
`StableSort` and `JavaMath`. The engine itself is written in the folder `src/ReindeerRenderingKernel/Rrk`, which holds
`RrkScratch`, the graph model it owns, `RrkModel` with its lists and `Spacings`, ELK's graph as mermaid gives it,
`RrkGraph`, its import and export, `ElkGraphImporter` and `ElkGraphLayoutTransferrer`, the drivers that pick and
run each graph's processors, `GraphConfigurator`, `AlgorithmAssembler`, `ElkLayered` and `GraphTransformer`, the
layering, `LabelDummyInserter`, `NetworkSimplex` and `NetworkSimplexLayerer`, the cycle breaking and the processors
round the layering, `DepthFirstCycleBreaker`, `EdgeAndLayerConstraintEdgeReverser`, `LayerConstraintPreprocessor`,
`LayerConstraintPostprocessor` and `ReversedEdgeRestorer`, the cuts and joins of edges across a container's border of
`CompoundGraphPreprocessor` and `CompoundGraphPostprocessor` with the container sizes of
`HierarchicalNodeResizingProcessor`, the processors before crossing minimisation, the node
sizes, ports and margins of `LabelAndNodeSizeProcessor` with its `CellSystem`, `InnermostNodeMarginCalculator`,
`LayerSizeAndGraphHeightCalculator` and `LGraphUtil`, the crossing counters, port distributors, barycenter heuristic
and constraint resolver of crossing minimisation, its layer sweep of `LayerSweepCrossingMinimizer` with
`GraphInfoHolder`, `LayerSweepTypeDecider` and `SweepCopy`, nested graphs included, the two-sided greedy switch of
`GreedySwitchHeuristic` with `SwitchDecider`, `CrossingMatrixFiller`, `BetweenLayerEdgeTwoNodeCrossingsCounter` and
`GreedyPortDistributor`, the self loop ports of `SelfLoopPreProcessor` with
`SelfLoopHolder`, `SelfHyperLoop`, `SelfLoopPort` and `SelfLoopEdge`, and of `SelfLoopPortRestorer` with
`PortSideAssigner` and `PortRestorer`, the self loop routes and labels of `SelfLoopRouter` with `RoutingDirector`,
`LabelPlacer`, `SelfHyperLoopLabels`, `RoutingSlotAssigner` and `OrthogonalSelfLoopRouter`, and
`SelfLoopPostProcessor`, Brandes
and Köpf's four layouts of `BKNodePlacer` with `NeighborhoodInformation`, `BKAligner`, `BKAlignedLayout`,
`BKCompactor` and `ThresholdStrategy`, the tracks between two layers of `OrthogonalRoutingGenerator` with
`HyperEdgeSegments`, `HyperEdgeCycleDetector`, `HyperEdgeSegmentSplitter` and the routing direction strategies, P5,
`OrthogonalEdgeRouter`, the centre label processors `LabelDummySwitcher`, `LabelSideSelector` and
`LabelDummyRemover`, the end labels of `EndLabelPreprocessor` with `RectangleStripOverlapRemover`,
`EndLabelSorter` and `EndLabelPostprocessor`, and the hierarchical port processors
`HierarchicalPortConstraintProcessor`, `HierarchicalPortDummySizeProcessor` and `HierarchicalPortPositionProcessor`
with `InvertedPortProcessor` and `HyperedgeDummyMerger`, so far.
`tests/ReindeerRenderingKernel.Tests/Transpile/Samples` holds span code in the shape of SplashTheMusical's parsers and a sample of each
construct the layered engine needs. The transpiler lowers all of them, and each target gives .NET's
results.

## The rule

A construct is in the subset when this document gives its lowering to TypeScript, Dart and Java with its cost in each,
and the transpiler emits it.

- **A construct is not judged by whether the three languages can say it.** None of them has a span. All of them can
  run what a span lowers to.
- **C# is never written slower for a target.** What .NET's speed rests on stays in the source: spans, `stackalloc` and
  structs. Where a target cannot match .NET, the cost is the target's, and this document names it.
- **The transpiler is the ban list.** It refuses a construct it has no lowering for, with the file, the line and a
  rule, and then writes nothing. No second list has to agree with it.
- **The subset grows by a lowering.** A pull request that needs a construct adds its lowering here, its emitting to
  the three emitters, and a sample that every target runs.

`TranspileTests` holds this. The sources of the subset lower without a problem, each refusal names its line and rule,
and the output of each target equals .NET's.

## Units

RRK is one unit, the same in every language, so each language gets one package. A unit is what a target writes as one
module, library or package. A unit lies over the ones it uses, as the .NET projects do.

| Unit | C# sources | Licence | Uses |
|---|---|---|---|
| `rrk` | the folders `Rrk` and `Common` of `src/ReindeerRenderingKernel` | `EPL-2.0 OR GPL-3.0-or-later` | nothing |

The files of `Common` keep their MIT SPDX headers. The package is under ELK's licence, as the .NET package is.

- **A unit lists its folders in place.** The owner decided on 2026-12-10 that the transpiler enforces the subset where
  the code is. A unit is the folders it names, read where they are, and no code moves between projects to be
  transpiled. A project may hold folders outside its unit: `ReindeerRenderingKernel` holds the folder `Elk`, the
  C# object model of elkjs's graph with `RrkLayout`, which reads its option strings and fills `RrkGraphBuilder` from
  it, because lists, dictionaries and the parsing of strings are not in the subset yet. `RrkGraphBuilder`, the public
  index-based graph with the run loop, is in `Rrk`. The unit `rrk` lists every folder of the project that is in the
  subset, which is `Rrk` and `Common`. `Rrk/Platform` holds `Elk` written by hand in TypeScript and Dart.
- **The engine is under ELK's licence in every language**, because it is a derived work of ELK, as
  [elk-port.md](../layered-layout/elk-port.md) says of the C#.
- **A unit takes types only from the units it uses**, and two units do not use each other. The transpiler refuses
  both with the rule `unit`.
- **A type's name is its own in all the units.** The output has no namespaces, so the transpiler refuses two types of
  one name with the rule `type`, even in two namespaces.
- **A unit is `ts/<unit>.ts`, `dart/<unit>.dart` and the Java package `<unit>`.** What C# leaves `internal` is
  `public` in Java, where another unit is another package.
- **Each type is a file of its own in every target**, so a reviewer reads the output a type at a time, as the C#. A
  type `RrkScratch` of `rrk` is `ts/rrk/RrkScratch.ts`, `dart/rrk/rrk_scratch.dart` and
  `java/rrk/RrkScratch.java`. `ts/<unit>.ts` exports each type from its file. `dart/<unit>.dart` is the library
  that holds the imports, and each type is a `part` of it, so the types share its scope. A TypeScript file imports
  each type it names from that type's file, in its unit or in one its unit uses.
- **A static field's value names no other type of its unit**, because TypeScript loads the files of a unit in the
  order of their imports. Two types of one unit may import each other, and one may not be loaded when the other's
  static fields are made. The transpiler refuses such a value with the rule `load`. A constant is folded, so it is
  not a reference.

`TranspileTests` runs `rrk` with two units of the tests, the samples over `rrk` and the probe over the other two.
Packages per language are not built yet.

## What is not transpiled

A folder named `Platform` in a unit's folders holds no C# the transpiler reads. It is for what has no lowering and is
written by hand in each language instead. A file of it is in the folder of its target, and the transpiler writes it in
its unit's folder of that target, beside the transpiled types, so it imports them as they import each other.

| Hand-written file | Written to | The unit names it |
|---|---|---|
| `Platform/ts/<file>.ts` | `ts/<unit>/<file>.ts` | `ts/<unit>.ts` has `export * from './<unit>/<file>.ts';` |
| `Platform/dart/<file>.dart` | `dart/<unit>/<file>.dart` | `dart/<unit>.dart` has `part '<unit>/<file>.dart';`, and the file starts `part of '../<unit>.dart';` |
| `Platform/java/<file>` | `java/<unit>/<file>` | Java finds it in the package `<unit>` |

- **A file outside a target's folder is refused**, with the rule `platform`, and so is a file at the path of a type the
  transpiler writes.
- **A Dart file adds no import**, because a part takes the library's. It has `dart:core`, `dart:math` and
  `dart:typed_data`.
- **The file is not checked against the C#.** Its tests hold it to .NET's results.

`src/ReindeerRenderingKernel/Rrk/Platform` holds RRK's entry for elkjs's graph, `ts/ElkLayout.ts` and
`dart/elk_layout.dart`, the TypeScript and Dart of the C# folder `Elk`, which [the API](../api.md) gives. The folder
`Elk` reads strings into options with lists and dictionaries, which the subset does not have yet. Each entry fills the
transpiled `RrkGraphBuilder`.

`tools/Transpile/Runtime` is the hand-written part of each target today: the empty arrays, the copy
of a string's UTF-16 units, and the arena that `stackalloc` lowers to.

## Spans

A span is three values in the output: its array, its offset into the array and its length. No target allocates for
one. The elements are `char`, `int` or `double`.

| C# | TypeScript | Dart | Java |
|---|---|---|---|
| `ReadOnlySpan<char> s`, `Span<char> s` | `s_a: Uint16Array`, `s_o`, `s_n` | `Uint16List s_a`, `s_o`, `s_n` | `char[] s_a`, `s_o`, `s_n` |
| `Span<int>`, `Span<double>` | `Int32Array`, `Float64Array` | `Int32List`, `Float64List` | `int[]`, `double[]` |
| `s[i]` | `s_a[s_o + i]` | the same | the same |
| `s.Length`, `s.IsEmpty` | `s_n`, `s_n === 0` | `s_n`, `s_n == 0` | the same |
| `s.Slice(a)`, `s[a..]` | `s_a`, `s_o + a`, `s_n - a` | the same | the same |
| `s.Slice(a, n)`, `s[a..b]` | `s_a`, `s_o + a`, `n` or `b - a` | the same | the same |
| an array as a span | the array, `0`, its length | the same | the same |
| `a.AsSpan(i)`, `a.AsSpan(i, n)` | `a`, `i`, `a.length - i` or `n` | the same | the same |
| `default` | `emptyU16`, `0`, `0` | the same | `StmRuntime.EMPTY_U16`, `0`, `0` |
| `foreach (var c in s)` | a `for` over an index | the same | the same |

- **A span parameter is three parameters**, and a span field of a `ref struct` is three fields.
- **The argument of a slice has no side effect**, because the output writes it twice.
- **The output does not check an index against the span's length.** An index past the span's end and inside its array
  reads the neighbour, where .NET throws. .NET's tests hold the bounds.

### A span that a method returns

A method or a getter that returns a span returns one number: the offset times 2^26, plus the length. It is a `number`
in TypeScript, an `int` in Dart and a `long` in Java, and nothing is allocated. The caller takes the array from what
it passed.

- **The returned span is a slice of one span parameter, or of one span field of `this`.** The transpiler finds which
  by following each `return`, and refuses a method that returns one of two.
- **A call that returns a span is the whole right side of a declaration, an assignment or a return.**
- **A length stays under 2^26 units and an offset under 2^27**, so the number stays under 2^53, which a double holds.

### A string as a span

`ReadOnlySpan<char> s = text;` copies the string's UTF-16 units once, with `chars(text)` or `toCharArray()`. This is
the one place a target allocates where .NET does not. It is written in a local's declaration, so the copy is seen.
A parser makes it once for its source.

### stackalloc

`Span<char> buffer = stackalloc char[11];` is the initializer of a span local, and it lives to the end of its block.

- **TypeScript and Dart** take a zeroed run from an arena of the runtime, `Stack` and `stack`, and give it back in a
  `finally`. A call allocates nothing. C# does not let such a span leave its method, which is what makes the arena
  safe. A run that does not fit starts a longer array, and the runs handed out before stay in the old one.
- **Java** writes `new char[n]`. The arena would be shared between threads there, and the JVM allocates a short-lived
  array cheaply.

### Fill, Clear and CopyTo

| C# | TypeScript | Dart | Java |
|---|---|---|---|
| `s.Fill(v)`, `Array.Fill(a, v)`, `Array.Fill(a, v, i, n)` | `a.fill(v, o, o + n)` | `a.fillRange(o, o + n, v)` | `java.util.Arrays.fill(a, o, o + n, v)` |
| `s.Clear()`, `Array.Clear(a)`, `Array.Clear(a, i, n)` | the same, with `0`, `false` or `null` | the same | the same |
| `s.CopyTo(t)`, `a.CopyTo(b, i)`, `Array.Copy(a, b, n)`, `Array.Copy(a, i, b, j, n)` | `arrayCopy(a, o, b, p, n)` | `b.setRange(p, p + n, a, o)` | `System.arraycopy(a, o, b, p, n)` |

- **None of them allocates in TypeScript.** The runtime's `arrayCopy` copies within one array with `copyWithin` and
  between two with a loop, because `set` of a `subarray` makes a view. Allocation in Dart and Java was not measured.
- **A copy within one array is right where the runs overlap**, as .NET's is: `copyWithin`, `setRange` and
  `System.arraycopy` each copy as memmove does.
- **The output does not check that the target is long enough**, where .NET throws. As with an index, .NET's tests hold
  it.
- **A start or a length given to `Array.Fill`, `Array.Clear` or `Array.Copy` has no side effect**, because the output
  writes it twice, as a slice's argument.

## Numbers

| C# | TypeScript | Dart | Java |
|---|---|---|---|
| `int` | `number` | `int` | `int` |
| `double` | `number` | `double` | `double` |
| `char` | `number`, a UTF-16 unit | `int` | `char` |
| `a / b` of ints | `Math.trunc(a / b)` | `a ~/ b` | `a / b` |
| `a % b` | `a % b` | `a.remainder(b)` | `a % b` |
| `b \|= x`, `b &= x`, `b ^= x` of bools | `b = (+b \| +x) !== 0` and so on | `b = b \| x` | `b = b \| x` |
| `unchecked(a + b)`, `unchecked(a * b)` | `(a + b) \| 0`, `Math.imul(a, b)` | `(a + b).toSigned(32)` | `a + b` |
| `(int)d` | `Math.trunc(d)` | `d.toInt()` | `(int) d` |
| `(char)i` | `i & 0xFFFF` | `i & 0xFFFF` | `(char) i` |
| `Math.Floor`, `Ceiling`, `Sqrt`, `Abs`, `Min`, `Max` | `Math.floor`, `Math.ceil` and so on | `floorToDouble`, `ceilToDouble`, `math.sqrt` and so on | `Math.floor`, `Math.ceil` and so on |
| `Math.Sign(i)`, `Math.Sign(d)` | `Math.sign` | `i.sign`, `d.sign.toInt()` | `Integer.signum(i)`, `(int) Math.signum(d)` |
| `double.PositiveInfinity`, `NegativeInfinity`, `NaN` | `Infinity`, `-Infinity`, `NaN` | `double.infinity`, `double.negativeInfinity`, `double.nan` | `Double.POSITIVE_INFINITY`, `Double.NEGATIVE_INFINITY`, `Double.NaN` |
| `double.IsNaN(d)` | `Number.isNaN(d)` | `d.isNaN` | `Double.isNaN(d)` |

- **Int arithmetic wraps to 32 bits only inside `unchecked`.** Outside it the C# does not overflow, and the output is
  plain arithmetic, which is what keeps TypeScript and Dart fast. `src/ReindeerRenderingKernel` builds
  with `CheckForOverflowUnderflow` outside Release, so an overflow
  outside `unchecked` throws in the tests. `++` and `--` are not wrapped and stay outside `unchecked`.
- **A target of `|=`, `&=` or `^=` on a bool, `%=`, or `/=` on an int has no side effect**, because the output writes
  the assignment out in full, as `b = b | x`, and so reads the target twice. Each of these evaluates both sides, as C#
  does.
- **A cast from `double` to `int` is of a value in range.** Out of range and NaN differ between the targets.
- **`Math` is the seven functions whose results IEEE 754 fixes**: `Floor`, `Ceiling`, `Sqrt`, `Abs`, `Min`, `Max` and
  `Sign`. Sine, cosine and powers differ between engines, so they come from transpiled code, as `JsMath` computes them
  today.
- **`Math.Sign` is of a number that is not NaN.** .NET and Dart throw on NaN, TypeScript gives NaN and Java gives 0.
  TypeScript gives -0 for -0.0, which is 0 as an int.
- **A constant is folded** by Roslyn and written as a literal. An infinity and NaN have no literal, so each target
  writes its own name for them. A value of an enum is a constant, so it is folded too.

## Types, members and statements

| C# | TypeScript | Dart | Java |
|---|---|---|---|
| `sealed class`, `static class` | `export class` | `final class`, `abstract final class` | `final class` |
| `ref struct` | a class | a class | a class |
| `partial class` | one class | one class | one class |
| `enum E { A, B = 7 }` | a class of `static readonly` numbers | an `abstract final class` of `static const int` | a `final class` of `static final int` |
| a value of an enum type | `number` | `int` | `int` |
| several constructors | a method each: `new Foo().ofInt(1)` | a named constructor each: `Foo.ofInt(1)` | overloads: `new Foo(1)` |
| `Foo?`, `string?` | `Foo \| null` | `Foo?` | `Foo` |
| `null`, `x == null`, `x is null`, `x is not null` | `null`, `x === null`, `x !== null` | `x == null`, `x != null` | `x == null`, `x != null` |
| a reference C# knows is not null | `x!` | `x!` | `x` |
| `Foo[]`, `new Foo[n]` | `(Foo \| null)[]`, `new Array<Foo \| null>(n).fill(null)` | `List<Foo?>`, `List<Foo?>.filled(n, null)` | `Foo[]`, `new Foo[n]` |
| `static readonly int[] T = [1, 2];` | `new Int32Array([1, 2])` | `Int32List.fromList([1, 2])` | `new int[] {1, 2}` |
| `a == b`, `a != b` of strings | `a === b`, `a !== b` | `a == b`, `a != b` | `java.util.Objects.equals(a, b)` and its negation |
| `delegate` | a function type | a `typedef` | a functional interface |
| a static method as a delegate | `Owner.method` | `Owner.method` | `Owner::method` |
| an instance method as a delegate, `x.M` | `x.m.bind(x)` | `x.m` | `x::m` |
| a lambda | an arrow function | a function literal | a lambda |
| `switch` | an `if` chain | an `if` chain | an `if` chain |
| a switch expression | conditionals | conditionals | conditionals |
| a getter with a body | `get name()` | `get name` | `name()` |
| a method `Name` | `name` | `name` | `name` |
| `throw new X("text")` | `throw new Error` | `throw StateError` | `throw new IllegalStateException` |

- **A `ref struct` is one object in the output**, where .NET has none. A copy of it would share that object, so the
  transpiler refuses a copy. Pass it by `ref`.
- **A partial type is one class in every target**, whose members follow the order of its files' paths. Its parts are in
  one unit. A partial method is refused.
- **An enum is of `int`**, and every target holds its values as ints. Its class names the values for code written by
  hand, and code written in C# reads them as folded constants. A cast between an enum and an int writes nothing.
- **A method has no overloads**, because TypeScript and Dart have none.
- **A type with several constructors is made by name** in TypeScript and Dart, which have one constructor each. The name
  is `of` and the name of each parameter's type, such as `ofIntArrayInt` for `(int[] items, int count)`. TypeScript
  makes the object with its field initializers, then calls the constructor's method, which returns `this`, so a field
  that is `readonly` in C# is not in TypeScript. Java keeps C#'s overloads, so two constructors whose parameters are
  the same types in the output are refused, as `(int)` and `(NodeKind)` are. A constructor does not call another with
  `: this(...)`, and its name is not a method's.
- **A reference that may be null is typed so in TypeScript and Dart.** Where C#'s flow analysis knows it is not null,
  both write `!`, because Dart does not promote a field after a null check. C# types a `var` local as one that may be
  null, so the output types it so only when a value that may be null is assigned to it. Java's references may all be
  null. `?.` and `??` are not emitted yet.
- **An array of objects holds null in every target until it is written**, as .NET's does. Its elements are typed as
  ones that may be null, so a read of `Foo[]` is asserted with `!`.
- **An array with elements is the initializer of a static readonly field**, and its elements are constants of `int`,
  `double`, `char` or `bool`. Each target makes it once, when the class is loaded.
- **String equality is ordinal**, as C#'s `==` is. Java calls `Objects.equals`, because its `==` compares references.
- **A delegate of an instance method reads its object once**, where C# makes the delegate. TypeScript writes the object
  twice, in `x.m.bind(x)`, so the object has no side effect.
- **A lambda captures `this` only.** Java's lambdas take no local that changes, so a lambda that reads a local or a
  parameter of the method around it is refused. Each target makes a new function each time a lambda runs, as .NET
  does for one that captures `this`. .NET caches a lambda that captures nothing and the targets do not, so code that
  makes one often holds it in a field.
- **A switch is over an `int`, a `char` or an enum.** A case is a constant, constants joined by `or`, or `default`,
  without `when`. The value is read once, into a local unless it is a name. The `break` that ends a section is dropped,
  and another `break` out of the switch is refused. A local of a section is used in that section only, because the
  output scopes it there. An `if` chain costs a comparison per case before the one that matches, where .NET may jump.
- **A switch expression ends with the arm `_`**, which the output takes when no other arm matches. Its value has no
  side effect, because each arm's test reads it again.
- **The statements are** locals, assignments, `if`, `while`, `do`, `for`, `foreach` over a span or an array, `switch`,
  `return`, `break`, `continue`, `throw`, blocks and `unchecked` blocks.
- **Arrays are `int[]`, `double[]`, `char[]` and `bool[]`, and arrays of the sources' classes**, of one dimension,
  made with `new T[n]`.

## Allowed by the rule and not emitted yet

Each of these has a lowering to write here and to emit before code uses it. The transpiler refuses them until then.

- `out` parameters.
- `readonly struct` and `readonly record struct`, as immutable classes with value equality.
- Pattern matching beyond the constants of a switch, `is null` and `is not null`, and a switch over a string.
- String operators other than `==` and `!=`, interpolation and the formatting of numbers, which `JsNumber` does today.
- `?.` and `??`.
- `List<T>` and `Dictionary<TKey, TValue>`, generics, interfaces and inheritance.
- A lambda that captures a local or a parameter, which Java takes only when it does not change.
- Overloads of a method, by a name per signature, as constructors have.
- A span of structs, static data as a span, and `long`, which Java has and TypeScript and Dart on the web do not. A
  Java `long` that the layered engine needs is a `JavaLong` of two `int` halves today.

## Refused

- A static field that changes, which SplashTheMusical's AGENTS.md refuses in all of its code.
- `MemoryMarshal`, `Unsafe`, pointers, and `ref` locals and returns.
- Reflection, `dynamic` and regex, which SplashTheMusical's AGENTS.md refuses in all of its code.
- A `Math` function outside the seven.

## What was measured, and what was not

- **Every target gives .NET's results** on the probes of `TranspileProbe`: the random draws, trimming and slicing, a
  `ref struct` reader, formatting and parsing integers on a `stackalloc` buffer, a merge sort over spans with a
  comparer, sums over arrays, enums and switches, a partial type with several constructors, linked ports with null and
  string equality, sorts by instance methods and lambdas, infinities and NaN with `Ceiling` and `Sign`, static tables,
  fills, clears and copies over spans and arrays, `StableSort`'s comparisons through `RrkScratch` for a total and a
  cyclic order, `JavaMath` on zeros, NaN and infinities, `JavaRandom`'s `nextLong` and `setSeed` of a long, the graph
  model filled twice on one scratch, with its lists, layers, anchors and spacings, and ELK's import and export of a
  graph with a separate and a nested container, twice on one scratch, and the drivers' processors and the turned
  coordinates of such a graph in each of the four directions, with its edges across two borders and to its own
  container cut and joined and its container given its minimum size, the network simplex on a chain that loses its subtrees
  and on a graph whose feasible tree it improves, with the label dummies and layers of a graph of two components, the
  reversed edges and layers of a graph with a cycle, a `FIRST` node and two separate dummies, twice on one model,
  the processors before crossing minimisation from the layers to the join of long edges, on a graph of 9 nodes and
  one of 49, the sizes, ports, margins and places of a layer's nodes, twice on one model, the crossing counters and
  both port distributors on a graph of four layers with an in-layer edge, swept forwards and backwards, the barycenter
  heuristic and constraint resolver with their draws on a graph of three layers with an in-layer edge, a self loop and
  two successor constraints, the layer sweep's tries and draws on a graph of three layers with an in-layer edge and a
self loop hidden first, without model order and with it, on one scratch, the four layouts of Brandes and Köpf and each fixed alignment of a graph with a type 1
  conflict, two classes and an inline label dummy, with and without edge straightening, on one scratch, and the tracks
  of a layer gap with a straight edge, a crossing, a critical cycle that a random draw and a split break and a segment
  of west ports alone, twice on one generator, the layer, sides, ports and label boxes of the centre label processors
  left to right and upwards, twice on one model, and the end labels of a vertical graph whose cells move apart, one
  ending where another ends, and of a horizontal graph whose two edges' head labels meet at one port and are sorted,
  each twice on one scratch, and the self loop ports of a node with a hyper loop of three ports and six loops of two,
  hidden and restored under each of the three distributions, on one scratch, the routes, labels and margins of
  that node's loops with labels on three of them, in each of the three runs and in a vertical layout for the last,
  and the hierarchical port processors, inverted ports and hyperedge merger on a graph with a container of fixed
  sides, west dummies of fixed positions, a north dummy and two long edge dummies of one hyperedge, twice on one
  scratch, and the layer sweep into a nested graph whose external port dummies follow its parent's ports and give
  them their order, with a second nested graph swept on its own that orders its parent's east ports, twice on one
  scratch, and the two-sided greedy switch on a graph of three layers with crossing edges, an in-layer edge, a
  successor constraint, a north edge and a long-edge dummy, twice on one scratch, and `|=`, `&=` and `^=` on bools
  with the right side's side effects, each tested with `==`. The Java test also holds the transpiled `JavaRandom` to the JDK's own
  `java.util.Random`, `nextLong` and `setSeed` included.
- **The lowerings were picked on allocation**, measured by hand on Node 22 and Dart 3.14 before the transpiler was
  written. A span as three values allocated nothing. A span returned as an object allocated one per call, and as one
  number nothing. A typed array per `stackalloc` allocated and was the slowest form on Node by a wide margin, and the
  arena allocated nothing.
- **The TypeScript the transpiler writes allocates nothing per call**, measured on Node 22 once warm. 200,000 rounds
  of trimming, slicing, hashing, formatting on a `stackalloc` buffer, parsing and a sort of 64 items allocated 3,304
  bytes in all, on two runs in a row. That is under a byte per fifty rounds, so no call allocates.
- **Fills and copies allocate nothing in TypeScript**, measured on Node 22 once warm. A million rounds of `fill` and
  `arrayCopy` on typed arrays and arrays of objects, within one array and between two, ran without a scavenge.
- **Not measured:** times, which need a quiet machine and a budget per target. Allocation in Java. Dart compiled for
  the web, where an int is a double and `toSigned(32)` does not hold for a product. One of SplashTheMusical's own parsers.

## Running it

This command writes the three targets to `.artifacts/transpile`, as the three units of the tests:

```bash
dotnet run --project tools/Transpile -- .artifacts/transpile \
  rrk=src/ReindeerRenderingKernel/Rrk,src/ReindeerRenderingKernel/Common \
  samples:rrk=tests/ReindeerRenderingKernel.Tests/Transpile/Samples \
  probe:rrk,samples=tests/ReindeerRenderingKernel.Tests/Transpile/Probe
```

`TranspileTests` also lays out 60 recordings of `corpus` and graphs that RRK lays out or refuses through the TypeScript
and Dart entries of `Rrk/Platform`, and compares every number and every refusal with C#'s `RrkLayout`.

`TranspileTests` runs each target and skips one whose tools are missing: a `node` of 22.6 or later, the Dart SDK, and a JDK on the path or in `JAVA_HOME`.
