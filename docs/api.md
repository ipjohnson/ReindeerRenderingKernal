# RRK's public API

RRK takes the graph elkjs takes and writes elkjs's layout into it. A graph holds nodes with `id`, `width`, `height`,
`children`, `labels` and `layoutOptions`, and edges with `id`, `sources`, `targets` and `labels`. The layout writes `x`
and `y` on nodes and labels, and a `container` and `sections` on edges. Its numbers are elkjs 0.12.1's on the
recordings in `corpus`, as `ElkEngineTests` holds.

RRK reads the option keys and values this document lists. Any other key throws, and so does any other value of a listed
key. The exception names the key.

## C#

```csharp
var graph = new ElkNode
{
    Id = "root",
    LayoutOptions = { ["elk.direction"] = "DOWN", ["elk.layered.cycleBreaking.strategy"] = "DEPTH_FIRST" },
    Children = { new ElkNode { Id = "a", Width = 80, Height = 40 }, new ElkNode { Id = "b", Width = 80, Height = 40 } },
    Edges = { new ElkEdge { Id = "e", Sources = { "a" }, Targets = { "b" } } },
};
RrkLayout.Layout(graph);
// graph.Children[1].Y, graph.Edges[0].Sections[0].BendPoints, ...
```

| Type | What it is |
|---|---|
| `ElkNode` | A node, the root included: `Id`, `X`, `Y`, `Width`, `Height`, `Children`, `Edges`, `Labels`, `LayoutOptions` |
| `ElkEdge` | An edge: `Id`, `Sources`, `Targets`, `Labels`, `LayoutOptions`, and the layout's `Container` and `Sections` |
| `ElkLabel` | A label: `Id`, `Text`, `X`, `Y`, `Width`, `Height`, `LayoutOptions` |
| `ElkEdgeSection` | A route: `Id`, `StartPoint`, `BendPoints`, `EndPoint`, `IncomingShape`, `OutgoingShape` |
| `ElkPoint` | `X` and `Y` |
| `RrkLayout` | `Layout(graph, buffers, check)` and `Layout(graph, cancellationToken, buffers)` |
| `RrkBuffers` | The arrays and collections a caller that lays out many graphs passes to each layout, one layout at a time |
| `RrkCheck` | A delegate the engine calls every few thousand iterations and between its processors. It stops the layout by throwing |
| `RrkGraphBuilder` | The index-based graph, for a caller that wants no object graph |
| `RrkException` | A graph RRK refuses, with the reason in its message |
| `RrkOptionException` | An option RRK does not support, with its `Key` and `Value` |

`RrkLayout.Layout` writes into the graph it is given and returns it:

- every node's `X` and `Y` relative to its parent, and its `Width` and `Height`, which a container's layout changes;
- the `X` and `Y` of a node's label relative to the node;
- each edge's `Container`, the id of the node whose coordinates its section and labels are in, the lowest common
  ancestor of its ends, as ELK's `JsonImporter` moves the edge;
- each edge's one section, whose id is the edge's id and `_s0`, or no section for an edge that no run routes, as an edge
  inside an `elk.box` node;
- the `X` and `Y` of each edge label relative to the edge's container.

The property names are elkjs's field names in Pascal case. The values of `LayoutOptions` are strings, as elkjs's
`LayoutOptions` type gives them.

### The index-based builder

`RrkGraphBuilder` is the graph `RrkLayout` fills. It is written in the subset of
[transpile/subset.md](transpile/subset.md), so the TypeScript, Dart and Java RRK have it too. A node, an edge and a label
are each an index in the order they were added, and node 0 is the root. It takes each option as a typed value rather
than as a string, and refuses an index or a size it cannot take with `ArgumentException`.

```csharp
var builder = new RrkGraphBuilder();
var root = builder.AddNode(-1, 0, 0);
builder.SetDirection(root, Direction.Down);
var a = builder.AddNode(root, 80, 40);
var b = builder.AddNode(root, 80, 40);
var e = builder.AddEdge(a, b);
builder.Layout(null);
// builder.Y(b), builder.SectionPointCount(e), builder.SectionX(e, 1), ...
```

A setter of the builder is an option of the tables below. Its `Layout` gives a node of `HierarchyHandling.Inherit` its
parent's handling and the root `SeparateChildren`, as ELK does, and a node with children of `Direction.Undefined` its
parent's direction. `RrkGraphBuilder` assumes depth-first cycle breaking and the other values the tables fix, and does
not check them. `Clear` empties the builder for the next graph and keeps its arrays.

