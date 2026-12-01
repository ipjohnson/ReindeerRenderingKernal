# Layered layout stages: flowchart

Each stage of [the design](../design.md) scored alone on the 837 flowchart cases with an `.elk.txt` recording of
mermaid.js 12.3.0, 163 of them nested. [README.md](README.md) gives each measure. `mise run stages`
writes this file. The input match leaves out the type's 50 hand-drawn recordings.

| # | Stage | Measure | Entry | All | Flat | Nested |
|---|---|---|---|---:|---:|---:|
| In | ELK input | Same input | FlowchartElk input | 97.3% (766 of 787) | 97.3% (615 of 632) | 97.4% (151 of 155) |
| S1 | Cycle breaking | Same reversed edges | cycles: depth first, sources first | 94.4% (17 of 18) | 94.4% (17 of 18) | n/a |
| S1 | Cycle breaking | Same reversed edges | cycles: depth first, model order | 88.9% (16 of 18) | 88.9% (16 of 18) | n/a |
| S1 | Cycle breaking | Same reversed edges | engine: depth first, sources first | 100.0% (18 of 18) | 100.0% (18 of 18) | n/a |
| S2 | Layering | Same layers | layers: network simplex, a label takes a layer | 89.3% (545 of 610) | 99.2% (467 of 471) | 56.1% (78 of 139) |
| S2 | Layering | Same layers | layers: network simplex | 87.7% (535 of 610) | 97.0% (457 of 471) | 56.1% (78 of 139) |
| S2 | Layering | Same layers | layers: longest path | 82.0% (500 of 610) | 92.1% (434 of 471) | 47.5% (66 of 139) |
| S2 | Layering | Same layers | engine: network simplex, a centre label takes a layer, balanced | 99.2% (605 of 610) | 99.2% (467 of 471) | 99.3% (138 of 139) |
| S3 | Ordering | Same order | order: barycenter sweeps | 85.2% (259 of 304) | 95.8% (203 of 212) | 60.9% (56 of 92) |
| S3 | Ordering | Same order | order: model order | 85.2% (259 of 304) | 96.2% (204 of 212) | 59.8% (55 of 92) |
| S3 | Ordering | Same order | order: barycenter sweeps, edge order first | 79.3% (241 of 304) | 94.8% (201 of 212) | 43.5% (40 of 92) |
| S3 | Ordering | Same order | engine: barycenter sweeps down and up, model order ties | 89.5% (272 of 304) | 96.2% (204 of 212) | 73.9% (68 of 92) |
| S4 | Ports | Same route ends | ports: (w − 20) / (k + 1) apart | 90.4% (535 of 592) | 89.6% (420 of 469) | 93.5% (115 of 123) |
| S4 | Ports | Same route ends | engine: ends spread on a side in the order of their other ends | 96.6% (572 of 592) | 100.0% (469 of 469) | 83.7% (103 of 123) |
| S5 | Node placement | Boxes and canvas | placement: dagre's Brandes–Köpf, ELK spacing | 60.2% (437 of 726) | 68.0% (437 of 643) | 0.0% (0 of 83) |
| S5 | Node placement | Boxes and canvas | engine: balanced Brandes–Köpf on ports, a track per jog | 77.6% (641 of 826) | 96.7% (641 of 663) | 0.0% (0 of 163) |
| S6 | Edge routing | Same bends | routing: Z routes between ELK's ends | 81.7% (499 of 611) | 84.0% (394 of 469) | 73.9% (105 of 142) |
| S6 | Edge routing | Same bends | engine: orthogonal, a track per overlapping jog | 95.3% (582 of 611) | 99.6% (467 of 469) | 81.0% (115 of 142) |
| S7 | Self loops | Same self-loop bends | self loops: 2 bends | 100.0% (4 of 4) | 100.0% (2 of 2) | 100.0% (2 of 2) |
| S7 | Self loops | Same self-loop bends | engine: before the node, nested in model order | 100.0% (4 of 4) | 100.0% (2 of 2) | 100.0% (2 of 2) |
| S8 | Labels | Label boxes | labels: centre of the middle segment | 57.0% (102 of 179) | 56.2% (82 of 146) | 60.6% (20 of 33) |
| S8 | Labels | Label boxes | engine: centre label on its dummy, end labels at the ports | 96.6% (173 of 179) | 100.0% (146 of 146) | 81.8% (27 of 33) |
| S9 | Nested graphs | Cluster boxes | nested: children's box and padding | 51.5% (84 of 163) | n/a | 51.5% (84 of 163) |
| S9 | Nested graphs | Cluster boxes | engine: children's box grown by padding, header and minimum size | 97.5% (159 of 163) | n/a | 97.5% (159 of 163) |
| S0 | Components | Same component order | components: model order across | 98.4% (120 of 122) | 100.0% (85 of 85) | 94.6% (35 of 37) |
| S0 | Components | Same component order | engine: least source first | 100.0% (122 of 122) | 100.0% (85 of 85) | 100.0% (37 of 37) |
| E | Whole engine | All four | engine: graphs without edges | 100.0% (223 of 223) | 100.0% (203 of 203) | 100.0% (20 of 20) |

## Rules read from the recordings

The values the spikes' spacing and routing rules come from, counted over every recorded ELK call. Each table
gives the eight most common values.

### Gap between layers, flat graphs laid out down

| Value | Count |
|---|---:|
| 40 | 423 |
| 101 | 113 |
| 60 | 90 |
| 80 | 27 |
| 100 | 24 |
| 122 | 6 |
| 15 | 4 |
| 120 | 3 |
| **total** | 697 |

### Gap between neighbours in a layer, flat graphs laid out down

| Value | Count |
|---|---:|
| 40 | 357 |
| 232 | 3 |
| 54 | 3 |
| 109.25 | 2 |
| 136 | 2 |
| 40.43 | 2 |
| 40.89 | 2 |
| 41 | 2 |
| **total** | 438 |

### Least x and y of a leaf, flat graphs laid out down

| Value | Count |
|---|---:|
| 12 12 | 499 |
| 33 12 | 4 |
| 36 12 | 4 |
| 54 12 | 4 |
| 13.5 12 | 2 |
| 15 15 | 2 |
| 16 12 | 2 |
| 18.5 12 | 2 |
| **total** | 525 |

### Bends of a self loop

| Value | Count |
|---|---:|
| 2 | 12 |
| 0 | 1 |
| **total** | 13 |

### Bends of an edge that is not a self loop

| Value | Count |
|---|---:|
| 0 | 1031 |
| 2 | 1020 |
| 4 | 255 |
| 6 | 12 |
| 8 | 4 |
| **total** | 2322 |
