# The transpiled subset of C#

RRK's C# is the one source of a TypeScript, a Dart and a Java RRK.
[InauguralSwim](https://github.com/ipjohnson/InauguralSwim) reads the C# and writes the three. Its
[subset.md](https://github.com/ipjohnson/InauguralSwim/blob/v0.1.0-alpha/docs/subset.md) is the rule for what that C#
may use, and it gives the lowering of each construct to each target. RRK uses version 0.1.0-alpha, the version of
`InauguralSwim.Build` in `Directory.Packages.props`. This document gives what is RRK's own.

## The units

`src/ReindeerRenderingKernel/swim.json` lists the one unit `rrk`, the folders `Rrk` and `Common`, and the targets `ts`
and `dart`, the npm package `reindeer-rendering-kernel` and the pub package `reindeer_rendering_kernel`.
`src/ReindeerRenderingKernel/Rrk` is the layered engine of [the ELK port's design](../layered-layout/elk-port-design.md),
and `src/ReindeerRenderingKernel/Common` holds its helpers: `JavaRandom` with `JavaLong` and the log of its draws,
`StableSort` and `JavaMath`. The folders `Elk` and `Stm` of the project are C# alone.

`tests/ReindeerRenderingKernel.Tests/swim.json` lists `rrk` with two units over it, `samples` of
`tests/ReindeerRenderingKernel.Tests/Transpile/Samples` and `probe` of `tests/ReindeerRenderingKernel.Tests/Transpile/Probe`,
and the targets `ts`, `dart` and `java`. The samples hold span code in the shape of SplashTheMusical's parsers and a
sample of each construct the layered engine needs.

- `dotnet build` of `src/ReindeerRenderingKernel` runs `swim check` of its swim.json after compile, through the package
  `InauguralSwim.Build`. A construct of `Rrk` or `Common` outside the subset fails the build with its file, line and rule.
- `dotnet build -t:SwimBuild` of `src/ReindeerRenderingKernel` writes the two packages under `.artifacts/swim`, which
  `tools/packages/pack.sh` packs.
- The build of `tests/ReindeerRenderingKernel.Tests` runs `swim build` of its swim.json into
  `.artifacts/transpile-tests/swim`, which `TranspileTests` runs.

## The entries

`src/ReindeerRenderingKernel/Native` holds RRK's entry for elkjs's graph, `ts/rrk/ElkLayout.ts` and
`dart/rrk/elk_layout.dart`, the TypeScript and Dart of the C# folder `Elk`, which [the API](../api.md) gives. The folder
`Elk` reads strings into options with lists and dictionaries, and it is written by hand in each language. Each entry
fills the transpiled `RrkGraphBuilder`.

It is the native folder of each target in both swim.json files. `swim build` copies it into the folder of the units,
beside the transpiled types of `rrk`, as InauguralSwim's
[escape-hatches.md](https://github.com/ipjohnson/InauguralSwim/blob/v0.1.0-alpha/docs/escape-hatches.md#native) gives.
The TypeScript file imports each type from its file. The Dart file is a library that imports the unit's library,
`../../rrk.dart`. No C# type is marked `[Native]`, so the unit's module does not export the entries.

The entry module of each package does: `packages/npm/src/index.ts` exports `rrk.ts` and `rrk/ElkLayout.ts`, and
`packages/dart/lib/reindeer_rendering_kernel.dart` exports `rrk.dart` and `src/rrk/elk_layout.dart`. `pack.sh` adds them
to the packages swim writes, and `TranspileTests` runs the entries through them.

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
- **Not measured here:** what InauguralSwim's subset.md gives, such as allocation and times.

## Running it

`dotnet build tests/ReindeerRenderingKernel.Tests` writes the three targets of the tests' units to
`.artifacts/transpile-tests/swim`. InauguralSwim's command `swim`, installed with
`dotnet tool install --global InauguralSwim.Tool --prerelease`, does the same from that folder with `swim build`, and
`swim check` prints what it refuses.

`TranspileTests` copies each target to a folder of its own under `.artifacts/transpile-tests` and runs the probe in it.
It also lays out 60 recordings of `corpus` and graphs that RRK lays out or refuses through the TypeScript and Dart
entries, and compares every number and every refusal with C#'s `RrkLayout`.

`TranspileTests` runs each target and skips one whose tools are missing: a `node` of 22.6 or later, the Dart SDK, and a
JDK on the path or in `JAVA_HOME`.

`tools/packages/compare.sh` holds the packed npm and pub packages to the NuGet package on any recordings it is given.
It installs each package from its file into a scratch project, lays out the recordings, and compares every number and
every refusal with the NuGet package's. `tools/packages/pack.sh` runs it on two recordings. CI's `corpus` jobs run it on
every recording in `corpus`, one job for each of the npm package, the pub package, the NuGet package through
SplashTheMusical's `IElkLayoutEngine` and the NuGet package under native AOT. A release publishes nothing unless each of
them passes.
