# Clean-room rules for the layered layout engine

On 2026-11-20 the owner decided that STM does not port ELK. STM designs and writes its own layered layout library, in
`src/SplashTheMusical.Layout`, that reproduces the layouts mermaid.js gets from ELK. The work is tracked in
ipjohnson/SplashTheMusical#25.

ELK is licensed `EPL-2.0 OR GPL-3.0-or-later`, and STM is MIT. Every port in STM so far is from MIT code. A port of ELK,
or code written by someone who has read ELK's source, could be a derived work of ELK. So the engine is built from what
ELK does, never from how its source does it.

These rules apply to every session, subagent and person working on the engine, its tests, its tools and its design
documents.

## What a session may read

- **Published papers on layered graph drawing.** For example Sugiyama, Tagawa and Toda, "Methods for Visual
  Understanding of Hierarchical System Structures" (1981); Gansner, Koutsofios, North and Vo, "A Technique for Drawing
  Directed Graphs" (1993); Brandes and Köpf, "Fast and Simple Horizontal Coordinate Assignment" (2001); and Schulze,
  Spönemann and von Hanxleden, "Drawing Layered Graphs with Port Constraints" (2014). Papers by ELK's authors are
  allowed, as is their pseudocode. Code listings or repositories that accompany a paper are not, when they are ELK's
  code.
- **ELK's public option reference.** The reference pages of the ELK website, which name the algorithms and describe
  each layout option, its values and its default. Not the developer pages that show or link to ELK's source.
