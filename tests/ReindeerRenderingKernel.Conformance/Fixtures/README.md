# Fixtures

The ELK logs the conformance tests compare the engine's stages with, and the lists of the calls where the engine does
not give ELK's numbers. They come from `tests/SplashTheMusical.Conformance/Fixtures` of
[SplashTheMusical](https://github.com/ipjohnson/SplashTheMusical) at commit `9a12f6ce1`, where `tools/oracle` writes the
logs.

| File | What it holds |
|---|---|
| `elk-logs/<type>.txt` | ELK's progress log on every recorded call of the type's cases in `corpus` |
| `elk-seeds/<seed>.txt` | ELK's progress log at `randomSeed` 2 to 9 on the calls whose order changes with the seed |
| `rrk-exact.txt` | The calls a stage test of the engine does not hold exactly, under the issue of each cause |
| `elk-order.txt`, `elk-layers-and-bends.txt`, `elk-placement.txt` | The cases where the engine's order, layers, routes or boxes differ from ELK's |
| `elk-greedy.txt` | elkjs 0.12.1's layouts of 90 graphs with cycles that leave cycle breaking at `GREEDY`, which `RrkGreedyTests` reads |
| `elk-greedy.mjs` | The script that writes the graphs of `elk-greedy.txt` |

## Greedy cycle breaking

Mermaid sets `DEPTH_FIRST` on every node it gives options. Only four class recordings of the corpus leave a node with
children at ELK's default `GREEDY`, the namespaces of a class of the same id, and none of them has an edge. So no
recording holds the greedy breaker's draws. `elk-greedy.mjs` writes 90 seeded graphs in the input lines of an `.elk.txt` file: a
third flat with `GREEDY` on the root, a third nested with `GREEDY` on the root, and a third nested with mermaid's
`DEPTH_FIRST` on the root and containers that leave the option out. Its containers get the options mermaid gives a
flowchart subgraph, and some are `SEPARATE_CHILDREN` with a direction of their own. SplashTheMusical's
`tools/oracle/elk-probe.mjs` lays them out and writes the file:

```
node elk-greedy.mjs 24 90 > graphs.txt
node <SplashTheMusical>/tools/oracle/elk-probe.mjs graphs.txt > elk-greedy.txt
```

The third comment line of `elk-greedy.txt` names the script and its arguments in place of the probe's path.

RRK gives elkjs's numbers on 88 of the 90 calls. Layouts 60 and 69 have another root size. Each has a
`SEPARATE_CHILDREN` container holding an `INCLUDE_CHILDREN` container, and self loops, and no other cycle, so the greedy
breaker turns no edge and draws nothing there. With `DEPTH_FIRST` on every graph they differ from elkjs in the same
numbers, and without their self loops or without the separate run they do not differ. `RrkGreedyTests` lists them.

Each list starts with comment lines that say which test reads it and how. The issue numbers in them are issues of
SplashTheMusical.

## ELK logs

SplashTheMusical's `mise run elk-logs` lays out every recorded ELK call of the corpus again with elkjs's
`{ logging: true }` and writes ELK's progress log. The run with the log must give the recorded result. `ElkLogs` reads
the files, and `ElkLogsTests` holds them to the recordings.

ELK's log names a node by the text of its first label, or else by its id after its parents' ids joined with dots, and a
dummy by its type and its index in its layer. So the run gives elkjs a copy of the graph in which each node and port has
a token of its own as its id and as the text of its first label, and the lines name each node by its id again. A node
that mermaid.js gives twice under one id is two nodes of the copy.

ELK logs three things for mermaid's options. `SortByInputModelProcessor` logs each layer and each node's port list after
it sorts them. It runs on a graph that sets `considerModelOrder.strategy`, which mermaid sets on the root alone.
`BKNodePlacer` logs the size of each of its four layouts, the layouts whose order it checked, the one it chose and the
nodes of its blocks. A separate run logs the classes of its processors. `LayerSweepCrossingMinimizer` logs nothing, so
the order P3 leaves is read from `BKNodePlacer`'s blocks. For the balanced layout they are one list of every node in
layer order, which is P3's order after `InLayerConstraintProcessor`, `LabelDummySwitcher`, `HyperedgeDummyMerger` and a
separate run's greedy switch. A graph that `SortByInputModelProcessor` sorted is split into its layers: a node keeps its
layer after P2, and a dummy's index starts a layer at 0. elkjs fails on a nested graph that sets
`considerModelOrder.strategy`, so a nested graph's order stays one list. The four layouts are then each laid out alone
with `elk.layered.nodePlacement.bk.fixedAlignment` on the root, and their sizes recorded.

The file starts with two comment lines, the command and the elkjs version. Each recorded call is a `case` line when its
case starts, a `layout` line and its log:

| Line | Fields |
|---|---|
| `case` | the case, such as `flowchart/docs-flowchart-007` |
| `layout` | the call's number in the case's `.elk.txt` file |
| `task` | its depth, 0 for `Recursive Graph Layout`, and its name as ELK gives it. Every task of the log, depth first. The lines below belong to the task before them |
| `module` | the slot and the class of a processor, as a separate run logs them |
| `sorted-ports` | the graph, the node, and one field per port: its index, then `>>` or `<<`, the index of the port at the other end and its node when the port has one edge |
| `sorted` | the graph, the layer, and its nodes after `SortByInputModelProcessor` |
| `bk-size` | the graph, a layout (`RIGHTDOWN`, `RIGHTUP`, `LEFTDOWN` or `LEFTUP`) and its size |
| `bk-feasible` | the graph, a layout whose order `BKNodePlacer` checked, and `true` or `false` |
| `bk-chosen` | the graph and the layout `BKNodePlacer` chose |
| `bk-order` | the graph, the layer, and its nodes as `BKNodePlacer` reads them. The layer is empty for a graph without `sorted` lines, whose one line holds every node in layer order |
| `bk-block` | the graph, the block's root and its nodes, for a chosen layout other than `BALANCED` |
| `bk-fixed` | the root graph, a layout and its size when it is computed alone |

A graph is named by the id of the node whose children it holds. A node in a list is its id, escaped as in an ELK file
with `\s` for a space and `\(` for a leading parenthesis, or a dummy written `(<type>)<index>`, such as
`(long_edge)0`, with its index in its layer when ELK logged it. `sorted-ports` lines are logged as each layer is sorted,
so a dummy of a later layer has its index before its layer's sort. Sizes are written as elkjs writes them.

The files of `elk-seeds` have the same lines. SplashTheMusical's `mise run elk-seeds` writes them with
`elk-probe.mjs --option randomSeed=N`.
