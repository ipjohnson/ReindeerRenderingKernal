# Layered layout stages

Each stage of [the design](design.md) scored alone on the 2,305 corpus cases with an `.elk.txt` recording of
mermaid.js 12.3.0, 487 of them nested. `ElkStageComparer` in `tests/SplashTheMusical.Conformance` holds the
measures of the design's section "How a stage is measured". Each measure gives the stage what the stages before it
would give, taken from ELK's recorded result, and scores the stage's output on one measure. `mise run stages` writes
this file, and `ElkStageComparerTests` fails when it is out of date.

An entry is one way of doing a stage. The spikes of the design, in `ElkStageSpikes`, are the first entries. Each
rollout step adds its engine stage as an entry. A case passes when every ELK call it records that the measure
applies to passes. A case is nested when one of its calls has a cluster. A cell gives the share of the type's cases
the entry applies to, and n/a when it applies to none.

## Summary

| # | Stage | Measure | Entry | Cases | Share | Flat | Nested |
|---|---|---|---|---:|---:|---:|---:|
| In | ELK input | Same input | FlowchartElk input | 1,826 | 98.2% | 98.0% | 99.2% |
| S1 | Cycle breaking | Same reversed edges | cycles: depth first, sources first | 93 | 95.7% | 97.8% | 93.8% |
| S1 | Cycle breaking | Same reversed edges | cycles: depth first, model order | 93 | 93.5% | 95.6% | 91.7% |
| S2 | Layering | Same layers | layers: network simplex, a label takes a layer | 1,654 | 89.4% | 99.4% | 58.5% |
| S2 | Layering | Same layers | layers: network simplex | 1,654 | 85.2% | 95.0% | 55.1% |
| S2 | Layering | Same layers | layers: longest path | 1,654 | 76.6% | 84.3% | 52.8% |
| S3 | Ordering | Same order | order: barycenter sweeps | 844 | 89.5% | 94.4% | 76.8% |
| S3 | Ordering | Same order | order: model order | 844 | 86.3% | 91.9% | 71.7% |
| S3 | Ordering | Same order | order: barycenter sweeps, edge order first | 844 | 79.7% | 90.0% | 53.6% |
| S4 | Ports | Same route ends | ports: (w − 20) / (k + 1) apart | 1,618 | 81.5% | 85.2% | 68.7% |
| S5 | Node placement | Boxes and canvas | placement: dagre's Brandes–Köpf, ELK spacing | 1,970 | 47.3% | 55.1% | 0.0% |
| S6 | Edge routing | Same bends | routing: Z routes between ELK's ends | 1,654 | 82.9% | 85.6% | 74.7% |
| S7 | Self loops | Same self-loop bends | self loops: 2 bends | 43 | 83.7% | 100.0% | 46.2% |
| S8 | Labels | Label boxes | labels: centre of the middle segment | 816 | 66.4% | 67.1% | 63.0% |
| S9 | Nested graphs | Cluster boxes | nested: children's box and padding | 487 | 69.8% | n/a | 69.8% |
| S0 | Components | Same component order | components: model order across | 378 | 95.8% | 95.5% | 97.1% |
| S0 | Components | Same component order | engine: least source first | 378 | 99.5% | 99.4% | 100.0% |
| E | Whole engine | All four | engine: graphs without edges | 639 | 99.5% | 100.0% | 96.0% |

## In ELK input

Same input. `FlowchartElk` builds the graph mermaid.js gives ELK, from the module's layout data, and `ElkInputComparer`
compares it with the recording's input lines: each node with its parent and size, each option of a node and an edge
label in key order, each label with its text and size, and each edge with its ends, in the recorded order. Sizes
compare within 0.01. A case passes when its input is the same. The 172 hand-drawn recordings of the five types
are left out, because mermaid.js sizes their nodes from roughjs's random strokes. `Fixtures/elk-inputs.txt` lists
each case that differs under its issue. Agentflow and usecase have no module yet.

| Entry | Cases | flowchart | state | class | er | requirement | agentflow | usecase | all |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| FlowchartElk input | all | 98.7% (744 of 754) | 98.9% (276 of 279) | 99.4% (330 of 332) | 95.1% (291 of 306) | 98.7% (153 of 155) | n/a | n/a | 98.2% (1794 of 1826) |
|  | flat | 98.8% (594 of 601) | 98.0% (146 of 149) | 99.3% (291 of 293) | 94.5% (256 of 271) | 98.7% (153 of 155) | n/a | n/a | 98.0% (1440 of 1469) |
|  | nested | 98.0% (150 of 153) | 100.0% (130 of 130) | 100.0% (39 of 39) | 100.0% (35 of 35) | n/a | n/a | n/a | 99.2% (354 of 357) |