- **The committed `.elk.txt` recordings.** The oracle's record of the graph and options mermaid.js gives ELK and the
  graph ELK returns, for each corpus case mermaid.js lays out with ELK (ipjohnson/SplashTheMusical#200).
- **The output of running ELK as a black box.** What the oracle or a probe writes when it runs elkjs on a graph, such as
  the stage-by-stage probe of ipjohnson/SplashTheMusical#204. The probe runs elkjs and reads its result. It does not
  open, copy or patch elkjs's files.
- **mermaid's own MIT code, including its ELK glue.** The code under
  `packages/mermaid/src/rendering-util/layout-algorithms/elk` of mermaid-js/mermaid at the pinned tag, which builds the
  graph ELK is given and draws what ELK returns, and the rest of mermaid's source.
- **Mermaider's `Sugiyama` project.** `src/Sugiyama` of ipjohnson/mermaider, which is MIT. Its notices name dagre as
  the only project it derives from.
- Everything else STM already ports from: dagre-d3-es, d3-shape and the other MIT projects in
  [THIRD-PARTY-NOTICES.md](../../THIRD-PARTY-NOTICES.md).

## What a session may not read or paste into a prompt

- **ELK's Java source.** Any file of the eclipse/elk repository or a fork of it that is source code, its tests and its
  generated code, wherever it appears: GitHub, a Maven or source jar, a code search result, a blog post, an issue or an
  answer that quotes it.
- **Any file under `node_modules/elkjs`.** elkjs is GWT output of ELK's Java. `tools/oracle` runs it and never opens it.
  Node prints the line of code that throws an uncaught exception, which for elkjs is a line of its build, so a script
  that runs elkjs catches its exceptions and prints only their message, as `tools/oracle/elk-probe.mjs` does.
- **Bundled builds that contain elkjs.** mermaid depends on elkjs, and its bundled builds under `node_modules/mermaid/dist`
  can inline it. Read mermaid's code in its TypeScript source at the pinned tag instead.

A session also does not ask a model, a subagent or a search to recall, reproduce or describe ELK's source: its classes,
methods or code paths. Ask about the papers, the option reference or the recordings instead. A question to a model about
ELK names the behaviour, such as "which layer does a node with `layering.layerChoiceConstraint` set go to", and is
answered from the recordings or a probe.

A session that sees forbidden material by accident stops work on the part of the engine the material is about, says so
in its task notes and pull request, and leaves that part to another session.

## What a pull request that changes the engine records

A pull request that adds or changes an algorithm of the engine, or the design it follows, records where each algorithm
came from. Its description has a **Sources** section that gives, for each algorithm or stage it touches:

- the papers it follows, with the authors, the title, the year and the section or algorithm number;
- the option reference pages it relied on;
- the `.elk.txt` recordings and probe outputs it was designed against or tuned on, by corpus case or probe name;
- the mermaid or Mermaider code it adapts, by path;
- a statement that no forbidden source was read or pasted into a prompt.

The same pull request adds or updates the stage's row of the provenance table below, so a later session finds the
sources without reading old pull requests.

## Provenance

| Stage | Source file | Papers | Recordings and probes | Other sources | Pull request |
|---|---|---|---|---|---|
| Design of every stage | [design.md](design.md), spikes in `tests/SplashTheMusical.Conformance/ElkStageSpikes.cs`, measures in `ElkStageComparer.cs`, scores from `mise run stages` | Those of each stage below | All recordings of mermaid 12.3.0; the probe files in `tests/SplashTheMusical.Conformance/Fixtures/elk-probes`; the pinned `--check` run on every recording | The option reference pages listed under "Sources" in design.md; mermaid 12.3.0's `rendering-util/layout-algorithms/elk/render.ts`, `algorithms.ts`, `rendering-util/render.ts` and `rendering-elements/edges.js` | #231 |
| ELK input, the glue that builds ELK's graph | `src/SplashTheMusical/Diagrams/Flowchart/FlowchartElk.cs`, compared by `ElkInputComparer.cs` | none | The input lines of the flowchart, state, class, ER and requirement recordings that are not hand-drawn | mermaid 12.3.0's `rendering-util/layout-algorithms/elk/render.ts`, `subgraphFeedbackEdges.ts`, `nestedEdgeOrder.ts`, `find-common-ancestor.ts`, `elkOptionCatalogue.ts`, `rendering-util/createGraph.ts`, `layout-algorithms/common/index.ts`, `rendering-elements/edges.js`, `diagrams/state/dataFetcher.ts` and `diagrams/class/classDb.ts` | rollout step 2 |
| ELK output, the glue that places and paints ELK's result | `src/SplashTheMusical/Diagrams/Flowchart/FlowchartElkOutput.cs`, `src/SplashTheMusical.Layout/Paths/LineJumps.cs`, scored by `ElkDrawingTests.cs` | none | The output lines of the 837 flowchart recordings | mermaid 12.3.0's `rendering-util/layout-algorithms/elk/render.ts`, `geometry.ts`, `lineHops.ts`, `layout-algorithms/common/index.ts`, `rendering-elements/lineJump.ts` and `rendering-elements/edges.js` | the drawing glue of rollout step 12 |
| Engine skeleton: input, output, working graph and refusals | `src/SplashTheMusical.Layout/Layered/LayeredInput.cs`, `LayeredLayout.cs`, `LayeredGraph.cs`, `LayeredEngine.cs`; `ElkLayeredInput.cs` in the conformance tests | none | The input lines of all recordings | The design's Library section | rollout step 3 |
| S0 Components | `src/SplashTheMusical.Layout/Layered/ConnectedComponents.cs`, scored by `ElkEngineEntries.cs` | none | The 378 recordings whose root has two components or more, among them `class/parser-classdiagram-090`, `class/docs-classDiagram-017` and `class/docs-classDiagram-029`; `components.txt` | Option reference: `separateConnectedComponents` | #231, design; rollout step 3 |
| Placement of graphs without edges | `src/SplashTheMusical.Layout/Layered/EdgeFreePlacement.cs`, scored by `ElkEngineEntries.cs` | none | The 639 recordings without edges, among them `flowchart/e2e-flowchart-nightly-check-8326-should-merge-repeated-subgraph-ids`, `er/parser-subgraph-008` and `agentflow/parser-agentflow-attachment-mapping-001` | none | rollout step 3 |
| S1 Cycle breaking | `src/SplashTheMusical.Layout/Layered/CycleBreaking.cs`, scored by `ElkEngineEntries.cs` | Tarjan 1972; Gansner, Koutsofios, North and Vo 1993, section 2.1 | The 91 recordings where ELK or the stage reverses an edge, among them `flowchart/e2e-flowchart-visual-check-should-keep-the-true-entry-on-top-when-a-back-edge-feeds-it-79`, `flowchart/parser-flow-direction-002` and `state/e2e-state-diagram-v2-nightly-check-v2-should-handle-different-rendering-directions-in-composite-states` | Option reference: `layered.cycleBreaking.strategy` | #231, design; rollout step 4 |
| S2 Layering | `src/SplashTheMusical.Layout/Layered/Layering.cs`, scored by `ElkEngineEntries.cs` | Gansner, Koutsofios, North and Vo 1993, section 2, network simplex and its balance step | The recordings with more than one layer, among them `state/mermaider-spec-state-order-workflow`, `er/mermaider-db-erd-21-navigation` and `er/mermaider-db-erd-25-release-notes`; `label-layer.txt` | The dagre port's `NetworkSimplex`, from dagre-d3-es; option reference: `layered.layering.strategy` | #231, design; rollout step 4 |
| S3 Ordering | `src/SplashTheMusical.Layout/Layered/Ordering.cs`, scored by `ElkEngineEntries.cs` | Sugiyama, Tagawa and Toda 1981, the barycenter method; Barth, Jünger and Mutzel 2004, section 2, bilayer cross counting; Forster 2002, for S9 | The 607 flat cases with a layer of two leaves or more, among them the six neo-look `requirement/e2e-requirement-nightly-check-a-complex-diagram-with-multiple-requirements-and-elements-*` cases, `class/mermaider-spec-class-complex-class-hierarchy` and `class/docs-classDiagram-001`; `order-tie.txt`; a probe of two components beside a taller node; from step 13, the tie rules of the sweeps from `state/mermaider-spec-state-v1-syntax`, `er/e2e-er-diagram-visual-check-complex-er-diagram-with-multiple-relationships-*` and `er/mermaider-db-erd-11-link-graph`, scored on the L3 of every flowchart, state, class, ER and requirement recording drawn from the engine | Option reference: `layered.considerModelOrder.strategy`, `crossingMinimization.forceNodeModelOrder`, `crossingMinimization.greedySwitch.type`, `greedySwitchHierarchical.type`, `thoroughness`, `randomSeed` | #231, design; rollout steps 5 and 13 |
| S4 Ports | `src/SplashTheMusical.Layout/Layered/Ports.cs`, scored by `ElkEngineEntries.cs` | Schulze, Spönemann and von Hanxleden 2014, sections 2 and 3 | The 1,617 recordings with an edge between leaves of different layers, among them `state/docs-stateDiagram-001`, `state/docs-stateDiagram-010` and `er/docs-entityRelationshipDiagram-007`; `ports.txt`, `order-tie.txt`, `label-layer.txt`, `routing.txt` | Option reference: `spacing.portsSurrounding` | #231, design; rollout steps 6 and 7 |
| S5 Node placement | `src/SplashTheMusical.Layout/Layered/Placement.cs`, scored by `ElkEngineEntries.cs` | Brandes and Köpf 2001, algorithms 1 and 2 and the balanced combination; Sander 2003, for the tracks of jogging edges | The 1,793 flat recordings, among them `state/docs-stateDiagram-001`, `state/docs-stateDiagram-010`, `er/parser-erdiagram-044`, `er/parser-erdiagram-004`, `class/parser-classdiagram-036`, `flowchart/parser-flow-node-data-007` and `requirement/docs-requirementDiagram-001`; `layer-alignment.txt`, `label-layer.txt`, `port-alignment.txt` | The dagre port's `BrandesKopf`, from dagre-d3-es, for the block graph compaction and the alignment to the narrowest layout | #231, design; rollout step 6 |
| S6 Edge routing | `src/SplashTheMusical.Layout/Layered/Routing.cs`, scored by `ElkEngineEntries.cs` | Sander 2003, "Layout of Directed Hypergraphs with Orthogonal Hyperedges", the routing of segments between layers and the ordering of their tracks | The 1,653 recordings with more than one layer, among them `state/docs-stateDiagram-001`, `state/e2e-state-diagram-v2-nightly-check-basic-states-neo-look-neo-theme`, `flowchart/mermaider-flowchart-chained`, `flowchart/parser-flow-node-data-007` and `er/docs-entityRelationshipDiagram-007`; `order-tie.txt`, `routing.txt` | Option reference: `edgeRouting`, `layered.unnecessaryBendpoints` | #231, design; rollout step 7 |
| S7 Self loops | `src/SplashTheMusical.Layout/Layered/SelfLoops.cs`, scored by `ElkEngineEntries.cs` | Schulze, Spönemann and von Hanxleden 2014, for edges between ports of one side | The 38 recordings with a self loop, among them `state/mermaider-compat-state-multiple-self-loops`, `class/mermaider-i86-self-relation`, `flowchart/e2e-flowchart-visual-check-should-render-self-loops` and `flowchart/e2e-flowchart-visual-check-should-render-self-loops-in-non-tb-directions`; `self-loop.txt`, `labels.txt` | Option reference: `layered.edgeRouting.selfLoopDistribution` | #231, design; rollout step 8 |
| S8 Labels | `src/SplashTheMusical.Layout/Layered/Labels.cs`, with the label rules of `Placement.cs`, scored by `ElkEngineEntries.cs` | Gansner, Koutsofios, North and Vo 1993, an edge label as a virtual node in the middle of its edge | The 826 recordings with a sized centre label, among them `class/docs-classDiagram-023`, `class/parser-classdiagram-036`, `class/e2e-class-diagram-pr-check-2-should-render-a-simple-class-diagrams-with-cardinality-3`, `er/mermaider-db-erd-21-navigation` and `state/mermaider-state-notes`; `label-layer.txt`, `labels.txt` | Option reference: `edgeLabels.placement`, `edgeLabels.inline` | #231, design; rollout step 8 |
| S9 Nested graphs | `src/SplashTheMusical.Layout/Layered/Hierarchy.cs`, with the generic cores of `CycleBreaking.cs`, `Layering.cs` and `Ordering.cs`; from step 10 `SeparateRuns.cs`, with the port inset of `Ports.cs` and the ties of `LayeredGraph.ModelOrder`; scored by `ElkEngineEntries.cs` | Sander 1996, "Layout of Compound Directed Graphs"; Forster 2002; Gansner, Koutsofios, North and Vo 1993, section 2, for each run's network simplex | The 487 nested recordings, among them `flowchart/e2e-flowchart-pr-check-3-layout-elk-subgraphs`, `flowchart/parser-subgraph-038`, `flowchart/parser-subgraph-040`, `flowchart/mermaider-spec-flowchart-nested-subgraphs`, `flowchart/e2e-flowchart-visual-check-5064-should-render-when-subgraph-child-has-links-to-outside-node-and-subgraph`, `state/docs-stateDiagram-017` and `state/parser-statediagram-colorindex-001`; `clusters.txt` and probes of packed boxes and of ties inside a cluster. From step 10 the 124 calls with an edge and a separate container, among them `state/docs-stateDiagram-011`, `state/parser-statediagram-015`, `state/fuzz-0d9d473878ae5176`, `state/e2e-state-diagram-nightly-check-default-theme` and `flowchart/e2e-flowchart-visual-check-3258-should-render-subgraphs-with-large-nodespacing-and-rankspacing`; `separate.txt` | Option reference: `hierarchyHandling`, `padding`, `nodeSize.constraints`, `nodeSize.minimum`, `layered.mergeHierarchyEdges`, `randomSeed`, `layered.considerModelOrder.strategy`, `spacing.portsSurrounding` | #231, design; rollout step 9 | rollout step 10 |
| The assembled engine, with the stage interactions it showed | `src/SplashTheMusical.Layout/Layered/LayeredEngine.cs`; the track rule of `Routing.Tracks`; the packing of `EdgeFreePlacement.Pack`; the fixed ends, sides and track spacing of `SeparateRuns.cs`, `Ports.cs` and `Placement.cs`; scored by `ElkEngineEntries.Assembled` and `mise run baseline` | Sander 2003, for the tracks; Sander 1996, for a cluster laid out as one node of its parent's run | All 2,424 recordings through `ElkLayoutComparer`, among them `flowchart/e2e-flowchart-nightly-check-shape-themes-07-connect-all-shapes-with-each-other`, `flowchart/docs-flowchart-083`, `flowchart/e2e-conf-and-directives-pr-check-no-config-use-default`, `flowchart/e2e-flowchart-nightly-check-redux-color-subgraphs-03-should-render-collapsed-subgraph-containers`, `flowchart/parser-subgraph-025`, `state/e2e-state-diagram-nightly-check-default-theme` and `state/fuzz-0064da32fd6cb3d4` | Option reference: `spacing.edgeNodeBetweenLayers`, `spacing.edgeEdge`, `hierarchyHandling` | rollout step 11 |
| Flowchart on the engine: the layout choice, the engine's input from the glue's graph, the engine's checks, and the gap of S5 beside a crossed cluster border | `src/SplashTheMusical/Diagrams/GraphLayoutChoice.cs`, `src/SplashTheMusical/Diagrams/Flowchart/FlowchartElkEngine.cs`, `FlowchartModule.Layout`, `ClusterBorderMargin` of `Placement.cs`, `LayeredScratch.Check`; scored by `ElkDrawingTests.cs` and `mise run baseline` | Gansner, Koutsofios, North and Vo 1993, section 3, for the transposition that was tried and dropped | The 837 flowchart recordings, among them `flowchart/e2e-flowchart-nightly-check-redux-color-subgraphs-02-should-render-nested-subgraph-containers`, `flowchart/e2e-flowchart-nightly-check-shape-themes-08-connect-all-shapes-with-each-other`, `flowchart/mermaider-compat-flowchart-subgraph-edges-out` and `flowchart/e2e-flowchart-visual-check-default-theme-new-syntax` | mermaid 12.3.0's `rendering-util/render.ts` and `diagrams/flowchart/elk/detector.ts` | rollout step 12 |
| S5 on nested graphs: the ports of crossed `IncludeChildren` borders, the margins beside a container and under a wide header, and the ends past a fixed end | `src/SplashTheMusical.Layout/Layered/SeparateRuns.cs`, `Placement.cs`, `Ports.cs`, `LayeredGraph.cs`; the S5 entry of `ElkEngineEntries.cs` on nested graphs; scored by `ElkEngineEntries.cs`, `ElkDrawingTests.cs` and the ledgers | Sander 1996, for each container laid out as a run; Brandes and Köpf 2001; Rüegg, Schulze, Carstens and von Hanxleden 2015, section 4, read for the misses left under #422 and not implemented | The 163 nested flowchart and 164 nested state recordings, among them `flowchart/mermaider-compat-flowchart-subgraph-edges-out`, `flowchart/parser-subgraph-038`, `flowchart/mermaider-spec-flowchart-nested-subgraphs`, `flowchart/e2e-flowchart-visual-check-53-handle-nested-subgraphs-with-edges-in-and-out`, `flowchart/e2e-flowchart-visual-check-default-theme-new-syntax`, `state/parser-state-parser-014`, `state/parser-statediagram-023` and `state/e2e-state-diagram-pr-check-should-render-a-state-with-a-note-together-with-another-state`; `clusters.txt`, `crossing-ports.txt` | Option reference: `layered.nodePlacement.bk.edgeStraightening`, `layered.nodePlacement.favorStraightEdges`, `layered.mergeHierarchyEdges` | the step that placed nested graphs in S5 |
