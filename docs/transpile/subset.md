# The transpiled subset of C#

STM's C# is the one source of a TypeScript, a Dart and a Java STM. `tools/SplashTheMusical.Transpile` reads C# with
Roslyn and writes the three. This document is the rule for what that C# may use, and it gives the lowering of each
construct. The owner set the direction on 2026-12-10: C# stays the source and keeps its speed, and `Span` and
`stackalloc` are in the subset.

It starts as a spike. `src/SplashTheMusical.Common` holds `JavaRandom`, the first helper of the layered engine of
[the ELK port's design](../layered-layout/elk-port-design.md), and `tests/SplashTheMusical.Tests/Transpile/Samples`
holds span code in the shape of STM's parsers. The transpiler lowers both, and each target gives .NET's results.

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

The owner decided on 2026-12-10 that STM is three units, the same in every language. A unit is what a target writes
as one module, library or package. Each lies over the ones it uses, as the .NET projects do.

| Unit | .NET projects | Licence | Uses |
|---|---|---|---|
| `layout` | `SplashTheMusical.Layout`, `SplashTheMusical.Common` | MIT | nothing |
| `rrk` | `SplashTheMusical.ReindeerRenderingKernel` | `EPL-2.0 OR GPL-3.0-or-later` | `layout` |
| `stm` | `SplashTheMusical` | MIT | `layout`, `rrk` |

- **The engine is a unit of its own**, because it is a derived work of ELK in every language, as
  [elk-port.md](../layered-layout/elk-port.md) says of the C#.
- **`layout` is under the engine**, because the engine ranks with the dagre port. So the MIT code is two units, not
  one: one unit over and under `rrk` would be two packages that import each other.
- **A unit takes types only from the units it uses**, and two units do not use each other. The transpiler refuses
  both with the rule `unit`.
- **A type's name is its own in all the units.** The output has no namespaces, so a C# type keeps its namespace when
  it moves between projects, and nothing in a target changes.
- **A unit is `ts/<unit>.ts`, `dart/<unit>.dart` and the Java package `stm.<unit>`.** What C# leaves `internal` is
  `public` in Java, where another unit is another package.

Today only `layout` has transpiled code, `JavaRandom` of `SplashTheMusical.Common`. `TranspileTests` runs three
units, with the samples over it and the probe over both. Packages per language are not built yet.

## What is not transpiled

A folder named `Platform` in a transpiled project is skipped. It is for what has no lowering and is written by hand in
each language instead, such as the clock. No project has one yet.

`tools/SplashTheMusical.Transpile/Runtime` is the hand-written part of each target today: the empty arrays, the copy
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

## Numbers

| C# | TypeScript | Dart | Java |
|---|---|---|---|
| `int` | `number` | `int` | `int` |
| `double` | `number` | `double` | `double` |
| `char` | `number`, a UTF-16 unit | `int` | `char` |
| `a / b` of ints | `Math.trunc(a / b)` | `a ~/ b` | `a / b` |
| `a % b` | `a % b` | `a.remainder(b)` | `a % b` |
| `unchecked(a + b)`, `unchecked(a * b)` | `(a + b) \| 0`, `Math.imul(a, b)` | `(a + b).toSigned(32)` | `a + b` |
| `(int)d` | `Math.trunc(d)` | `d.toInt()` | `(int) d` |
| `(char)i` | `i & 0xFFFF` | `i & 0xFFFF` | `(char) i` |
| `Math.Floor`, `Sqrt`, `Abs`, `Min`, `Max` | `Math.floor` and so on | `floorToDouble`, `math.sqrt` and so on | `Math.floor` and so on |

- **Int arithmetic wraps to 32 bits only inside `unchecked`.** Outside it the C# does not overflow, and the output is
  plain arithmetic, which is what keeps TypeScript and Dart fast. `src/SplashTheMusical.Common` builds with
  `CheckForOverflowUnderflow` outside Release, so an overflow outside `unchecked` throws in the tests. `++` and `--`
  are not wrapped and stay outside `unchecked`.
- **A cast from `double` to `int` is of a value in range.** Out of range and NaN differ between the targets.
- **`Math` is the five functions IEEE 754 fixes.** Sine, cosine and powers differ between engines, so they come from
  transpiled code, as `JsMath` computes them today.
- **A constant is folded** by Roslyn and written as a literal.

## Types, members and statements

| C# | TypeScript | Dart | Java |
|---|---|---|---|
| `sealed class`, `static class` | `export class` | `final class`, `abstract final class` | `final class` |
| `ref struct` | a class | a class | a class |
| `delegate` | a function type | a `typedef` | a functional interface |
| a static method as a delegate | `Owner.method` | `Owner.method` | `Owner::method` |
| a getter with a body | `get name()` | `get name` | `name()` |
| a method `Name` | `name` | `name` | `name` |
| `throw new X("text")` | `throw new Error` | `throw StateError` | `throw new IllegalStateException` |

- **A `ref struct` is one object in the output**, where .NET has none. A copy of it would share that object, so the
  transpiler refuses a copy. Pass it by `ref`.
- **A type has one constructor and no overloads**, because TypeScript and Dart have none.
- **The statements are** locals, assignments, `if`, `while`, `do`, `for`, `foreach` over a span or an array,
  `return`, `break`, `continue`, `throw`, blocks and `unchecked` blocks.
- **Arrays are `int[]`, `double[]`, `char[]` and `bool[]`** of one dimension, made with `new T[n]`.

## Allowed by the rule and not emitted yet

Each of these has a lowering to write here and to emit before code uses it. The transpiler refuses them until then.

- `out` parameters.
- `readonly struct` and `readonly record struct`, as immutable classes with value equality.
- Enums, `switch`, switch expressions and pattern matching.
- String operators, interpolation and the formatting of numbers, which `JsNumber` does today.
- `List<T>` and `Dictionary<TKey, TValue>`, lambdas, generics, interfaces and inheritance.
- Overloads, by a name per signature.
- A span of structs, static data as a span, and `long`, which Java has and TypeScript and Dart on the web do not.
- Partial types, which the transpiler has to merge, and one file per type in TypeScript and Dart. Java already gets
  one file per type.

## Refused

- A static field that changes, which AGENTS.md refuses in all of STM.
- `MemoryMarshal`, `Unsafe`, pointers, and `ref` locals and returns.
- Reflection, `dynamic` and regex, which AGENTS.md refuses in all of STM.
- A `Math` function outside the five.

## What was measured, and what was not

- **Every target gives .NET's results** on the probes of `TranspileProbe`: the random draws, trimming and slicing, a
  `ref struct` reader, formatting and parsing integers on a `stackalloc` buffer, a merge sort over spans with a
  comparer, and sums over arrays. The Java test also holds the transpiled `JavaRandom` to the JDK's own
  `java.util.Random`.
- **The lowerings were picked on allocation**, measured by hand on Node 22 and Dart 3.14 before the transpiler was
  written. A span as three values allocated nothing. A span returned as an object allocated one per call, and as one
  number nothing. A typed array per `stackalloc` allocated and was the slowest form on Node by a wide margin, and the
  arena allocated nothing.
- **The TypeScript the transpiler writes allocates nothing per call**, measured on Node 22 once warm. 200,000 rounds
  of trimming, slicing, hashing, formatting on a `stackalloc` buffer, parsing and a sort of 64 items allocated 3,304
  bytes in all, on two runs in a row. That is under a byte per fifty rounds, so no call allocates.
- **Not measured:** times, which need a quiet machine and a budget per target. Allocation in Java. Dart compiled for
  the web, where an int is a double and `toSigned(32)` does not hold for a product. One of STM's own parsers.

## Running it

`mise run transpile` writes the three targets to `.artifacts/transpile`, as the three units of the tests. `TranspileTests` runs each target and skips
one whose tools are missing: a `node` of 22.6 or later, the Dart SDK, and a JDK on the path or in `JAVA_HOME`.