### SplashTheMusical

`RrkElkEngine` is SplashTheMusical's `IElkLayoutEngine`, from the package `SplashTheMusical.Layout` 0.3.0-alpha or
later, so STM lays out its `elk` and `elk.box` diagrams with RRK. A host with a container calls
`AddReindeerRenderingKernel`, before or after `AddSplashTheMusical`. A second call adds nothing.

```csharp
services.AddSplashTheMusical();
services.AddReindeerRenderingKernel();
```

A host without a container passes the one instance to `Mermaid`:

```csharp
var mermaid = new Mermaid(elkEngine: RrkElkEngine.Default);
```

`RrkElkEngine.Layout` copies STM's `ElkNode` into RRK's, lays it out with `RrkLayout.Layout` and its
`CancellationToken`, and writes the same numbers into STM's graph: each node's and label's `X`, `Y`, `Width` and
`Height`, and each edge's `Container` and `Sections`. A size or text that STM's graph leaves null is read as 0 or empty.
A refusal of RRK is an `ElkLayoutException` with RRK's message, whose inner exception is the `RrkException` or
`RrkOptionException`. STM's graph is unchanged when the layout throws. The engine holds buffers per thread and serves
calls on several threads at once. It is in `src/ReindeerRenderingKernel/Stm`, which swim.json does not list, so the
npm and pub packages do not depend on STM.

## TypeScript

The entry is `rrk/ElkLayout.ts`, which `swim build` writes beside the module `rrk.ts` of the transpiled engine. It
takes elkjs's graph as JSON gives it and writes the layout into the same objects, as the C# does. The module `index.ts`
of the npm package `reindeer-rendering-kernel` exports both, built into ES modules with `.d.ts` files, so a caller of
the package imports from `'reindeer-rendering-kernel'`.

```ts
import { layout, layoutAsync } from 'reindeer-rendering-kernel';

const graph = {
  id: 'root',
  layoutOptions: { 'elk.direction': 'DOWN', 'elk.layered.cycleBreaking.strategy': 'DEPTH_FIRST' },
  children: [{ id: 'a', width: 80, height: 40 }, { id: 'b', width: 80, height: 40 }],
  edges: [{ id: 'e', sources: ['a'], targets: ['b'] }],
};
layout(graph);
// graph.children[1].y, graph.edges[0].sections[0].bendPoints, ...
await layoutAsync(graph);
```

| Export | What it is |
|---|---|
| `layout(graph, buffers?)` | Lays out the graph on the caller's thread and returns it |
| `layoutAsync(graph, buffers?)` | `layout` after the caller's code has run, as a `Promise`, as elkjs's `layout` gives its result |
| `ElkNode`, `ElkEdge`, `ElkLabel`, `ElkEdgeSection`, `ElkPoint` | elkjs's types, with the fields RRK reads and writes |
| `RrkBuffers` | The engine's arrays and the graph's index, for a caller that passes its own. Without it, the module's own are used |
| `RrkException`, `RrkOptionException` | The refusals of C#, as `Error`s with the same messages. `RrkOptionException` has `key` and `value` |
| `RrkGraphBuilder` | The index-based builder, transpiled from C#, with its methods in camel case |

## Dart

The library `src/rrk/elk_layout.dart`, beside the library `rrk.dart` of the transpiled engine, holds the same entry
over `Map<String, dynamic>`, as `jsonDecode` gives the graph. A map of the graph takes a `double`, so a map literal of a child is typed
`<String, dynamic>{...}`.
The pub package `reindeer_rendering_kernel` holds both, and a caller imports
`package:reindeer_rendering_kernel/reindeer_rendering_kernel.dart`, which exports them.

```dart
import 'dart:convert';

import 'package:reindeer_rendering_kernel/reindeer_rendering_kernel.dart';

final graph = jsonDecode(json) as Map<String, dynamic>;
layout(graph);
// graph['children'][1]['y'], graph['edges'][0]['sections'][0]['bendPoints'], ...
await layoutAsync(graph);
```

`layout(graph, [buffers])`, `layoutAsync(graph, [buffers])`, which gives a `Future`, `RrkBuffers`, `RrkException` and
`RrkOptionException` with `key` and `value` are the TypeScript's, and `RrkGraphBuilder` is transpiled from C#.

### What TypeScript and Dart read as C# does not