## S1 Cycle breaking

Same reversed edges. The stage is given the leaves and the edges between them in input order. A call passes when the stage reverses an edge whose ends ELK put in different layers if and only if ELK put its target in the earlier layer. The measure applies to the calls where ELK or the stage reverses an edge.

| Entry | Cases | flowchart | state | class | er | requirement | agentflow | usecase | all |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| cycles: depth first, sources first | all | 89.5% (17 of 19) | 98.4% (62 of 63) | 100.0% (1 of 1) | 100.0% (7 of 7) | n/a | 66.7% (2 of 3) | n/a | 95.7% (89 of 93) |
|  | flat | 94.4% (17 of 18) | 100.0% (17 of 17) | 100.0% (1 of 1) | 100.0% (7 of 7) | n/a | 100.0% (2 of 2) | n/a | 97.8% (44 of 45) |
|  | nested | 0.0% (0 of 1) | 97.8% (45 of 46) | n/a | n/a | n/a | 0.0% (0 of 1) | n/a | 93.8% (45 of 48) |
| cycles: depth first, model order | all | 84.2% (16 of 19) | 96.8% (61 of 63) | 100.0% (1 of 1) | 100.0% (7 of 7) | n/a | 66.7% (2 of 3) | n/a | 93.5% (87 of 93) |
|  | flat | 88.9% (16 of 18) | 100.0% (17 of 17) | 100.0% (1 of 1) | 100.0% (7 of 7) | n/a | 100.0% (2 of 2) | n/a | 95.6% (43 of 45) |
|  | nested | 0.0% (0 of 1) | 95.7% (44 of 46) | n/a | n/a | n/a | 0.0% (0 of 1) | n/a | 91.7% (44 of 48) |

## S2 Layering

Same layers. The stage is given ELK's orientation of every edge whose ends are in different layers, and the node sizes. A call passes when every leaf is in ELK's layer. The measure applies to the calls with more than one layer.

| Entry | Cases | flowchart | state | class | er | requirement | agentflow | usecase | all |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| layers: network simplex, a label takes a layer | all | 89.3% (534 of 598) | 65.1% (157 of 241) | 98.9% (181 of 183) | 97.5% (275 of 282) | 100.0% (141 of 141) | 91.5% (118 of 129) | 90.0% (72 of 80) | 89.4% (1478 of 1654) |
|  | flat | 99.1% (457 of 461) | 99.1% (112 of 113) | 100.0% (159 of 159) | 98.8% (255 of 258) | 100.0% (141 of 141) | 100.0% (65 of 65) | 100.0% (52 of 52) | 99.4% (1241 of 1249) |
|  | nested | 56.2% (77 of 137) | 35.2% (45 of 128) | 91.7% (22 of 24) | 83.3% (20 of 24) | n/a | 82.8% (53 of 64) | 71.4% (20 of 28) | 58.5% (237 of 405) |
| layers: network simplex | all | 87.6% (524 of 598) | 59.8% (144 of 241) | 83.1% (152 of 183) | 97.5% (275 of 282) | 100.0% (141 of 141) | 89.9% (116 of 129) | 72.5% (58 of 80) | 85.2% (1410 of 1654) |
|  | flat | 97.0% (447 of 461) | 92.0% (104 of 113) | 81.8% (130 of 159) | 98.8% (255 of 258) | 100.0% (141 of 141) | 96.9% (63 of 65) | 90.4% (47 of 52) | 95.0% (1187 of 1249) |
|  | nested | 56.2% (77 of 137) | 31.3% (40 of 128) | 91.7% (22 of 24) | 83.3% (20 of 24) | n/a | 82.8% (53 of 64) | 39.3% (11 of 28) | 55.1% (223 of 405) |
| layers: longest path | all | 81.9% (490 of 598) | 59.8% (144 of 241) | 66.7% (122 of 183) | 78.7% (222 of 282) | 95.0% (134 of 141) | 78.3% (101 of 129) | 67.5% (54 of 80) | 76.6% (1267 of 1654) |
|  | flat | 92.2% (425 of 461) | 89.4% (101 of 113) | 62.9% (100 of 159) | 78.3% (202 of 258) | 95.0% (134 of 141) | 73.8% (48 of 65) | 82.7% (43 of 52) | 84.3% (1053 of 1249) |
|  | nested | 47.4% (65 of 137) | 33.6% (43 of 128) | 91.7% (22 of 24) | 83.3% (20 of 24) | n/a | 82.8% (53 of 64) | 39.3% (11 of 28) | 52.8% (214 of 405) |

