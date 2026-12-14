# Benchmarks

RRK 0.1.0-alpha beside elkjs 0.12.1 on the 3063 graphs of the recordings in `corpus`. Each RRK
package is the one `tools/packages/pack.sh` builds, installed into a scratch project from its packed file.
`tools/benchmarks/run.sh` wrote this file from one run. CI does not run it.

The run was on 2026-12-14, at commit `fde62c9`, on macOS 27.0.1 (arm64), Apple M3 Pro, 11 cores and 18 GiB of memory,
with .NET SDK 10.0.403, node v22.16.0 and Dart 3.14.0. elkjs runs in node alone, so its one row
stands beside RRK on every platform.

A graph has from 0 to 54 nodes, 3 at the median, and from 0 to 77 edges,
2 at the median. The root is not counted.

## Time

Each engine laid out every graph in 3 warm-up passes and then 10 measured passes. A graph's time
is the median of its measured passes. Total is the sum of the graphs' times, and median and p95 are over the graphs.
The times are over the 3057 graphs every engine laid out.

The engines run one after another, so other work on the machine falls on some rows and not others. Two runs of
the same commit on a laptop can differ by half in a total. The ratio to elkjs holds to its order of magnitude.

| Engine | Total | Median | p95 | elkjs total / total |
|---|--:|--:|--:|--:|
| RRK, .NET JIT | 217 ms | 38 µs | 214 µs | 32.30 |
| RRK, .NET native AOT | 170 ms | 32 µs | 160 µs | 41.26 |
| RRK, node | 246 ms | 44 µs | 226 µs | 28.53 |
| RRK, Dart AOT | 176 ms | 31 µs | 168 µs | 39.77 |
| elkjs, node | 7.02 s | 1.4 ms | 6.5 ms | 1.00 |

## Memory

Peak RSS is the maximum resident set size of the process that ran the passes. The second column is the peak RSS of
the same process when it reads the graphs' text and lays out none: the runtime, the engine's code and the input.

| Engine | Peak RSS | Peak RSS with no layout |
|---|--:|--:|
| RRK, .NET JIT | 88 MiB | 57 MiB |
| RRK, .NET native AOT | 36 MiB | 24 MiB |
| RRK, node | 179 MiB | 84 MiB |
| RRK, Dart AOT | 79 MiB | 43 MiB |
| elkjs, node | 225 MiB | 100 MiB |

## Size

Packed is the file the package manager downloads. Installed is the folder it writes: the NuGet folder holds a copy
of the `.nupkg` beside the files it extracts. Code is the file the engine runs from.

| Package | Packed | Installed | Code |
|---|--:|--:|--:|
| NuGet `ReindeerRenderingKernel` | 137 KiB | 464 KiB | 305 KiB `ReindeerRenderingKernel.dll` |
| npm `reindeer-rendering-kernel` | 171 KiB | 1010 KiB | |
| pub `reindeer_rendering_kernel` | 164 KiB | 822 KiB | |
| npm `elkjs` 0.12.1 | 1.6 MiB | 7.8 MiB | 1.6 MiB `lib/elk-worker.min.js` |

The native AOT harness of .NET is 2.9 MiB and the AOT harness of Dart is 6.9 MiB. Each holds its
runtime, the engine and the harness.

## Refused graphs

These graphs are left out of every engine's times, because an engine refused them. The reason is the message of
the first engine that refused the graph.

| Recording | Refused by | Reason |
|---|---|---|
| `corpus/agentflow/docs-agentflow-012.elk.txt` | RRK, .NET JIT; RRK, .NET native AOT; RRK, node; RRK, Dart AOT | The node 'tools' sets the option 'elk.algorithm' to 'elk.rectpacking', which RRK does not support. RRK takes layered, elk.layered, org.eclipse.elk.layered, box, elk.box or org.eclipse.elk.box. |
| `corpus/class/fuzz-123fb30a7756c89b.elk.txt` | RRK, .NET JIT; RRK, .NET native AOT; RRK, node; RRK, Dart AOT | The node '-' has children that ELK Layered lays out, and leaves the option 'elk.layered.cycleBreaking.strategy' at ELK's default GREEDY, which RRK does not have. Set it to DEPTH_FIRST. |
| `corpus/class/fuzz-19b221aa64829d0f.elk.txt` | RRK, .NET JIT; RRK, .NET native AOT; RRK, node; RRK, Dart AOT | The node '-' has children that ELK Layered lays out, and leaves the option 'elk.layered.cycleBreaking.strategy' at ELK's default GREEDY, which RRK does not have. Set it to DEPTH_FIRST. |
| `corpus/class/fuzz-47c5685bbbc1348e.elk.txt` | RRK, .NET JIT; RRK, .NET native AOT; RRK, node; RRK, Dart AOT | The node '-' has children that ELK Layered lays out, and leaves the option 'elk.layered.cycleBreaking.strategy' at ELK's default GREEDY, which RRK does not have. Set it to DEPTH_FIRST. |
| `corpus/class/fuzz-6f220ee96d5de966.elk.txt` | RRK, .NET JIT; RRK, .NET native AOT; RRK, node; RRK, Dart AOT | The node 'A' has children that ELK Layered lays out, and leaves the option 'elk.layered.cycleBreaking.strategy' at ELK's default GREEDY, which RRK does not have. Set it to DEPTH_FIRST. |
| `corpus/flowchart/e2e-flowchart-nightly-check-elk-container-algorithms-elk-rectpacking-layout-with-edges.elk.txt` | RRK, .NET JIT; RRK, .NET native AOT; RRK, node; RRK, Dart AOT | The node 'root' sets the option 'elk.algorithm' to 'elk.rectpacking', which RRK does not support. RRK takes layered, elk.layered, org.eclipse.elk.layered, box, elk.box or org.eclipse.elk.box. |

## How it was measured

Each pass lays out every graph once, in the order of the recordings. Before each layout the harness reads the graph
from its JSON line, because the layout writes into the graph, and only the engine's layout call is timed:
`RrkLayout.Layout` in .NET, and `layout(graph)`, the sync entry, in node and Dart. The .NET harness reads the graph
with a source-generated `JsonSerializerContext`, so the same code runs under JIT and native AOT.

elkjs's `elk.layout(graph)` posts the graph to the worker that node's `ELK` constructor makes, and the answer back,
with a `setTimeout(0)` each way. That adds at least 2 ms to a call in node. The harness calls the worker's dispatcher
itself, which runs the same layout with no timer, so the time is the layout's alone.

`/usr/bin/time` gives the peak RSS. The harnesses are `tools/benchmarks/Program.cs`, `bench.mjs` and `bench.dart`.

## Run it again

```sh
bash tools/benchmarks/run.sh [warm-up passes] [measured passes]
```

It needs the .NET SDK of `global.json`, node 18 or later with npm, and the Dart SDK, and fetches elkjs and the
ILCompiler package of native AOT. It leaves its results in `.artifacts/benchmarks` and writes this file.
