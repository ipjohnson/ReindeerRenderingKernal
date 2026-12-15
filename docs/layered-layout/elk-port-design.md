# Design of the port of ELK's layered algorithm

On 2026-12-10 the owner decided that STM's layered engine becomes a port of ELK, under the rules of
[elk-port.md](elk-port.md), so that STM lays out a graph diagram exactly as mermaid.js with ELK does. The same day, at
19:54 UTC, the owner directed that the port is a new engine written from ELK's source in the `ReindeerRenderingKernel`
project, not a patch of the current engine's stages, and that it is written in a subset of C# that can later be
transpiled to TypeScript and Dart. This document is the design of that engine. It was written from ELK's Java source at
the pinned version, read outside the repository, and from the recordings. None of ELK's source is committed.

[design.md](design.md) stays the design of the engine STM drew with before the port, its measures and its glue. This
document replaces its Stages section as the plan for the engine's code, and keeps its measures. Row 29 of the rollout
deleted that engine, the folder `Layered`'s stages. Where a section written before row 29 says "the current engine", it
means that engine, as it stood when the section was written.

## Decision summary

- **The engine follows ELK v0.12.1**, the version elkjs 0.12.1 is built from, which the oracle pins.
- **ELK runs 20 to 39 phases and processors per graph for mermaid's options**, in a fixed order that
  [the processor table](#what-elk-runs-for-mermaids-options) lists. With `INCLUDE_CHILDREN` at the root, ELK never
  splits a graph into connected components. Components are packed only inside a `SEPARATE_CHILDREN` container's own run.
- **Today's differences come from ELK's decisions that the engine does not have**: random draws in the crossing
  minimiser, the order of ports in a node's port list, dummy nodes for labels and long edges as layer members, and a few
  placement rules. [Today's differences](#todays-differences-as-elks-source-explains-them) names the class and the rule
  for each open issue.
- **The engine is replaced, not patched.** Patching needs ELK's graph model in every stage, which is the rewrite. The new
  engine keeps ELK's decisions and uses data structures of its own. It covers only the options mermaid sets.
- **It is about 15,000 lines of C#**, from about 20,400 lines of ELK's Java code that run for mermaid's options. The
  estimate of 8,000 to 12,000 lines is too low by a third. [Size](#size-of-the-new-engine) gives the count.
- **It is written in the transpiled subset of C#** in the folder `Rrk`, which InauguralSwim lowers in place as the
  unit `rrk`, with ELK's `java.util.Random`, sort and arithmetic as elkjs runs them, and its arrays reused through a
  scratch object.
- **Exactness is held to the last bit.** The recordings write each number as JavaScript's `String` writes it, so a new
  measure compares every coordinate exactly, and each stage is checked against ELK's own intermediate state from
  elkjs's log.
- **The rollout is 29 pull requests** of up to about 800 changed lines. The foundation comes first. The stages then
  follow in the order of the cases they clear, placement first, and can be built in parallel. The current engine keeps
  drawing until the last row switches STM over.

## The version of ELK

`tools/oracle/package-lock.json` resolves `node_modules/elkjs` to version 0.12.1. The release `0.12.1` of
[kieler/elkjs](https://github.com/kieler/elkjs/releases/tag/0.12.1), published on 2026-10-28, says "Based on ELK
0.12.1". elkjs's `build.gradle` compiles ELK from a checkout beside it, `../elk` by default, through GWT: the sources of
`org.eclipse.elk.core`, `graph`, `graph.json`, `alg.common`, `alg.disco`, `alg.force`, `alg.layered`, `alg.mrtree`,
`alg.rectpacking`, `alg.radial` and `alg.spore`. Its `publish.yml` publishes the `lib` folder committed at the tag. Its
`ci.yml` builds against ELK's `master`, so the release note is the only link from elkjs's tag to ELK's. The tag
`v0.12.1` of [eclipse-elk/elk](https://github.com/eclipse-elk/elk) is commit `3aa3b9fb98d8f9a41285b3061cff5efe79ed2ba4`
of 2026-10-20, "update version numbers for 0.12.1", as elk-port.md records.

The design was read from a shallow clone of that tag outside the repository.

ELK's layered algorithm lives in `plugins/org.eclipse.elk.alg.layered/src/org/eclipse/elk/alg/layered`:

| Package | What it holds | Lines |
|---|---|---:|
| the package root | `ElkLayered`, the driver; `GraphConfigurator`, which picks the phases and processors; `LayeredLayoutProvider`; debug output | 3,301 |
| `graph` | the graph model: `LGraph`, `Layer`, `LNode`, `LPort`, `LEdge`, `LLabel`, `LMargin`, `LPadding`, `LGraphUtil` | 3,839 |
| `graph/transform` | `ElkGraphImporter` and `ElkGraphLayoutTransferrer`, from ELK's graph and back | 2,215 |
| `p1cycles` to `p5edges` | the five phases and all their strategies | 21,259 |
| `intermediate` | the intermediate processors, with `loops` for self loops, `greedyswitch` and `preserveorder` | 23,616 |
| `compound` | `CompoundGraphPreprocessor` and `CompoundGraphPostprocessor`, for edges across a container's border | 1,506 |
| `components` | `ComponentsProcessor` and the graph placers | 2,614 |
| `options` | the options and `Spacings` | 2,509 |

Two other plugins hold code it calls: `org.eclipse.elk.alg.common`, with `networksimplex` (1,656 lines) and `nodespacing`
(6,123 lines), and `org.eclipse.elk.core`, with `RecursiveGraphLayoutEngine` (621 lines), `AlgorithmAssembler` (384
lines) and `BoxLayoutProvider` (810 lines).

## What ELK runs for mermaid's options

### How ELK assembles a run

mermaid gives the root `elk.layered` with `INCLUDE_CHILDREN`, and each container `INCLUDE_CHILDREN` or
`SEPARATE_CHILDREN`, with the fixed options of [design.md's table](design.md#options-in-scope).

`RecursiveGraphLayoutEngine.layoutRecursively` walks the containers. A container with `SEPARATE_CHILDREN`, or with
another algorithm, is laid out first in a run of its own, and is a node of fixed size in its parent's run. The rest of
the tree is one run.

`LayeredLayoutProvider.layout` imports the run with `ElkGraphImporter` and calls one of two drivers of `ElkLayered`:

- **`doCompoundLayout`**, when the run's root has `INCLUDE_CHILDREN`, which is every root mermaid gives. It runs
  `CompoundGraphPreprocessor`, then `hierarchicalLayout`, then `CompoundGraphPostprocessor`. `hierarchicalLayout`
  collects the run's graphs bottom-up, calls `GraphConfigurator.prepareGraphForLayout` on each, and runs each graph's
  processors in turn until it reaches a hierarchy-aware processor. The only one is `LayerSweepCrossingMinimizer`, which
  runs once, on the root, for every graph of the run. This driver never calls `ComponentsProcessor`, so a graph with
  several components is one layered graph.
- **`doLayout`**, when the run's root has `SEPARATE_CHILDREN`, which is a separate container's own run. It calls
  `prepareGraphForLayout`, splits the graph with `ComponentsProcessor.split`, lays out each component, packs them with
  `SimpleRowGraphPlacer`, or `ComponentGroupGraphPlacer` when the graph has external ports, and applies
  `resizeGraph` for `nodeSize.minimum`.

`GraphConfigurator.prepareGraphForLayout` sets each graph's properties and builds its list of processors.
`configureGraphProperties` gives every `LGraph` its own `new Random(randomSeed)`, with the default seed 1, and raises
`spacing.edgeEdge` to at least 2. `AlgorithmAssembler.build` asks each of the five phases for its processors, adds the
phase-independent ones, and orders them by slot: the processors before P1, P1, those before P2, and so on to those after
P5. Within a slot it sorts them by their place in the enum `IntermediateProcessorStrategy`.

Three facts of the configuration change what runs:

- The root has `INCLUDE_CHILDREN`, so `GraphConfigurator.activateGreedySwitchFor` reads
  `crossingMinimization.greedySwitchHierarchical.type`, whose default is `OFF`. No greedy switch runs in the main run. A
  separate container's run reads `greedySwitch.type`, whose default is `TWO_SIDED`, and runs it when the graph has fewer
  than `activationThreshold` nodes, 40 by default.
- `ElkGraphImporter` gives a nested `INCLUDE_CHILDREN` graph its parent's direction. A container's own `elk.direction`
  counts only when the container is `SEPARATE_CHILDREN`.
- The graph properties found on import decide the conditional processors. `CompoundGraphPreprocessor` adds
  `EXTERNAL_PORTS` to a container whose border an edge crosses, and `NON_FREE_PORTS` to its parent, because it fixes the
  container's port sides. It also adds both `END_LABELS` and `CENTER_LABELS` to the graph of each segment a label of
  a crossing edge moves to. `ElkGraphImporter` adds `SELF_LOOPS`, `CENTER_LABELS` and `END_LABELS`, and
  `HYPEREDGES` only when a port has more than one edge, which mermaid's input never has: the ports `mergeHierarchyEdges`
  shares are made after the import, so `HyperedgeDummyMerger` runs in no recorded call.

### The processor table

The table lists every phase and processor that runs for mermaid's options, in ELK's order. "Runs" says when: on every
graph, on a graph with centre labels, end labels or self loops, on a direction other than `RIGHT`, on a graph with an
edge across a container's border ("crossing"), on its parent ("parent of crossing"), on the root only, or in a separate
container's run ("separate"). A flat graph runs the rows marked "every graph" and the rows its labels, self loops and
direction ask for. A nested graph runs them on each graph of the run, with the "crossing" rows where an edge crosses a
border, and `LayerSweepCrossingMinimizer` once for all.

"Lines" is the length of the class's file, and after a plus, of the helpers only it uses. "Engine file" is the file of
`src/SplashTheMusical.Layout/Layered` that covers the step today. The verdict says what the measures show for that file:
"equal already" where the engine gives ELK's result on every measured case or all but a listed few, "patch" where a
known rule closes its listed cases, and "port" where the listed cases need ELK's own structure. Under the owner's
direction every row is written anew in the new engine. The verdict says how far the current file can serve as a check.

| # | Slot | ELK class | Lines | What it does | Runs | Engine file | Verdict |
|---:|---|---|---:|---|---|---|---|
| 1 | import | `core.RecursiveGraphLayoutEngine` | 621 | Lays out each `SEPARATE_CHILDREN` container in a run of its own before its parent's. | every call | `SeparateRuns` | patch |
| 2 | import | `graph.transform.ElkGraphImporter` | 1,282 | Builds the `LGraph`: one port per edge end in edge order, model order, labels, spacing from `spacing.baseValue`, graph properties. | every call | `LayeredGraph` | port |
| 3 | import | `compound.CompoundGraphPreprocessor` | 1,048 | Cuts each edge across a container's border into segments joined by external ports and their dummy nodes. | nested | `Hierarchy`, `SeparateRuns`, `Ports` | port |
| 4 | before P1 | `intermediate.GraphTransformer` (`DIRECTION_PREPROCESSOR`) | 867 | Turns a `DOWN`, `UP` or `LEFT` graph into a left-to-right one. | not `RIGHT` | each stage reads `LayeredGraph.DirectionOf` | port |
| 5 | before P1 | `intermediate.EdgeAndLayerConstraintEdgeReverser` | 352 | Reverses the edges into a `FIRST` node and out of a `LAST` node. | every graph | `Layering` (`FirstLayer`) | equal already |
| 6 | before P1 | `intermediate.SelfLoopPreProcessor` | 125 | Takes self loops out of the graph into a `SelfLoopHolder` per node. | self loops | `SelfLoops` | equal already |
| 7 | P1 | `p1cycles.DepthFirstCycleBreaker` | 163 | Reverses the back edges of a depth-first search from the sources, in node order. | every graph | `CycleBreaking` | equal already |
| 7a | P1 | `p1cycles.GreedyCycleBreaker` | 286 | Marks sinks from the right and sources from the left, draws a node of the largest outflow with `nextInt` when neither is left, and reverses each edge against the marks. | a graph that leaves `cycleBreaking.strategy` at ELK's default, such as the namespace of a class diagram whose class has its id | none | port |
| 8 | before P2 | `intermediate.LabelDummyInserter` | 186 | Puts a dummy node of the label's size in the middle of each edge with a centre label. | centre labels | `Layering`, `Labels` | patch |
| 9 | before P2 | `intermediate.LayerConstraintPreprocessor` | 253 | Hides the `FIRST_SEPARATE` and `LAST_SEPARATE` nodes, which are the external port dummies of `LGraphUtil.createExternalPortDummy`, so layering does not count them. | every graph | `SeparateRuns` | port |
| 10 | P2 | `p2layers.NetworkSimplexLayerer` | 322 + 1,656 | Layers each component with `alg.common.networksimplex.NetworkSimplex` and its balance step. | every graph | `Layering` | port |
| 11 | before P3 | `intermediate.LayerConstraintPostprocessor` | 251 | Moves `FIRST` and `LAST` nodes to the outer layers and puts the hidden dummies back in layers of their own before the first and after the last. | every graph | `Layering`, `SeparateRuns` | patch |
| 12 | before P3 | `intermediate.HierarchicalPortConstraintProcessor` | 386 | Fixes the order of external port dummies on the container's north and south sides. | crossing | `SeparateRuns` | port |
| 13 | before P3 | `intermediate.LongEdgeSplitter` | 249 | Splits each edge longer than one layer with a `LONG_EDGE` dummy per layer, of the edge's thickness. | every graph | `Ordering` (`LayeredGraph.Dummies`) | patch |
| 14 | before P3 | `intermediate.PortSideProcessor` | 110 | Puts free ports on the east side for outgoing and the west side for incoming edges. | every graph | `Ports` | equal already |
| 15 | before P3 | `intermediate.InvertedPortProcessor` | 345 | Adds dummies for an edge that leaves a west port or enters an east port. | parent of crossing | `SeparateRuns`, `Ports` | port |
| 16 | before P3 | `intermediate.PortListSorter` | 268 | Sorts each node's port list by side, and by order where the order is fixed. | every graph | none | port |
| 17 | before P3 | `intermediate.SortByInputModelProcessor` | 188 | Sorts each layer and port list by model order with `ModelOrderNodeComparator` and `ModelOrderPortComparator`. | every graph | `Ordering` | port |
| 18 | P3 | `p3order.LayerSweepCrossingMinimizer` | 681 + 3,742 | Sweeps the layers with `BarycenterHeuristic` and `ForsterConstraintResolver` over 7 randomised tries, keeping the fewest crossings. | every graph, hierarchy-aware | `Ordering`, `Hierarchy`, `SeparateRuns` | port |
| 19 | before P4 | `p3order.LayerSweepCrossingMinimizer` (`TWO_SIDED_GREEDY_SWITCH`) | 160 + 1,115 | Swaps neighbours in a layer while that removes crossings. | separate, under 40 nodes | none | port |
| 20 | before P4 | `intermediate.SelfLoopPortRestorer` | 93 | Puts the self loops' ports back and assigns their sides. | self loops | `SelfLoops` | equal already |
| 21 | before P4 | `intermediate.InLayerConstraintProcessor` | 106 | Moves in-layer `TOP` and `BOTTOM` nodes to the ends of their layer. | every graph | none | port |
| 22 | before P4 | `intermediate.LabelAndNodeSizeProcessor` | 229 + 6,123 | Places ports and node labels and sizes nodes through `alg.common.nodespacing`. | every graph | `Ports`, `Placement` | patch |
| 23 | before P4 | `intermediate.InnermostNodeMarginCalculator` | 68 | Sets each node's margins from its ports and labels. | every graph | `Placement` | patch |
| 24 | before P4 | `intermediate.SelfLoopRouter` | 112 | Routes self loops in slots round their node and widens its margins. | self loops | `SelfLoops` | patch |
| 25 | before P4 | `intermediate.EndLabelPreprocessor` | 487 | Places head and tail labels beside their ports and widens the node's margins. | end labels | `Labels` | patch |
| 26 | before P4 | `intermediate.LabelDummySwitcher` | 756 | Moves a label dummy to the middle layer of its long edge. | centre labels | `Labels` | patch |
| 27 | before P4 | `intermediate.LabelSideSelector` | 463 | Chooses the side of its edge each label goes on. | centre or end labels | `Labels` | patch |
| 28 | before P4 | `intermediate.HyperedgeDummyMerger` | 256 | Merges long-edge dummies of one hyperedge that sit side by side. | hyperedges, which no recorded call has | none | port |
| 29 | before P4 | `intermediate.HierarchicalPortDummySizeProcessor` | 131 | Widens external port dummies to fit the edges they carry. | crossing | `SeparateRuns` | port |
| 30 | P4 | `p4nodes.bk.BKNodePlacer` | 628 + 1,685 | Places nodes across the layers by Brandes and Köpf's four alignments and their balanced combination. | every graph | `Placement` | port |
| 31 | before P5 | `intermediate.LayerSizeAndGraphHeightCalculator` | 115 | Sizes each layer from its nodes and their margins and sets the graph's height. | every graph | `Placement` | patch |
| 32 | before P5 | `intermediate.HierarchicalPortPositionProcessor` | 128 | Fixes the across position of external port dummies. | crossing | `SeparateRuns` | port |
| 33 | P5 | `p5edges.OrthogonalEdgeRouter` | 297 + 2,474 | Places the layers along the direction and routes the edges between them in tracks. | every graph | `Routing`, `Ports` | patch |
| 34 | after P5 | `intermediate.HierarchicalPortOrthogonalEdgeRouter` | 871 | Places external port dummies on the container's border and routes their edges. | crossing | `SeparateRuns` | port |
| 35 | after P5 | `intermediate.LongEdgeJoiner` | 177 | Joins the segments of each long edge into one edge with bend points. | every graph | `Routing` | equal already |
| 36 | after P5 | `intermediate.SelfLoopPostProcessor` | 78 | Puts the self loops back in the graph with their routes. | self loops | `SelfLoops` | equal already |
| 37 | after P5 | `intermediate.LabelDummyRemover` | 175 | Removes label dummies and places each centre label in its dummy's box. | centre labels | `Labels` | patch |
| 38 | after P5 | `intermediate.EndLabelSorter` | 230 | Orders several end labels at one port. | every graph | `Labels` | equal already |
| 39 | after P5 | `intermediate.ReversedEdgeRestorer` | 70 | Turns reversed edges back and reverses their bend points. | every graph | `CycleBreaking`, `Routing` | equal already |
| 40 | after P5 | `intermediate.EndLabelPostprocessor` | 85 | Moves end labels to their final place from the node's position. | end labels | `Labels` | patch |
| 41 | after P5 | `intermediate.HierarchicalNodeResizingProcessor` | 229 | Sets a nested graph's size and padding on its container node. | every graph | `Hierarchy`, `SeparateRuns` | patch |
| 42 | after P5 | `intermediate.GraphTransformer` (`DIRECTION_POSTPROCESSOR`) | 867 | Turns the left-to-right result back to the input's direction. | not `RIGHT` | each stage | port |
| 43 | export | `compound.CompoundGraphPostprocessor` | 259 | Joins the segments of each edge across a border into the original edge. | nested | `SeparateRuns`, `Routing` | port |
| 44 | export | `graph.transform.ElkGraphLayoutTransferrer` | 800 | Writes positions, sizes, sections and label boxes back, relative to each parent. | every call | `LayeredGraph.ToLayout` | equal already |
| 45 | separate | `components.ComponentsProcessor`, `SimpleRowGraphPlacer`, `ComponentGroupGraphPlacer` | 234 + 166 + 402 | Splits a separate run into components and packs them in rows, the smaller area first. | separate | `ConnectedComponents`, `EdgeFreePlacement`, `SeparateRuns` | patch |

Row 45 runs only in a separate container's run. Outside one, `ConnectedComponents` and `EdgeFreePlacement` reproduce
what `doCompoundLayout` gives a graph whose components share layers, or which has no edges: every node is laid out by
the same five phases. In the new engine that comes out of rows 2 to 44, and outside separate runs the two files have no
counterpart.

The verdicts rest on the measures of `mise run stages` and `mise run baseline`, and on the three lists of the
conformance project:

- `mise run baseline`, run for this design on the 2,426 committed recordings, gives the engine all four measures of
  `ElkLayoutComparer` on 2,296 (94.6%). The other 130 differ first by boxes (61), by order (38), by layers (17) and by
  bends (14). elk-port.md's count of 2,746 of 3,059 includes the third-party cases.
- `mise run stages`, which holds the stages before each one at ELK's result, gives the engine's entry of each stage
  these shares, all, flat and nested:

  | Stage | Measure | All | Flat | Nested |
  |---|---|---:|---:|---:|
  | S1 | Same reversed edges | 98.9% (92 of 93) | 100.0% | 97.8% |
  | S2 | Same layers | 99.5% (1,703 of 1,711) | 99.6% | 99.3% |
  | S3 | Same order | 92.1% (781 of 848) | 96.2% | 81.5% |
  | S4 | Same route ends | 91.1% (1,515 of 1,663) | 100.0% | 62.2% |
  | S5 | Boxes and canvas | 99.0% (2,366 of 2,391) | 99.6% | 96.5% |
  | S6 | Same bends | 94.2% (1,601 of 1,700) | 99.8% | 77.4% |
  | S7 | Same self-loop bends | 94.9% (37 of 39) | 100.0% | 75.0% |
  | S8 | Label boxes | 98.0% (819 of 836) | 100.0% | 87.9% |
  | S9 | Cluster boxes | 99.0% (516 of 521) | n/a | 99.0% |
  | S0 | Same component order | 99.5% (381 of 383) | 99.4% | 100.0% |
  | E | All four, every graph | 94.8% (2,296 of 2,422) | 97.2% | 86.1% |

  The whole engine gives all four on 95.2% of the 124 graphs with a separate container, and on neither of the 2 graphs
  with an edge across a separate container's border.
- These shares pass with ELK's tolerances: a box that overlaps ELK's by 80% and a route with ELK's number of bends.
  A verdict of "equal already" is a stage whose measure misses no case of its own on flat graphs. None of the stages
  is known to give ELK's numbers exactly.
- `Fixtures/elk-order.txt` lists 44 cases. Under #418, 36 have an order that changes with `randomSeed` and 6 have one
  that does not, which no rule of the engine gives. Under #425, 2 have their layers differ first. They fall to rows 13
  to 18 of the table.
- `Fixtures/elk-layers-and-bends.txt` lists 17 layer differences, under #436 and #452, which fall to rows 8 to 11, and
  66 bend differences. Of those, 20 under #436 have ELK's layers, order and boxes, and the rest follow an order
  difference (#425), a placement difference (#422, #428) or a nested layering (#452).
- `Fixtures/elk-placement.txt` lists 3 cases where S5 misses with ELK's layers and order given, which fall to rows 3,
  12, 29, 30 and 34.

## What ELK has that the engine lacks

### The graph model

ELK's `LNode` has a type: `NORMAL`, `LONG_EDGE`, `LABEL`, `EXTERNAL_PORT`, `NORTH_SOUTH_PORT`, `BREAKING_POINT` and
`BIG_NODE`, of which mermaid's options make the first four. Each is a member of its layer, and every phase sees the
dummies as nodes. Each node holds an ordered list of `LPort`s, and each port has a side, a position, an anchor, and
ordered lists of incoming and outgoing edges. The order of a node's port list decides ties in the crossing minimiser, in
`BKNodePlacer.getEdge` and in the router. The importer makes one port per edge end, in the order of the edges, and
`PortListSorter` and `SortByInputModelProcessor` sort them. Each node also has margins (`LMargin`), and each graph has
padding (`LPadding`), an offset and a size.

The current engine has nodes, edges and a list of dummies per edge, and no ports. `Ports.cs` computes an edge's end
from the order of the edges at a side. `Layering` gives an edge with a sized centre label a minimum length of 2 instead
of a label node, so the label is not counted by the balance step, and a `LayeredDummy` has an edge, a layer and an
order but no type, size or ports. So the engine cannot follow ELK's tie rules, which read the port list and count the
dummies.

The new engine has the same four node types, ordered port lists and margins, as arrays of its own. It holds no
property map. Each option mermaid sets is a typed field, and each internal property ELK uses on a node, port or edge,
such as `MODEL_ORDER`, `ORIGIN`, `LONG_EDGE_SOURCE` or `EXT_PORT_SIDE`, is an array indexed by the element's id.

### The random source

`GraphConfigurator.configureGraphProperties` gives every `LGraph` its own `java.util.Random`, seeded with
`randomSeed`, 1 by default. The draws for mermaid's options, in order:

1. `LayerSweepCrossingMinimizer.initialize` draws `randomSeed = random.nextLong()` from the root graph's `Random`.
2. Each `GraphInfoHolder`, built for each graph of the run in breadth-first order, draws one `nextBoolean()` from its own
   graph's `Random` in `ISweepPortDistributor.create`. True picks `NodeRelativePortDistributor` and false
   `LayerTotalPortDistributor`. For the root this is its second draw. A child's `Random` is new, with seed 1, so every
   child makes the same choice.
3. `compareDifferentRandomizedLayouts` runs once for each graph swept on its own: the children swept bottom-up in
   reverse breadth-first order, then the root. Each time it calls `random.setSeed(randomSeed)` on the root's `Random`,
   then makes up to `thoroughness` (7) tries, stopping at a try with no crossing.
4. Each try in `minimizeCrossingsWithCounter` draws one `nextBoolean()` from the root's `Random` for the sweep's
   direction. In a graph whose `considerModelOrder.strategy` is not `NONE`, the first try keeps the initial order when
   it has no crossing, and otherwise sweeps forwards from it. `InternalProperties` declares
   `FIRST_TRY_WITH_INITIAL_ORDER` and `SECOND_TRY_WITH_INITIAL_ORDER` with the same key, `firstTryWithInitialOrder`,
   so the two are one flag, and the first try clears it. So from the second try on, and on every try of a graph
   without model order, `BarycenterHeuristic.setFirstLayerOrder` draws one `nextDouble()` per node of the sweep's first
   layer. After its first sweep, a try sweeps in the other direction while that lowers the crossings, and stops at none.
5. `BarycenterHeuristic.calculateBarycenter` adds `nextFloat() * 0.07 - 0.035` to the summed weight of each node with a
   degree above 0, in the order it visits them, in-layer neighbours first. `fillInUnknownBarycenters` draws
   `nextFloat() * maxBary - 1` for a node without a barycenter on the first sweep of a randomised try.
6. `sweepInHierarchicalNode` calls a child's `setFirstLayerOrder`, which draws `nextDouble()` from the child's `Random`,
   whenever the child's first layer is not external port dummies, on every try.

The barycenter heuristic of the root holds the root's `Random`, so step 3 resets its stream too. A child graph's
heuristic holds the child's own `Random`. `LayerSweepTypeDecider` draws nothing, and nothing before P3 draws for
mermaid's options. A spike of 2026-12-10 found that in `flowchart/parser-subgraph-037` the order of `a` and `b`
equals, on 24 of 24 seeds, the first `nextBoolean()` after `setSeed`. Row 10 recorded the seeds and draws elkjs makes on
that case and on `er/mermaider-compat-er-blog-schema`, by wrapping its `$nextInternal` and `$setSeed` in a copy of
`elk-worker.js` outside the repository, and `RrkDrawsTests` holds the new engine to them.

`HyperEdgeCycleDetector` draws `nextInt` when it breaks a cycle of track dependencies, from the graph's `Random`, and
`RoutingSlotAssigner` passes the graph's `Random` to the self-loop slot search.

elkjs runs GWT's emulation of `java.util.Random`, which follows the JDK's documented algorithm with the 48-bit state
held in two doubles of 24 bits each. The new engine's `JavaRandom` does the same. Its `NextLong` gives a `JavaLong` of
two `int` halves, which `SetSeedLong` takes back, so it needs no `long`.

### Numbers and rounding

ELK computes in `double`, and elkjs in JavaScript numbers, which are the same. The new engine uses `double`. The
differences from Java that matter:

- GWT compiles `float` to a JavaScript number. `AbstractBarycenterPortDistributor` keeps port ranks and barycenters in
  `float` arrays, `OrthogonalEdgeRouter.process` accumulates the layers' positions in `float xpos`, and
  `ElkLayered.resizeGraphNoReallyIMeanIt` divides by `2f`. Java rounds these to 32 bits. elkjs does not: the probe
  `Fixtures/elk-probes/float-xpos.txt` lays out a node 10.1 wide before another, to the right, and elkjs puts the
  second at 62.1, where Java's `float xpos` gives 12 + 50.099998474121094. `elk-probe.test.mjs` holds the answer. The
  new engine keeps these values in `double` and never rounds them to 32 bits.
- Java's `Math.round` is `floor(x + 0.5)`. C#'s `Math.Round` rounds half to even. The new engine uses a `JavaMath.Round`.
- Java's `Double.compare` orders -0.0 before 0.0. C#'s `double.CompareTo` does not. Comparators that ELK writes with
  `Double.compare` use `JavaMath.Compare`.
- Java's `int` wraps. Nothing in the classes that run relies on it, apart from `java.util.Random`, which uses `long`.
- `BKAligner` takes the median neighbours with `Math.floor((d + 1.0) / 2.0)` and `Math.ceil`, on doubles, which the new
  engine keeps as written.

### Sorting

elkjs sorts objects with GWT's emulation of `java.util.Arrays.sort`: a merge sort that sorts runs of under 7 elements by
insertion and skips a merge whose halves are in order. `Collections.sort` and `List.sort` copy the list to an array and
call it. For a comparator that is a total order, any stable sort gives the same result. `ModelOrderNodeComparator` and
`ModelOrderPortComparator` are not total orders: they cache the pairs they have decided, so their answer depends on the
order of the comparisons. The new engine's one sort, `StableSort`, is GWT's merge sort, so it asks the same comparisons
in the same order.

### Iteration order

ELK iterates its layers, nodes, ports, edges and labels as `ArrayList`s, in insertion order, and its order-relevant maps
are `LinkedHashMap`s and `LinkedHashSet`s, as in `BKNodePlacer` and `ForsterConstraintResolver`. GWT's `HashMap` and
`HashSet` iterate in another order than the JDK's. In the classes that run, they are used for lookups, or iterated in
loops whose result does not depend on the order: `CompoundGraphPreprocessor.dummyNodeMap`, `CompoundGraphPreprocessor
.crossHierarchyMap`, whose values are sorted before use, `CompoundGraphPostprocessor`'s `dummyEdges` and
`SelfHyperLoop.slEdges`. The new engine iterates lists only and uses dictionaries for lookups only.

The order of the elements in those lists is the decision that matters. The importer adds nodes in the input's order,
edges in the input's order, and a node's ports in the order of its edges. `LongEdgeSplitter` inserts each dummy into its
layer when it splits the edge. The new engine builds each list in that order.

## Today's differences, as ELK's source explains them

Each paragraph names the class and the rule, from ELK's source read beside the recordings. Where a paragraph says a
number was confirmed, it was worked out by hand from the rule and compared with the recording. ELK itself was not run
for this design.

**#436, layers.** The layering of `p2layers.NetworkSimplexLayerer` differs from `Layering.cs` in its input and in its
balance step. `intermediate.LabelDummyInserter` runs before P2, so each centre label is a node that
`alg.common.networksimplex.NetworkSimplex` layers and balances like any other. An empty label makes no dummy, because
`ElkGraphImporter` drops labels without text. The nodes are not in model order: `NetworkSimplexLayerer.connectedComponents`
orders them by a depth-first search that walks each node's ports in port order and each port's incoming, then outgoing
edges, with the largest component first. `NetworkSimplex.balance` visits the nodes in that order and considers every
node with as many incoming as outgoing edges, label dummies included. It scans the feasible layers upwards with a
strict `<`, so the lowest of the least-filled layers wins, and it moves the node when that layer has fewer nodes than
the node's own layer, the node still counted. `NetworkSimplex.minimalSpan` lets an incoming edge that is not a new
minimum lower the outgoing span, because of its `else if`, which narrows the range. The engine counts leaves only,
leaves label dummies where they are, visits in model order and takes the node out of its layer first, so it needs a gap
of two where ELK needs one. Traced by hand, ELK's rule gives the recorded layers of
`flowchart/mermaider-spec-flowchart-complex-decision-flow` and `state/mermaider-spec-state-order-workflow`, two cases
no tie rule of the engine gave together. For graphs of 40 nodes or more, `removeSubtrees` and `reattachSubtrees` also
reorder the node list, and so the balance order.

**#436, bends where layers, order and boxes match.** These are placement within the boxes measure's tolerance. A spike
of 2026-12-10 found that `p4nodes.bk.BKAligner.insideBlockShift` lines two neighbours of a block up on the edge
`BKNodePlacer.getEdge` returns, the first edge in port-list order that joins them, and not on the median edge. Patched
into the current engine with two other placement rules, it moved the engine from 2,754 to 2,780 passing calls. A node
lined up on another edge sits a fraction of a unit across, which is the kind of offset the issue reports, such as
`Still` 1.83 across in `state/docs-stateDiagram-001`. That case was not traced. The rule reads the port list, which the
engine does not have.

**#643.** `intermediate.LabelAndNodeSizeProcessor` sizes every node with node-size constraints through
`alg.common.nodespacing.NodeLabelAndSizeCalculator`. `NodeLabelCellCreator` puts the label of `[H_CENTER V_TOP, INSIDE]`
in the begin row and centre column of a `GridContainerCell`, whose padding is `nodeLabels.padding`, 5 by default, and
whose gap is twice `spacing.labelLabel`, 0. The size options do not contain `ASYMMETRICAL`, so the grid is symmetrical,
and `GridContainerCell.minRowHeights` gives the end row the begin row's height of 50. The node is 5 + 50 + 50 + 5 = 110
high and 5 + 50 + 5 = 60 wide, with the label at (5, 5). `nodeSize.minimum` (50, 0) does not bind, and `elk.padding`
plays no part in a node without children. The namespace around it is 60 + 2 × 12 by 110 + 2 × 12, with ELK's default
padding of 12. All three numbers were confirmed against `class/fuzz-6f220ee96d5de966`. The engine gives graph options
only to a node with children, so the class is 0 by 0.

**#590.** The label is placed in its layer, and the layer is wider in ELK. `compound.CompoundGraphPreprocessor
.createExternalPortProperties` gives each port where an edge crosses a container's border a `PORT_BORDER_OFFSET` of
`spacing.edgeEdge` / 2 = 10, so `PortPlacementCalculator` places it 10 outside the container. `NodeMarginCalculator`
turns that into a margin of 10 on the node's side. `intermediate.LayerSizeAndGraphHeightCalculator` sizes a layer as the
largest of each node's size plus its own margins, here 207 + 10 = 217 from 110 to 327. `LGraphUtil.placeNodesHorizontally`
places each node in the layer by the share of its outgoing ports, outports / (inports + outports), clamped by its own
margins, which gives the label dummy, with one of each, the middle: 110 + (217 - 21) / 2 = 208.
`LabelDummyRemover.placeLabelsForVerticalLayout` puts an inline label at its dummy's place, 208, where mermaid.js draws
it. `Placement.Along` puts the 10 into the gap before the layer, so the engine's layer runs from 120 to 327, and
`Labels.Centred` gives 213. This was confirmed on
`state/e2e-state-diagram-pr-check-should-render-a-state-with-a-note-together-with-another-state`, including ELK's
places of the two notes' nodes at 120 and 194. The two other cases were not traced.

**#418.** The order follows the random source of `p3order.LayerSweepCrossingMinimizer`, as
[The random source](#the-random-source) lists its draws. `GraphConfigurator.configureGraphProperties` seeds each graph's
`Random` with 1. The sweep's tries differ by their first direction, a `nextBoolean()`, by the random first-layer order of
`BarycenterHeuristic.setFirstLayerOrder`, and by the jitter `calculateBarycenter` adds to each barycenter. ELK keeps the
first try with the fewest crossings. When two orders have the same crossings, as `a` and `b` of
`flowchart/parser-subgraph-037` and the eight flowchart theme cases do, the order kept is the first try's, and the
first try's direction is the first `nextBoolean()` after `setSeed`. A spike of 2026-12-10 found that bit gives the
order on 24 of 24 seeds. Where the order changes with the seed through the barycenters, as in
`er/mermaider-compat-er-blog-schema`, the jitter of up to 0.035 decides close barycenters. No rule of the graph gives
seed 1's order, because the order is a function of the draws. `java.util.Random` reproduced exactly, with each draw in
ELK's place, gives it. The 6 cases whose order does not change with the seed need ELK's sweep and tie rules exactly:
`SortByInputModelProcessor` and its comparators for the start, `ForsterConstraintResolver` for the in-layer
constraints, and the port distributor `ISweepPortDistributor.create` chose. They were not traced one by one.

**#452.** `compound.CompoundGraphPreprocessor.introduceHierarchicalEdgeSegment` gives each edge across a container's
border an external port dummy through `LGraphUtil.createExternalPortDummy`. `mergeHierarchyEdges` merges only the edges
of one child port, because the current external port resets for each port. A free container port's side follows its
net flow. In a `DOWN` graph the dummy gets the in-layer constraint `TOP` or `BOTTOM`, which
`GraphTransformer.transposeLayerConstraint` turns into `FIRST_SEPARATE` or `LAST_SEPARATE`. `LayerConstraintPreprocessor`
hides these dummies while P2 runs, so they do not pull the container's layering, and `LayerConstraintPostprocessor` puts
them in layers of their own before the first and after the last. P4 runs on the child before the parent. The child's
`BKNodePlacer` places the dummies freely, `HierarchicalPortPositionProcessor` leaves them, because the ports are neither
`FIXED_POS` nor `FIXED_RATIO`, and `HierarchicalNodeResizingProcessor.graphLayoutToNode` copies their places onto the
container's ports and fixes them. The parent's placement then aligns to those fixed ports. So whether an edge runs
straight onto a container's port is decided inside the container. `usecase/parser-usecase-011` fits this: both edges
cross the border of `Authentication` at y 191 and 203, the heights of `Login`'s ports, and run straight to `Login`. The
engine's `SeparateRuns` does not take these decisions in this order. Which of them makes each case of #452 differ was
not traced.

**#584.** Both groups are placement rules of the label and of the node margins. In `class/docs-classDiagram-022`, the
label dummies of the two edges from `Company` are nodes of the root graph, placed by `p4nodes.bk.BKNodePlacer`.
`Backend`'s label is wider than `Backend`, so `NodeMarginCalculator` gives the dummy margins of 4.746 on each side.
Worked by hand, two of the four alignments line `Company` up with the first dummy and two with the second. The
right-down layout ties for the narrowest at 443.273 and is the reference, and the balanced layout puts
`Company` at (19.801 + 218.101) / 2 + 12 = 130.951, `Backend` at 16.746 and `Frontend` at 247.875, and the label at
323.074, as the recording has. Where the engine's 342.086 comes from was not traced. In the canvas cases,
`intermediate.EndLabelPreprocessor.placeLabels` puts a head label on a north port at the port's x plus the edge's
thickness plus `spacing.edgeLabel`, and `updateNodeMargins` widens the node's margin to cover it. In
`class/mermaider-i88-cardinality`, `many` sits at x 46.5, and `Duck`'s right margin grows by 2.789, so
`LayerSizeAndGraphHeightCalculator` makes the layer 73.406 + 12 = 85.406 wide, as ELK records. The engine places end
labels after placement and does not widen the margins, so its canvas leaves the label out.

**#602.** Three rules of `p4nodes.bk` account for the kinds of miss the issue lists. `BKNodePlacer` builds the four
layouts in the order right-down, right-up, left-down, left-up, takes the narrowest by `BKAlignedLayout.layoutSize`, which
counts margins, and keeps the first on a tie. It shifts the down layouts to the narrowest one's minimum and the up
layouts to its maximum, and places each node at the mean of the two middle values of four. `checkOrderConstraint` then
checks the balanced layout for overlaps, margins included. If it overlaps, ELK takes the narrowest single layout that
does not, or the right-down one. The engine always keeps the balanced layout. `BKCompactor.placeBlock` separates two
classes by `spacing.nodeNode` and blocks of one class by the spacing of their node types, where the engine uses the
typed spacing for both. `SimpleThresholdStrategy`, which edge straightening selects, checks one block's `su` twice in
`pickEdge` and runs its queue and then its stack in reverse in `postProcess`. For the 2 by 2 start node of the shape
themes, the ports' offsets are the same in ELK and the engine, and the margins differ: `NodeMarginCalculator`, with
ports included, gives `n00` margins of 4.4 and 4.398, which enter `insideBlockShift`, `layoutSize` and
`checkOrderConstraint`, and the engine gives it none. The 1 unit was not derived from that. For the nested canvases,
`LayerSizeAndGraphHeightCalculator` reads only the first and last node of each layer and adds `spacing.portsSurrounding`
when that node is an external port dummy, and `HierarchicalNodeResizingProcessor` moves the south and east port dummies
when the minimum size enlarges the graph. The spike's three rules of [#436](#todays-differences-as-elks-source-explains-them)
also apply here: the long-edge dummy's thickness of 1 with its ports at `floor(thickness / 2)` in
`LongEdgeSplitter.splitEdge`, `BKNodePlacer.getEdge` in `insideBlockShift`, and `LGraphUtil.placeNodesHorizontally`.
This paragraph was read from the code. Only the port offsets of `n00` were compared with a recording.

## Patch or port

The owner chose a new engine written from ELK's source. The measures agree with that choice.

The open differences need ELK's decisions in the crossing minimiser, the placement and the label processors. Each of
those decisions reads the port list, the dummy nodes in the layers, or the random source. The current engine has none of
them. A patch of `Ordering.cs` to replay ELK's random draws has to rebuild ELK's port lists and dummies first, and
`Placement.cs` needs the same model for `BKNodePlacer.getEdge` and the margins. Patching stage by stage therefore
rewrites `LayeredGraph` and every stage that reads it, which is the port, done in place on a moving target. A new engine
written beside the old one is tested stage by stage against ELK's own intermediate state, while the old one keeps
drawing.

The cost is the new engine's size, about 15,000 lines, against the 6,659 lines of the current engine. The last row
deleted the current engine's files and their tests.

The public shape stays. `LayeredEngine.Run(LayeredInput, RrkBuffers?, RrkCheck?)` returns a `LayeredLayout`, and
`LayeredInput`, `LayeredNode`, `LayeredGraphOptions`, `LayeredEdge`, `LayeredLabel`, `LayeredLayout` and `LayeredRoute`
keep their fields. The glue of `FlowchartElkEngine.cs` and `ElkLayeredInput.cs` builds the input as before.

### Size of the new engine

The classes that run for mermaid's options are 42,446 lines, of which 20,354 are code: lines that are not blank, not a
comment and not an `import`. The new engine drops the branches for options mermaid never sets, and most of
`nodespacing`, which handles port labels, outside labels and size options mermaid does not use.

| Part | ELK code lines | Kept | New engine |
|---|---:|---|---:|
| Driver, configurator and assembler | 564 | most | 450 |
| Graph model | 1,785 | most, without the property map | 1,500 |
| Import and export | 1,125 | mermaid's input only | 550 |
| Spacings | 197 | all | 200 |
| Compound pre- and postprocessor | 708 | all | 700 |
| Components and placers | 543 | `SimpleRowGraphPlacer`, `ComponentGroupGraphPlacer` | 450 |
| Direction transform | 485 | the four directions | 300 |
| P1 and its processors | 236 | all | 240 |
| P2, network simplex and label dummies | 1,254 | all | 1,150 |
| Before P3: splitter, port sides and sorts, model order | 1,074 | all | 1,050 |
| P3 sweep, heuristic, distributors and counters | 2,499 | without the median and hyperedge counters | 2,100 |
| Greedy switch | 640 | two-sided | 550 |
| Hierarchical ports, inverted ports, hyperedges | 1,018 | without north and south ports | 900 |
| Node sizes and margins | 3,069 | inside labels, minimum size, free and fixed-side ports | 900 |
| P4 Brandes and Köpf | 1,078 | all | 1,050 |
| P5 orthogonal routing | 1,237 | all | 1,150 |
| Self loops | 1,797 | orthogonal, the three distributions | 1,350 |
| Labels | 1,045 | all | 1,000 |
| Subset helpers: `JavaRandom`, `StableSort`, `JavaMath`, scratch | none | new | 400 |
| **Total** | **20,354** | | **about 15,000** |

C# with Allman braces takes about one line in six more than Java's brace style, and ELK's getters, setters and property
lookups take about as many lines as that. So a Java code line becomes about one C# line, and the estimate's range is
13,000 to 17,000 lines. The estimate of 8,000 to 12,000 is reached only by dropping self loops, the greedy switch or the
hierarchical ports, and each of those is in the corpus. The tests of each row add about a third again.

## The C# subset

The engine is the single source of a later TypeScript, Dart and Java engine. What it may use is
[the transpiled subset](../transpile/subset.md): a construct with a lowering to each target that the transpiler emits.
The owner decided on 2026-12-10 that the transpiler holds the subset in place. There is no list of banned constructs of
the engine's own, and no code moves to another project to be transpiled.

The new engine is the folder `src/ReindeerRenderingKernel/Rrk`, in the namespace
`ReindeerRenderingKernel`. InauguralSwim lowers that folder with the folder `Common` beside it as the unit `rrk` of
`src/ReindeerRenderingKernel/swim.json`. The project's build runs `swim check` and fails on a construct of the folder
that the transpiler refuses, and names its file, its line and the rule. The project's folders `Layered`, which since the last row of the
rollout holds only the public shape, and `Glue` are not in the unit, as they use records, lists and dictionaries. The project builds with `CheckForOverflowUnderflow` outside Release,
so an `int` that overflows outside `unchecked` throws in the tests.

The engine keeps these rules of its own, which the subset alone does not hold. Review holds them.

- **One stable sort, `StableSort`** of `Common`, through `RrkScratch.Sort`. It is GWT's merge sort, so
  it asks a comparer the comparisons elkjs asks, in the same order. The engine sorts nothing another way.
- **No iteration over a dictionary**, a set, or their keys and values, once the subset has them. A dictionary is for
  lookups, as [Iteration order](#iteration-order) says.
- **Java's arithmetic through `JavaMath`**, which lists the functions ELK calls: `Max`, `Min`, `MaxInt`, `MinInt`,
  `Abs`, `AbsInt`, `Floor`, `Ceil`, `Round`, `Sqrt`, `Signum`, `Compare` for `Double.compare` and `CompareInt` for
  `Integer.compare`. The engine calls `Math` only through it.
- **Random numbers only from `JavaRandom`**, one per graph as ELK holds them. A Java `long`, such as the seed
  `LayerSweepCrossingMinimizer` draws with `nextLong` and gives back to `setSeed`, is a `JavaLong` of two `int` halves.
- **No string formatting of numbers inside the engine.**

### Memory

The engine reuses its memory through one object, `RrkScratch`, that the caller's `RrkBuffers` holds between calls. The model is held as arrays indexed by element id: the nodes' types, layers, positions, sizes and margins in `int[]` and `double[]`, the ports and edges the
same way, and each list as an `int[]` with a count. An array starts as one of the empty arrays `RrkScratch.NoInts`,
`NoDoubles` and `NoBools`, first grows to 4, and then grows by doubling and never shrinks. An array of several values
per element, such as a node's four margins, grows with the element arrays to their length times that number. A run
resets the counts, not the arrays. A phase that needs working arrays, such as the four layouts of `BKNodePlacer` or the
crossing counter's tree, takes them from the scratch. Node and port objects are not allocated per call. The arrays map to
JavaScript's `Float64Array` and `Int32Array` and Dart's `Float64List` and `Int32List`.

The acceptance is the budget of [design.md's Cost section](design.md#cost): on every graph of `LayoutCases`, no more bytes
than the dagre port and no more time, held by `mise run layered-budget` and `LayeredBudgetTests`, with the rows of
`docs/benchmarks/layered-over-budget.txt` as the only exceptions. Row 28 makes that a target. Every row before it runs
`mise run bench-layered` on its stage and reports its row, as design.md asks.

## elk.box and elk.rectpacking

Four recordings ask for another algorithm. `flowchart/e2e-flowchart-nightly-check-elk-container-algorithms-elk-box-layout-with-edges`
sets `elk.box` on the root, and `flowchart/e2e-flowchart-nightly-check-elk-container-algorithms-elk-subgraph-with-box-algorithm`
on a container. `flowchart/e2e-flowchart-nightly-check-elk-container-algorithms-elk-rectpacking-layout-with-edges` sets
`elk.rectpacking` on the root, and `agentflow/docs-agentflow-012` on a container. All four fail L3 in their ledgers.

`elk.box` is `org.eclipse.elk.core.util.BoxLayoutProvider`, 810 lines. mermaid's default packing mode uses its
`placeBoxes` path, about 200 lines, which sorts the boxes by priority and size and fills rows. ELK returns no edge
sections for it, and mermaid draws straight lines. Row 27 ports it, because it is small and clears two cases.

`elk.rectpacking` is the plugin `org.eclipse.elk.alg.rectpacking`, 4,688 lines in 38 files, with width approximation,
row packing, compaction and white-space elimination, and the options the recordings set: `trybox`, `SCANLINE` width
approximation, 10 compaction iterations and `EQUAL_BETWEEN_STRUCTURES`. It clears two cases for a third of the layered
engine's size. It is not ported, and the two cases stay in their ledgers under the reason they have.

## How exactness is held

The engine is held to ELK's numbers, "Same numbers". The recordings write every number as JavaScript's `String`
writes it, which round-trips, so `double.Parse` gives ELK's double. `ElkLayoutComparer.Exact` compares every node's x,
y, width and height, every route's container and points and every label box with `==`, and names the first that
differs with both values. A call passes when every number is equal.

`ElkLayoutComparer.ScoreExact` scores the engine on the comparer's four measures. Layers and order are read from the
engine's boxes, as from ELK's: along the layout direction a layer is a run of leaves whose extents overlap, and its
order is the leaves' order across. The boxes measure fails on the first node or label box that is not ELK's, and the
bends measure on the first route whose container or points are not ELK's. `ElkBaseline.RunEngine` scores every case
with an ELK recording, third-party cases included, and counts its calls with "Same numbers".

`ElkEngineTests` holds the engine on that score:

- `TheEngineHasElksNumbersOnNinetyPercentOfTheLayeredCalls` fails when fewer than 90% of the layered calls have ELK's
  numbers, the share the owner set on 2026-12-12.
- `EveryCaseWithoutElksNumbersIsListedUnderItsIssue` fails on a case without ELK's numbers that `Fixtures/rrk-exact.txt`
  does not list under an issue line that names the test, and on a listed case that has them.
- `EveryOrderDifferenceIsListed`, `EveryLayerAndRouteDifferenceIsListed` and `EveryPlacementDifferenceIsListed` do
  the same for the cases whose order, layers or routes, and boxes, differ, with `Fixtures/elk-order.txt`,
  `elk-layers-and-bends.txt` and `elk-placement.txt`.

The drawing is held by `ElkDrawingTests` and by the ledgers at L3 and `corpus/l4` at L4.

`ElkLayoutComparer.Score` keeps the measures with tolerances for the dagre port and Mermaider's Sugiyama, which do not
port ELK: each box must overlap ELK's by `MinOverlap`, 0.8, with the canvas within `CanvasTolerance`, 5%, and each edge
must have ELK's number of bends, with points on a straight run within `Epsilon`, 0.01. A box that overlaps ELK's by 80%
can be 10 units off, which is why the engine is not scored so.

**Stage fixtures from ELK's log.** elkjs returns ELK's log when `layout` is called with `{ logging: true }`: the
processors that ran, each layer's order and each port list after `SortByInputModelProcessor`, and the sizes of the
four Brandes and Köpf layouts. `elk.layered.nodePlacement.bk.fixedAlignment` set to `RIGHTDOWN`, `RIGHTUP`, `LEFTDOWN`
or `LEFTUP` returns each of the four layouts alone. Row 2 added `elk-probe.mjs --log` and a task, `mise run elk-logs`,
that writes these facts for every recorded call to `tests/SplashTheMusical.Conformance/Fixtures/elk-logs/<type>.txt`,
as [the oracle's README](../../tools/oracle/README.md#elk-logs) describes. Each stage of the new engine is then scored
on ELK's own state before it, and compared with ELK's own state after it.

Four limits of the log hold for the stages that use it. `LayerSweepCrossingMinimizer` logs nothing. The order after P3
comes from the nodes `BKNodePlacer` logs, which is P3's order after rows 19 to 29 of the processor table, so row 11
compares P3 with it where none of `InLayerConstraintProcessor`, `LabelDummySwitcher`, `HyperedgeDummyMerger` and the
greedy switch ran. `SortByInputModelProcessor` runs only on the root, because mermaid sets `considerModelOrder.strategy`
there alone and elkjs fails on a nested graph that sets it. So a nested graph's order before P4 is one list without
its layers' bounds, and rows 22 to 24 take a nested graph's layers from the recordings. The log names a dummy by its
type and its index in its layer, not by its edge, so a stage matches dummies by place. The log holds nothing from
before `SortByInputModelProcessor`, so row 8 holds ELK's state before `LongEdgeSplitter` with the logged layers: it
takes self loops out, reverses the edges that run back against the logged layers, and runs `LabelDummyInserter` and
`NetworkSimplexLayerer`. The layerer gives the order each layer holds its nodes in before the sort, which the log
shows only through the indices of later layers' dummies, and the layer of each label dummy, which the log leaves open
where an edge spans more than two layers.

The log holds no coordinates either. ELK adds a node's place, its port's and the graph's offset in turn, and with the
balanced layout of `BKNodePlacer` that offset is a value the recording does not give, such as 0.690104166666671 in
`er/docs-entityRelationshipDiagram-023`. So a stage scored on route ends before row 7 holds the ends across the layers
exactly only where some offset gives every recorded end, and lists the other calls in `Fixtures/rrk-exact.txt`.

The log gives the sizes of the four layouts of `BKNodePlacer` and nothing of their places, so row 6 scores each
layout by `BKAlignedLayout.layoutSize`. Its dummies come from the recording: the log names them by place, so a layer's
dummies take the log's places in the order their edges' routes cross the layer. Two processors that run before
`BKNodePlacer` and are not ported by then, `SelfLoopRouter` and `EndLabelPreprocessor`, widen the margins of a node
with a self loop or an end label, so row 6 widens them to the recorded bends and label boxes. With those margins every
layout of the calls with such a node is exact.

Row 7 holds the state of row 6, runs `BKNodePlacer` and `LayerSizeAndGraphHeightCalculator`, and turns the graph back to
its direction. A node's place along the layers is `OrthogonalEdgeRouter`'s, so `RrkPlacementTests` compares every box,
every route end and the graph's size across the layers with `==`, each with the sums of `ElkGraphLayoutTransferrer`.
With the balanced layout's places the offset across the layers is ELK's, so the calls that `RrkSizeTests` holds only to
their rounding are exact there. A margin held for a self loop can still miss ELK's in its last place.

**Tightening.** Each row of the rollout scores its stage exactly, with `==`, on the cases its target names. A case its
stage cannot yet match is listed in `Fixtures/rrk-exact.txt` under its issue, and the test fails when a listed case
becomes exact, as the other lists do. Later pull requests clear the listed calls under their issues.

## Rollout

Each row is one pull request of up to about 800 changed lines, tests included. Rows 1 to 4 build the model, the
fixtures and the driver that every stage uses. From row 5, each stage is built and scored with the stages before it held
at ELK's state from the logs and the recordings, as `ElkEngineEntries` did for the current engine, so rows whose
"Depends on" is met can run in parallel. The stage rows are ordered by the cases they clear: of the current engine's 130
differences on the committed recordings, 61 are first by boxes, 38 by order, 17 by layers and 14 by bends, and
elk-port.md's 313 over the third-party cases too rank in the same order. So placement comes first, then ordering,
layering and routing. Nested graphs, separate runs, `elk.box` and the budget follow, and the last row switches STM over.

"Flat calls" are the recorded calls without a container, and "nested calls" the others. A share is of the calls a
measure applies to, over all seven types, as `mise run baseline` counts them. Each row names the ELK classes it follows
and updates the provenance table of elk-port.md.

| Step | Pull request | Target | Depends on |
|---:|---|---|---|
| 1 | The subset and its helpers: the folder `Rrk` as the unit `rrk` of the transpiler, `JavaRandom`'s `nextLong` and `setSeed` of a long with their state in two halves, `StableSort` as GWT's merge sort, `JavaMath` and `RrkScratch` | `TranspileTests` lowers the unit `rrk` without a problem, refuses one sample per rule, and refuses a file of the unit with a `long` with its file, line and rule. A probe of the transpiled `StableSort`, `JavaMath` and `JavaRandom` gives .NET's results in TypeScript, Dart and Java, and the Java run holds `JavaRandom`'s draws, `nextLong` and `setSeed` of a long to the JDK's `java.util.Random`. In .NET, `nextLong`, `nextBoolean`, `nextInt(n)`, `nextDouble` and `nextFloat` equal the algorithm of `java.util.Random`'s documentation for seeds 1 to 9 and 1,000 draws each. `StableSort` asks the same comparisons as GWT's `mergeSort` on the lists of `Fixtures/StableSort/comparisons.txt`, which `mise run stable-sort-fixture` writes from the pinned elkjs | none |
| 2 | ELK's log as fixtures: `elk-probe.mjs --log` and `--option` for the four fixed alignments, `mise run elk-logs`, the reader of `Fixtures/elk-logs`, and the probe of whether elkjs rounds `float` | `Fixtures/elk-logs` holds the processors, the orders after `SortByInputModelProcessor` and P3, and the four alignments' sizes for 100% of the recorded calls. A test reads every file. The `float` question is recorded in this design | none |
| 3 | The graph model, `Spacings`, and the import and export of `ElkGraphImporter` and `ElkGraphLayoutTransferrer` for mermaid's input | With every node and route set from the recording, the export equals the recorded `LayeredLayout` in "Same numbers" on 100% of the calls. Port lists and model orders equal the logs' on 100% of the flat calls | 1 |
| 4 | `GraphConfigurator`, `AlgorithmAssembler`, the `ElkLayered` drivers and `GraphTransformer` | The list of processors built for each graph equals the log's on 100% of the calls. `GraphTransformer` there and back gives every recorded layout unchanged | 2, 3 |
| 5 | Node sizes, ports and margins: `LabelAndNodeSizeProcessor` with the subset of `nodespacing` mermaid needs, `InnermostNodeMarginCalculator`, `LayerSizeAndGraphHeightCalculator` and `LGraphUtil.placeNodesHorizontally` | Port positions, node sizes and margins exact on 100% of the flat calls, scored on the route ends with ELK's layers and order. The four class cases of #643 sized 60 by 110 | 4 |
| 6 | Brandes and Köpf's alignments: `NeighborhoodInformation`, `BKAligner` with `insideBlockShift` on `BKNodePlacer.getEdge`, `BKAlignedLayout`, `BKCompactor` and `ThresholdStrategy` | Each of the four alignments exact against ELK's fixed-alignment layout from the logs on 99% of the flat calls | 5 |
| 7 | `BKNodePlacer`: the balanced combination, the order check and edge straightening | S5 "Same numbers" with ELK's layers and order on 99% of the flat calls. The 7 flat cases of #602, the flat cases of #584 and the flat case of `elk-placement.txt` exact. The three cases `elk-placement.txt` lists are nested, so it adds none | 6 |
| 8 | Before P3: `LongEdgeSplitter`, `LongEdgeJoiner`, `PortSideProcessor`, `PortListSorter`, `SortByInputModelProcessor`, `ModelOrderNodeComparator`, `ModelOrderPortComparator` and `InLayerConstraintProcessor` | Each layer's order and each node's port order after `SortByInputModelProcessor` equal the logs' on 100% of the flat calls | 4 |
| 9 | The crossing counters and port distributors: `AllCrossingsCounter`, `CrossingsCounter`, `BinaryIndexedTree`, `AbstractBarycenterPortDistributor`, `NodeRelativePortDistributor` and `LayerTotalPortDistributor` | A CsCheck property: the counters equal a count by brute force on random layered graphs with ports. The distributors' port ranks equal a hand-computed fixture on the probes of `order-tie.txt` and `ports.txt` | 8 |
| 10 | `BarycenterHeuristic` and `ForsterConstraintResolver`, with the random draws of this design | The draws on `flowchart/parser-subgraph-037` and `er/mermaider-compat-er-blog-schema` come in the order this design lists, checked by a test that records them | 9 |
| 11 | `LayerSweepCrossingMinimizer`, `GraphInfoHolder`, `LayerSweepTypeDecider` and `SweepCopy` on flat graphs | "Same order" with ELK's layers on 100% of the flat calls, at seeds 1 to 9 for the 36 cases of #418, checked with `elk-probe --option randomSeed=N`. The flat entries of `elk-order.txt` go | 10 |
| 12 | `alg.common.networksimplex.NetworkSimplex` and `NetworkSimplexLayerer`, with `LabelDummyInserter` and `LongEdgeSplitter.splitEdge`, because the layering counts the label dummies | "Same layers" with ELK's reversed edges on 100% of the flat calls, label dummies included. The flat layer lines of `elk-layers-and-bends.txt` under #436 and #452 get ELK's layers from the new engine. The lines hold the current engine, so they go with row 29 | 4 |
| 13 | P1 and the processors round P2: `DepthFirstCycleBreaker`, `EdgeAndLayerConstraintEdgeReverser`, `ReversedEdgeRestorer`, `LayerConstraintPreprocessor` and `LayerConstraintPostprocessor`, and P1 and P2 run by the driver on a flat run | S1 "Same reversed edges" on 100% of the calls with a reversed edge whose runs are flat. Label dummies and their layers equal the logs' on 100% of the flat calls. A run with a nested graph keeps P1 and P2 as gaps until row 21 cuts its edges across a border into segments (#757) | 12 |
| 14 | Orthogonal routing, part 1: `HyperEdgeSegment`, `HyperEdgeSegmentDependency`, `HyperEdgeCycleDetector`, `HyperEdgeSegmentSplitter` and `OrthogonalRoutingGenerator` | Each edge's track, scored by the x of its vertical segments with ELK's boxes, exact on 99% of the flat calls | 5 |
| 15 | Orthogonal routing, part 2: `OrthogonalEdgeRouter` and its direction strategies | S6 "Same numbers" on every route with ELK's boxes on 99% of the flat calls. The 20 bend lines of #436 go | 14 |
| 16 | Centre labels: `LabelDummySwitcher`, `LabelSideSelector` and `LabelDummyRemover` | S8 centre label boxes exact with ELK's routes on 100% of the flat calls, but those where no offset of the graph gives a label dummy one place for its route and its label, as `BKNodePlacer`'s offset is not logged, which `rrk-exact.txt` lists under #720. The three cases of #590 are nested calls, and move to row 23 | 13, 15 |
| 17 | End labels: `EndLabelPreprocessor`, `EndLabelPostprocessor` and `EndLabelSorter` | End label boxes and the canvas exact on 100% of the flat calls with end labels. The two canvas cases of #584 exact | 5, 15 |
| 18 | The flat engine assembled, from ELK's input with no stage held | "Same numbers" on 99% of the flat calls without self loops, the rest in `rrk-exact.txt` | 7, 11, 13, 16, 17 |
| 19 | Self loops, part 1: `SelfLoopPreProcessor`, `SelfLoopHolder`, `SelfHyperLoop`, `SelfLoopPort`, `SelfLoopEdge`, `PortSideAssigner`, `PortRestorer` and `SelfLoopPortRestorer` | The sides and port order of every self loop equal ELK's on the 38 calls with a self loop | 18 |
| 20 | Self loops, part 2: `RoutingDirector`, `RoutingSlotAssigner`, `OrthogonalSelfLoopRouter`, `LabelPlacer`, `SelfLoopRouter` and `SelfLoopPostProcessor` | "Same numbers" on the 38 calls with a self loop | 19 |
| 21 | Nested runs: `CompoundGraphPreprocessor`, `CompoundGraphPostprocessor`, `HierarchicalNodeResizingProcessor`, `ElkGraphImporter.calculateMinimumGraphSize`, which gives a container its minimum size with row 5's `NodeLabelAndSizeCalculator`, and the bottom-up loop of `ElkLayered.hierarchicalLayout` | "Same layers" on 100% of the nested calls without a separate container. S1 "Same reversed edges" on 100% of the calls with a reversed edge and a run with a nested graph (#757). Container sizes exact with ELK's child boxes | 18 |
| 22 | Hierarchical ports, part 1: `HierarchicalPortConstraintProcessor`, `HierarchicalPortDummySizeProcessor`, `HierarchicalPortPositionProcessor`, `InvertedPortProcessor` and `HyperedgeDummyMerger` | External port dummies' sides, order and sizes equal the logs' on 100% of the calls with an edge across a border | 21 |
| 23 | Hierarchical ports, part 2: `HierarchicalPortOrthogonalEdgeRouter` | "Same numbers" on 95% of the nested calls without a separate container, with ELK's order. The three cases of #590, nested calls with an edge into a note's container, have centre label boxes exact | 22 |
| 24 | Crossing minimisation across the hierarchy: sweeping into child graphs, `setPortOrderOnParentGraph`, and each child's `Random` | "Same order" on 100% of the nested calls. `elk-order.txt` is empty | 11, 22 |
| 25 | Separate runs: the walk of `RecursiveGraphLayoutEngine`, `ComponentsProcessor`, `SimpleRowGraphPlacer`, `ComponentGroupGraphPlacer` and `ElkLayered.resizeGraph` | "Same numbers" on 90% of the 124 calls with a separate container, with the greedy switch's cases listed | 18, 21 |
| 26 | The two-sided greedy switch of a separate run: `GreedySwitchHeuristic`, `SwitchDecider`, `CrossingMatrixFiller` and `BetweenLayerEdgeTwoNodeCrossingsCounter` | "Same numbers" on 99% of the 124 calls with a separate container | 25 |
| 27 | `elk.box`: the `placeBoxes` path of `BoxLayoutProvider` | The two `elk.box` flowcharts pass L3 and leave their ledger | 18 |
| 28 | The budget: the new engine's arrays in `RrkScratch`, its stages in `LayeredStages` and its rows in `mise run bench-layered` | `mise run layered-budget` passes with the new engine in place of the current one: no row over the dagre port's bytes or time but those `layered-over-budget.txt` lists with a cause | 20, 24, 26 |
| 29 | The switch: `LayeredEngine.Run` runs the new engine, the current engine's files and their tests are deleted, `ElkLayoutComparer` gains "Same numbers", and the ledgers and lists are rewritten | "Same numbers" on 90% of the 3,059 layered calls, with each other call listed in `rrk-exact.txt` under its issue. `elk-order.txt`, `elk-layers-and-bends.txt`, `elk-placement.txt` and the ledgers are rewritten from the new engine, and each case they still list keeps its issue | 23, 27, 28 |

Row 11 met its target on the flat calls. It also ported the hiding half of `SelfLoopPreProcessor`, because P3 counts a
self loop's ports otherwise, and leaves the restoring half to row 19. 14 of the 36 cases of #418 are nested, so their
order at seeds 1 to 9 waits for rows 21 and 24. `RrkOrderTests` compares P3's order with the order `BKNodePlacer` logs,
and counts a label dummy and a long-edge dummy as one on a call where `LabelDummySwitcher` runs, because it swaps the
two.

Row 18 met its target with every flat call without a self loop exact, 2,352 calls. The stages of rows 5 to 17 needed
no change once run together. The one gap was `HierarchicalNodeResizingProcessor`, which a flat run of mermaid's
`INCLUDE_CHILDREN` root runs after P5 to move its nodes out of their layers, so that the export writes them. Row 18
ports it for a graph without a parent node and leaves `graphLayoutToNode`, a nested graph's minimum size and its
external ports to row 21. The calls `rrk-exact.txt` lists under #720 without a self loop are exact when the engine
runs whole, because the offset of `BKNodePlacer`'s balanced layout is then the engine's own. They stay listed for the
tests that hold stages at ELK's logged state.

Row 19 met its target on the flat calls: on all 49 flat calls with a self loop, each end of each self loop is on ELK's
side of its node at ELK's place along it. Of the 39 upstream and hand-written calls with a self loop, 31 are flat and 8
nested, and of the 21 third-party ones, 18 are flat and 3 nested. The nested calls wait for rows 21 and 24, as the driver
does not yet layer a nested run. Mermaid sets
`edgeRouting.selfLoopDistribution` to `EQUALLY` on the root only. It is an option of nodes, and ELK reads it from the
node, so every node of mermaid's graphs has the default, `NORTH`, and `STACKED` ordering. The recordings agree: the four
loops of `state/mermaider-compat-state-multiple-self-loops` are stacked on one side. Row 19 ports all three
distributions and all three orderings, and the unit tests hold the ones mermaid does not reach.

Row 20 met its target on the flat calls: every one of the 49 flat calls with a self loop, third-party cases included,
has ELK's numbers when the engine lays it out whole, with the routes of their 84 self loops and the boxes of their 98
labels among the 60 calls with a self loop. Of the 11 nested calls, 8 upstream and 3 third-party, 5 are exact too
once row 21 lays out nested runs, and 4 more once row 25 packs separate runs. The other 2 are listed in `rrk-exact.txt`
under #725 until P3 sweeps into nested graphs in row 24. The row needed no change to the stages before it. `SelfLoopRouter` draws from the
graph's random source only where `RoutingSlotAssigner` breaks a cycle of loops with tied crossings or overlapping
labels, which no recorded call has. Mermaid sets no label manager and no `edgeRouting`, so `manageLabels` and the
polyline and spline routers are not ported. The held stage tests still widen a self loop's node's margins from the
recording, as they hold ELK's state before P5 with the loops' ports off their nodes, and keep their calls under #724.

Row 21 met its targets on the 490 recorded nested calls without a separate run. Every node of every graph is in ELK's
layer: the root's held to the logs after `SortByInputModelProcessor`, and a nested graph's, which ELK does not log, to
the layers its children and centre labels take in the recording after `LabelDummySwitcher`. S1 holds on every call with
a reversed edge, so #757 closes with it. 698 of the 701 containers whose children have ELK's boxes have ELK's size. The
other 3 keep the order the processors before P3 leave their external port dummies, because P3 does not sweep into a
nested graph until row 24, and `rrk-exact.txt` lists their 2 calls under #725. The driver now runs every built
processor on a nested run and skips only P3 there. A run that a test stops skips the compound graph postprocessor, as
ELK's layout test does, so the test sees the segments. ELK transposes a node's `nodeSize.minimum` with its graph's
direction and not a graph's, so in a graph laid out `DOWN` or `UP` the resizer bounds the internal x, the input's
height, by the minimum width, and the port keeps that. The row also fixed `TransitiveOrdering`, which read its rows
before a lookup could grow them and failed on a sort of more than 16 ports.

Row 22 met its target for sides and order: on the 303 recorded calls with an edge across a border and no separate
run, every external port dummy of the 582 graphs that have one is on ELK's side at ELK's place in the order
`BKNodePlacer` logs. Mermaid sets no port constraints, so each nested graph's are `FREE` and each crossed container's
`FIXED_SIDE`. `HierarchicalPortConstraintProcessor` and `HierarchicalPortPositionProcessor` then change nothing, and
`GraphTransformer` turns every dummy to the west or east side, where `HierarchicalPortDummySizeProcessor` changes
nothing either. The unit tests hold the paths mermaid does not reach, `HyperedgeDummyMerger`'s among them.
`InvertedPortProcessor` adds dummies in nested graphs that hold a crossed container, and never in the root. Each such
graph holds ELK's nodes when `BKNodePlacer` reads them, and the root's layers and port lists after
`SortByInputModelProcessor` are ELK's on every nested call. The log gives no dummy's size, so sizes are held through
the four sizes of `BKNodePlacer`'s layouts, which a dummy's size counts in. They are ELK's on the 447 graphs whose every
node is in ELK's place, but in 23 calls that `rrk-exact.txt` lists under #725. P3 does not sweep into nested graphs,
so a node's free ports keep the order of the import. Swapping the two ports of `c1` in `flowchart/docs-flowchart-099`
gives ELK's four sizes. The cause is outside the dummies, which are 0 by 0 in both engines. `ElkLayered.Observe` lets a test see each graph after each
processor.

Row 23 met its target: of the 490 recorded nested calls without a separate run, 351 have ELK's nodes in ELK's order in
every graph when `BKNodePlacer` reads them, and 344 of those have ELK's numbers, 98.0%. The three state cases of #590
are among them, with every centre label box exact. The other 139 calls wait for P3 to sweep into nested graphs (#725),
and are not scored. ELK logs no port list of a nested graph, so `RrkHierarchicalRouteTests` holds each node's free
ports at the order of the recording after P3, from where their edges end. A container's ports are left out, because
their recorded places come from its nested graph's dummies and not from its port list. The held order is the engine's
own on all 322 calls the engine lays out exactly without it. The 7 listed calls under #725 have two long-edge or label
dummies of one type swapped in a layer, which the log, naming a dummy by its type and index, does not show.
`HierarchicalPortOrthogonalEdgeRouter` changes no number of a recorded call. Mermaid's nested graphs have free port
constraints, so no north or south dummy is replaced. The west and east dummies it moves to the border are moved there
again by `graphLayoutToNode`, and their first and last bend points already have their port's y. The unit tests and the
probe hold the north and south routing and the fixed positions and ratios mermaid does not reach.

Row 24 met its target: every layer of every graph of the 656 recorded nested calls is in the order `BKNodePlacer`
logs, 1,637 graphs of the runs that include their children, and every component of every separate run keeps ELK's
order. The 14 nested cases of #418 follow ELK at `randomSeed` 2 to 9 too, 112 calls that `mise run elk-seeds` now
writes beside the flat ones, among them `flowchart/parser-subgraph-037`, whose `a` and `b` change places with the
seed. Every case of `elk-order.txt` has ELK's order with the new engine. The list holds the current engine, which
still draws, so it is rewritten by row 29, as row 12 left its layer lines. The driver now runs P3 on every run. A
nested graph that `LayerSweepTypeDecider` does not sweep on its own is swept from its parent's sweep each time the
sweep reaches its node: the external port dummies of its first layer take the order of the node's ports on the side
the sweep enters by, or else its first layer is ordered at random from its own source, and after its sweep the node's
ports on the side the sweep leaves by take the order of the dummies of its last layer. A graph swept on its own that
has external ports gives its parent node the port order of its best try and fixes it. With that, the 39 calls
`rrk-exact.txt` listed under #725 are exact: 2 by their container sizes, 23 by the four sizes of `BKNodePlacer`'s
layouts, 2 with a self loop, 5 with a separate container and the 7 of row 23 with two dummies of one type swapped. All
490 nested calls without a separate run have ELK's numbers, row 23's target of 95% raised to all of them, and
`RrkHierarchicalRouteTests` no longer holds a node's free ports at the recording's order: P3 gives ELK's, and the held
order put two ports 2 apart in the wrong order in `state/gh-deepankar-aicloud-aisdlc-v1-1` and
`state/gh-dhuynh95-duck-talk-1`. The self loop sides now hold on the 11 nested calls with
a self loop as on the flat ones. ELK keeps the graphs whose order changed in a `HashSet`, whose order does not matter,
as each graph copies only its own order, so the engine keeps a flag per holder.

Row 25 met its target: 120 of the 124 calls with an edge and a separate container have ELK's numbers, 96.8%, and 140
of the 145 with the third-party cases. `RrkGraph.LayoutRuns` has walked the runs in `RecursiveGraphLayoutEngine`'s
order since row 3. The row adds `ComponentsProcessor.combine` with `SimpleRowGraphPlacer` and `ComponentGroupGraphPlacer`,
`ElkLayered.resizeGraph`, and `ElkGraphImporter.calculateMinimumGraphSize` for a separate run's root, which ELK computes
on the input node and which gives a container with a wide label its width. ELK drops a component's minimum size, so
the component's resizer stores the default of 20, which `combine` copies to the run's graph. The input node keeps the
minimum `calculateMinimumGraphSize` raised, as the two share ELK's `KVector`, and `ElkGraphLayoutTransferrer` resizes
the node to it. Every component of every separate run has ELK's order before `BKNodePlacer` without the greedy switch,
so no call waits for row 26. The other 5 calls miss in the root's nested run, where P3 does not sweep into a nested
graph yet (#725), while each of their separate containers is exact. `rrk-exact.txt` lists them for
`RrkSeparateTests`. With row 20's `SelfLoopRouter`, the 4 calls with a self loop in or round a separate run are exact.
Mermaid gives no ports, so ELK's flat import never gives a separate run external ports, and `ComponentGroupGraphPlacer`
runs in no recorded call. Unit tests and the probe `Components` hold it.

Row 26 met its target: all 124 calls with an edge and a separate container have ELK's numbers, and all 145 with the
third-party cases. Row 24 had cleared the 5 calls `rrk-exact.txt` listed under #725, which missed in the root's run,
where no greedy switch runs. The switch is a second `LayerSweepCrossingMinimizer`, of the type
`TWO_SIDED_GREEDY_SWITCH`, which the driver runs on each component of a separate run after P3 when
`activateGreedySwitchFor` adds it. It sweeps with `GreedySwitchHeuristic`, `SwitchDecider`, `CrossingMatrixFiller`,
`BetweenLayerEdgeTwoNodeCrossingsCounter` and `GreedyPortDistributor`, and as a deterministic heuristic that never adds
crossings it makes one run, as `minimizeCrossingsNoCounter`. It draws a `nextLong` and a `nextBoolean` from the
component's random source, which the component shares with its graph, so `SelfLoopRouter` and `OrthogonalEdgeRouter`
now draw after them, and every call stays exact. On every recorded call the switch keeps P3's order, which
`RrkSeparateTests` now compares with ELK's log after the switch, so `RrkGreedySwitchTests` holds the switches it makes on
small graphs at both first directions. `GreedyPortDistributor` finds no free node there, because P3 fixes the port
order of every node it orders. Mermaid's graphs run no `NorthSouthPortPreprocessor`, so every layout unit is null and
`NorthSouthEdgeNeighbouringNodeCrossingsCounter`, which counts nothing without its dummies, is not ported. A separate
run is imported flat and has no nested graph, so the crossings a switch causes across a hierarchy are not ported, and a
graph that would need them is refused.

Row 27 met its target: both `elk.box` calls are exact, and both cases pass L3. `RrkCall` lays out a box run with
`BoxLayoutProvider` in place of copying it from the recording, so the import and driver tests run it too. Until row 29,
STM draws a graph with a box node through `RrkBoxRuns`, which runs the box runs on the new engine and the layered parts
round them on the current one. It makes an `RrkScratch` per call, which row 28 moves into the pooled scratch.

Row 28 met its target for bytes: with the new engine in place of the current one, every row of `mise run
layered-budget` allocates fewer bytes than the dagre port under JIT and native AOT, and the two `flowchart-medium`
bytes rows of `layered-over-budget.txt` are gone. `RrkLayered.Run` lays out an input whole on the `RrkBuffers` of a
`DagreScratch`'s engine slot. A slot that holds the other engine's buffers gives null, and that engine lays out with
new buffers, so `RrkBoxRuns`, which runs both engines on one scratch, keeps an `RrkScratch` per call until row 29. With a reused scratch a layout allocates
only its output, the boxed enumerators of the input and a few delegates and `JavaLong`s: 688 B on `nodes-2` against
the dagre port's 2,728 B, and 363,512 B on `graph-1000` against 3,488,880 B under AOT. P3 keeps each graph's
`GraphInfoHolder`, with its counter, decider, distributor, resolver and heuristic, at its index from one call to the
next, and resets it as ELK's constructor makes one, with the same draw. A new scratch makes no array until a run asks:
every array field starts as an empty array of `RrkScratch` and first grows to 4, so `nodes-2` takes 34,280 B under AOT against
37,576 B. `TransitiveOrdering` holds its rows as bits, 32 to an `int`, so the model order sort of a layer of 100 nodes
no longer takes the cube of its count in flags. `LayeredStages` measures the import, the five phases, the slots of
intermediate processors round them, the export and the output inside whole layouts, from `ElkLayered.Observe`. No
layout number changed: `RrkRunTests` holds every recorded call to the driver's numbers with new buffers and with one
scratch that every call before it used.

For time the target holds through the list. 28 rows of `layered-over-budget.txt` hold the engine to a ratio over 1,
each with its cause under #727. The edge-free graphs of 2 to 10 nodes take 1.02 to 1.77 of the dagre port's time,
because ELK's driver runs every processor of each graph's list whatever the graph's size. `graph-100` with a reused
scratch takes 1.61 under AOT and 1.84 under JIT, and `flowchart-large` with one about 1.1, because P3's seven
randomized tries with their crossing counts take most of the layout. `nodes-100` takes about 1.27 with a reused
scratch, from the model order sort of its one layer. Every other row, `graph-1000` and the three recorded flowcharts
without a reused scratch among them, is within the dagre port's time. The ratios are those of two runs on a shared
macOS machine, the larger of the two for each row, and CI's `benchmarks` job judges them on its own runner.

The P3 step of #727 made P3 faster without changing a number. P3 reads a list through a span of `RrkLists.Items` in place of `RrkLists.Get`, finds a side view with one read of each port's side, and reads a port's incoming edges and then its outgoing ones, as `LPort.getConnectedEdges` orders them. `AbstractBarycenterPortDistributor` does not compute the fixed layer's ranks again after `BarycenterHeuristic` computed them for the same layer and port type, walks a node's ports once for its side and the north and south sides, and does not sort a node of fewer than two ports. `ForsterConstraintResolver` leaves a layer without a successor constraint as it is, which is what its merges and write-back give. `LayerSweepCrossingMinimizer` does not sweep into nested graphs in a graph that has none. `flowchart-large` with a reused scratch is now within the dagre port's time under JIT and native AOT, and so is `graph-100` without one under JIT, and their rows are gone from the list. `graph-100` without a reused scratch takes 0.92 to 1.04 under AOT, where the dagre port's time varies with its allocations, and its row keeps 1.04, from 1.15. `graph-100` with a reused scratch takes 1.42 under JIT and 1.26 under AOT, from 1.84 and 1.61, and its rows keep those limits, because P3 still takes more than half of its layout. These are the larger ratios of the last two runs of `mise run layered-budget` on a shared macOS machine at load averages from 14 down to 2.

Row 29 met its target: `LayeredEngine.Run` runs the new engine whole through `RrkLayered.Run`, and 3,057 of the 3,059
layered calls, third-party cases included, have ELK's numbers, 99.9%. The other 2 ask for `elk.rectpacking`, which the
port leaves out, as [elk.box and elk.rectpacking](#elkbox-and-elkrectpacking) says: `agentflow/docs-agentflow-012`
under #687, and the flowchart nightly case of `elk.rectpacking` out of scope. `rrk-exact.txt` lists them for
`ElkEngineTests`, which holds the share to 90% and every other case to ELK's numbers. The folder `Layered` keeps only
the public shape, `LayeredEngine`, `LayeredInput` and `LayeredLayout`. Its stages, `LayeredScratch`, `RrkBoxRuns`,
`ElkEngineEntries`, `NestedOrderSpikes`, `LayeredHandles` and their tests are deleted. `ElkLayoutComparer.ScoreExact`
scores the engine's boxes and bends as "Same numbers", the boxes measure on every node and label box and the bends
measure on every route's points, and `Score` keeps the overlap and bend measures for the dagre port and Mermaider's
Sugiyama. `elk-order.txt` lists no case, and `elk-layers-and-bends.txt` and `elk-placement.txt` the `elk.rectpacking`
calls. The glue refuses with `LayeredException` the input `LayeredGraph.Build` refused, fills `RrkGraph` from an
explicit stack, so that a tree 2,500 containers deep takes no deep stack, and turns an `InvalidOperationException` of
the engine, a part of ELK the port does not have, into a `LayeredException`. The engine calls the render's
`LayoutCheck` between two processors and on every 1,024th iteration of P3's sweep through
`RrkScratch.StartChecking`, which changes no number. The ledgers lose every entry the current engine's layout caused.
They gain two requirement cases under #727, which fail L3 when drawn from ELK's recorded result too. Of the issues of
[today's differences](#todays-differences-as-elks-source-explains-them), #418, #436, #452, #584 and #590 have no case
left. #602 keeps six shape theme flowcharts. Their layout is ELK's on the recorded input, and their drawing from
ELK's recorded result passes, but STM's drawing misses an edge's box. So the cause is in the input STM gives the
engine, which `ElkInputTests` holds only to its tolerance. It was not traced. #643 keeps its four class cases, which have no layered call the
recordings hold, as mermaid.js repeats a node id in them, and whose leaf `FlowchartElk.EngineInput` gives no graph
options, so the class is not sized round its label.