## S3 Ordering

Same order. The stage is given ELK's layers. A call passes when the leaves of each layer are in ELK's order. The measure applies to the calls where a layer holds two leaves or more.

| Entry | Cases | flowchart | state | class | er | requirement | agentflow | usecase | all |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| order: barycenter sweeps | all | 85.1% (257 of 302) | 94.0% (94 of 100) | 95.2% (138 of 145) | 90.1% (118 of 131) | 90.0% (54 of 60) | 87.0% (40 of 46) | 90.0% (54 of 60) | 89.5% (755 of 844) |
|  | flat | 95.7% (201 of 210) | 97.2% (35 of 36) | 94.1% (112 of 119) | 90.8% (109 of 120) | 90.0% (54 of 60) | 100.0% (26 of 26) | 100.0% (36 of 36) | 94.4% (573 of 607) |
|  | nested | 60.9% (56 of 92) | 92.2% (59 of 64) | 100.0% (26 of 26) | 81.8% (9 of 11) | n/a | 70.0% (14 of 20) | 75.0% (18 of 24) | 76.8% (182 of 237) |
| order: model order | all | 85.1% (257 of 302) | 93.0% (93 of 100) | 93.1% (135 of 145) | 87.8% (115 of 131) | 76.7% (46 of 60) | 87.0% (40 of 46) | 70.0% (42 of 60) | 86.3% (728 of 844) |
|  | flat | 96.2% (202 of 210) | 94.4% (34 of 36) | 91.6% (109 of 119) | 88.3% (106 of 120) | 76.7% (46 of 60) | 100.0% (26 of 26) | 97.2% (35 of 36) | 91.9% (558 of 607) |
|  | nested | 59.8% (55 of 92) | 92.2% (59 of 64) | 100.0% (26 of 26) | 81.8% (9 of 11) | n/a | 70.0% (14 of 20) | 29.2% (7 of 24) | 71.7% (170 of 237) |
| order: barycenter sweeps, edge order first | all | 79.1% (239 of 302) | 55.0% (55 of 100) | 95.2% (138 of 145) | 77.1% (101 of 131) | 81.7% (49 of 60) | 84.8% (39 of 46) | 86.7% (52 of 60) | 79.7% (673 of 844) |
|  | flat | 94.8% (199 of 210) | 97.2% (35 of 36) | 94.1% (112 of 119) | 77.5% (93 of 120) | 81.7% (49 of 60) | 100.0% (26 of 26) | 88.9% (32 of 36) | 90.0% (546 of 607) |
|  | nested | 43.5% (40 of 92) | 31.3% (20 of 64) | 100.0% (26 of 26) | 72.7% (8 of 11) | n/a | 65.0% (13 of 20) | 83.3% (20 of 24) | 53.6% (127 of 237) |

## S4 Ports

Same route ends. The stage is given ELK's node boxes and layers. A call passes when every end on a leaf of a route between leaves of different layers is within 0.5 of ELK's across the layout direction. The measure applies to the calls with such a route.

| Entry | Cases | flowchart | state | class | er | requirement | agentflow | usecase | all |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| ports: (w − 20) / (k + 1) apart | all | 90.2% (523 of 580) | 15.3% (36 of 236) | 96.7% (177 of 183) | 96.0% (263 of 274) | 100.0% (141 of 141) | 100.0% (124 of 124) | 67.5% (54 of 80) | 81.5% (1318 of 1618) |
|  | flat | 89.3% (410 of 459) | 7.1% (8 of 113) | 96.2% (153 of 159) | 96.1% (248 of 258) | 100.0% (141 of 141) | 100.0% (65 of 65) | 73.1% (38 of 52) | 85.2% (1063 of 1247) |
|  | nested | 93.4% (113 of 121) | 22.8% (28 of 123) | 100.0% (24 of 24) | 93.8% (15 of 16) | n/a | 100.0% (59 of 59) | 57.1% (16 of 28) | 68.7% (255 of 371) |

## S5 Node placement

Boxes and canvas. The stage is given ELK's layers and order. A call passes when the comparer's boxes and canvas measure passes. The measure applies to the calls with a leaf.

| Entry | Cases | flowchart | state | class | er | requirement | agentflow | usecase | all |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| placement: dagre's Brandes–Köpf, ELK spacing | all | 59.7% (417 of 698) | 18.0% (32 of 178) | 69.4% (238 of 343) | 16.1% (53 of 330) | 23.0% (37 of 161) | 59.7% (105 of 176) | 59.5% (50 of 84) | 47.3% (932 of 1970) |
|  | flat | 67.7% (417 of 616) | 24.6% (32 of 130) | 78.5% (238 of 303) | 17.7% (53 of 299) | 23.0% (37 of 161) | 92.1% (105 of 114) | 74.6% (50 of 67) | 55.1% (932 of 1690) |
|  | nested | 0.0% (0 of 82) | 0.0% (0 of 48) | 0.0% (0 of 40) | 0.0% (0 of 31) | n/a | 0.0% (0 of 62) | 0.0% (0 of 17) | 0.0% (0 of 280) |

