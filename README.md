![Reindeer with graph nodes on its antlers](https://raw.githubusercontent.com/ipjohnson/ReindeerRenderingKernal/main/docs/branding/logo.svg)

# ReindeerRenderingKernel

ReindeerRenderingKernel (RRK) is a layered graph layout engine for .NET. It is a port of the layered algorithm of the
[Eclipse Layout Kernel](https://github.com/eclipse-elk/elk) (ELK) 0.12.1, the version the elkjs that mermaid.js uses is
built from, and it aims to give elkjs's numbers for the graphs mermaid.js gives ELK.

The engine is written in a subset of C# that [InauguralSwim](https://github.com/ipjohnson/InauguralSwim) also writes as
TypeScript, Dart and Java. [docs/transpile/subset.md](docs/transpile/subset.md) gives RRK's use of it, and
[docs/layered-layout/elk-port-design.md](docs/layered-layout/elk-port-design.md) gives the port's design.

The package `ReindeerRenderingKernel` targets .NET 10 and is AOT compatible. `RrkLayout.Layout` takes the graph elkjs
takes, as `ElkNode`, and writes elkjs's layout into it. `RrkGraphBuilder` is the same graph by index, for a caller that
wants no object graph. [docs/api.md](docs/api.md) gives the types and the options RRK reads. Any other option throws
with its key named. The TypeScript and Dart that InauguralSwim writes have the same entry, `layout(graph)` and
`layoutAsync(graph)` over elkjs's JSON graph, written by hand in `src/ReindeerRenderingKernel/Native`.

The package is also SplashTheMusical's `elk` layout. A host calls `services.AddReindeerRenderingKernel()` or passes
`RrkElkEngine.Default` to `new Mermaid(elkEngine: ...)`, and STM lays out `elk` and `elk.box` with RRK.
[docs/api.md](docs/api.md#splashthemusical) says how. The npm and pub packages do not have it.

## Layout

- `src/ReindeerRenderingKernel/Rrk`: the engine, ported from ELK's source.
- `src/ReindeerRenderingKernel/Common`: Java's random source, arithmetic and stable sort, as the engine needs them.
- `src/ReindeerRenderingKernel/Elk`: the public object model of elkjs's graph, `RrkLayout`, and the reader of its
  options.
- `src/ReindeerRenderingKernel/Native`: the same entry in TypeScript and Dart, which `swim build` writes beside the
  engine.
- `src/ReindeerRenderingKernel/swim.json`: the unit `rrk`, the folders `Rrk` and `Common`, and the npm and pub packages
  `swim build` writes from it. `dotnet build` of the project runs `swim check` of it.
- `src/ReindeerRenderingKernel/Stm`: `RrkElkEngine`, SplashTheMusical's `IElkLayoutEngine` over `RrkLayout`, and
  `AddReindeerRenderingKernel`. The package references `SplashTheMusical.Layout` for it, and swim.json does not list it.
- `packages/npm`, `packages/dart`: what the npm package `reindeer-rendering-kernel` and the pub package
  `reindeer_rendering_kernel` hold beside the TypeScript and Dart `swim build` writes: the entry module, the README and
  the manifest's metadata.
- `tools/packages/pack.sh`: builds the NuGet, npm and pub packages into `.artifacts/packages`, each with the `Version` of
  `src/ReindeerRenderingKernel`. It fails when a package misses a file or states another licence, and runs
  `tools/packages/compare.sh` on two recordings of `corpus`.
- `tools/packages/compare.sh`: installs each package from its file into a scratch project, lays out recordings with it,
  and fails when the npm package, the pub package, the NuGet package through SplashTheMusical's `IElkLayoutEngine` or
  the NuGet package under native AOT gives a number or a refusal other than the NuGet package's.
- `tools/benchmarks/run.sh`: times those packages and elkjs on every recording of `corpus` and writes
  [docs/benchmarks.md](docs/benchmarks.md). CI does not run it.
- `.github/workflows/ci.yml`: on every pull request and push to `main`, builds and tests in Debug and Release, runs
  the tests under native AOT, runs `tools/packages/pack.sh`, and runs `corpus.yml` on the packages it builds.
- `.github/workflows/corpus.yml`: one job for each engine of `tools/packages/compare.sh`, each of which lays out every
  recording in `corpus` with its package and fails on any layout or refusal other than the NuGet package's.
- `.github/workflows/release.yml`: on a tag `v<version>`, runs `tools/packages/pack.sh` and `corpus.yml`, and publishes
  the three packages to nuget.org, npm and pub.dev with each registry's trusted publishing. It fails before it publishes
  anything when the tag is not `v` and the `Version` of `src/ReindeerRenderingKernel`, when the tag's commit is not on
  `main`, or when a `corpus.yml` job fails.
- `tests/ReindeerRenderingKernel.Tests`: the engine's unit tests and the transpile tests, whose units its swim.json
  lists.
- `tests/ReindeerRenderingKernel.Conformance`: the conformance tests, which lay out every recorded graph and compare the
  result with elkjs's, stage by stage and whole.
- `corpus`: the recordings of each graph mermaid.js gave elkjs and the layout elkjs returned, which
  [corpus/README.md](corpus/README.md) describes.

`dotnet test ReindeerRenderingKernel.slnx` builds and runs the tests. The build runs `swim build` for the transpile
tests, which run the TypeScript, Dart and Java it writes when `node` 22.6 or later, the Dart SDK and a JDK are
installed, and skip a target whose tools are missing.

## License

`EPL-2.0 OR GPL-3.0-or-later`, ELK's licence: the Eclipse Public License 2.0, with GPL-3.0 as a secondary licence.
[LICENSE.md](LICENSE.md) and [NOTICE.md](NOTICE.md) are ELK's. The files of `src/ReindeerRenderingKernel/Common` are
MIT, as their SPDX headers say, under [LICENSE-MIT.md](LICENSE-MIT.md), and so is the runtime of InauguralSwim that the
npm and pub packages hold. Each package holds all
three, named `LICENSE`, `NOTICE` and `LICENSE-MIT` in the pub package. The diagrams the recordings in `corpus` are made from are under the licences
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) names.

The engine was written in [SplashTheMusical](https://github.com/ipjohnson/SplashTheMusical), and this repository keeps
its history.