- A field the graph leaves out is what C#'s object model starts with: no children, edges, labels or options, a size of
  0, and an empty label text.
- An option value that is a number or a boolean is read as its string. A key whose value is `null` or `undefined` is
  left out, as ELK never sees it.
- An id that is not a string is read as its string. `container`, `incomingShape` and `outgoingShape` are written as the
  graph gives the ids.
- An edge with no section gets `sections` of none, and an edge with no container has its `container` removed.
- A size that is not a number is refused as one that is not finite.
- Neither has the `check` delegate or the cancellation of C#.

`TranspileTests` lays out 60 recordings and graphs that RRK refuses through both entries, and compares every number
and every refusal with C#'s.

## What RRK refuses

`RrkException` names what RRK refuses in a graph:

- two nodes with one id, or one node twice in the tree;
- two edges with one id;
- an edge without exactly one source and one target, an edge that ends on a node the graph lacks, and an edge that ends
  on the root;
- an edge in the `edges` of a node other than the root;
- a node with more than one label;
- a size that is negative or not finite;
- a graph that needs a part of ELK the port does not have.

`RrkOptionException` names the key of every other refusal:

- a key RRK does not read, on a node, an edge, an edge label or a node label;
- a value of a key outside those the tables list;
- a node with children that ELK Layered lays out and that does not set `elk.layered.cycleBreaking.strategy` to
  `DEPTH_FIRST`, because RRK does not have ELK's default, `GREEDY`;
- a node with a label that does not set `elk.nodeLabels.placement` to `[H_CENTER V_TOP, INSIDE]`, the one placement RRK
  lays out;
- `elk.aspectRatio`, `elk.expandNodes` or `elk.contentAlignment` on a node whose algorithm is not `elk.box`.

## Keys

A key matches an option by ELK's full id, such as `org.eclipse.elk.direction`, or by any part of the id after a dot,
such as `elk.direction` or `direction`, as ELK matches it. A key that matches two options RRK reads throws. Enum values
are upper case, as ELK writes them. A boolean is `true` or `false` in any case. A number is a finite number in
JavaScript's notation. A key that a node leaves out keeps ELK's default.

The `Corpus` column counts the option lines of each value in `corpus/**/*.elk.txt`, the options mermaid.js 12.3.0 gave
elkjs, over all 3,063 recorded calls.

### Node options