## S6 Edge routing

Same bends. The stage is given ELK's node boxes and route ends. A call passes when every route that is not a self loop has as many bends as ELK's. The measure applies to the calls with such a route.

| Entry | Cases | flowchart | state | class | er | requirement | agentflow | usecase | all |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| routing: Z routes between ELK's ends | all | 81.3% (487 of 599) | 65.4% (157 of 240) | 94.1% (174 of 185) | 87.2% (245 of 281) | 87.9% (124 of 141) | 89.8% (115 of 128) | 86.3% (69 of 80) | 82.9% (1371 of 1654) |
|  | flat | 83.7% (384 of 459) | 64.6% (73 of 113) | 93.7% (149 of 159) | 87.2% (225 of 258) | 87.9% (124 of 141) | 100.0% (65 of 65) | 90.4% (47 of 52) | 85.6% (1067 of 1247) |
|  | nested | 73.6% (103 of 140) | 66.1% (84 of 127) | 96.2% (25 of 26) | 87.0% (20 of 23) | n/a | 79.4% (50 of 63) | 78.6% (22 of 28) | 74.7% (304 of 407) |

## S7 Self loops

Same self-loop bends. The stage is given ELK's node boxes. A call passes when every self loop has as many bends as ELK's. The measure applies to the calls with a routed self loop.

| Entry | Cases | flowchart | state | class | er | requirement | agentflow | usecase | all |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| self loops: 2 bends | all | 80.0% (4 of 5) | 75.0% (6 of 8) | 100.0% (4 of 4) | 100.0% (19 of 19) | n/a | 33.3% (2 of 6) | 100.0% (1 of 1) | 83.7% (36 of 43) |
|  | flat | 100.0% (2 of 2) | 100.0% (3 of 3) | 100.0% (4 of 4) | 100.0% (19 of 19) | n/a | 100.0% (2 of 2) | n/a | 100.0% (30 of 30) |
|  | nested | 66.7% (2 of 3) | 60.0% (3 of 5) | n/a | n/a | n/a | 0.0% (0 of 4) | 100.0% (1 of 1) | 46.2% (6 of 13) |

## S8 Labels

Label boxes. The stage is given ELK's routes. A call passes when every sized centre label's box overlaps ELK's by 80% of the larger box. The measure applies to the calls with a sized centre label on an edge that is not a self loop.

| Entry | Cases | flowchart | state | class | er | requirement | agentflow | usecase | all |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| labels: centre of the middle segment | all | 54.7% (93 of 170) | 54.8% (46 of 84) | 59.0% (62 of 105) | 72.2% (200 of 277) | 87.2% (123 of 141) | 30.8% (4 of 13) | 53.8% (14 of 26) | 66.4% (542 of 816) |
|  | flat | 54.0% (75 of 139) | 47.4% (18 of 38) | 54.7% (47 of 86) | 70.1% (178 of 254) | 87.2% (123 of 141) | 50.0% (4 of 8) | 83.3% (10 of 12) | 67.1% (455 of 678) |
|  | nested | 58.1% (18 of 31) | 60.9% (28 of 46) | 78.9% (15 of 19) | 95.7% (22 of 23) | n/a | 0.0% (0 of 5) | 28.6% (4 of 14) | 63.0% (87 of 138) |

## S9 Nested graphs

Cluster boxes. The stage is given ELK's boxes of each cluster's children. A call passes when every cluster's box overlaps ELK's by 80% of the larger box. The measure applies to the calls with a cluster.

| Entry | Cases | flowchart | state | class | er | requirement | agentflow | usecase | all |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| nested: children's box and padding | all | 50.9% (82 of 161) | 59.0% (79 of 134) | 93.0% (40 of 43) | 100.0% (37 of 37) | n/a | 93.5% (72 of 77) | 85.7% (30 of 35) | 69.8% (340 of 487) |
|  | flat | n/a | n/a | n/a | n/a | n/a | n/a | n/a | n/a |
|  | nested | 50.9% (82 of 161) | 59.0% (79 of 134) | 93.0% (40 of 43) | 100.0% (37 of 37) | n/a | 93.5% (72 of 77) | 85.7% (30 of 35) | 69.8% (340 of 487) |

