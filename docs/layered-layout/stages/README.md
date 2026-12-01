# Layered layout stages

Each stage of [the design](../design.md) scored alone on the corpus cases with an `.elk.txt` recording, one file per
type, so branches that change different types do not change the same file. `ElkStageComparer` in
`tests/SplashTheMusical.Conformance` holds the measures of the design's section "How a stage is measured". Each
measure gives the stage what the stages before it would give, taken from ELK's recorded result, and scores the
stage's output on one measure. `mise run stages` writes these files, and `ElkStageComparerTests` fails when one is
out of date. `mise run stage-totals` adds the types up.

An entry is one way of doing a stage. The spikes of the design, in `ElkStageSpikes`, are the first entries. Each
rollout step adds its engine stage as an entry. A case passes when every ELK call it records that the measure
applies to passes. A case is nested when one of its calls has a cluster. A cell gives the share of the type's cases
the entry applies to, and n/a when it applies to none.

## In ELK input

Same input. `FlowchartElk` builds the graph mermaid.js gives ELK, from the module's layout data, and `ElkInputComparer`
compares it with the recording's input lines: each node with its parent and size, each option of a node and an edge
label in key order, each label with its text and size, and each edge with its ends, in the recorded order. Sizes
compare within 0.01. A case passes when its input is the same. Hand-drawn recordings are left out,
because mermaid.js sizes their nodes from roughjs's random strokes. `Fixtures/elk-inputs.txt` lists each case that
differs under its issue. The measure applies to flowchart, state, class, er, requirement.

## S1 Cycle breaking

Same reversed edges. The stage is given the leaves and the edges between them in input order. A call passes when the stage reverses an edge whose ends ELK put in different layers if and only if ELK put its target in the earlier layer, read along the direction of the innermost graph laid out on its own that holds both ends. The measure applies to the calls where ELK or the stage reverses an edge.

## S2 Layering

Same layers. The stage is given ELK's orientation of every edge whose ends are in different layers, and the node sizes. In a nested graph each edge between two children of a container takes ELK's orientation of their boxes along the container's direction, and the engine's layers are read from its sketch of the boxes. A call passes when every leaf is in ELK's layer. The measure applies to the calls with more than one layer.

## S3 Ordering

Same order. The stage is given ELK's layers. In a nested graph each container's children take the layers ELK's boxes give them along its direction, and the engine's order is read across its sketch of the boxes. A call passes when the leaves of each layer are in ELK's order. The measure applies to the calls where a layer holds two leaves or more.

## S4 Ports

Same route ends. The stage is given ELK's node boxes and layers, and for an engine entry ELK's order. A call passes when every end on a leaf of a route between leaves of different layers is within 0.5 of ELK's across the layout direction. The measure applies to the calls with such a route.

## S5 Node placement

Boxes and canvas. The stage is given ELK's layers and order. A call passes when the comparer's boxes and canvas measure passes. The measure applies to the calls with a leaf.

## S6 Edge routing

Same bends. The stage is given ELK's node boxes and route ends, and for an engine entry ELK's layers and order and where ELK's routes cross each layer. A call passes when every route that is not a self loop has as many bends as ELK's. The measure applies to the calls with such a route.

## S7 Self loops

Same self-loop bends. The stage is given ELK's node boxes. A call passes when every self loop, an edge given the same node as its source and target, has as many bends as ELK's. The measure applies to the calls with a routed self loop.

## S8 Labels

Label boxes. The stage is given ELK's routes. A call passes when every sized centre label's box overlaps ELK's by 80% of the larger box. The measure applies to the calls with a sized centre label on an edge that is not a self loop.

## S9 Nested graphs

Cluster boxes. The stage is given ELK's boxes of each cluster's children. A call passes when every cluster's box overlaps ELK's by 80% of the larger box. The measure applies to the calls with a cluster.

## S0 Components

Same component order. The stage is given ELK's boxes. A call passes when the root's connected components follow each other across the layout direction in ELK's order. The measure applies to the calls whose root has two components or more.

## E Whole engine

All four. The stage is given nothing. A call passes when the comparer's same layers, same order, boxes and canvas and same bends all pass. The measure applies to the calls the entry lays out.