| Key | Values RRK takes | Corpus | What RRK does |
|---|---|---|---|
| `elk.algorithm` | `layered`, `elk.layered`, `org.eclipse.elk.layered`, `box`, `elk.box`, `org.eclipse.elk.box` | `elk.layered` 3,538, `elk.box` 2, `elk.rectpacking` 2 | ELK Layered, or `elk.box` for the node's children. `elk.rectpacking` throws |
| `elk.direction` | `UNDEFINED`, `RIGHT`, `LEFT`, `DOWN`, `UP` | `DOWN` 2,904, `RIGHT` 562, `LEFT` 39, `UP` 35 | A node with children that leaves it out or sets `UNDEFINED` takes its parent's. A root that does is laid out to the right |
| `elk.hierarchyHandling` | `INHERIT`, `INCLUDE_CHILDREN`, `SEPARATE_CHILDREN` | `INCLUDE_CHILDREN` 4,964, `SEPARATE_CHILDREN` 421 | `INHERIT`, the default, takes the parent's, and the root's is `SEPARATE_CHILDREN` |
| `elk.layered.spacing.baseValue` | a number | `40` 3,062, `24` 1,413, `15` 2 | The spacings the node does not set are taken from it |
| `elk.spacing.nodeNode` | a number | `50` 1,413, `15` 2 | |
| `elk.spacing.edgeEdge` | a number | `20` 1,414 | |
| `elk.layered.spacing.edgeNodeBetweenLayers` | a number | `30` 1,414 | |
| `elk.padding` | `[top=t,left=l,bottom=b,right=r]`, each side once, the brackets optional | `[top=24,left=24,bottom=24,right=24]` 1,412, three others once each | |
| `elk.spacing.portsSurrounding` | `[top=s,left=s,bottom=s,right=s]`, the same on every side | `[top=12,left=12,bottom=12,right=12]` 4,477 | |
| `elk.nodeSize.minimum` | `(width, height)`, the parentheses optional | one value per container, 1,215 lines | Read when `nodeSize.constraints` holds `MINIMUM_SIZE` |
| `elk.nodeSize.constraints` | `[MINIMUM_SIZE, NODE_LABELS]` in any order, or `[]` | `[MINIMUM_SIZE, NODE_LABELS]` 1,215 | |
| `elk.nodeLabels.placement` | `[H_CENTER V_TOP, INSIDE]` in any order | 1,414 | The node's one label sits inside it at its top, centred |
| `elk.layered.layering.layerConstraint` | `NONE`, `FIRST` | `FIRST` 1 | |
| `elk.portAlignment.default` | `DISTRIBUTED`, `CENTER` | `CENTER` 179 | |
| `elk.layered.considerModelOrder.strategy` | `NONE`, `NODES_AND_EDGES` | `NODES_AND_EDGES` 3,063 | |
| `elk.layered.unnecessaryBendpoints` | a boolean | `true` 3,063 | |
| `elk.layered.nodePlacement.bk.fixedAlignment` | `NONE`, `LEFTUP`, `RIGHTUP`, `LEFTDOWN`, `RIGHTDOWN`, `BALANCED` | `BALANCED` 4,477 | |
| `elk.layered.cycleBreaking.strategy` | `DEPTH_FIRST` | `DEPTH_FIRST` 4,477 | A node with children that ELK Layered lays out must set it |
| `elk.layered.layering.strategy` | `NETWORK_SIMPLEX` | `NETWORK_SIMPLEX` 3,063 | ELK's default, the one layering RRK has |
| `elk.layered.nodePlacement.strategy` | `BRANDES_KOEPF` | `BRANDES_KOEPF` 4,477 | ELK's default, the one node placement RRK has |
| `elk.layered.crossingMinimization.forceNodeModelOrder` | `false` | `false` 3,063 | ELK's default |
| `elk.layered.mergeEdges` | `false` | `false` 4,477 | ELK's default |
| `elk.layered.mergeHierarchyEdges` | `true` | `true` 3,063 | ELK's default |
| `elk.layered.edgeRouting.selfLoopDistribution` | `NORTH`, and on the root also `NORTH_SOUTH` and `EQUALLY` | `EQUALLY` 3,063, all on the root | RRK lays out every self loop with ELK's default, `NORTH`. The root has no self loop, so its value changes nothing |
| `elk.layered.layering.coffmanGraham.layerBound` | an integer | `4` 3,063 | Read by a layering RRK does not have, so it changes nothing |
| `elk.layered.nodePlacement.networkSimplex.nodeFlexibility` | `NONE`, `PORT_POSITION`, `NODE_SIZE_WHERE_SPACE_PERMITS`, `NODE_SIZE` | `PORT_POSITION` 1,414 | Read by a node placement RRK does not have, so it changes nothing |
| `elk.layered.wrapping.multiEdge.improveCuts` | a boolean | `true` 3,063 | Read by graph wrapping, which ELK leaves off by default, so it changes nothing |
| `elk.layered.wrapping.multiEdge.improveWrappedEdges` | a boolean | `true` 3,063 | The same |
| `elk.aspectRatio` | a number, on an `elk.box` node | `1.6` 2, `2.0` 1 | The rows' aspect ratio |
| `elk.expandNodes` | a boolean, on an `elk.box` node | `true` 3 | |
| `elk.contentAlignment` | one of `V_TOP`, `V_CENTER`, `V_BOTTOM` and one of `H_LEFT`, `H_CENTER`, `H_RIGHT`, on an `elk.box` node | `H_CENTER V_TOP` 3 | |

The corpus also holds `elk.rectpacking.packing.compaction.iterations`, `elk.rectpacking.packing.compaction.rowHeightReevaluation`,
`elk.rectpacking.trybox`, `elk.rectpacking.whiteSpaceElimination.strategy` and
`elk.rectpacking.widthApproximation.strategy`, twice each, on the two nodes that ask for `elk.rectpacking`. RRK does
not have `elk.rectpacking`, so they throw.

### Edge label options

| Key | Values RRK takes | Corpus |
|---|---|---|
| `elk.edgeLabels.placement` | `CENTER`, `HEAD`, `TAIL` | `CENTER` 10,346, `TAIL` 115, `HEAD` 114 |
| `elk.edgeLabels.inline` | a boolean | `true` 10,346 |

An edge label whose text is empty is left out of the layout, as ELK leaves it out, and keeps its size.

### Edges and node labels

The corpus sets no option on an edge or a node label, and RRK reads none, so any key there throws.