## S0 Components

Same component order. The stage is given ELK's boxes. A call passes when the root's connected components follow each other across the layout direction in ELK's order. The measure applies to the calls whose root has two components or more.

| Entry | Cases | flowchart | state | class | er | requirement | agentflow | usecase | all |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| components: model order across | all | 98.3% (117 of 119) | 100.0% (18 of 18) | 89.8% (79 of 88) | 95.0% (57 of 60) | 100.0% (42 of 42) | 96.4% (27 of 28) | 95.7% (22 of 23) | 95.8% (362 of 378) |
|  | flat | 100.0% (83 of 83) | 100.0% (7 of 7) | 89.2% (74 of 83) | 94.9% (56 of 59) | 100.0% (42 of 42) | 94.1% (16 of 17) | 94.4% (17 of 18) | 95.5% (295 of 309) |
|  | nested | 94.4% (34 of 36) | 100.0% (11 of 11) | 100.0% (5 of 5) | 100.0% (1 of 1) | n/a | 100.0% (11 of 11) | 100.0% (5 of 5) | 97.1% (67 of 69) |
| engine: least source first | all | 100.0% (119 of 119) | 100.0% (18 of 18) | 100.0% (88 of 88) | 96.7% (58 of 60) | 100.0% (42 of 42) | 100.0% (28 of 28) | 100.0% (23 of 23) | 99.5% (376 of 378) |
|  | flat | 100.0% (83 of 83) | 100.0% (7 of 7) | 100.0% (83 of 83) | 96.6% (57 of 59) | 100.0% (42 of 42) | 100.0% (17 of 17) | 100.0% (18 of 18) | 99.4% (307 of 309) |
|  | nested | 100.0% (36 of 36) | 100.0% (11 of 11) | 100.0% (5 of 5) | 100.0% (1 of 1) | n/a | 100.0% (11 of 11) | 100.0% (5 of 5) | 100.0% (69 of 69) |

## E Whole engine

All four. The stage is given nothing. A call passes when the comparer's same layers, same order, boxes and canvas and same bends all pass. The measure applies to the calls the entry lays out.

| Entry | Cases | flowchart | state | class | er | requirement | agentflow | usecase | all |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| engine: graphs without edges | all | 100.0% (203 of 203) | 97.7% (43 of 44) | 100.0% (195 of 195) | 98.5% (65 of 66) | 100.0% (38 of 38) | 98.4% (60 of 61) | 100.0% (32 of 32) | 99.5% (636 of 639) |
|  | flat | 100.0% (183 of 183) | 100.0% (37 of 37) | 100.0% (178 of 178) | 100.0% (52 of 52) | 100.0% (38 of 38) | 100.0% (51 of 51) | 100.0% (25 of 25) | 100.0% (564 of 564) |
|  | nested | 100.0% (20 of 20) | 85.7% (6 of 7) | 100.0% (17 of 17) | 92.9% (13 of 14) | n/a | 90.0% (9 of 10) | 100.0% (7 of 7) | 96.0% (72 of 75) |

## Rules read from the recordings

The values the spikes' spacing and routing rules come from, counted over every recorded ELK call. Each table
gives the eight most common values.

### Gap between layers, flat graphs laid out down

| Value | Count |
|---|---:|
| 40 | 868 |
| 101 | 651 |
| 60 | 132 |
| 100 | 108 |
| 80 | 30 |
| 121 | 16 |
| 122 | 15 |
| 154 | 12 |
| **total** | 1884 |

### Gap between neighbours in a layer, flat graphs laid out down

| Value | Count |
|---|---:|
| 40 | 986 |
| 68.8 | 36 |
| 105.3 | 12 |
| 46.22 | 12 |
| 57.09 | 12 |
| 83.47 | 12 |
| 120.47 | 9 |
| 191.85 | 9 |
| **total** | 1416 |

### Least x and y of a leaf, flat graphs laid out down

| Value | Count |
|---|---:|
| 12 12 | 1434 |
| 14.5 12 | 8 |
| 93.59 12 | 7 |
| 22.65 12 | 6 |
| 33 12 | 4 |
| 36 12 | 4 |
| 54 12 | 4 |
| 44.5 12 | 3 |
| **total** | 1520 |

### Bends of a self loop

| Value | Count |
|---|---:|
| 2 | 49 |
| 0 | 6 |
| 4 | 2 |
| **total** | 57 |

### Bends of an edge that is not a self loop

| Value | Count |
|---|---:|
| 0 | 2883 |
| 2 | 2035 |
| 4 | 715 |
| 6 | 14 |
| 8 | 4 |
| **total** | 5651 |
