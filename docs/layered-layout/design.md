# Design of the layered layout engine

On 2026-12-10 the owner decided that the engine is ported from ELK, into the package `SplashTheMusical.ReindeerRenderingKernel` under
the rules of [elk-port.md](elk-port.md). From that date the engine follows ELK's source. The statements below that no
part of the design comes from ELK's source, or that no ELK source was read, describe the work before that date.

Row 29 of [the port's rollout](elk-port-design.md#rollout) deleted the engine this document designs: its stages in the
folder `Layered`, `ElkEngineEntries` and their tests. STM draws with the port of ELK in the folder `Rrk`, and
[elk-port-design.md](elk-port-design.md) is its design. This document keeps the measures, the options in scope and the
history of the stages, and its statements about the stages' files describe the code before that row.

This is the design of the layered layout library of ipjohnson/SplashTheMusical#25, from issue #231. The library
reproduces the layouts mermaid.js 12.3.0 gets from ELK. It was written under the clean-room rules that
[elk-port.md](elk-port.md) replaced, and no part of this design comes from ELK's source. The owner approves it in the
review of its pull request, and one issue per row of [the rollout table](#rollout) is filed under #25 after that.

## Decision summary

- **The engine is a pipeline of ten stages**, each a published algorithm with rules read from the recordings and the
  probe. Every stage has a measure that scores it alone, with the stages before it held still at ELK's recorded result.
- **The spikes already reach most of the way on the early stages.** On the cases each measure applies to, depth-first
  cycle breaking reaches 95.7%. Network simplex layering, with a layer for each centre label, reaches 89.4% (99.4% of
  flat graphs). Barycenter ordering reaches 89.5%. The port rule reaches 81.4%, orthogonal routing 82.9% and self
  loops 83.7%. The late stages are further off. Brandes–Köpf placement reaches 47.3%, label placement 66.4% and
  cluster boxes 69.8%. The [stage table](#stages) gives each share and the share below which the approach is replaced.
- **Nested graphs are where the work is.** Nested cases are 487 of 2,304 (21.1%). Layering reaches 99.4% on flat graphs
  and 58.5% on nested ones, and ordering 94.4% against 76.8%. Two rollout steps go to them.
- **The scope leaves out 4 cases of the five types' and agentflow's recordings**: the 3 flowchart cases and the 1
  agentflow case that ask for `elk.box` or `elk.rectpacking`. It left out `elk.portAlignment.default`, which only
  usecase sets and which changes 32 of its layouts, until #428 added its `CENTER` value to S4. No recorded case uses
  ports or hyperedges.
- **The finished engine is held to L3 on 80% and L4 on 60%** of the 1,998 flowchart, state, class, ER and requirement
  cases that mermaid.js draws with ELK at default config. Today they pass at 26.7% (533) and 13.9% (278). The cases
  mermaid.js draws with `layout: dagre`, where STM already has an exact port, pass L4 at 82.6% (109 of 132). That is
  the ceiling the rest of the renderer allows.
- **A module picks the engine from `layout` as mermaid.js does.** `elk` goes to the engine and `dagre` to the dagre
  port. Any other name goes to the dagre port with a warning. mermaid.js's own fallback for a layout it cannot load is
  also dagre.
- **Routes are drawn as mermaid's ELK glue draws them**, with its `rounded` curve, which `RoundedPath` already ports.

## Scope

The survey, which `mise run elk-survey` writes, counted what the 2,304 recordings of this design's time asked of ELK.
Every root sets the same
block of layered options. The options that vary are the direction, the container options of a subgraph, a node's
layer constraint and an edge label's placement. The library takes only the options that vary as inputs. The rest are
fixed behaviour.

### Options in scope

| Option | Values in the corpus | Cases | In the library |
|---|---|---:|---|
| `elk.algorithm` | `elk.layered` at the root and on 367 containers | 2,302 | The only algorithm |
| `elk.direction` | `DOWN`, `RIGHT`, `LEFT`, `UP` at the root and on containers | 2,304 | `LayeredDirection` per graph |
| `elk.hierarchyHandling` | `INCLUDE_CHILDREN` at the root, `INCLUDE_CHILDREN` or `SEPARATE_CHILDREN` on containers | 2,304 | `LayeredHierarchy` per container |
| `elk.layered.considerModelOrder.strategy` | `NODES_AND_EDGES` | 2,304 | Fixed: input order breaks ties |
| `elk.layered.crossingMinimization.forceNodeModelOrder` | `false` | 2,304 | Fixed |
| `elk.layered.cycleBreaking.strategy` | `DEPTH_FIRST` | 2,304 | Fixed |
| `elk.layered.layering.strategy` | `NETWORK_SIMPLEX` | 2,304 | Fixed |
| `elk.layered.nodePlacement.strategy`, `bk.fixedAlignment` | `BRANDES_KOEPF`, `BALANCED` | 2,304 | Fixed |
| `elk.layered.edgeRouting.selfLoopDistribution` | `EQUALLY` | 2,304 | Fixed |
| `elk.layered.mergeEdges`, `mergeHierarchyEdges` | `false`, `true` | 2,304 | Fixed |
| `elk.layered.unnecessaryBendpoints` | `true` | 2,304 | Fixed. The comparer drops points on a straight run, so it changes no measure |
| `elk.spacing.portsSurrounding` | 12 on every side | 2,304 | `PortsSurrounding` per graph |
| `spacing.baseValue` | 40 at the root, 24 on containers | 2,303 | `SpacingBase` per graph |
| `spacing.nodeNode`, `elk.spacing.edgeEdge`, `elk.layered.spacing.edgeNodeBetweenLayers` | 50, 20, 30 on containers | 486 | Optional overrides per graph |
| `elk.padding` | 24 on containers, and two other values | 487 | `Padding` per container |
| `nodeSize.constraints`, `nodeSize.minimum` | `[MINIMUM_SIZE, NODE_LABELS]` and the title's width | 461 | `MinimumSize` per container |
| `nodeLabels.placement` | `[H_CENTER V_TOP, INSIDE]` | 487 | `Header` per container: the label box at the top |
| `elk.layered.layering.layerConstraint` | `FIRST` on one node | 1 | `FirstLayer` per node |
| `elk.portAlignment.default` | `CENTER` on usecase use cases | 94 usecase | `CenterPorts` per node, from #428. None of the five types sets it. With the option removed, the probe's layout differs from the recording in 32 of the 94 usecase cases that set it |
| `edgeLabels.placement`, `edgeLabels.inline` | `CENTER` inline, `HEAD`, `TAIL` | 1,665 | `LabelPlacement` per edge label |
| `elk.layered.layering.coffmanGraham.layerBound`, `wrapping.multiEdge.*`, `nodePlacement.networkSimplex.nodeFlexibility` | one value each | 2,304 | Ignored. The option reference ties each to a strategy the corpus does not use, and wrapping is off by default |

The option reference pages that back the "Fixed" and "Ignored" rows are listed under [Sources](#sources).

### Left out

| Option or feature | Cases it affects | Why |
|---|---:|---|
| `elk.box` at the root or on a container | 2 flowchart | Not a layered layout. ELK returns no edge sections, and mermaid draws straight lines. Rollout row 27 of [elk-port-design.md](elk-port-design.md#rollout) lays it out with the new engine's `BoxLayoutProvider` |
| `elk.rectpacking` at the root or on a container, with its `aspectRatio`, `contentAlignment`, `expandNodes`, padding 15 and rectpacking options | 1 flowchart, 1 agentflow | Not a layered layout |
| Ports | 0 | No case gives a port. The engine makes the implicit ports ELK makes, as the [ports stage](#s4-ports) describes |
| Hyperedges, an edge with more than one source or target | 0 | None recorded |
| Edges held by a container | 0 | None recorded. Every edge is in the root's `edges` |
| `config.elk` values other than the default preset | 0 | Every recording has the default preset. A config that sets another value falls back to the dagre port with a warning |

The 4 cases of the two other algorithms are 0.2% of the recordings. Every other graph feature of the survey is in scope: nested graphs
(487 cases), nesting depth 3 or more (139), self loops (38), edge labels (826), parallel edges (38), reverse pairs
(70), cycles (90), disconnected components (378), hierarchy-crossing edges (210) and edges that end on a container
(153).

## The library

The engine is `src/SplashTheMusical.ReindeerRenderingKernel/Layered`, namespace `SplashTheMusical.Layout.Layered`. Like the dagre port,
its types are internal and the core reaches them through `InternalsVisibleTo`. It does not reference the core and
knows nothing of Mermaid. It takes no option strings. The core's ELK glue reads mermaid's option strings and builds the
typed input.

### Input

```csharp
internal sealed record LayeredInput(LayeredNode Root, IReadOnlyList<LayeredEdge> Edges);

internal sealed record LayeredNode(
	string Id,
	double Width,
	double Height,
	IReadOnlyList<LayeredNode> Children,
	LayeredGraphOptions? Graph = null, // set on the root and on every node with children
	bool FirstLayer = false);

internal sealed record LayeredGraphOptions(
	LayeredDirection Direction,
	LayeredHierarchy Hierarchy, // IncludeChildren or SeparateChildren
	double SpacingBase,
	double? NodeNode = null,
	double? EdgeEdge = null,
	double? EdgeNodeBetweenLayers = null,
	LayeredPadding? Padding = null, // 12 on every side when null, as the option reference gives
	double PortsSurrounding = 0,
	(double Width, double Height)? MinimumSize = null,
	(double Width, double Height)? Header = null);

internal sealed record LayeredEdge(string Id, string Source, string Target, IReadOnlyList<LayeredLabel> Labels);

internal sealed record LayeredLabel(double Width, double Height, LabelPlacement Placement, bool Inline);
```

The input order of children and edges is the model order that breaks ties in every stage. The core's glue keeps
mermaid's order, including the reordering of `orderEdgesByNesting` and the reversed edges of
`reverseSubgraphFeedbackEdges`, because those happen before ELK is called and are in the recordings.

### Output

The output has ELK's shape, so that the port of mermaid's `applyElkLayoutResult` maps it one to one.

```csharp
internal sealed record LayeredLayout(
	IReadOnlyDictionary<string, LayeredBox> Nodes,   // x and y relative to the parent, as ELK gives them
	IReadOnlyDictionary<string, LayeredRoute> Edges);

internal sealed record LayeredRoute(
	string Container,                                // the node whose coordinates the points are in
	IReadOnlyList<LayeredPoint> Points,              // start, bends, end
	IReadOnlyList<LayeredBox> Labels);               // in the container's coordinates
```

`LayeredEngine.Run(LayeredInput, DagreScratch?)` returns a `LayeredLayout` or throws `LayeredException` on a graph it
refuses. A refused graph is one with an edge to a node that is not in the graph, or with a cycle of containment. It is
deterministic and holds no state. Its caller may pass a `DagreScratch`, whose buffers the engine reuses from one call
to the next, and the result is the same with and without one. [Cost](#cost) records the decision. It is held to the
dagre port's limit: `ResourceLimits.Default.RenderDeadline` for 5,000 nodes, and to the dagre port's time and bytes on
every graph both lay out.

### Stage interfaces

Each stage is a static class with one entry point that reads and writes a `LayeredGraph`, the engine's working graph of
nodes, dummy nodes, layers and orders. A stage's test can build the graph a stage expects from a recording, which is how
the stage measures hold the earlier stages still.

`LayeredGraph.Build` numbers the nodes in the input's pre-order, which is their model order, and refuses the graphs
`LayeredEngine.Run` refuses. Step 3 wrote `ConnectedComponents` (S0) and `EdgeFreePlacement`, so `Run` lays out a graph
without edges and refuses one with an edge until the stages it needs are written. Step 5 wrote `Ordering` (S3), which
adds the dummies of long edges to `LayeredGraph.Dummies` and the order of each layer to `LayeredGraph.Layers`. Step 6
wrote `Placement` (S5), which sets the box of every node and the canvas from them. Step 7 wrote `Ports` (S4), which
`Placement` reads the edges' ends from, and `Routing` (S6), which routes the edges on the `Placement.Geometry`
`Placement.Run` returns. Step 8 wrote `SelfLoops` (S7), which routes the self loops on the same geometry, and
`Labels` (S8), which places every label of the other edges from the geometry's `Spans`, the stretch each layer takes
with its nodes' head and tail labels. Step 9 wrote `Hierarchy` (S9), which lays out a nested graph as a `Hierarchy.Run`
per node with children: `Runs`, `BreakCycles`, `Layer` and `Order` are S1 to S3 on each run, through the generic cores
`CycleBreaking.Reverse`, `Layering.RankPart` and `Ordering.Sweep`, and `Sketch` places the nodes until S5 does. Step 10
wrote `SeparateRuns` (S9), which lays out each container of a graph with a `SeparateChildren` container as a flat run
through S1 to S8, so `Run` lays out such a graph with edges. Step 11 assembled `Run`: a graph without edges goes to
`EdgeFreePlacement`, a nested graph that `SeparateRuns.Fits` to `SeparateRuns`, and any other graph through
`SeparateRuns.Flat`, S1 to S8. `Run` now refuses only what `LayeredGraph.Build` refuses.
`ElkLayeredInput` in
`tests/SplashTheMusical.Conformance` builds the input from a recording's option strings, and `ElkEngineEntries` scores
the engine's stages in each type's file of `mise run stages`. Its measure "E Whole engine" is the comparer's "All four" on the calls the
engine lays out.

## How a stage is measured

`ElkLayoutComparer` reads ELK's layers and order from the recorded coordinates. A stage measure gives the stage the
graph the earlier stages would give it, built from ELK's recorded result. The layering stage gets ELK's orientation of
each edge. The ordering stage gets ELK's layers. Placement gets ELK's layers and order. Routing gets ELK's node boxes.
Labels get ELK's routes, and cluster boxes get ELK's child boxes. The stage's output is then scored on one measure, on
the cases it applies to.

The probe's pins hold ELK's own stages still only in part. Run with `--keep-layers --keep-order --place-from-result
--check` on all 2,304 recordings, ELK gives back its recorded result on 1,704 (74.0%). Of the 600 it does not, 325 have
a sized edge label, against 501 of the 1,704. In the two cases looked at, the pinned layout is longer along the layout
direction: by 40 in `state/mermaider-spec-state-simple-lifecycle`, and by 80 and wider in `class/docs-classDiagram-014`. So
the measures take the earlier stages from the recordings, and the pins are kept for graphs the corpus lacks.
`.artifacts/elk-spikes/pinned-check.txt` holds the result of each case on the machine that ran it. The table below is
the run's count by type.

| Type | Recordings | Pinned run equals the recording |
|---|---:|---:|
| agentflow | 194 | 132 |
| class | 382 | 293 |
| er | 349 | 251 |
| flowchart | 804 | 587 |
| requirement | 179 | 155 |
| state | 284 | 185 |
| usecase | 112 | 101 |
| **Total** | 2,304 | 1,704 (74.0%) |

`ElkStageComparer` in `tests/SplashTheMusical.Conformance` holds these measures, one per stage, and
`mise run stages` writes every measure, flat and nested, in one file per type to `.artifacts/layered-layout/stages`.
The spikes are its first entries, and each rollout step adds its engine stage's rows.

## Stages

Each share is of the cases the measure applies to, counted as `mise run baseline` counts them: a case passes when every ELK call it
records does. "Floor" is the share below which the approach is replaced by the named alternative. A stage whose
build stays under its floor after its rollout step's tuning is not shipped. The next step replaces its algorithm
instead. "Target" is the share the stage's rollout step must reach.

| # | Stage | Algorithm | Measure | Applies to | Spike | Floor | Target |
|---|---|---|---|---:|---:|---:|---:|
| S1 | Cycle breaking | Depth-first search, sources first, in model order | Same reversed edges | 93 | 95.7% | 90% | 98% |
| S2 | Layering | Network simplex, a centre label takes a layer | Same layers | 1,653 | 89.4% (flat 99.4%) | 85% (flat 97%) | 95% (flat 99%) |
| S3 | Ordering | Layer sweeps with barycenters, model order start and ties | Same order | 844 | 89.5% (flat 94.4%) | 85% | 95% |
| S4 | Ports | Ends spread (w − 20) / (k + 1) apart round a side's centre | Same route ends | 1,617 | 81.4% (flat 85.2%) | 80% | 95% |
| S5 | Node placement | Brandes–Köpf, balanced, with ELK's spacing | Boxes and canvas | 1,969 | 47.3% (flat 55.2%) | 40% (flat 50%) | 90% |
| S6 | Edge routing | Orthogonal routing between layers | Same bends | 1,653 | 82.9% | 80% | 95% |
| S7 | Self loops | A loop on the side before the layer, 2 bends, loops nested | Same self-loop bends | 43 | 83.7% (flat 100%) | 80% | 95% |
| S8 | Labels | Centre labels in their layer on the edge's run, end labels at the ports | Label boxes | 815 | 66.4% | 60% | 90% |
| S9 | Nested graphs | One layering of a hierarchy with contiguous clusters, a run per separate child | Cluster boxes | 487 | 69.8% | 65% | 90% |
| S0 | Components | Each component alone, packed across the direction in model order | Same component order | 378 | 95.8% | 90% | 98% |

The spikes' current share for each type is in that type's file of `mise run stages`.

### S1 Cycle breaking

- **Algorithm.** A depth-first search reverses the edges it meets that point to a node still on its stack. It starts
  from the nodes without incoming edges, in model order, then from the remaining nodes in model order, and follows each
  node's outgoing edges in model order. Starting from every node in model order reaches 93.5%, so sources first is the
  rule.
- **Sources.** Tarjan, "Depth-first search and linear graph algorithms", SIAM Journal on Computing 1(2), 1972, for the
  back edges of a depth-first search. Gansner et al. (1993), section 2.1, for breaking cycles by reversing the back
  edges of a depth-first search. The option reference for `elk.layered.cycleBreaking.strategy`.
- **Measure.** Same reversed edges. For each edge whose ends ELK put in different layers, the stage reverses it if and
  only if ELK put its target in an earlier layer. It applies to the 93 cases where ELK or the stage reverses an edge.
- **Spike.** 95.7% (89 of 93): 97.8% of flat cases and 93.8% of nested ones. It misses 2 flowchart cases, 1 state case
  and 1 agentflow case. The spike takes an edge to a container as an edge to the container's first leaf, which the
  step replaces with the container's border points of S9.
- **Floor and alternative.** 90%. Below it, the stage becomes the greedy heuristic of Eades, Lin and Smyth, "A fast and
  effective heuristic for the feedback arc set problem", Information Processing Letters 47, 1993, with model order
  ties.
- **Rules from the recordings.** Step 4 found two of the spike's misses were the measure's. A container with
  `SeparateChildren` and its own direction is laid out along that direction, and the measure read its layers along the
  root's. In `flowchart/parser-flow-direction-002` the subgraph is laid out `UP` in a root laid out `DOWN`, and in
  `state/e2e-state-diagram-v2-nightly-check-v2-should-handle-different-rendering-directions-in-composite-states` a
  state is laid out `LEFT` in a root laid out `RIGHT`. The measure now reads an edge along the direction of the
  innermost graph laid out on its own that holds both its ends, and applies to 91 cases where it applied to 93. The
  spike reaches 97.8% (89 of 91) on it. A third miss is the layer constraint: an edge into a node pinned to the first
  layer from one that is not is reversed before the search, as in
  `flowchart/e2e-flowchart-visual-check-should-keep-the-true-entry-on-top-when-a-back-edge-feeds-it-79`.
  `CycleBreaking` is the stage, and reaches 98.9% (90 of 91). Its one miss, `agentflow/parser-diagnostics-001`, has
  edges from a node to the container that holds it, which the first leaf of S9's stand-in turns into a cycle.

### S2 Layering

- **Algorithm.** Network simplex on the acyclic graph, with the minimum length of each edge 1, or 2 when it has a sized
  centre label. The label's dummy node takes the middle layer. The probe shows the rule: in `label-layer.txt`, an
  unlabelled edge spans a gap of 40. A label 21 high adds a layer, and the gap becomes 40 + 21 + 40 = 101. That is also
  the second most common gap in the corpus (651 of 1,884 gaps in flat graphs laid out down). An empty 0 × 0 label adds
  no layer. `FirstLayer` pins a node to layer 0.
- **Sources.** Gansner, Koutsofios, North and Vo, "A Technique for Drawing Directed Graphs", IEEE Transactions on
  Software Engineering 19(3), 1993, section 2, the network simplex ranking. The dagre port's `NetworkSimplex`,
  `FeasibleTree` and `Rank`, from dagre-d3-es (MIT), which the spike ran. The option reference for
  `elk.layered.layering.strategy`.
- **Measure.** Same layers, with ELK's orientation of every edge given. It applies to the 1,653 cases with more than one
  layer.
- **Spike.** 89.4% (1,477 of 1,653) with the label rule, against 85.2% without it and 76.6% for longest path. The spike
  flattens clusters. It reaches 99.4% of flat graphs and 58.5% of nested ones. S9 adds the nested part.
- **Floor and alternative.** 85% overall and 97% flat. Below it, the stage becomes longest path with the promotion of
  Nikolov and Tarassov, "Graph layering by promotion of nodes", Discrete Applied Mathematics 154(5), 2006.
- **Rule from the recordings.** Network simplex leaves a node free between its neighbours when its incoming and
  outgoing edges are as many, and ELK does not leave it where the dagre port does. Step 4 adds the balance step that
  ends the ranking of Gansner et al. (1993), section 2: each such node, in model order, moves to the feasible layer that
  holds the fewest leaves, and keeps its layer on a tie. In `state/mermaider-spec-state-order-workflow`, `Cancelled`
  moves from the layer of `Refunded` to the layer of the label between `Confirmed` and `Shipped`. The rule fixes that
  case, `er/mermaider-db-erd-21-navigation` and `er/mermaider-db-erd-25-release-notes`, and changes no other flat
  case. Counting the dummies of long edges and labels too fixes `flowchart/mermaider-spec-flowchart-complex-decision-flow`
  and `er/mermaider-db-erd-05-building-blocks` but breaks four others. `Layering` is the stage. On flat graphs it
  reaches fc 99.1%, st 100%, cl 100%, er 99.6% and rq 100%. An edge to a container ends on the container's first leaf,
  as in the spike, until S9.
- **Tried in the step "S6 bends and S2 layers".** The whole engine puts every leaf in ELK's layer on all but 9 of the
  recordings, which `Fixtures/elk-layers-and-bends.txt` lists under #436. In
  `flowchart/mermaider-spec-flowchart-complex-decision-flow` ELK puts `C` in `D`'s layer, which fits a balance that
  counts the centre labels of the layer after `D` as nodes. Counting centre labels as nodes of the ranking, moved by
  the balance or not, with ties kept, broken to the lowest, the highest or the nearest layer, fixed no more cases than
  it broke. Ties to the highest layer fix the two `full-of-circles` flowcharts and break
  `er/mermaider-db-erd-21-navigation` and `state/mermaider-spec-state-order-workflow`. The rule stays as step 4 left it.

### S3 Ordering

- **Algorithm.** Long edges get a dummy node in each layer they cross. Each layer starts in model order. Alternate down
  and up sweeps sort each layer by the barycenter of its neighbours in the layer before. A node without neighbours
  there keeps its place, and a tie keeps the current order. The order with the fewest crossings wins, the earlier one
  on a tie. Crossings are counted by the bilayer method of Barth, Jünger and Mutzel. Clusters stay contiguous through
  the constraint graph of Forster's method, which S9 adds.
- **Rule from the probe.** `order-tie.txt` shows that two children of one node take the order of the edges that reach
  them, not of the nodes. Starting each layer in the order of each node's first incoming edge does worse on the corpus,
  at 79.7% against 89.5%. So the tie rule only applies between nodes whose barycenters are equal and is tuned in the
  step.
- **Sources.** Sugiyama, Tagawa and Toda, "Methods for Visual Understanding of Hierarchical System Structures", IEEE
  Transactions on Systems, Man, and Cybernetics 11(2), 1981, the barycenter method. Barth, Jünger and Mutzel,
  "Simple and Efficient Bilayer Cross Counting", Journal of Graph Algorithms and Applications 8(2), 2004. Forster,
  "Applying Crossing Reduction Strategies to Layered Compound Graphs", Graph Drawing 2002, LNCS 2528. The option
  reference for `elk.layered.considerModelOrder.strategy` and `crossingMinimization.forceNodeModelOrder`.
- **Measure.** Same order, with ELK's layers given. It applies to the 844 cases where a layer holds two leaves or more.
- **Spike.** 89.5% (755 of 844). Model order alone reaches 86.3%. Flat graphs reach 94.4%, nested ones 76.8%.
- **Floor and alternative.** 85%. Below it, the stage becomes the weighted median with transposition of Gansner et al.
  (1993), section 3.
- **Rules from the recordings.** Step 5 tuned the spike's sweeps on the flat recordings. Three rules raise it. Equal
  barycenters go in model order, the leaves in pre-order and then the dummies in edge order, rather than in the
  current order. All 8 sweeps run, and the last order with the fewest crossings is kept rather than the first. That
  makes the last sweep an up sweep, which is how ELK orders `sw_element` before `sys_req` in the six neo-look cases of
  `requirement/e2e-requirement-nightly-check-a-complex-diagram-with-multiple-requirements-and-elements-*` and `Car`
  before `Truck` in `class/mermaider-spec-class-complex-class-hierarchy`. A second run starts with an up sweep, and its
  order wins only with fewer crossings, which fixes one more flowchart case. The parity of the sweep count matters, not
  its size: every even count from 2 to 20 scores the same on flat graphs. Each component of S0 is ordered alone, and
  the components follow each other in each layer in S0's order. `Ordering` is the stage. On flat graphs it reaches
  fc 96.2%, st 97.2%, cl 94.1%, er 90.8% and rq 100%, against the spike's 95.7%, 97.2%, 94.1%, 90.8% and 90.0%.
- **What did worse.** Starting with an up sweep alone lost two flat cases. Ordering all components in one run, which
  fits `class/docs-classDiagram-001`, where ELK puts the lone `note0` between two nodes of another component, lost
  24. A probe of two components shows ELK puts them in shared layers, since `c` of `c → d` sits at the bottom of the
  first layer beside a taller node, yet their orders mostly follow each other. Offsetting each edge's barycenter by its
  port's place on the node it comes from, in edge order, fits layouts 1 and 2 of `order-tie.txt`. It gained 5 cases in
  class, ER and flowchart but lost 9 in requirement, 574 flat cases against 579. Ranking those ports by the position
  of the edge's other end did worse, at 571. The engine misses layouts 1 and 3 of `order-tie.txt`, where ELK orders
  two nodes of equal barycenter against model order. The option reference gives the layered algorithm `thoroughness` 7,
  "how much effort should be spent", and `randomSeed` 1, the seed of its pseudo-random number generators, so ELK's
  ties may follow from random choices no rule of the recordings gives. The reference also says greedy switch is off by default under `INCLUDE_CHILDREN`, which
  every root sets, so no greedy switch pass follows. The flat misses left are 8 flowchart, 1 state, 7 class and 11 ER
  cases.
- **Rules from step 13.** Drawn whole, the four other types showed ties broken the other way. A down sweep now breaks a
  tie first by putting a vertex without neighbours in the layer before ahead, then by the model order of the first edge
  that joins each vertex to the layer before, then by model order. An up sweep keeps the layer's order on a tie. The
  edge order fits layouts 1 and 2 of `order-tie.txt`, where ELK orders `c b` and `b c` by the edges whatever the nodes'
  order, and `state/mermaider-spec-state-v1-syntax`, where a long edge's dummy goes before a node whose edge comes
  later. The up sweep's kept order fits
  `er/e2e-er-diagram-visual-check-complex-er-diagram-with-multiple-relationships-*`, where vertex numbers put
  `CUSTOMER --> ORDER`'s dummy before the label dummy of `DELIVERY-ADDRESS --> ORDER`. The lone vertex fits
  `er/mermaider-db-erd-11-link-graph`. Drawn from the engine, the five types' L3 passes rose from 1,600 to 1,656. The
  rules lose `class/mermaider-spec-class-complex-class-hierarchy`, where ELK puts a dummy before a lone node, and the
  order of `sw_element` and `sys_req` in the requirement cases above, which fail L3 for other causes. Edge order on up
  sweeps too did worse, at 1,599, as did keeping the layer's order on both sweeps, at 1,631, and putting dummies before
  lone vertices and lone vertices before leaves, at 1,628. Every type stays at or above step 5's target on flat graphs.
- **Rules from step 14.** Step 14 scores the whole engine, with no stage held still, on the "Same order" of
  `mise run baseline`, which was 96.7% overall and 84.8% for usecase. Of the 79 cases it failed, 49 have an order
  that ELK changes with `randomSeed`: `elk-probe --option randomSeed=N` gives another order at one of the seeds 2 to 9.
  In 30 of them seed 1, which mermaid.js uses, gives an order at most 3 of the 9 seeds give. In
  `flowchart/parser-subgraph-037` and the eight flowchart theme cases such as
  `flowchart/e2e-flowchart-visual-check-default-theme-new-syntax`, both orders have no crossing and ELK flips them
  with the seed's parity. So the step's 99% per type is out of reach for flowchart and ER, and the owner chose to fix
  the cases most seeds agree on. Four rules were added.
  - *Fixed ends as ports.* An edge that runs on into an `IncludeChildren` container ends on the container in the
    parent's run, with `TargetOffset` or `SourceOffset`. Its link adds to the barycenter the place of its end among the
    distinct offsets of that side of the container, ranked as ports, with the container's own edges on one more port
    after them, as `Hierarchy.PortPlaces` places a cluster's ports. It fixes the nine themed usecase cases such as
    `usecase/e2e-usecase-pr-check-themed-elements-default-theme`, `usecase/mermaider-usecase-ordering`,
    `usecase/docs-usecase-023`, `flowchart/parser-subgraph-038`, `flowchart/parser-subgraph-039`,
    `flowchart/parser-flow-direction-004`, `flowchart/e2e-flowchart-pr-check-52-handle-nested-subgraphs-in-several-levels`
    and `flowchart/e2e-flowchart-visual-check-3-a-link-with-correct-arrowhead-to-a-subgraph`. The offsets' own
    values, rather than ranks, lose `flowchart/mermaider-db-flow-01-system`, where the engine's placement inside
    `Authoring` lines `DocSet` up with `OpenApi`. Ranks lose it too, as ELK centres `DocSet` between `OpenApi` and
    `Changelog`. Putting a container's own edges before the fixed ends when they come first in edge order fits
    `flowchart/e2e-flowchart-visual-check-5059-should-render-when-subgraph-contains-only-subgraphs-has-link-to-outside-and-itself-is-part-of-a-link`
    but loses the four cases of `parser-subgraph-038`'s kind, 813 flowchart cases against 816.
  - *The children of a container without edges.* `SeparateRuns` lays out the children of an `IncludeChildren`
    container without edges of its own with no sweep, and ELK orders them with the parent's layers. They go in the
    order a down sweep gives them with the outside ends in model order: the children no edge enters first, then by
    the barycenter of their edges' outside ends, and the edges that leave the container when none enters. It fixes
    `flowchart/e2e-flowchart-visual-check-3-a-link-with-correct-arrowhead-to-a-subgraph` and
    `flowchart/e2e-flowchart-visual-check-subgraph-titles-wider-than-children`. After #426 ran the edges into a
    container through ports in its run, that run's components followed their ports and undid this order, until #425
    put them in the children's model order, below. Counting the edges of both sides lost the themed usecase cases,
    where `Login` also has an edge out to `Checkout`.
  - *A lone vertex keeps its slot on an up sweep.* A vertex without a neighbour below stays in its slot and the others
    are sorted into the rest. In `usecase/e2e-usecase-nightly-check-04-labels-and-notes` ELK leaves `note-0` after
    `Literal` and `Quoted` on the last up sweep.
  - *A run with reversed ties.* When the down-first run ends with crossings, a second down-first run breaks the down
    sweeps' ties of edge order the other way, and wins with fewer crossings. The up-first run then wins only with fewer
    crossings than both. In `requirement/e2e-requirement-pr-check-sample` and its seven other not-so-simple cases, ELK
    puts `contains` before `traces`, both from `test_req`, and has no crossing. The up-first run also reaches no
    crossing, with `test_entity` before `test_req`, which is why it now comes last. It also fixes
    `er/mermaider-db-erd-02-shared-vocab`. Reversing the vertex numbers too found ELK's mirror image in the neo-look
    requirement cases.

  These four rules were closed with step 14 at 98.1%, and #425 picked them up again after #426 and the usecase layout
  had changed the engine: on that main they reach 2,376 of the 2,426 recordings, 97.9%. Two more rules reach 98%.
  - *The components of a container's run.* In the run of an `IncludeChildren` container, the ports of the edges from
    outside join the components they reach into one, as ELK orders them with the nodes outside. Ordered as components,
    the children of `usecase/docs-usecase-023`'s container `ordering`, which have no edge between them but
    `Checkout --> Payment`, followed their first ports, and `Checkout` came before `Browse`. A component without a port
    stays apart: joined, the lone `note2` of `class/e2e-class-diagram-nightly-check-should-add-notes-in-namespaces`
    kept ELK's order but sat 24 from the next note, not ELK's node spacing of 50, and class fell under its L3 floor. When no edge joins two children, the components go in the children's model order, which
    `SeparateRuns` gives by their outside ends, rather than by their ports. That fixes
    `usecase/parser-usecase-019`, `usecase/e2e-usecase-nightly-check-02-system-boundaries`, where `Returns` comes
    before `Process` because `Support` comes before `Order`, and `flowchart/mermaider-db-flow-03-isolated`. Holding
    the port layers in their start order as well wins 4 flowchart box cases but loses the order of 11 usecase cases,
    the themed ones among them.
  - *Up sweeps break ties against model order without model order.* In a `SeparateChildren` container, ties of an up
    sweep go in the reverse of model order. In the container `TV` of
    `state/e2e-state-diagram-pr-check-should-render-forks-in-composit-states` and its v2 copy, ELK puts `State3`
    before `State2` between a fork and a join. The probe file `separate-ties.txt` gives two or three branches that
    join again, and two or three sources of one node, last first, and keeps two sinks of one node in model order, at
    seeds 1 to 9 alike, as the rule does. Its layouts of three sinks and of four branches give `t3 t1 t2` and
    `t4 t1 t2 t3`, which the rule does not.

  Ordering the ports of a container's run by the model order of their outside ends, rather than by the first edge of
  each, loses the five `agentflow/e2e-agentflow-visual-check-15-support-triage` cases and
  `flowchart/e2e-flowchart-pr-check-3-layout-elk-subgraphs`.

  The engine reaches agentflow 99.5%, class 99.3%, ER 96.7%, flowchart 97.6%, requirement 96.7%, state 99.7% and
  usecase 99.1%, 2,382 of 2,426 or 98.2% overall. In the six neo-look
  `requirement/e2e-requirement-nightly-check-a-complex-diagram-with-multiple-requirements-and-elements-*` cases two
  orders have no crossing: the reversed run finds `sys_req` before `sw_element`, and ELK gives `sw_element` first at 6
  of the 9 seeds. The requirement sample has the same structure, and there ELK keeps the lone `test_entity` second.
  `tests/SplashTheMusical.Conformance/Fixtures/elk-order.txt` lists the 44 cases left by cause: 36 whose order ELK
  changes with `randomSeed` and 6 that no rule gives yet under #418, and 2 whose layers differ first under #425.
  `ElkEngineEntriesTests` fails on an unlisted difference, on a listed case that gets ELK's order, on a type under
  its share, and when the share of all recordings is under 98%.
- **Rule from #707.** On a down sweep's tie of edge order, an edge with the same ends as an earlier one, after cycle
  breaking, takes that one's place. In `state/gh-automerge-automerge-repo-swift-1`, ELK puts the dummies of
  `handshake --> closed` and the reversed `closed --> handshake` before `peered`, though `handshake --> peered` comes
  between them in edge order, and does so at seeds 1 to 9. The probe file `parallel-ties.txt` gives the same order
  with the second edge reversed or not and whatever the nodes' order, and keeps a dummy to another node in its place
  in edge order.
  The "Same order" measure compares leaves only and leaves out third-party cases, so it does not see the rule, and
  the stage table and `mise run baseline` are unchanged. Drawn whole, it passes L4 in
  `state/gh-automerge-automerge-repo-swift-2`, `state/gh-robog-two-subseer-1`,
  `state/ms-microsoft-agent-host-protocol-3` and `-4` and
  `flowchart/ms-azure-samples-agent-openai-java-banking-assistant-langgraph4j-1`, passes L3 in
  `er/mermaider-db-erd-02-shared-vocab` as well, and fails no case at a level it passed.

### S4 Ports

- **Algorithm.** An edge leaves a node on the side that faces the next layer and enters on the side that faces the
  previous one. The k ends on one side of length w are spaced (w − 20) / (k + 1) apart, centred on the side, in the
  order of the other ends across the layout direction. The rule fits every layout of the probe's `ports.txt`, with
  widths 30, 60 and 200 and 2 and 3 ends, and the two-end layouts of `order-tie.txt` and `label-layer.txt`. All of them
  have `portsSurrounding` of 12. The step learns from the probe how the 20 follows from it.
- **Sources.** Schulze, Spönemann and von Hanxleden, "Drawing Layered Graphs with Port Constraints", Journal of Visual
  Languages and Computing 25(2), 2014, for ports with free positions on a side. The step names the section it follows. The option reference for
  `elk.spacing.portsSurrounding`. The probe file `ports.txt`.
- **Measure.** Same route ends: every route end on a leaf is within 0.5 of ELK's across the layout direction, with ELK's
  node boxes given. It applies to the 1,617 cases with an edge between leaves in different layers.
- **Spike.** 81.4% (1,317 of 1,617). State reaches 15.3%. Its start and end nodes are small circles, and the step
  probes them first to learn the rule their ends follow.
- **Floor and alternative.** 80%. Below it, the ends are ordered by the barycenter of the other ends' positions rather
  than their order.
- **Rules from the recordings.** Step 6 found the rule for sides shorter than 20, which the spike missed on most state
  cases: the gap is negative, so the ends go back from half of it in the opposite order, and a lone end sits 10 from
  the side's start, as on the start and end circles of `state/docs-stateDiagram-001`. Step 7 moved the rule out of
  `Placement` into `Ports`, which `Placement.Vertices` calls, and found one more: a link that ends on the dummy of a
  centre label keeps offset 0 there, as on an edge's dummy, because the edge runs through the label's centre. With the
  short-side rule, a label narrower than 20 had moved the edge off its run, as the label 10 wide of
  `er/docs-entityRelationshipDiagram-007` and layout 1 of `routing.txt` show. The engine's entry takes ELK's layers and
  order as the S5 entry does, ELK's box of each node, and orders a side's ends by the places of their other ends in
  ELK's order, a dummy by where ELK's route crosses its layer. On flat graphs it reaches 100% of each of the five
  types, against the spike's fc 89.3%, st 7.1%, cl 96.2%, er 96.1% and rq 100%. From Schulze, Spönemann and von
  Hanxleden (2014) it follows section 2, the port constraint levels, for ports whose side is fixed by the edge's
  direction and whose order on the side is free, and section 3, crossing minimization with port constraints, for
  ordering them by their other ends. The spacing of the ends on a side comes from the probe, not the paper. Usecase
  stays at 73.1%, because it sets `elk.portAlignment.default`, which the [scope](#scope) leaves out.
  Step 10 found that the 20 is twice `portsSurrounding` less a tenth of the base value, so a side in a container whose
  base is 24 takes 21.6, as layouts 7 to 11 of `separate.txt` show. The flat recordings all have a base of 40.
  #428 added `elk.portAlignment.default` `CENTER`, which usecase sets on its use cases and `LayeredNode.CenterPorts`
  carries. The probe file `port-center.txt` gives the rule: the ends of a side sit half the base value apart round its
  centre, 20 at a base of 40 and 12 at 24, and when that does not fit inside the inset they run evenly from half the
  inset to the side's length less half of it. Three ends on `Start` in
  `usecase/e2e-usecase-nightly-check-05-association-markers`, a side 58 long, sit at 10, 29 and 48, where the spread
  rule gave 19.5, 29 and 38.5, and a lone end on a side shorter than the inset sits at half the inset.

### S5 Node placement

- **Algorithm.** Brandes–Köpf with the four alignments balanced, along the layers. Across them, the layers follow each
  other at the spacing read from the recordings: 40 between the layers of a flat graph and 40 between neighbours in a
  layer at a base value of 40, and 12 from the canvas's edge. Those are the most common values: 868 of 1,884 layer
  gaps, 986 of 1,416 neighbour gaps and 1,434 of 1,520 margins in flat graphs laid out down. A node shorter than its
  layer sits against the side of the layer that faces its edges. In `layer-alignment.txt`, a node with an edge to the next layer
  sits at the layer's far side, one with an edge from the previous layer at its near side, and one without edges in
  the middle.
- **Sources.** Brandes and Köpf, "Fast and Simple Horizontal Coordinate Assignment", Graph Drawing 2001, LNCS 2265, and
  Brandes, Walter and Zink, "Erratum: Fast and Simple Horizontal Coordinate Assignment", arXiv 2008.01252, 2020. The
  dagre port's `BrandesKopf`, from dagre-d3-es (MIT), which the spike ran. From the step of #422, Rüegg, Schulze,
  Carstens and von Hanxleden, "Size- and Port-Aware Horizontal Node Coordinate Assignment", Graph Drawing 2015, LNCS
  9411, section 4, Algorithms 1 to 3. The option reference for
  `elk.layered.nodePlacement.strategy`, `bk.fixedAlignment`, `spacing.nodeNode` and
  `layered.spacing.nodeNodeBetweenLayers`.
- **Measure.** Boxes and canvas, with ELK's layers and order given.
- **Spike.** 47.3% (932 of 1,969), of the cases where the dagre port already gets ELK's layers and order. That holds
  the earlier stages still by choosing the cases, because the dagre port cannot take given layers. It ran with
  nodesep and ranksep 40 and margins 12. It reaches 55.2% of flat graphs and 0% of nested ones, because dagre's
  cluster borders differ from ELK's. ER reaches 16.1% and requirement 23.0%. They are the types with labels on most of
  their edges, 279 of 349 ER cases and 141 of 179 requirement cases, and the spike spaces labels as dagre does.
- **Floor and alternative.** 40% overall and 50% flat. The spike is near the floor because it is dagre's placement and
  not the planned one. The step's first build replaces it. Below the floor, the stage becomes network simplex
  placement, from Gansner et al. (1993), section 4.
- **Rules from the recordings.** Step 6 wrote `Placement`. Its measure takes ELK's layers of the leaves and of the
  sized centre labels together, because a centre label has a layer of its own, as in
  `requirement/docs-requirementDiagram-001`, and orders each layer as ELK did, a dummy by where ELK's route crosses
  the layer. These rules took it from fc 71.4%, st 24.8%, cl 70.9%, er 16.7% and rq 12.4% on flat graphs to the
  shares below.
  - Across the layout direction, Brandes–Köpf aligns the ends of an edge, not the centres of its nodes. The ends follow
    S4's rule, and on a side shorter than 20 its gap is negative: in `state/docs-stateDiagram-001` the two ends on the
    end circle sit 8 and 6 from its left, in the order of their other ends. A lone end on such a side sits 10 from its
    start, as on the start circle of `state/docs-stateDiagram-010`. Layout 2 of `port-alignment.txt` shows the alignment: `b` sits over the second of
    `e`'s two ends.
  - The balanced result is the paper's: the four alignments aligned to the narrowest, then the average of the two
    medians. Neighbours are 40 apart, a node and an edge's dummy 20, and two dummies 20, a centre label's dummy
    counting as a dummy beside a dummy and as a node beside a node. The centre labels of
    `er/e2e-er-diagram-visual-check-er-diagram-with-all-relationship-types-neo-look-neo-theme` are 20 apart, and the
    label of layout 3 of `label-layer.txt` is 40 from `b`.
  - The components share the layers and are placed in one run, not side by side. In `er/parser-erdiagram-044` the lone
    entity follows `CUSTOMER` by 40 in the first layer, though the other component is wider in its last layer, and in
    the class case `e2e-class-diagram-nightly-check-7-should-render-a-simple-class-diagram-with-generic-class` the
    component `Class08 → C2` sits at the bottom of the first layer that `Class01` makes 156 long. One run reaches more
    of every type than placing the components side by side: fc 93.9% against 92.3%, cl 95.3% against 92.6%, er 87.2%
    against 83.7%.
  - A self loop takes 20 before its node across the layout direction, and its label's width and 4 more when it has a
    sized label, as in `er/parser-erdiagram-004`.
  - Along the layout direction a layer is as long as its longest vertex. A shorter node sits at the layer's far side
    when its edges only leave it, at the near side when they only enter it, and in the middle otherwise, as in
    `layer-alignment.txt` and layout 1 of `port-alignment.txt`. A gap is 40, or `2 × edgeNodeBetweenLayers + (t − 1) ×
    edgeEdge` for t tracks of jogging edges when that is more. Two jogs whose runs overlap take two tracks, in the order
    that crosses fewer of the other's ends, after Sander (2003). An order that lays a vertical run within half of
    `edgeEdge` of the other's counts first, which step 7 found, where step 6 had taken all of `edgeEdge`, and when both orders do, one jog is split round the other and takes a third track, as
    `L_E_F_0` of `flowchart/parser-flow-node-data-007` is. Counting the split only then gains 12 flowchart cases.
    Splitting whenever both orders cross loses 18 state cases.
  - A head or a tail label grows the gap on its node's side by its size along the direction and 4, less what the node
    leaves free of its layer, as in `class/parser-classdiagram-036`.
  - `Placement` reaches fc 96.2%, st 95.0%, cl 97.3%, er 96.2% and rq 100% on flat graphs, 97.0% of the 1,793 flat
    cases of all types. Nested cases fail until S9 places the clusters. Among the 54 flat misses, 3 ER cases have a
    centre label whose text is a space and whose size is 0 × 0, which ELK gives a layer and the layering does not, and 2
    flowchart cases ask for `elk.box` or `elk.rectpacking`. The other 49 were not traced one by one: 32 miss on a
    node's box and 17 on the canvas.
- **Rule from the step "S6 bends and S2 layers".** After each alignment's compaction, a block of one vertex moves, in
  the blocks' topological order, to the closest place where one of its links to the layer the alignment comes from
  runs straight, when its neighbours in its layer leave room. This is the edge straightening of Rüegg, Schulze,
  Carstens and von Hanxleden, "Size- and Port-Aware Horizontal Node Coordinate Assignment", Graph Drawing 2015, LNCS
  9411, section 4, and the option reference's `elk.layered.nodePlacement.bk.edgeStraightening`, whose default is
  `IMPROVE_STRAIGHTNESS`. In the shape-themes flowcharts, such as
  `flowchart/e2e-flowchart-nightly-check-shape-themes-01-connect-all-shapes-with-each-other`, the down-leftward
  alignment aligns `n11` with its leftmost child, so the first dummy of `n11`'s edge to `n33` is a block of its own,
  and the median of the four alignments put it 7 from `n11`'s end. ELK runs the edge straight down. The rule took the
  whole engine's same bends from fc 763 to 783, cl 409 to 410 and st 300 to 302 of the recordings, and its boxes and
  canvas from st 282 to 284, and changed no other case. Moving every block to its nearest straight link fixes none of the shape-themes cases and loses flowchart and ER cases.
  Straightening a lone block's nearest link on either side fixes none of them either, because the dummy of `n11`'s
  edge then straightens towards `n33`. The step of #422 below replaced this rule with the paper's whole compaction.
- **Rules from the step on ER, requirement, agentflow and usecase.** The S5 entry placed a nested graph with the flat
  stages and passed none. It now places one as the engine does, through `SeparateRuns`, with each run's layers and
  order taken from ELK's boxes of the run's children, and the children of a run without edges in ELK's order. It
  leaves out the calls of `elk.box` and `elk.rectpacking`, as the scope does. Two rules came from the recordings.
  - An edge from a node to a container that holds it, as `a --> myFlow` in
    `agentflow/parser-agentflow-flow-self-reference-001`, leaves the container's box as it is without the edge. The node
    sits at the far side of its layer, as for an edge to the next layer, and the edge runs straight on from it to the
    container's far border, in the container's coordinates: from 347,171 to 347,195 in
    `agentflow/parser-agentflow-flow-self-reference-003`. `SeparateRuns.LeavesToHolder` finds such an edge, and the
    four self-reference recordings get ELK's canvas. Before, the engine laid these graphs out as if flat.
  - A centre label whose text is white space takes a layer though its size is 0 × 0, and one whose text is empty does
    not, as the labels `" "`, `"  "` and `""` of
    `er/e2e-er-diagram-visual-check-an-er-diagram-with-blank-or-empty-labels-elk-layout` show. `LayeredLabel.Blank`
    carries it, and the three ER cases above pass.
  - The entry reaches er 98.3% (355 of 361), rq 100% (178 of 178), agentflow 95.3% (183 of 192) and usecase 91.7% (99
    of 108), flat and nested. `Fixtures/elk-placement.txt` lists the 24 misses under #428. Most need one of two
    features S5 does not hold: ELK routes an edge across the border of an `IncludeChildren` container through the
    container's own layers, and the container grows to hold its dummies, where `SeparateRuns` ends the edge on the
    border. Usecase sets `elk.portAlignment.default`, which the [scope](#scope) leaves out.
- **Rules from the step that placed nested graphs.** This step placed nested flowcharts and state diagrams in the
  measure as the step above does, and added the rules below. With them the measure reaches fc 96.7% (796 of 823) and
  st 93.0% (292 of 314), from 78.8% and 45.2%, and nested fc 89.5% and st 91.5%. The target was 98%. The cases left
  are listed under #422, and `ElkEngineEntriesTests` holds the shares reached.
  - An edge that crosses the border of an `IncludeChildren` container runs through the container's run to a port, as
    step 9 found for S2: before the run's first layer for an edge that enters, after its last for one that leaves. The
    port has no size, its layer no length and no gap, and S5 places it as an edge's dummy, so the edge takes a dummy
    beside the nodes it passes inside. In `flowchart/mermaider-compat-flowchart-subgraph-edges-out` the edge from
    `sub1` to `sub4` passes `sub2` inside `S1`, which makes `S1` 244 wide, not 200. The port's place fixes the edge's
    end on the container in the parent's run, and the route joins the pieces of each run. Layouts 3 to 9 of
    `clusters.txt` and the layouts of `crossing-ports.txt` show the ports.
  - Edges from one node to containers inside another container keep the containers' model order, as if they shared a
    port: `Inner2` stays before `Inner1` in `flowchart/mermaider-spec-flowchart-nested-subgraphs`. Edges to leaves keep
    their edge order, as in `flowchart/e2e-flowchart-visual-check-53-handle-nested-subgraphs-with-edges-in-and-out`.
  - On a side of a container with such a fixed end, the ends `Ports` would spread sit after the last fixed end, half the
    container's base value apart: 12 at a base of 24 and 20 at a base of 40, in layouts 1, 4 and 5 of
    `crossing-ports.txt`. Layout 2, with two such ends, does not follow it. Two edges to one container are ordered by
    their fixed ends there when both end on leaves inside, as the edges from `B` into `section` of
    `flowchart/e2e-flowchart-visual-check-default-theme-new-syntax` are, and keep their edge order when they end on
    containers, as in `flowchart/mermaider-spec-flowchart-nested-subgraphs`.
  - A container keeps 10 free beside its layer on a side where an edge runs on inside it, whatever its own and its
    run's `edgeNodeBetweenLayers`: in `flowchart/parser-subgraph-038` both are 30 and `B` still starts 70 after the
    nodes above it. On the side the edge enters, the 10 is added to the gap before the layer, as in
    `state/parser-state-parser-014`. On the side it leaves, it counts as part of the node: the layer is as long as its
    longest node with its 10, and each node aligns to a far side the layer's largest 10 before the layer's end. In
    `state/e2e-state-diagram-pr-check-should-render-a-state-with-a-note-together-with-another-state` the note's group,
    123 long in a layer 207 long, ends 10 before the far side, and in `state/parser-statediagram-023` the start
    circle ends where the group beside it does.
  - A container whose header is wider than its box keeps half the difference free on its left and on its right in
    its parent's run. In `state/parser-state-parser-014` the note's group is 198 wide under a header 325.34 wide, and
    sits 63.67 from the canvas's edge and from `State2`'s node spacing. `LayeredGraphNode.LabelMargin` carries it.
  - Most of the misses left are Brandes–Köpf compactions that differ from ELK's. ELK's default
    `nodePlacement.bk.edgeStraightening` is `IMPROVE_STRAIGHTNESS`, which the option reference says straightens more
    edges inside each of the four alignments. Rüegg, Schulze, Carstens and von Hanxleden, "Size- and Port-Aware
    Horizontal Node Coordinate Assignment" (GD 2015), section 4, Algorithms 1 to 3, describe it: a compaction that
    uses each node's inner shift and size, and a threshold and a queue that straighten one more edge per block. The
    engine compacts as the dagre port does. In `state/parser-statediagram-016` ELK runs both labelled edges between
    `Idle` and `Configuring` straight into `Configuring`, which no single alignment of the original algorithm gives.
    The four redux themes of `state/e2e-state-diagram-v2-nightly-check-redux-theme`, the four
    `state/e2e-state-diagram-v2-nightly-check-basic-states-neo-look-*` cases and the four shape-themes flowcharts
    place long edges' dummies elsewhere than ELK. `flowchart/e2e-flowchart-visual-check-66-more-nested-subgraph-cases-tb`
    and `-69-...-lr`, one graph in two directions with the same ends, differ only in what ELK aligns.
  - The measure holds the ports of a container's run too. Each takes the layer `SeparateRuns.PortLayers` gives it, and
    the order of where ELK's route crosses the container's border: in `agentflow/parser-agentflow-global-003` the edge
    from `A` enters `f` to the right of the edge from `X`, though it comes first. The children of a
    `SeparateChildren` container without edges keep their model order, because the container packs them in rows. Sorting
    them by ELK's boxes, as the step above does for other runs without edges, put the regions of 21 concurrent state
    cases out of order, such as `state/e2e-state-diagram-pr-check-should-render-concurrency-states`.
  - With the ports, the five `agentflow/e2e-agentflow-visual-check-15-support-triage` cases and three usecase cases
    that `Fixtures/elk-placement.txt` listed for edges across a border pass, as does `er/docs-entityRelationshipDiagram-019`.
    The measure reaches er 98.6% (356 of 361), rq 100%, agentflow 97.9% (188 of 192) and usecase 86.1% (93 of 108).
    Nine usecase cases miss where they passed before, all with two edges that enter a system boundary to one use case
    with `elk.portAlignment.default CENTER`, as in `usecase/e2e-usecase-pr-check-themed-elements-default-theme`. ELK
    runs both straight into `Login`, and Brandes–Köpf lines up only one of the two ports with its end. The fixture lists
    them with the other `portAlignment` misses under #428.
- **Rules from the step that routed edges across an including container's border (#428, #452).** The probe file
  `free-ports.txt` holds the graphs four of these rules came from. Its containers set mermaid's
  `elk.layered.nodePlacement.bk.fixedAlignment BALANCED`: without it ELK places a container's run with one alignment, the
  option reference's default `NONE`, and layout 3 gives another end.
  - A block of one vertex with no link to the layer its alignment comes from straightens a link to the other side, as
    `Placement.BrandesKopf.Straighten` does with the links it has. In `agentflow/e2e-agentflow-visual-check-15-support-triage`
    the port where `severity`'s edge to `escalate` leaves `triage` has no link below it, and ELK runs the edge straight
    down from `severity`, so the three edges out of `triage` share one track. The step "S6 bends and S2 layers" had
    straightened only towards the alignment's side, which moved that port 15 aside and opened a second track. Layout 4
    shows it.
  - Two ports of a container's run are half its base value apart, whatever its `edgeEdge`: 12 in `admin` of
    `usecase/e2e-usecase-nightly-check-02-system-boundaries`, whose `edgeEdge` is 20, and 20 at a base of 40 in probes of
    `agentflow/docs-agentflow-002` with an `edgeEdge` of 5 or 20. In `usecase/docs-usecase-002` and layout 6 both ports
    then follow their ends on the use case, 12.13 apart, and the edges run straight.
  - The gap beside a layer of ports has no length unless edges jog there. Then it holds their tracks as any gap does. In
    `system-boundaries` the two edges into `Process` jog 30 past `admin`'s ports and `Process` starts 60 past them, as
    in layout 5.
  - An edge that ends on an including container whose run has ports only on the other side meets the container at a
    port of the run that no edge inside joins. In each alignment `Placement.BrandesKopf.PlaceFree` puts such ports at the
    left of the block of the next layer's first vertex in the alignment's direction, half the base value apart, and the
    container keeps its `portsSurrounding` free before them. In `agentflow/docs-agentflow-002` the edge from `writer`
    meets `reviewer` at the left of `ok`, which makes `reviewer` 231 wide, not 219. Layouts 1 to 3 and 18 probes of that
    case, with two and three such edges, a node beside `check`, the edge out of `check` instead of `ok`, other widths and
    spacings and the direction right, all get ELK's boxes. The end of the edge from `one` to `two` in
    `flowchart/docs-flowchart-101` lands where ELK's does too. Without ports on the other side the end is spread over the
    side as before, and with ports on its side it follows them, as `Ports.AfterFixed` says.
  - The S5 measure reaches agentflow 98.4% (189 of 192) and usecase 95.4% (103 of 108), from 95.3% and 86.1%, and changes
    no case of another type. The whole engine's same bends rise from 2,318 to 2,331 of 2,426 recordings. `admin` of
    `system-boundaries` is still 20 wider than ELK's, within the measure: the dagre port's compaction moves the lone
    port of `Support`'s edge to `Process` towards `Returns`' port, where ELK leaves it beside the other port into
    `Process`, and with them side by side the track rule of S6 splits the two jogs, closer than half of `admin`'s
    `edgeEdge` of 20, that ELK puts on one track. Layout 5, without that `edgeEdge`, gets ELK's box of `S1`.
- **Rules from the step of #422, size-aware compaction and edge straightening.** Each alignment's compaction is now
  section 4 of Rüegg, Schulze, Carstens and von Hanxleden, "Size- and Port-Aware Horizontal Node Coordinate
  Assignment" (GD 2015, LNCS 9411), in `Placement.BrandesKopf.Compactor`, where the dagre port's block graph compaction
  and `Straighten` were before. `PlaceFree` still places the free ports of the step above, after the compaction.
  - Algorithm 1's inner shift is each vertex's offset in its block, measured from the root's centre rather than the
    block's left border, so the ports of the links inside a block line up. Algorithm 2 places each block as close after
    the blocks before its vertices as each pair of neighbours' own sizes and separation allow, so blocks of different
    widths flow into each other. A neighbour in another class gives that class a shift.
  - The class shifts follow the erratum of Brandes, Walter and Zink, "Erratum: Fast and Simple Horizontal Coordinate
    Assignment" (arXiv 2008.01252, 2020): a class's shift counts the shifts of the classes it is moved against, resolved
    in a topological order of the classes. Algorithm 2 as printed keeps the least separation alone, which can overlap
    two classes. No recording and none of 400 random graphs of `mise run elk-diff` tells the two apart.
  - Algorithm 3's threshold: at a block's root, the place where its first link to the layer the alignment comes from
    runs straight, when the other end's block is placed, is a lower bound of the block's place; at its last vertex, the
    same for its first link to the next layer, when the root gave none. A link whose other end is not placed is queued,
    and after the class shifts `post_process` moves its block towards running it straight as far as the vertices
    beside the block's vertices allow. The threshold at the last vertex covers the rule above for a block of one vertex
    with no link to the layer its alignment comes from.
  - Three rules the paper leaves open came from the recordings. The roots are placed in the layers' order from the first
    layer, whichever way the alignment runs: from the alignment's first layer, the four
    `state/e2e-state-diagram-v2-nightly-check-basic-states-neo-look-*` cases, `flowchart/mermaider-agentdriver-mcp-1`
    and `er/mermaider-db-erd-25-release-notes` miss. A block counts as placed for a threshold once its placement has
    finished, not from its start, which places `flowchart/mermaider-agentdriver-work-1`. And `post_process` does not
    move a block that has a vertex at the end of its layer on the side it would move to: moving it outward misses the
    neo-look cases, `flowchart/mermaider-rfc-build-flow` and `flowchart/mermaider-agentdriver-mcp-1`. Picking a link by
    its port's place instead of edge order changes no case.
  - The measure reaches fc 98.1% (809 of 825), st 98.1% (308 of 314), cl 99.5% (411 of 413), er 100% (361 of 361), rq
    100%, agentflow 99.5% (191 of 192) and usecase 96.3% (104 of 108), from fc 96.7%, st 93.6%, cl 99.3%, er 98.6%,
    agentflow 98.4% and usecase 95.4% with the step above. In the measure, no case that passed misses but the
    shape-themes flowcharts 10, 20, 30 and 40, whose start node is 2 × 2 and sits 1 left of ELK's, and
    `usecase/e2e-usecase-nightly-check-02-system-boundaries`, which the step above placed. There the balanced result
    puts the dummy of the edge from `Order` to `Process` at 177.7, between its port at 179 and its end at 176.4, where
    ELK keeps it at 179, so the edge jogs twice, takes another track, and `admin` is 40 wider than ELK's. Of 400 random
    flat graphs of `mise run elk-diff 400 7 --engine S5 --nested 0`, 19 differ from ELK, from 30 before this step. The
    cases left are listed under #422.
- **Rules from #428's `CENTER` step.** S4 centres the ends of a `CENTER` node, as the S4 section says. Half the base
  value is also the space between a run's ports, so in
  `usecase/e2e-usecase-pr-check-themed-elements-default-theme` the edges from `Normal` and `note-0` cross into the
  boundary 12 apart, straight onto `Login`'s centred ends. With the rule and the compaction above,
  `usecase/docs-usecase-012` and `usecase/e2e-usecase-nightly-check-05-association-markers` get ELK's boxes, canvas and
  bends, and the measure reaches usecase 98.1% (106 of 108). `Fixtures/elk-placement.txt` lists
  `usecase/parser-usecase-019` under placement the rules do not give yet: ELK runs one edge from each actor straight
  onto the boundary's fixed ends, and the engine runs neither straight.

### S6 Edge routing

- **Algorithm.** Orthogonal routing. An edge whose ends line up runs straight. Any other edge runs from its port to the
  middle of the gap between the layers, across, and on to the other port: two bends. The probe puts the jog at the
  middle of the gap: 20 into a gap of 40. A long edge runs through its dummy nodes' positions, and jogs where they do
  not line up. Edges that jog in the same gap get separate tracks, `edgeEdge` apart, in an order without crossings
  where one exists.
- **Sources.** Sander, "Layout of Directed Hypergraphs with Orthogonal Hyperedges", Graph Drawing 2003, LNCS 2912, for
  routing segments between layers and ordering their tracks. The option reference for `elk.edgeRouting`, whose layered default is `ORTHOGONAL` on the layered algorithm page.
- **Measure.** Same bends, with ELK's node boxes and route ends given. It applies to the 1,653 cases with more than one
  layer.
- **Spike.** 82.9% (1,370 of 1,653), with the rule "0 bends when the ends line up, else 2". Of the 5,646 routes that
  are not self loops, 2,878 have 0 bends, 2,035 have 2, 715 have 4 and 18 have more. `e1` of `order-tie.txt` is one
  with 4: it jogs twice in one gap, on two tracks.
- **Floor and alternative.** 80%. Below it, the stage routes long edges as one straight run through their dummies'
  positions and adds the tracks of Sander's method only where two segments overlap.
- **Rules from the recordings.** Step 7 wrote `Routing`. `Placement` returns a `Placement.Geometry`, where each
  vertex is and the gap between each two layers, and `Routing` routes each link of an edge between neighbouring
  layers: straight on when its ends line up, else across on a track of the gap. The tracks are `Routing.Tracks`, which
  `Placement` also counts to size the gap. A gap of t tracks holds them `edgeEdge` apart and centred, so one track sits
  in the middle and three tracks of a gap of 80 sit at 20, 40 and 60, as in layout 4 of `routing.txt`. The engine's
  entry takes ELK's node boxes and route ends, ELK's layers and order as the S5 entry does, and each dummy where ELK's
  route crosses its layer. Three rules took it from fc 96.3%, st 92.9%, er 93.0% to the shares below.
  - An edge runs straight through a centre label narrower than 20, as S4's rules give.
  - Two jogs lie along each other when their runs are closer than half of `edgeEdge`, not all of it. In
    `state/e2e-state-diagram-v2-nightly-check-basic-states-neo-look-neo-theme`, `edge7` and `edge2` would run 17.4
    and 7.7 apart, and ELK routes each on one track. Only when both orders lay runs along each other is a jog split
    round the other, and the jog from the later vertex of the layer is the one split, whatever the edge order. Layouts
    4 and 5 of `routing.txt` and layout 3 of `order-tie.txt` show it. The split piece runs across to the middle of its
    two ends, on the tracks before and after the other jog. `flowchart/mermaider-flowchart-chained` is the one
    recording that splits the other jog, and nothing in its graph tells it apart from layout 5.
  - Step 11 found that two jogs whose runs do not overlap still take two tracks when one's run to its end and the
    other's run from its start would lie along each other, closer than half of `edgeEdge`. In the shape-themes
    flowcharts, such as `flowchart/e2e-flowchart-nightly-check-shape-themes-07-connect-all-shapes-with-each-other`,
    `n00`'s jog to `n22` ends 9.5 before its jog to `n33` starts, and ELK puts the jog to `n33` on the first track and
    the one to `n22` on the second. Two jogs that leave one node in opposite directions keep one track, as `a`'s do in
    `flowchart/docs-flowchart-083`, whose starts are 8.4 apart.
  - Of two overlapping jogs, the one whose order crosses fewer of the other's ends takes the earlier track. That
    predicts ELK's order on all 460 such pairs of the flat recordings whose counts differ. On a tie, the jog of the
    later vertex of the layer goes first, which fits 60 of the 79 tied pairs, as `edge5` before `edge1` in
    `state/docs-stateDiagram-001`.
  - `Routing` reaches fc 99.6%, st 100%, cl 100%, er 100% and rq 100% on flat graphs. The two flowchart misses are
    `mermaider-flowchart-chained` and an icon case where the layers the measure reads from ELK's boxes put a jog's
    track on its node's border. Routed on the S5 entry's own placement, 98.3% of the 3,384 routes between layers of
    the flat cases whose boxes pass S5 match ELK's points within 0.5 along the layout direction. The routes that do
    not are mostly long edges whose dummies S5 puts elsewhere across the layout direction than ELK, which S5's
    measure does not score, and fan-outs of three or more edges whose tied jogs overlap by a few units.

### S7 Self loops

- **Algorithm.** A self loop leaves and enters the node on the side that comes before its layer across the layout
  direction, which is the left in a graph laid out down. It has 2 bends. Several loops on one node nest, each 20
  further out, with their ends spread on the side. `self-loop.txt` shows both.
- **Sources.** Schulze, Spönemann and von Hanxleden (2014), for edges between ports of one node. The option reference
  for `elk.layered.edgeRouting.selfLoopDistribution`. The probe file `self-loop.txt`.
- **Measure.** Same bends on every self loop, with ELK's node boxes given. It applies to the 43 cases with a routed self
  loop.
- **Spike.** 83.7% (36 of 43). Every flat case passes, and 46.2% of nested ones. 49 of 57 loops have 2 bends, 6 have
  none and 2 have 4.
- **Floor and alternative.** 80%. Below it, the loops of a nested graph are routed after its container's border is
  fixed, on the side the probe shows for each case that misses.
- **Rules from the recordings.** Step 8 found that 5 of the spike's 43 cases were the measure's. `ElkInputGraph` ends
  an edge to a container on the container's first leaf, so an edge from a container to that leaf counted as a self
  loop. The measure now takes only an edge given the same node as its source and its target, and applies to 38 cases,
  on which the spike reaches 94.7% (36 of 38). `SelfLoops` is the stage, and also reaches 94.7%: 100% of the 30 flat
  cases and 6 of the 8 nested ones. It routes every loop with 2 bends on the side before its node, which is the left in
  a graph laid out down or up and the top in one laid out right or left, and routes the loops of a container from the
  container's box. These rules give ELK's points within 0.5 on all 34 loops of the flat recordings.
  - The 2k ends of a node's k loops are spread (s − 24) / (2k + 1) apart on the side of length s, the first loop's two
    in the middle and the last loop's outermost. Each loop starts at the end with the lesser coordinate. In layout 2 of
    `self-loop.txt` the two loops of a node 40 high end at 27.2, 30.4, 33.6 and 36.8 from its top's 12. The 24 is twice
    `portsSurrounding`, where an edge between layers takes 20.
  - A loop runs out half of the spacing base of the graph that holds its node, 20 at the root and 12 in a container
    whose base value is 24, as `D1` and `D` of `flowchart/e2e-flowchart-visual-check-should-render-self-loops` show.
    Each further loop runs out that far beyond the one before and its labels.
  - A loop's sized labels sit outside it, each ending 4 from it, one after another along the side in the order of the
    edge's labels, the stack centred on the node, as the four loops of
    `state/mermaider-compat-state-multiple-self-loops` and the centre, tail and head labels of
    `class/mermaider-i86-self-relation` are. When the stack is longer than the node, the node's layer grows by half the
    difference on each side, as in layout 3 of `labels.txt`.
  - The 2 misses were one graph recorded twice, `state/parser-statediagram-v2-028` and
    `state/e2e-state-diagram-v2-pr-check-v2-a-compound-state-should-be-able-to-link-to-itself`, where ELK takes the loop
    of the container `Active` from its bottom round its right side to its top, with 4 bends. The probe file
    `container-loop.txt`, 13 variants of that graph, gives the rule, which `SeparateRuns.RoundLoops` and
    `SelfLoops.Round` follow (#708). ELK routes a loop round its node only when the node is an `IncludeChildren`
    container whose border an edge crosses. Without such an edge, with an edge that only ends on the container, and on
    the `SeparateChildren` containers of `state/parser-statediagram-019` and `state/parser-statediagram-colorindex-010`,
    the loop stays on the side before, as above. The label does not change the route.
  - Such a loop leaves the side after the container's layer and enters the side before it, as an edge from the
    container to itself in the next layer would. It passes the side after the container across the layout direction
    when an edge enters the container, the right in a graph laid out down, and the side before when edges only leave
    it. Layouts 10 and 11 show the same laid out right.
  - On a side where other edges meet the container, the loop's end follows the last of them by half the container's
    base value, 12. On a side without, it sits halfway between the start of the container's content and the loop's end
    on the other side: a child 40, 60, 100, 136, 200 or 300 wide puts it 16, 21, 31, 40, 56 or 81 past the padding. The
    ends of k loops on one side are 12 apart, those of a side without other edges centred on that halfway point.
  - The loop runs out the half base of the container's parent, 20 at the root, past the container on a side without
    crossing edges, and 10 further on a side with them, past the room the crossing edges keep beside a container. Its
    segment beside the container is 20 and half its widest label beyond it, and its labels are centred on that segment
    and on the container. Each further loop runs 20 beyond the one before and its labels. The container's layer grows
    by 20 on each side for each loop.
  - The S7 entry of the stage measures routes the loops on ELK's boxes without `SeparateRuns`, so it does not give a
    loop its fixed ends and still misses the two cases. The whole engine draws both as ELK does, and the measures "E Whole
    engine" and S5 count them.
  - Layouts 7, 8 and 10 still differ from ELK inside the container: the run of a container with two children, one of
    which no edge reaches, and the header of a container laid out right. The loops follow the engine's box there.

### S8 Labels

- **Algorithm.** A centre label is the dummy node of its layer, and the edge runs through it, as `edgeLabels.inline`
  says. Its box is centred on the edge's run in that layer. In `label-layer.txt` the label of `e1` is centred on the
  run at x 137. A head or a tail label is placed at its end of the route, at the place the step learns from the probe
  on the 36 and 34 class cases that have them. mermaid's glue then moves the end labels, as
  [the glue](#how-elk-routes-are-drawn) describes.
- **Sources.** Gansner et al. (1993), which gives an edge label a virtual node in the middle of its edge. The step names
  the section it follows. The option
  reference for `edgeLabels.placement` and `edgeLabels.inline`. The probe file `label-layer.txt`.
- **Measure.** Label boxes: every centre label's box overlaps ELK's by 80%, with ELK's routes given. It applies to the
  815 cases with a sized centre label.
- **Spike.** 66.4% (541 of 815). The spike centres the label on the middle segment of ELK's route. It does not know the
  label's layer, so it misses when the run through the label's layer is not the middle segment.
- **Floor and alternative.** 60%. Below it, the label is placed on the longest segment of its route in the label's
  layer.
- **Rules from the recordings.** Step 8 wrote `Labels`. Its entry takes ELK's routes, and ELK's layers, order and node
  boxes as the S6 entry does. It reaches fc 96.6%, st 88.1%, cl 100%, er 99.6% and rq 100%, 97.9% (809 of 826) of all
  types and every one of the 686 flat cases. These rules give ELK's box within 0.5 for every centre, head, tail and
  loop label of the flat recordings but one, which the stacking rule below then also fits.
  - The label's dummy is the middle one of the edge's dummies, the earlier of the two middle ones when they are even,
    counted from the end the edge leaves in the layering. That holds for all 102 flat edges with two dummies or more,
    reversed or not, and layout 1 of `labels.txt` shows it.
  - Along the layout direction the label is centred on its layer with the head and tail labels of the layer's nodes. In
    `class/docs-classDiagram-023` the layer of `Ticket` and `Course` starts with their head labels at 153.5 and ends at
    267, and the label of `Galaxy` to `Star` is centred at 210.25. In a nested graph the layer also holds each cluster
    whose leaves all lie in it, as in `state/mermaider-state-notes`. `Placement` centres the label's dummy the same way.
  - Across it the label starts ⌈w⌉ / 2 before the edge's run in a graph laid out down or up, and (⌈h⌉ + 1) / 2 before it
    in one laid out right or left. That is exact for all 1,784 centre labels of the flat recordings.
  - A head or a tail label starts 5 after its end of the route across the layout direction, and sits 4 from the node
    along it, on the route's side, as in `class/parser-classdiagram-036`. A label that would overlap an earlier one of
    the same side of the node, in edge order, sits beyond it. In
    `class/e2e-class-diagram-pr-check-2-should-render-a-simple-class-diagrams-with-cardinality-3` the two head labels on
    `C2` end 7 apart, and the second sits 28.5 further out. `Placement` sizes the layer's room for the stack, as layout 4
    of `labels.txt` shows.
  - A label without a size gets the empty box at 0, 0, as ELK gives it.
  - The 17 misses are nested. There the layers the measure reads from ELK's boxes do not match the layers ELK placed
    the label in, because clusters and their borders share them, so they wait for S9. These rules also raise S5 on flat
    graphs from 97.1% (1,798 of 1,852) to 97.5% (1,806).

### S9 Nested graphs

- **Algorithm.** A container with `IncludeChildren` is laid out in one run with everything inside it. Its leaves share
  the layering of the whole run. Each cluster's nodes stay contiguous in each layer, and its edges are kept inside its
  border. The border is the children's box grown by the padding and the header, and grown to `MinimumSize`. A container
  with `SeparateChildren` is laid out first on its own, with its own direction, and then placed as one node of its
  parent's run. An edge that crosses a border enters the container through a point on its border. As the option
  reference says of `mergeHierarchyEdges`, the edges that cross a border use as few such points as possible.
- **Sources.** Sander, "Layout of Compound Directed Graphs", technical report A/03/96, Universität des Saarlandes,
  1996. Forster (2002), for ordering with clusters. The option reference for `elk.hierarchyHandling`, `elk.padding`,
  `nodeSize.constraints` and `nodeSize.minimum`.
- **Measure.** Cluster boxes: every cluster's box overlaps ELK's by 80%, with its children's boxes given. It applies to
  the 487 cases with containers. The nested shares of S2 and S3, 58.5% and 76.8%, are this stage's other measures.
- **Spike.** 69.8% (340 of 487), with the box of the children grown by the container's `elk.padding` and to its
  `nodeSize.minimum` width. ER reaches 100%, class 93.0%, flowchart 50.9% and state 59.0%. Flowchart and state are
  also the types with the most hierarchy-crossing edges and edges that end on a container: 86 and 43 flowchart cases,
  40 and 82 state cases.
- **Floor and alternative.** 65%. Below it, every container is laid out on its own first, as `SeparateChildren` is,
  and its border points are fixed before its parent's run.
- **Rules from the recordings and the probe.** Step 9 found that ELK does not layer an `IncludeChildren` cluster in
  one run with its parent. The probe file `clusters.txt` shows it. `Hierarchy` is the stage. It lays out each node
  with children as a run of its own, the alternative above, and the rules below took the nested shares of S2 from fc
  56.1%, st 34.2%, cl 91.7% and er 83.3% to fc 99.3%, st 99.4%, cl 100% and er 100%.
  - A cluster is one node of its parent's layers. In layouts 1 and 2 the leaf beside a cluster takes the cluster's
    layer, not the layer of the cluster's first leaf.
  - An edge that crosses a cluster's border enters its run through a port. The port of an edge that enters sits in a
    layer of its own before the run's first layer, and the port of an edge that leaves in one after its last, so a
    port pulls the nodes it joins to the border. In layout 7 the node `V`, whose only edge leaves the cluster, shares
    the last layer with the end of a path of three. The nodes no port joins start at layer 0, as `I` and `P` do in
    layout 10. The network simplex of S2 ranks each run, the ports as two vertices every child follows or precedes by
    an edge of weight 0. An edge that ends on a cluster ends on it in the parent's run and enters the cluster's run
    through a port.
  - The edges that cross a border from one node share one port, as the option reference says of
    `mergeHierarchyEdges`. In `flowchart/mermaider-spec-flowchart-nested-subgraphs` the two edges from `LB` into
    `Outer` share one, so `Inner2` and `Inner1` tie and keep their model order.
  - In a run, a vertex's barycenter takes the place of each edge's port on a cluster, not the cluster's centre. The
    ports of a side are in the order of their ends inside, then the edges that end on the cluster itself. In
    `flowchart/e2e-flowchart-pr-check-3-layout-elk-subgraphs` `Backend` comes before `Auth` because its edge leaves
    `Frontend` first, and in `flowchart/parser-subgraph-038` and `flowchart/parser-subgraph-040`, one graph in two
    model orders, `a`, whose edge enters `B`, comes before `b`, whose edge ends on `B`. The runs are ordered from the
    root down twice, so the second pass knows the order inside each cluster.
  - The components of a `SeparateChildren` container are each laid out alone, top-aligned, and packed in rows the
    base value apart. A row takes components while its width stays within 1.6 times the root of their total area, or
    the widest. Layout 13 and a probe of 2 to 9 boxes 100 square, packed 2, 2 + 1, 2 + 2, 3 + 2, 3 + 3 and 4 + 4 + 1,
    show it, as do the regions of `state/docs-stateDiagram-017`. In `state/parser-statediagram-colorindex-001`,
    `Kernel` is a component of its own, so it does not push `Firmware` down. These rules took state's nested layering
    from 58.2% to 99.4%. Every state miss before them had a separate container, which step 10 was to take up.
  - The cluster's box is its children's box grown by its padding, by its header's height and 5 above the children, and
    to its minimum width, as for graphs without edges. Given ELK's boxes of the children it reaches fc 97.5%, st 86.0%,
    cl 100% and er 100%. Most of the state misses are separate containers whose regions ELK packs.
  - S2 and S3 read a nested graph's layers and order from `Hierarchy.Sketch`, a first placement that stands in for S5
    until step 11: each run's layers the base value apart, each node at the side of its layer its edges face, and each
    layer's vertices side by side and centred.
  - Ordering reaches fc 73.9% and st 92.2% of nested cases, from 59.8% and 92.2%. The flowchart misses are mostly ties
    inside a cluster. There ELK does not break a tie in model order. Three sinks of one node come `t3 t1 t2` and three
    sources of one node `n3 n2 n1`, layouts 14 and 15, and a probe of 2 to 12 sinks gives one fixed order for each
    count, each new node put somewhere into the order before. The four sources of `flowchart/mermaider-db-flow-04-composing`
    come `R3 R1 R2 R4`, as four sinks do in the probe. No seeded shuffle of `java.util.Random` or random key per node
    tried gives those orders. As under S3, the option reference's `randomSeed` may be where they come from.
- **Rules from step 10.** `SeparateRuns` lays out a graph with a `SeparateChildren` container whose edges each join two
  children of one node. Each container is a run of its own, deepest first, after Sander (1996), and the run goes through
  S1 to S8 as a flat graph. The container is then one node of its parent's run, and an edge that ends on it ends on that
  node, as in `state/docs-stateDiagram-011`. The measure "E Whole engine" scores it on the 124 calls of flowchart, state
  and ER with an edge and a separate container, less the flowchart case that asks for `elk.rectpacking`. It reaches
  86.3% (107 of 124): fc 94.1% (16 of 17), st 84.8% (89 of 105) and er 100% (2 of 2). These rules took it from 63.7%.
  - A separate container is laid out in its own direction and spacing. Its components are each laid out alone and packed
    in rows by `Hierarchy.Pack`, which spaces a row's components by their count, so that an empty divider 0 wide is
    still the base value before the region after it, as in `state/fuzz-0d9d473878ae5176`.
  - A separate container does not have the root's `considerModelOrder.strategy`, so ties there do not go in model
    order. Parallel edges between two nodes go in the reverse of their edge order, in S3 and in S4, in every layout of
    the probe file `separate.txt` and in `state/parser-statediagram-015`. Layout 3 sets the option on the container and
    gets edge order back. Sinks and sources of one node come in the orders step 9 found inside clusters, `t3 t1 t2` for
    three sinks in layout 12, which the engine does not reproduce.
  - A side's ends are spread by an inset of twice `portsSurrounding` less a tenth of the base value: 20 at the root and
    21.6 in a container whose base is 24, as layouts 7 to 11 show for widths 60, 136 and 200, and 0 without
    `portsSurrounding`. A lone end on a short side sits half of it from the side's start, 10.8 on a state's start circle.
  - An `IncludeChildren` container beside a separate one, such as the group of a state's note, is laid out as a run of
    its own in model order, its components in shared layers and its children `nodeNode` apart when it has no edges, as
    in `flowchart/e2e-flowchart-visual-check-3258-should-render-subgraphs-with-large-nodespacing-and-rankspacing`. An
    edge into it ends on it in the parent's run and goes on along its last segment to the node inside, as the edge to
    the note of `state/e2e-state-diagram-nightly-check-default-theme` does. The rules of S5 for nested graphs replace
    this with a port of the container's run. Step 11 lays out a graph whose containers
    all include their children with these runs too, under the rules of step 11 below.
  - The S9 measure takes the engine's box of each cluster of a graph `SeparateRuns` lays out, moved so that its
    children start where ELK's do, because a container also holds the routes and labels of its run. Jogs and labels
    beside the children make `Configuring` of `state/parser-statediagram-015` wider than its children. That took S9
    to st 100% and kept fc at 97.5%.
  - Of the 17 misses, 6 are Brandes–Köpf placements of the root's run that differ from ELK's: the four redux themes of
    `state/e2e-state-diagram-v2-nightly-check-redux-theme`, and `state/parser-statediagram-019` and its v2. Two are
    `state/parser-statediagram-014` and its v2, where ELK's route holds a jog less than 0.1 long. The other 9 were not traced
    one by one. Four miss on the order of a layer: the two fork cases, where ELK puts `State3` before `State2`,
    `state/e2e-state-diagram-v2-nightly-check-should-render-edge-labels-correctly` and `flowchart/docs-flowchart-103`.
- **Rules from step 11.** `LayeredEngine.Run` sends a nested graph to `SeparateRuns` whenever `SeparateRuns.Fits`
  holds, that is when no edge crosses the border of a `SeparateChildren` container or reaches a container's child from
  inside it, whatever its containers' hierarchy. That is 425 of the 432 recorded nested calls with edges. The other 7
  go through S1 to S8 as if flat, with each edge on the leaves `LayeredGraph.LeafOf` gives, and none of them matches
  ELK. Three rules of an `IncludeChildren` container came from the recordings where the edges from outside run on into
  it. With the S6 rule of step 11, they took the nested calls that fit from 59.5% (253 of 425) to 70.1% (298) "All four":
  - The edge meets the container across from the centre of the node inside, not at an end `Ports` spreads over the
    side, and runs straight on to that node, as in `flowchart/e2e-conf-and-directives-pr-check-no-config-use-default`.
    `SeparateRuns` fixes the end with `LayeredGraphEdge.SourceOffset` or `TargetOffset`, and `Ports` keeps it.
  - The node inside sits against the side of its layer the edge comes from, as a node whose only edges come from the
    layer before does in a flat graph. `B` and `C` of the same case, 36 and 45 high, both start at the top of their
    layer. `LayeredGraphNode.EnteredFromOutside` and `LeftToOutside` carry it into the container's run.
  - The container keeps its own `edgeNodeBetweenLayers`, 30, from the gap such an edge crosses, where the root keeps
    20, so the gap is 50 with or without a jog. The case above and the collapsed subgraphs of
    `flowchart/e2e-flowchart-nightly-check-redux-color-subgraphs-03-should-render-collapsed-subgraph-containers` show it.
    An edge that ends on the container's border does not move it: the gap from `Active` to `SomethingElse` in
    `state/e2e-state-diagram-nightly-check-default-theme` stays 40. `LayeredGraphNode.TrackSpacing` carries it. The
    rules of S5 for nested graphs replace this with a constant 10 beside the container, which counts as part of it on
    the side the edge leaves.
- **Crossings of nested graphs, from the spike of the order of a container's ports.** `mise run layout-quality`
  writes `.artifacts/layered-layout/quality.md` from `LayoutQuality` in the conformance tests: for every recording,
  third-party cases included, the edge crossings, edge length, bends and canvas area of ELK's layout and the engine's.
  A crossing is a pair of different edges whose routes have two segments that cross at a point inside both, each
  segment's ends more than 0.5 from the other's line, so shared trunks and touching ends do not count. On the 656
  nested recordings at the time of the spike, the engine drew more crossings than ELK on 37, as many on 612 and fewer on
  7: 301 against 123, or 178 extra. Third-party nested recordings held most of them, 230 against 85. Edge length was
  667.8 thousand pixels against ELK's 630.5, and area 215.1 million square pixels against 211.2. The 2,404 flat
  recordings drew 293 crossings against 243.
  - Where they arise. `quality.md` puts each crossing in the run of the innermost cluster whose box holds its point.
    Between two edges that end on or inside one container of a run, at the same end, the engine drew 240 crossings
    against ELK's 37, 203 extra. Inside a container's border, between an edge that crosses it and the edges inside,
    it drew 9 against 45, 36 fewer. Between containers and leaves in a run otherwise it drew 8 extra, between the
    children of one container 1 and between the root's leaves 2. By case, the 31 recordings whose layers differ from
    ELK's first hold 61 of the 178.
  - Why. `SeparateRuns` lays out each container's run before its parent's. The run's ports sit in a first and last
    layer of their own that its sweeps order as freely as any other, so the ports follow the children inside. The
    parent's run then meets the container as one vertex. `Ordering.Offsets` gives each link the place of its port in
    a barycenter, but the bilayer count that picks the kept order does not see the ports, so two links into one
    container never count as crossing, and the parent cannot change the ports' order. ELK orders the ports by the
    outside and pays for it inside the border, where it has 45 crossings to the engine's 9.
  - The spike `NestedOrderSpikes` lays out each recording again through an internal seam of `SeparateRuns.Run` and
    `Ordering.Run`, `Ordering.PortOrder`, whose default is the engine's own order. `mise run layout-quality
    --experiments` writes `.artifacts/layered-layout/nested-order.md`. The ranks of B to I are, for each port, where its
    edge runs outside the container in the layout before: across the layout direction, the last place the route held
    before it turned towards the port. That is the place of the link's other vertex in the parent's run's neighbouring
    layer.

| Approach | More crossings than ELK | Equal | Fewer | Extra crossings | Length | Area | Kept matches | New | Time |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Today's engine | 37 | 612 | 7 | +178 | 667.8 | 215.1 | 495 of 495 | 0 | 1.0 |
| A. Ports ranked by the model order of their outside ends, kept | 40 | 609 | 7 | +223 | 680.0 | 216.8 | 484 | 3 | 1.0 |
| B. Ports ranked by their outside ends in today's layout and kept, one more pass | 25 | 621 | 10 | +55 | 656.2 | 214.1 | 495 | 2 | 1.8 |
| C. B repeated up to 6 times while crossings fall, the last pass kept | 25 | 621 | 10 | +53 | 656.3 | 214.0 | 495 | 2 | 1.7 |
| D. C with the pass of fewest crossings of the whole layout kept | 25 | 621 | 10 | +52 | 654.6 | 214.0 | 495 | 2 | 1.7 |
| E. B with the ranks as the ports' start order only, not kept | 32 | 617 | 7 | +149 | 661.4 | 214.7 | 495 | 0 | 1.5 |
| F. B for each container only where the whole layout's crossings fall | 24 | 622 | 10 | +52 | 655.8 | 214.1 | 495 | 2 | 3.8 |
| G. Today's ports, each run's kept order picked by crossings counted at the ports | 36 | 613 | 7 | +143 | 661.3 | 214.4 | 495 | 0 | 0.7 |
| H. B and G | 24 | 622 | 10 | +45 | 653.1 | 213.7 | 495 | 2 | 1.6 |
| I. H repeated as D repeats B | 24 | 622 | 10 | +45 | 653.5 | 213.7 | 495 | 2 | 1.7 |

The rows are the 656 nested recordings. Length is in thousands of pixels and area in millions of square pixels. Kept
matches are the 495 recordings that match ELK on all four measures today and still do, and new those that match only
with the approach. Time is the time of laying out the nested calls one after another, as a multiple of today's 87 to
102 ms in one run each, and includes the spike's own count of the whole layout's crossings. On the 2,404 flat
recordings every approach draws what the engine draws today, because a flat graph has no ports.

- **What did worse.** A, the model order of the outside ends, which `SeparateRuns.ByOutsideEnds` uses for a container
  without edges of its own, is worse than today: 16 recordings gain crossings and 11 that match ELK today stop
  matching, among them the agentflow cases of every container kind and `usecase/docs-usecase-023`. Model order does not
  stand for the parent's order. E shows that the ports must keep the outside order through the sweeps: as a start
  order only, the sweeps of the container's run put them back after the children, and it keeps 149 extra. G alone
  changes little: it only picks among the orders the parent's sweeps produce, and the ports still follow the children
  inside. More passes, C and D, and a choice per container, F, gain at most 3 crossings over B at up to twice B's time.
- **What helped.** B removes 123 of the 178 extra crossings with one more pass, makes no recording worse than today and
  makes 27 better. H, B with G's count in both passes, removes 133 and makes 29 better and none worse. Fixing the
  ports moves crossings inside the border, 34 more than ELK there under B, and G's count lets the parent's run avoid
  most of them, 8 under H. Both keep all 495 matches and add two,
  `flowchart/e2e-flowchart-visual-check-56-handle-nested-subgraphs-with-outgoing-links-3` and
  `flowchart/ms-microsoft-entra-pocadvisor-3`. Same order goes from 583 to 582 recordings under H, and the one that
  loses it did not match ELK before. H draws fewer crossings than B on 9 recordings and more on one,
  `flowchart/ms-microsoft-hve-core-7`, 20 against 9, because G's count changes the first pass's order and with it the
  second pass's ranks. Of the 45 extra crossings left under H, 23 are in recordings whose layers differ from ELK's
  first, such as `flowchart/ms-microsoft-scope-8` and `flowchart/ms-azure-kars-1`, which S2 and not ordering decides.
- **Not tried.** Forster (2002) orders an `IncludeChildren` container's children in one sweep with its surroundings,
  each cluster kept contiguous, as this section first proposed. It needs one layering of the whole hierarchy, and step 9
  found that ELK layers each cluster in a run of its own, which took the nested shares of S2 to 99% and more, as the
  rules above say. H reaches the same aim, the ports in the order of the outside, without giving that up. A step before
  this spike tried thirty random restarts of `Ordering.Sweep` and a transposition with one equal swap of look ahead: on
  nested recordings they took the extra crossings from 116 to 92, by a text search for `subgraph` rather than this
  measure's split, so more search in one run does not reach the ports.
- **Recommendation: build H.** In `SeparateRuns.Run`, after the bottom-up pass, when some container's run has two ports
  whose order differs from the order of their links' other vertices in the parent's run, lay out every run again,
  bottom up, with each container's `In` and `Out` ports ranked by the place of that vertex in the parent's run and
  kept through the sweeps, as `Ordering.PortOrder` does in the spike. `Ordering`'s count of the kept order counts each
  link at its port's place on a node with fixed ends, as `Ordering.Offsets` ranks the ports, with the accumulator tree
  of Barth, Jünger and Mutzel (2004) over a slot per port rather than the spike's count pair by pair. It touches
  `SeparateRuns.cs` and `Ordering.cs`, tests in `tests/SplashTheMusical.Tests/Layout`, this section, and the
  `Fixtures/elk-*.txt` entries, ledgers and `corpus/l4` outcomes of the recordings it changes. Its size is m, about
  300 to 500 changed lines, the most of them tests. The trigger keeps the second pass to graphs with such ports and
  must be scored against H's numbers, which run the second pass on every nested graph.
- **Gain.** Against the goal of matching ELK's picture the gain is small: two more nested recordings match, 497 of 656,
  and none is lost. The nested misses left are mostly boxes (68), order (57) and layers (31), which H does not address.
  Against the goal of a layout no worse than ELK's, it is the change to build: the extra crossings of nested recordings
  fall from 178 to 45, the recordings with more crossings than ELK from 37 to 24, the excess edge length over ELK from
  37.3 to 22.6 thousand pixels and the excess area from 3.9 to 2.5 million square pixels, for at most one more layout of
  a nested graph. On the named cases it takes `flowchart/ms-microsoft-hve-core-7` from 34 crossings to 20 against ELK's
  11, `flowchart/ms-azure-samples-durable-task-extension-for-agent-framework-1` from 19 to 9 against 1, and
  `flowchart/ms-azure-samples-chat-with-your-data-solution-accelerator-1` from 35 to 19 against 15. B alone, about half
  the size, removes 123 of the 178.

### S0 Components

- **Algorithm.** Each connected component is laid out on its own, and the components are placed side by side across
  the layout direction, in the model order of their first nodes, `nodeNode` apart. `components.txt` shows two
  components 40 apart, aligned at the top. The option reference gives `separateConnectedComponents` as true by default
  for the layered algorithm.
- **Sources.** The option reference for `elk.separateConnectedComponents`. The probe file `components.txt`.
- **Measure.** Same component order: the root's components follow each other across the layout direction in ELK's
  order. It applies to the 378 disconnected cases.
- **Spike.** 95.8% (362 of 378). Class misses 9 of its 88 cases, the most of any type.
- **Floor and alternative.** 90%. Below it, the components are packed in rows by size.
- **Rule from the recordings.** Step 3 found that a component's place is not its first node's. It is the least model
  index of its leaves that no edge enters, or of all its leaves when each has an incoming edge. In
  `class/parser-classdiagram-090`, the component `Class09 → Class1 → Class02` comes last although `Class1` is the
  first node, because its only source, `Class09`, is the last. The rule reaches 99.5% (376 of 378). The two misses are
  the large ER cases `er/mermaider-db-erd-19-docset` and `er/mermaider-db-erd-20-content`. `ConnectedComponents` is the
  stage.
- **Graphs without edges.** 639 recorded cases have no edge. In each, the children of the root, or of a container laid
  out on its own, are components of one node each. They form one layer in component order, `SpacingBase` apart across
  the layout direction, each centred on the layer along it, 12 from the canvas's edge. The children of an
  `IncludeChildren` container follow the same rule in model order, `NodeNode` apart. A container's box is its children's
  box grown by its padding, by its header's height and 5 above the children when the header is higher than 0, and to its
  `MinimumSize` width around the children. `EdgeFreePlacement` is the stage. It passes "All four" on 636 of the 639
  cases (99.5%): all 564 flat ones and 72 of the 75 nested ones. The three misses are the agentflow container with
  `elk.rectpacking`, `er/parser-subgraph-016`, where ELK puts a container between two leaves that come before it, and
  the state regions of `state/e2e-state-diagram-v2-nightly-check-should-align-dividers-correctly`, which ELK stacks
  along the direction.
- **Step 11.** The children of a `SeparateChildren` container other than the root are packed in rows by
  `Hierarchy.Pack`, as `SeparateRuns` packs a separate container's components, each at the start of its row. ELK stacks
  the empty divider of a state's concurrent regions above the region in `state/fuzz-0064da32fd6cb3d4` and 10 more fuzz
  cases, because the two do not fit one row. That took state's graphs without edges from 81.3% to 100%, and the
  dividers case above with them.

### The whole engine

The engine's assembled measure is the comparer's "All four", with no stage held still. The dagre port reaches 15.8% of
the recordings on it and Mermaider's `Sugiyama` reaches 12.1%, in the baseline `mise run baseline` wrote when this design was written. The last
engine step
must reach 85%.

Step 11 assembled the stages in `LayeredEngine.Run`, as [S9's rules of step 11](#s9-nested-graphs) say, and
`mise run baseline` scores the engine beside the two others on every recording. On the 2,424 recordings of mermaid
12.3.0 at that step, the share of each that passes "All four":

| Type | Cases | dagre port | `Sugiyama` | Layered engine |
|---|---:|---:|---:|---:|
| flowchart | 837 | 16.1% (135) | 19.0% (159) | 85.5% (716) |
| state | 324 | 0.9% (3) | 1.5% (5) | 78.4% (254) |
| class | 415 | 19.3% (80) | 0.0% (0) | 96.6% (401) |
| er | 362 | 22.9% (83) | 14.1% (51) | 90.9% (329) |
| requirement | 180 | 12.2% (22) | 0.0% (0) | 90.6% (163) |
| agentflow | 194 | 19.1% (37) | 29.9% (58) | 91.2% (177) |
| usecase | 112 | 7.1% (8) | 10.7% (12) | 78.6% (88) |
| **Total** | 2,424 | 15.2% (368) | 11.8% (285) | 87.8% (2,128) |

The baseline counts the 3 flowchart cases and the 1 agentflow case of `elk.box` and `elk.rectpacking`, which the scope
leaves out. `ElkEngineEntries.Assembled`, which `ElkEngineEntriesTests` holds to the step's targets, leaves them out:
fc 85.9% (716 of 834), st 78.4%, cl 96.6%, er 90.9%, rq 90.6%, and 88.1% (1,863 of 2,115) over the five types. Flat
calls reach 91.8% and nested ones 73.7%. `engine-failures.md`, which `mise run baseline` writes beside the baseline,
names the first difference of each case the engine fails. The largest groups left are the shape-themes flowcharts,
whose long edges' dummies Brandes–Köpf places elsewhere than ELK, the nested calls whose ordering across a cluster's
border ELK does otherwise, such as the `C G` order of the theme flowcharts of `flowchart/e2e-flowchart-visual-check-*-theme-*`,
and orders of the full engine that cross less than ELK's, as the eleven requirement cases where ELK keeps `test_req`
before `test_entity`.

Running the stages together showed three interactions the held measures could not: the tracks of jogs whose runs do
not overlap (S6), the packing of a separate container without edges (S0), and the ends, sides and spacing of an
`IncludeChildren` container that `SeparateRuns` lays out as one node (S9).

## How a module chooses the dagre port or the engine

mermaid.js's flowchart renderer, `flowRenderer-v3-unified.ts`, sets `layoutAlgorithm` from
`getRegisteredLayoutAlgorithm(config.layout)` in `rendering-util/render.ts`. The registered names are `dagre`,
`swimlane`, `cose-bilkent`, `elk`, and `elk.stress`, `elk.force`, `elk.mrtree`, `elk.sporeOverlap`, `elk.box` and
`elk.rectpacking`. A name that is not registered falls back to `dagre` with a warning. `elk` is ELK layered.

STM's flowchart, state, class, ER and requirement modules read the resolved `layout` once in their layout step, through
one core helper, `GraphLayoutChoice`:

| `layout` | Engine | Diagnostics |
|---|---|---|
| a name a host's registered `ILayoutEngine` answers to, `dagre` and `elk` included | The host's engine, through `FlowchartElk.LayOutWith` | none |
| `elk`, the default, and `elk.box` | The layered engine, through the ELK glue | none |
| `dagre` | The dagre port, through `FlowchartDagre` as today | none |
| any other ELK name, `swimlane` or `cose-bilkent` | The dagre port | A warning that STM lays out the name with dagre |
| a name mermaid does not register | The dagre port | The warning mermaid.js logs |
| `elk` with a `config.elk` value outside the [scope](#scope) | The dagre port | A warning that names the value |

Each module gets a second layout class next to its `*Layout`: `FlowchartElk` holds the glue, as `FlowchartDagre` holds
mermaid's dagre glue, and state, class, ER and requirement call it as they call `FlowchartDagre` today. Their shared
layout step, `GraphDrawing.Draw`, asks `GraphLayoutChoice.HostEngine` for the first row of the table before the others,
as `FlowchartModule.Layout` does.

### A host's engine

The layered engine does not implement `ILayoutEngine`, and the built-in engines are not reached through it. A host's
engine is. These are the decisions, made on 2026-11-29 as defaults the owner asked for, each with what it costs to
reverse:

1. **The built-in engines keep their own glue.** `elk` and `dagre` go through `FlowchartElk` and `FlowchartDagre`
   with no conversion through `LayoutGraph`, so with no host engine every corpus SVG is byte for byte what it was and
   no `render` or `layout` row of `mise run bench` grows. The only work added to their path is one name lookup in an
   empty list. Reversing it would add a conversion each way to every render.
2. **`GraphLayoutChoice` has one more outcome.** A registered engine that answers to the resolved `layout` lays the
   diagram out, before every other row of the table, so an engine registered as `dagre` or `elk` replaces the
   built-in. A `flowchart-elk` diagram, whose detector sets `elk`, goes to an engine named `elk`. Reversing the
   replacement is one name check in `GraphLayoutChoice.HostEngine`.
3. **`LayoutGraph` is widened.** It carries what the dagre glue and the engine's `LayeredInput` carry and what
   Mermaider's `Sugiyama` takes in `LayoutGraph`, `LayoutNode`, `LayoutEdge`, `LayoutSubgraph` and `LayoutOptions`:
   `LayoutGroup`s with their members, title size, padding, direction and the box the engine gives each; each edge's
   `LayoutLabel`s, centre, head and tail, with their sizes going in and their centres coming out; its route in
   `Points`, its `MinLength`, whether it is `Invisible`, and the group whose border it ends on in `SourceGroup` and
   `TargetGroup`; the `Direction`, `NodeSpacing` and `RankSpacing`; the `SameRank` pairs, which STM fills from the
   entry nodes `elk.keepEntryNodeOnTop` puts on the first rank; and a node's `Outline`, sampled from its shape's
   intersect at 24 angles, or null for a box. It broke the public API of the alpha packages once. Narrowing it again
   breaks it again for every host engine.
4. **One piece of core code serves the five types.** `FlowchartElk.LayOutWith` builds the graph from the `ElkGraph`
   that `FlowchartElk.Input` makes from the measured nodes and edges, the graph mermaid.js gives ELK layered, calls the
   engine, turns its absolute coordinates into a `LayeredLayout` and draws it with `FlowchartElk.DrawPlaced`.
   `DrawPlaced` is `Draw` without the changes mermaid's ELK renderer makes to ELK's result, its frames, anchors,
   terminals and labels, and without its line jumps, so the drawing is where the engine put it. An edge keeps its own
   curve. Route points inside an end's box are left out before the output step adds the ends' centres and clips at their
   outlines, so a route may run between centres or between borders. Reversing it would need a builder per type.
5. **The site config makes an engine the default.** `layout` in `MermaidOptions.SiteConfig` names it for every diagram,
   and `LockedKeys` with `layout` stops a diagram changing it. The style cache keys its entries by the resolved config,
   which holds `layout`, so two engines of one `Mermaid` never share a cached layout value, as
   `HostLayoutEngineTests.TwoEnginesOfOneInstanceNeverShareALayout` shows.
6. **The limits hold.** `MaxNodesAfterLayout` counts the graph's nodes and groups and the root before the call. The
   engine's token is the render's, linked to a source that is cancelled at `RenderDeadline`, and a cancellation by the
   deadline becomes `MermaidResourceLimitException`. The deadline is checked again after the call. An engine that
   writes a value that is not finite, or adds or removes nodes, groups or edges, is refused with
   `InvalidOperationException` naming it. Reversing any of these opens the render to an engine that ignores them.

`HostLayoutEngineTests` holds them with `GridLayoutEngine`, an engine of the tests that places nodes on a grid.

The package `SplashTheMusical.Layout.Sugiyama` is the first engine of this kind that STM ships. `SugiyamaLayoutEngine`
answers to `sugiyama` and maps the graph to `HierarchicalLayout.Compute` of Mermaider's `Sugiyama` package. Its README
lists what the mapping drops: a group's own direction, the `SameRank` pairs, room for head and tail labels, and the
padding and title height of each group apart from the largest.

## How ELK routes are drawn

STM ports mermaid's ELK glue, `packages/mermaid/src/rendering-util/layout-algorithms/elk/render.ts` at `mermaid@12.3.0`,
as `FlowchartElk`. The glue is mermaid's MIT code, and the port follows it function by function.

- **Input.** `buildElkGraphFromLayoutData`: `createRootElkGraph` with `resolveElkPreset`, `addSubGraphs`,
  `addVertices`, `addEdgesToElkGraph` with `terminalElkLabels`, `configureSubgraphNodes`,
  `configureCrossHierarchyEdges`, `setIncludeChildrenPolicy`, `reverseSubgraphFeedbackEdges` from
  `subgraphFeedbackEdges.ts`, `orderEdgesByNesting` from `nestedEdgeOrder.ts`, and `applyCyclicEntryConstraint`. Group
  labels are measured unwrapped, as `measureLayout` asks. `ElkInputTests` compares the input STM builds with the input
  lines of every recording but the hand-drawn ones, and `mise run stages` gives the share by type. Step 2 reached
  fc 98.7%, st 98.9%, cl 99.4%, er 95.1% and rq 98.7%. A label's text is the db's, which `encodeEntities` and
  `sanitizeText` give it, and an edge label's line breaks are line feeds, as `buildEdgeData` makes them.
- **Nodes.** `applyElkLayoutResult` and `applyElkNodePositions`, with `evenGroupFrames`, and `orderNodesForElkPaint`.
- **Edges.** `applyElkEdgeLayout`. A route is the first section's start, bends and end, offset to the root by
  `calcOffset`, and reversed back for an edge `reverseSubgraphFeedbackEdges` turned. `alignDegenerateNodeToAnchor` moves
  a small node onto its line. The node centres are added at both ends unless the shape is `rect33`, then
  `sanitizeElkEdgePoints` clips them at the node borders, because the paint step skips the intersect. Then
  `ensureEndMarkerSegmentLength` and `ensureStartMarkerSegmentLength` keep room for the markers. The curve is
  `rounded`, which `insertEdge` draws with `generateRoundedPath`. That is STM's `RoundedPath` in
  `src/SplashTheMusical.Layout/Paths`. An edge without sections, from `elk.box` or `elk.rectpacking`, is a straight line
  between the node centres with a `linear` curve.
- **Labels.** The centre label goes where ELK put it. `straightenEdgeTerminals` removes a step of up to 16 at either
  end of a route that turns within 30 of the node, and `projectLabelOntoStraightenedRun` moves the label with the run. Then
  `followMovedEndpoints`, `slideTerminalLabelsOffFrames`, `putTerminalLabelsOnTheirSide` and
  `separateOppositeEdgeLabels` place the end labels.
- **After paint.** `applyElkLineJumps` from `lineHops.ts` draws the hops where `config.elk.lineHops` asks.

The renderers draw the result through `FlowchartRenderer` as they draw dagre's. Only the points and the curve differ.

The output side is `FlowchartElk.Draw` in `src/SplashTheMusical/Diagrams/Flowchart/FlowchartElkOutput.cs`, and the
line jumps are `LineJumps` in `src/SplashTheMusical.Layout/Paths`. `Draw` reads a `LayeredLayout`: each node's box
relative to its parent, and each edge's first section with its labels' boxes in the order of the edge's labels. An edge
with no points has no sections. It paints through the dagre renderer's `InsertCluster`, `NodeDrawing` and
`SkipIntersectEdge`. `FlowchartModule.LayoutFromElk` takes the function that lays out the `ElkGraph`, and from step 12
`FlowchartModule.Layout` gives it the engine. A terminal label's centre is kept in `FlowEdge.TerminalLabelCenters`, because no
renderer of STM draws terminal labels yet.

`ElkDrawingTests` in `tests/SplashTheMusical.Conformance` draws every flowchart recording from ELK's recorded result
through `Draw`, which is the ceiling step 12 reaches with an engine that reproduces ELK. When the glue was written, 771
of the 837 recordings (92.1%) passed L0 to L3 and 750 (89.6%) passed L4, against 164 (19.6%) and 124 (14.8%) with the
dagre port. Every miss is a renderer bug or a cause outside layout: the hand-drawn look, which the plan holds to L2;
cases whose ELK input differs under its issue; L1 bugs of the parser; and SVG labels, icons and themed shapes that the
dagre port draws the same way. `STM_ELK_SVG_DIR` writes the SVGs, which `raster.mjs` scores with `STM_RASTER_CASES`
set to the recordings.

Step 12 put flowchart on the engine. `GraphLayoutChoice` picks it as [the section above](#how-a-module-chooses-the-dagre-port-or-the-engine)
says, `FlowchartElk.EngineInput` reads the `ElkGraph`'s option strings into a `LayeredInput` as `ElkLayeredInput` does
in the tests, and `LayeredEngine.Run` takes the render's `LayoutCheck`, which every stage ticks. A graph whose
subgraphs hold each other goes to the dagre port, which refuses it as graphlib does, because the glue climbs the
parents without end. `ElkDrawingTests` draws every recording through `FlowchartModule.Layout` too. Drawn from the
engine's layout, 648 of the 837 recordings (77.4%) pass L0 to L3 and 627 (74.9%) pass L4, against the step's targets of
85% and 75%. The targets assumed that the engine's 85.5% on "All four" would carry through, but the glue's own misses,
8% at L3, fall mostly on other cases, so the two compound. Of the 189 L3 misses, 66 also miss from ELK's own result.
The engine's misses, in `engine-failures.md`, group as:

- 36 shape-themes cases, 9 graphs in 4 themes each, where ELK orders the dummies of long edges otherwise. On
  `flowchart/e2e-flowchart-nightly-check-shape-themes-08-connect-all-shapes-with-each-other` ELK's order crosses once
  and the engine's twice, and a transposition pass after the sweeps, after Gansner et al. (1993), section 3, reaches
  another order with one crossing. ELK's ties here likely come from its random restarts.
- About 20 nested cases where an edge leaves an `IncludeChildren` cluster. `SeparateRuns` gives the edge no dummy in
  the cluster's layers, so it runs through a sibling, where ELK widens the cluster for it, as in
  `flowchart/mermaider-compat-flowchart-subgraph-edges-out`.
- The 8 theme flowcharts `flowchart/e2e-flowchart-visual-check-*-theme-*`, where ELK puts `G` before `C`. Counting
  neighbour positions from 1, so that a vertex without neighbours sorts before an equal barycenter, does not fix them
  and loses 8 cases elsewhere.
- 8 hand-drawn cases, whose node sizes come from roughjs's random strokes, which the plan holds to L2, and about 30
  orders and layers of single cases.

One rule of S5 came from the step: a gap without jogs is the layer spacing and 10 on each side where an edge crosses a
cluster's border, as in `flowchart/e2e-flowchart-nightly-check-redux-color-subgraphs-02-should-render-nested-subgraph-containers`,
where the gap between two clusters inside a cluster of base value 24 is 44 and at the root 60. It gains 5 cases at L3
and loses none in any type.

Step 13 put state, class, ER and requirement on the engine. They build the same `ElkGraph` and paint through the same
renderer, so `GraphDrawing.Draw` gives each type's layout step the choice flowchart makes and keeps its viewport and
title code. The renderer now draws terminal labels, such as a class relation's cardinalities, as `g.edgeTerminals`:
at the centre the ELK output gives, as `terminalLabelTranslate` does, or by `calcTerminalLabelPosition` under dagre.
The step also changed S3's tie rules, which its section records, and two renderer causes of L4 misses: the class
colour slots now select the `rect` and `line`s `ClassBox` draws where mermaid.js draws paths, and a linked class has
no `data-look`, as mermaid.js moves it to the `a` STM leaves out. The ELK cases, drawn from the engine:

| Type | ELK cases | L3 | L3 target | L3 from ELK's result | L4 | L4 target |
|---|---:|---:|---:|---:|---:|---:|
| flowchart | 837 | 80.4% (673) | 85% | 92.1% (771) | 78.6% (658) | 75% |
| state | 324 | 62.7% (203) | 75% | 75.6% (245) | 78.4% (254) | 50% |
| class | 419 | 80.0% (335) | 85% | 85.3% (354 of 415) | 74.5% (312) | 50% |
| er | 362 | 81.2% (294) | 85% | 87.8% (318) | 67.7% (245) | 70% |
| requirement | 180 | 83.9% (151) | 85% | 89.4% (161) | 53.3% (96) | 50% |
| **Total** | 2,122 | 78.0% (1,656) | 80% | | 73.8% (1,565) | 60% |

The corpus has grown since the targets were set, from 1,998 ELK cases to 2,122. L3 misses every type's target and the
total's. L4 meets the total's and every type's but ER's. The L3 ceiling, drawn from ELK's own result, is under
state's target, because 76 state cases are in the ledger for causes outside layout, under their own issues and
`by-design`. The hand-drawn look, which the plan holds to L2, is about 29 class, 32 ER and 17 requirement misses,
because STM has no port of rough.js. The engine's own misses group as:

- Port spacing on a node's side, where the order matches ELK's and a node sits 1 to 2 px off, as in the 8
  `state/mermaider-spec-state-v1-syntax` cases, whose `Still` has three ends on its bottom side.
- Dense graphs whose sweeps cycle between orders with one crossing each where ELK reaches none, as in
  `requirement/e2e-requirement-pr-check-sample`, and the up sweeps of
  `state/e2e-state-diagram-v2-nightly-check-basic-states-*`.
- The order of the requirement neo-look cases and `class/mermaider-spec-class-complex-class-hierarchy`, which the
  step's tie rules lose.

One class case that is not an ELK case,
`class/e2e-class-diagram-nightly-check-dagre-dagre-should-render-classes-with-different-text-labels`, goes from L4 pass
to fail, because mermaid.js fills its coloured boxes white.

## Cost

The stage measures hold the engine to ELK's layouts. This section holds it to what it costs, because steps 12 and 13
move five diagram types from the dagre port to the engine at the default config, and a host must not wait longer or
allocate more for it.

### The budget

On every graph both lay out, the engine allocates no more bytes than the dagre port, exactly, and takes no longer. Each
graph is held under JIT and native AOT, with new buffers and with a reused `DagreScratch`. Time is judged as the
Mermaider budget judges the parse rows: the paired program times both engines in 300 alternating rounds of 5 ms in one
process per row, and the row is over when the median ratio of the engine's time to the port's is over 1. Bytes are
counted once both have warmed up, with `GC.GetAllocatedBytesForCurrentThread`.

Since row 28 of [the port's rollout](elk-port-design.md#rollout), the engine the budget measures is the new engine of
the folder `Rrk`, whole, through `RrkLayered.Run` with the `RrkBuffers` that a `DagreScratch` holds in its engine slot.
The rest of this section describes the engine of the folder `Layered` that row 29 deleted.

The graphs are those of `LayoutCases` in `tests/SplashTheMusical.Benchmarks.Layouts`: the seeded graphs of
`DagreGraphs.Flowchart` of 2, 3, 4, 5, 10, 100 and 1,000 nodes, their nodes without their edges, and the calls mermaid.js
made to dagre and to ELK for `flowchart-small`, `flowchart-medium` and `flowchart-large` of the benchmark set. A graph
the engine refuses has no row. It gets one without a code change when the stages it needs land, because the check asks
the engine which graphs it lays out.

A row that is over goes in `docs/benchmarks/layered-over-budget.txt` with its limit, the engine's exact bytes or its time
ratio, and why it is over. The check holds a listed row to its limit, and fails once the row is within the budget while
it is still listed, so the list says only what is true.

### Where it is checked

`mise run layered-budget` runs the check, and `LayeredBudgetTests` holds its rules. CI's `layered-budget` job counts the
bytes on every pull request, on Linux. Bytes are exact on any runner. CI's `benchmarks` job, which runs on main, weekly
and on a pull request labelled `benchmarks`, also judges the time on its macOS runner, beside the parse budget.

`mise run bench-layered` writes [layered.md](../benchmarks/layered.md): the engine's whole layout beside the dagre
port's on each graph, which is BenchmarkDotNet's measurement, and each stage of `LayeredStages` with a reused scratch,
so a later step sees which stage costs what. ELK's processors change the graph and cannot run twice on it, so
`LayeredStages` measures each stage inside whole layouts, from the driver's `Observe` hook: the import, ELK's five
phases, the intermediate processors in the slot before each phase and after the last, the export and the output. The
file informs. The check does not read it. `dotnet run --project tests/SplashTheMusical.Benchmarks.Paired -c Release --
stages` prints each stage's bytes.

**Each rollout step reports its stage's row.** A step that adds a stage adds it to `LayeredStages`, runs `mise run
bench-layered` and `mise run layered-budget`, and shows its stage's rows and any row of a graph the engine now lays out in
its pull request. A step that puts a row over the budget lists it with its reason, or brings it under.

When the budget was set, after step 6 of the rollout, the engine laid out only graphs without edges. On those it allocated 3,184 to
71,080 bytes per layout under JIT with a reused scratch, against the dagre port's 3,832 to 101,880, and it took 10% to
30% of the port's time. No row was over, so the list was empty.

Before rollout step 11 lays out graphs with edges, each stage's row of `LayeredStages` is the estimate. A layout of a
flat graph with edges adds up build, S1, S2, S3, S5, S6, S7, S8 and the output. S5 runs S4, so S4's row is shown and
not added, and S0's row is not added because S3 runs it. `dotnet run --project tests/SplashTheMusical.Benchmarks.Paired
-c Release -- stages` prints each stage's exact bytes with a reused scratch and their sum, and the same program
published with native AOT gives the AOT rows. A nested graph also takes S9, so its sum here adds S9's row to the flat
stages'. With a reused scratch under AOT, in bytes per layout:

| Graph | Nodes | Edges | Stages before | Stages after | dagre port, whole layout | Ratio after |
|---|---:|---:|---:|---:|---:|---:|
| `graph-2` | 2 | 1 | 29,592 | 3,752 | 6,304 | 0.60 |
| `graph-3` | 3 | 2 | 38,992 | 5,088 | 9,168 | 0.55 |
| `graph-4` | 4 | 3 | 48,072 | 6,632 | 12,016 | 0.55 |
| `graph-5` | 5 | 5 | 61,824 | 8,600 | 17,608 | 0.49 |
| `graph-10` | 10 | 11 | 131,728 | 16,560 | 44,520 | 0.37 |
| `graph-100` | 100 | 130 | 1,392,384 | 216,504 | 434,760 | 0.50 |
| `graph-1000` | 1,000 | 1,305 | 20,194,016 | 5,495,504 | 8,536,560 | 0.64 |
| `flowchart-small` | 3 | 2 | 37,928 | 5,056 | 9,784 | 0.52 |
| `flowchart-medium`, nested | 4 | 2 | 118,384 | 39,696 | 18,544 | 2.14, over |
| `flowchart-large`, nested | 17 | 15 | 380,360 | 116,848 | 68,616 | 1.70, over |

By stage, before and after, under AOT:

| Graph | build | S1 | S2 | S3 | S4 | S5 | S6 | S7 | S8 | S9 | output |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| `graph-3` before | 1,056 | 472 | 4,720 | 11,944 | 2,280 | 18,048 | 1,120 | 152 | 656 | | 824 |
| `graph-3` after | 1,064 | 0 | 2,280 | 0 | 0 | 440 | 256 | 32 | 192 | | 824 |
| `graph-100` before | 30,248 | 8,208 | 261,296 | 231,968 | 117,704 | 757,112 | 63,968 | 152 | 29,824 | | 9,608 |
| `graph-100` after | 30,256 | 0 | 136,808 | 2,464 | 0 | 8,792 | 16,064 | 32 | 12,480 | | 9,608 |
| `graph-1000` before | 291,496 | 80,152 | 9,664,744 | 1,936,368 | 1,201,528 | 7,221,144 | 629,336 | 152 | 275,736 | | 94,888 |
| `graph-1000` after | 291,504 | 0 | 4,724,400 | 19,584 | 0 | 77,672 | 162,144 | 32 | 125,280 | | 94,888 |
| `flowchart-large` before | 4,936 | 1,536 | 20,712 | 38,864 | 15,664 | 98,576 | 8,552 | 152 | 3,712 | 201,272 | 2,048 |
| `flowchart-large` after | 4,944 | 0 | 11,080 | 256 | 0 | 1,400 | 1,888 | 32 | 1,440 | 93,760 | 2,048 |

Until step 11 the paired program cannot time a graph with edges, so the estimate of time is the mean ns per call of
each stage's BenchmarkDotNet row in [layered.md](../benchmarks/layered.md), with a reused scratch under JIT, added up as
the bytes are, beside the dagre port's whole layout:

| Graph | Stages, ns | S9, ns | dagre port, ns | Ratio | Ratio with S9 |
|---|---:|---:|---:|---:|---:|
| `graph-2` | 2,078 | | 3,880 | 0.54 | |
| `graph-3` | 3,575 | | 8,158 | 0.44 | |
| `graph-4` | 6,997 | | 16,187 | 0.43 | |
| `graph-5` | 19,272 | | 22,369 | 0.86 | |
| `graph-10` | 18,009 | | 42,525 | 0.42 | |
| `graph-100` | 240,327 | | 779,278 | 0.31 | |
| `graph-1000` | 10,757,850 | | 15,184,683 | 0.71 | |
| `flowchart-small` | 3,391 | | 33,721 | 0.10 | |
| `flowchart-medium`, nested | 3,629 | 11,153 | 16,567 | 0.22 | 0.89 |
| `flowchart-large`, nested | 21,466 | 47,009 | 95,973 | 0.22 | 0.71 |

`graph-5` comes closest, where S3 takes 8,574 ns of the 19,272. These are rows of one BenchmarkDotNet run each, so the
paired program's `layout` mode judges the time once step 11 lays these graphs out.

The stages take their working arrays, lists and the links of `Placement.Vertices` from `DagreScratch.Layered`, as the
next section says. What is left is what a layout returns or keeps per call: the nodes, edges and dummies of
`LayeredGraph`, the route and label boxes of each edge, the `Placement.Geometry`, and in S2 the dagre port's network
simplex, which makes a `LayoutNode`, `LayoutEdge` and tree objects per call as the port's own rank phase does. `KeyOrder`
sorts the array index keys of the engine's numbered rank nodes on the stack or in an array it keeps, where it made one
per snapshot. S1 and S3 allocate nothing with a reused scratch once the graph is built.

When the stages' arrays moved into the scratch, the two nested graphs were not yet within the budget through S9.
`Hierarchy` makes its runs, their edges and dictionaries, and the lists of each run's sweep on each call: 34,328 bytes
on `flowchart-medium` and 93,760 on `flowchart-large`, which alone are over the port's 18,544 and nearly all of its
68,616. The engine refused those two cases then, so they had no row the budget measures.

Step 11 lays out both nested graphs with `SeparateRuns`, not `Hierarchy`, because every edge of theirs stays in one run,
and so every graph of `LayoutCases` has a row. Each row is within the budget, so the list stays empty. With a reused
scratch under AOT the engine allocates 5,496 bytes against the port's 9,784 on `flowchart-small`, 11,872 against 18,544
on `flowchart-medium` and 43,192 against 68,616 on `flowchart-large`. It takes 0.47, 0.23 and 0.27 of the port's time on
them in the paired rounds, and at most 0.62 of it on any graph with edges. [layered.md](../benchmarks/layered.md) has the
engine's `layout` row on every graph of `LayoutCases`, among them those three cases of the corpus.

### The engine reuses the caller's scratch

The engine holds no state. Its caller may pass a `DagreScratch`, the layout project's scratch type that a render's
pooled `RenderScratch` already owns, and the engine reuses its buffers from one call to the next.
`LayeredGraph.Build` takes its node index, its visited set, its stack and its edge id set from `DagreScratch.Layered`,
which is made when an engine layout first asks, and `Layering` takes its network simplex graph from the scratch as the
dagre port's rank phase does. A graph built with a scratch is valid until the next layout starts with the same instance.
`Release`, `Clear` and `Size` cover the engine's part, so `MermaidBufferPool`'s limits hold for it.
`LayeredScratchTests` requires the same values to the bit with new buffers and with a scratch shared by every case.

A stage that adds working arrays takes them from `DagreScratch.Layered` when they show in its row, through
`LayeredGraph.Buffers`, which is the graph's own `LayeredScratch` when the caller passes none. Each stage owns its
fields, an array may be longer than the graph needs, and a stage reads only the part it asked for. A stage is done with
its fields when it returns, except the arrays `Placement.Geometry` holds, which S6 to S8 read. A helper that other code
calls and keeps the result of, such as `ConnectedComponents.Run(graph, container)`, still returns new collections.
`LayeredScratch.Release` empties what holds a layout's objects. The node and edge objects of `LayeredGraph` stay per
call, because a reused object would need each later stage to reset every field it adds.

Cost to reverse: low. The scratch is internal and the engine takes it as an optional argument. A scratch type of the
engine's own would add one field to the core's `RenderScratch`. [Render performance](../render-performance.md#decisions-on-the-buffer-pool)
records the decision beside the pool's.

### Proposal: handles for the input and output

`LayeredGraph.Build` keeps a string-keyed index from node id to node, to find each edge's ends, and
`LayeredGraph.ToLayout` returns two string-keyed dictionaries, made on each call. The core's glue, `FlowchartElk`,
builds the input from its own nodes and edges in order, so it can keep the handle of each, its place in the input's
pre-order and in the edge list, as `FlowchartDagre` keeps the dagre port's handles. With handles an edge names its ends
by number, so the engine needs no index, and the output is an array of boxes by node and an array of routes by edge.

`dotnet run --project tests/SplashTheMusical.Benchmarks -c Release -- layered-handles` measures the saving, in bytes
per layout under JIT, without a scratch:

| Graph | Nodes | Edges | Index | Output dictionaries | Output arrays | Saving |
|---|---:|---:|---:|---:|---:|---:|
| `graph-3` | 3 | 2 | 528 | 824 | 224 | 1,128 |
| `flowchart-small` | 3 | 2 | 528 | 824 | 224 | 1,128 |
| `flowchart-large` | 17 | 15 | 2,144 | 2,048 | 776 | 3,416 |
| `graph-100` | 100 | 130 | 10,256 | 9,608 | 4,352 | 15,512 |
| `graph-1000` | 1,000 | 1,305 | 102,280 | 94,888 | 42,552 | 154,616 |

On `nodes-3` without a scratch the engine allocates 4,808 bytes, and the arrays would save 928 of them, 19%. The
lookups by string go with the index. The proposal is to make the change in step 12, when `FlowchartElk` first reads the
output, so that the stage steps, which write against `IndexOf` and the dictionaries in their tests, are not disturbed.
Until then the string keys stay. A reused scratch already saves the index's buffer, though not its hashing.

## Rollout

Each row is one pull request, in order. A row's targets are measured as the stage measures above, on the cases they
apply to, and by type for flowchart (fc), state (st), class (cl), ER (er) and requirement (rq). Agentflow and usecase
are scored too, and switch when their modules exist, as usecase has. A row that misses its floor replaces its approach, as the stage
says.

| Step | Pull request | Target |
|---:|---|---|
| 1 | `ElkStageComparer` and the stage files of `mise run stages`: the measures of this design as tests, with the spikes as their first entries | The files list every measure for all 7 types |
| 2 | `FlowchartElk` input: mermaid's `buildElkGraphFromLayoutData` for the five types, compared with every recording's input | The input STM builds equals the recorded input lines for fc 95%, st 90%, cl 95%, er 95%, rq 95% of the recordings. Differences are listed under their issue in `Fixtures/elk-inputs.txt` |
| 3 | Engine skeleton: `LayeredInput`, `LayeredLayout`, `LayeredEngine.Run`, S0 components, and placement of graphs without edges | S0 at 98% overall. "All four" on 95% of the 639 cases without edges, fc, st, cl, er and rq each 90% |
| 4 | S1 cycle breaking and S2 layering on flat graphs | S1 98% overall. S2 on flat graphs: fc 99%, st 98%, cl 99%, er 98%, rq 99% |
| 5 | S3 ordering on flat graphs | Flat graphs: fc 95%, st 95%, cl 94%, er 90%, rq 90% |
| 6 | S5 node placement on flat graphs | Boxes and canvas on flat graphs with ELK's layers and order: fc 90%, st 80%, cl 90%, er 85%, rq 85% |
| 7 | S4 ports and S6 orthogonal routing on flat graphs | Flat graphs: S4 and S6 each fc 95%, st 85%, cl 95%, er 95%, rq 95% |
| 8 | S7 self loops and S8 labels | S7 on flat graphs 100%. S8 overall: fc 85%, st 85%, cl 85%, er 90%, rq 95% |
| 9 | S9 nested graphs with `IncludeChildren`: contiguous clusters in S2 and S3, cluster boxes, border points | Nested cases: S2 fc 85%, st 80%, cl 90%, er 90%. S3 fc 85%, st 85%. Cluster boxes fc 85%, st 80%, cl 95%, er 100% |
| 10 | S9 with `SeparateChildren` and container directions, and edges that end on a container | The 124 cases with a separate container: "All four" on 80%. Nested cases: S9 cluster boxes st 90%, fc 90% |
| 11 | The assembled engine: "All four" with no stage held still | fc 85%, st 75%, cl 90%, er 85%, rq 90%. Overall 85% |
| 12 | `FlowchartElk` output and drawing: the glue of [How ELK routes are drawn](#how-elk-routes-are-drawn), `GraphLayoutChoice`, flowchart on the engine | Flowchart's ELK cases: L3 85%, L4 75% |
| 13 | State, class, ER and requirement on the engine. Remove their `bug #25` ledger entries that pass | L3: st 75%, cl 85%, er 85%, rq 85%. L4: st 50%, cl 50%, er 70%, rq 50% |
| 14 | S3 gives ELK's order on the whole engine: "Same order" of `mise run baseline` | 98% over every recording, by #425. Reached: ag 99.5%, cl 99.3%, er 96.7%, fc 97.6%, rq 96.7%, st 99.7%, uc 99.1%, 98.2% overall. The rest are listed in `Fixtures/elk-order.txt` |

When step 13 is done, the 1,998 cases of the five types that mermaid.js draws with ELK at default config pass L3 at
80% or more (1,599 cases) and L4 at 60% or more (1,199 cases). The per-type targets of steps 12 and 13 sum to 83.6% at
L3 and 63.6% at L4. Today these cases pass L3 at 26.7% (533) and L4 at 13.9% (278).

| Type | ELK cases | L3 today | L3 target | L4 today | L4 target | L4 of the `layout: dagre` cases today |
|---|---:|---:|---:|---:|---:|---:|
| flowchart | 804 | 19.3% (155) | 85% | 13.9% (112) | 75% | 97.1% (68 of 70) |
| state | 284 | 13.0% (37) | 75% | 3.5% (10) | 50% | 1 of 1 |
| class | 382 | 42.1% (161) | 85% | 10.2% (39) | 50% | 63.8% (37 of 58) |
| er | 349 | 42.4% (148) | 85% | 33.0% (115) | 70% | 2 of 2 |
| requirement | 179 | 17.9% (32) | 85% | 1.1% (2) | 50% | 1 of 1 |
| **Total** | 1,998 | 26.7% (533) | 80% | 13.9% (278) | 60% | 82.6% (109 of 132) |

The L4 targets of class, state and requirement are low because those renderers fail L4 for reasons other than layout.
Class's `layout: dagre` cases, whose layout is exact, pass L4 at 63.8%. The "today" columns count the ELK cases not in
the type's ledger for L3, and the `pass` lines of `corpus/l4` for L4.

## Where the spikes are

- **Code.** `tests/SplashTheMusical.Conformance/ElkStageSpikes.cs`, whose `Entries` are scored by the measures of
  `ElkStageComparer.cs`. `mise run stages` writes `.artifacts/layered-layout/stages`, one file per type with each spike's
  share, flat and nested, and the histograms of the type's recordings. It reads only the committed recordings. Nothing under `src` uses it.
  `ElkStageComparerTests` fails when the [appendix](#appendix-spikes) does not list `ElkStageSpikes.Entries`.
- **Probe graphs.** `tests/SplashTheMusical.Conformance/Fixtures/elk-probes`: `label-layer.txt`, `order-tie.txt`,
  `components.txt`, `self-loop.txt`, `layer-alignment.txt`, `ports.txt`, from step 6 `port-alignment.txt` and from
  step 7 `routing.txt`, from step 8 `labels.txt`, from step 9 `clusters.txt`, from step 10 `separate.txt`, from
  the step that placed nested graphs in S5 `crossing-ports.txt`, from #425 `separate-ties.txt`, from #428
  `port-center.txt` and from #708 `container-loop.txt`. `mise run elk-probe <file>` prints ELK's
  layout of each.
- **Differential run.** `mise run elk-diff [graphs] [seed] --engine <target> --nested <share>` sends seeded random
  graphs to the probe and shrinks each one ELK and the target differ on to the smallest that still differs, in
  `.artifacts/elk-diff`. A share of the graphs, half by default, gets one to three containers up to three deep, with the
  options `FlowchartElk` gives a subgraph: `elk.padding`, `nodeSize.minimum`, and one container in two with a direction
  of its own and `SEPARATE_CHILDREN`. Their edges run inside a container, cross a border or end on a container, and the
  ends of a cross-border edge include their children as mermaid's `configureCrossHierarchyEdges` sets. The shrinker
  removes containers too, moving their children to the parent, so a container stays only when the difference needs it.
  `--engine dagre` scores the dagre port with the comparer. `--engine layered` scores each stage of the engine through
  `ElkEngineEntries` on an `ElkStageCase` of ELK's result, so the stages before it are held still as in
  `mise run stages`, and names a find by the first stage that fails. `--engine S5` scores one stage. Rollout
  steps 9 and 10 start from the nested finds.
- **Layout quality.** `mise run layout-quality` writes `.artifacts/layered-layout/quality.md` from `LayoutQuality.cs`:
  the edge crossings, edge length, bends and canvas area of ELK's layout and the engine's on every recording, third-party
  cases included, for flat and nested graphs, with the nested crossings by kind. `--experiments` also writes
  `nested-order.md` from `NestedOrderSpikes.cs`, the experiments of S9 on the order of a container's ports, through the
  seam `Ordering.PortOrder` of `SeparateRuns.Run` and `Ordering.Run`, which the engine leaves null.
- **Pinned check.** `--keep-layers --keep-order --place-from-result --check` of `elk-probe.mjs` on every recording.
  `.artifacts/elk-spikes/pinned-check.txt` holds the result of each case. It is not committed, and the counts are in
  [How a stage is measured](#how-a-stage-is-measured).

## Sources

The papers each stage follows are under its heading. The option reference pages read are these, at
`https://eclipse.dev/elk/reference/`: the ELK Layered algorithm page `algorithms/org-eclipse-elk-layered.html`, and
the option pages for `layered.cycleBreaking.strategy`, `layered.layering.strategy`,
`layered.considerModelOrder.strategy`, `layered.crossingMinimization.strategy`,
`layered.crossingMinimization.forceNodeModelOrder`, `layered.nodePlacement.strategy`,
`layered.nodePlacement.bk.fixedAlignment`, `edgeRouting`, `layered.unnecessaryBendpoints`, `layered.spacing.baseValue`,
`spacing.nodeNode`, `layered.spacing.nodeNodeBetweenLayers`, `spacing.edgeEdge`,
`layered.spacing.edgeNodeBetweenLayers`, `spacing.portsSurrounding`, `separateConnectedComponents`,
`hierarchyHandling`, `edgeLabels.placement`, `edgeLabels.inline`, `layered.mergeEdges`, `layered.mergeHierarchyEdges`,
`layered.edgeRouting.selfLoopDistribution`, `layered.wrapping.strategy`, `padding`, `nodeSize.constraints`,
`nodeSize.minimum`, and for step 5 `layered.crossingMinimization.greedySwitch.type`,
`layered.crossingMinimization.greedySwitch.activationThreshold`,
`layered.crossingMinimization.greedySwitchHierarchical.type`, `layered.thoroughness`, `randomSeed`,
`layered.considerModelOrder.crossingCounterNodeInfluence` and `layered.considerModelOrder.crossingCounterPortInfluence`,
and for the step that placed nested graphs in S5 `layered.nodePlacement.bk.edgeStraightening` and
`layered.nodePlacement.favorStraightEdges`. The pages give no description per value, so the rules of each stage come from the recordings and
the probe. mermaid's code is read at `mermaid@12.3.0`: `rendering-util/layout-algorithms/elk/render.ts`,
`algorithms.ts`, `rendering-util/render.ts`, `rendering-util/rendering-elements/edges.js` and
`diagrams/flowchart/flowRenderer-v3-unified.ts`. No ELK source and no file under `node_modules/elkjs` was read.

## Open questions

Each needs the owner's decision. The recommendation comes first.

1. **The L3 and L4 share of #25.** Recommended: L3 80% and L4 60% of the 1,998 ELK cases of the five types, with the
   per-type targets of steps 12 and 13. The other choice is to hold L4 to the share each type reaches with `layout:
   dagre`, which would make the target depend on renderer work outside #25.
2. **What `layout` names other than `elk` and `dagre` do.** Recommended: the dagre port with a warning, as mermaid's
   tiny build does for ELK. The other choice is to refuse the diagram, which mermaid.js does not do.
3. **Whether the engine implements `ILayoutEngine`.** Settled on 2026-11-29: no. `LayoutGraph` was widened instead, so
   a host's engine gets groups, labels, routes, spacing and outlines, and the built-in engines keep their own glue at
   their own cost. [A host's engine](#a-hosts-engine) records the decisions.
4. **Agentflow and usecase.** Their modules did not exist yet. Recommended: score the engine on their 306 recordings in
   every step, as this design does, and switch them to the engine when their modules land, outside #25. Usecase lays
   out with the engine since its renderer landed.
5. **The probe's pins.** They reproduce 74.0% of the recordings. Recommended: leave them, because the stage measures
   take their held-still inputs from the recordings. The other choice is a step that finds why the pinned runs add a
   layer, so the pins hold for every recording.
6. **Whether a stage below its floor blocks the rollout.** Recommended: yes. The step that misses its floor replaces
   the stage's approach before the next step starts, because each later measure holds the earlier stages still and
   would hide the miss only on the corpus, not in STM's output.

## Appendix: spikes

The spikes of `ElkStageSpikes.Entries`, in order. Their shares are in each type's file of `mise run stages`,
and `mise run stage-totals` adds the types up.

| Stage | Spike |
|---|---|
| S1 | cycles: depth first, sources first |
| S1 | cycles: depth first, model order |
| S2 | layers: network simplex, a label takes a layer |
| S2 | layers: network simplex |
| S2 | layers: longest path |
| S3 | order: barycenter sweeps |
| S3 | order: model order |
| S3 | order: barycenter sweeps, edge order first |
| S4 | ports: (w − 20) / (k + 1) apart |
| S5 | placement: dagre's Brandes–Köpf, ELK spacing |
| S6 | routing: Z routes between ELK's ends |
| S7 | self loops: 2 bends |
| S8 | labels: centre of the middle segment |
| S9 | nested: children's box and padding |
| S0 | components: model order across |
