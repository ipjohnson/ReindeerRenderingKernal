# Layered layout stages: class

Each stage of [the design](../design.md) scored alone on the 415 class cases with an `.elk.txt` recording of
mermaid.js 12.3.0, 44 of them nested. [README.md](README.md) gives each measure. `mise run stages`
writes this file. The input match leaves out the type's 50 hand-drawn recordings.

| # | Stage | Measure | Entry | All | Flat | Nested |
|---|---|---|---|---:|---:|---:|
| In | ELK input | Same input | FlowchartElk input | 92.4% (341 of 369) | 92.6% (301 of 325) | 90.9% (40 of 44) |
| S1 | Cycle breaking | Same reversed edges | cycles: depth first, sources first | 100.0% (1 of 1) | 100.0% (1 of 1) | n/a |
| S1 | Cycle breaking | Same reversed edges | cycles: depth first, model order | 100.0% (1 of 1) | 100.0% (1 of 1) | n/a |
| S1 | Cycle breaking | Same reversed edges | engine: depth first, sources first | 100.0% (1 of 1) | 100.0% (1 of 1) | n/a |
| S2 | Layering | Same layers | layers: network simplex, a label takes a layer | 98.9% (184 of 186) | 100.0% (162 of 162) | 91.7% (22 of 24) |
| S2 | Layering | Same layers | layers: network simplex | 83.3% (155 of 186) | 82.1% (133 of 162) | 91.7% (22 of 24) |
| S2 | Layering | Same layers | layers: longest path | 67.2% (125 of 186) | 63.6% (103 of 162) | 91.7% (22 of 24) |
| S2 | Layering | Same layers | engine: network simplex, a centre label takes a layer, balanced | 100.0% (186 of 186) | 100.0% (162 of 162) | 100.0% (24 of 24) |
| S3 | Ordering | Same order | order: barycenter sweeps | 95.2% (138 of 145) | 94.1% (112 of 119) | 100.0% (26 of 26) |
| S3 | Ordering | Same order | order: model order | 93.1% (135 of 145) | 91.6% (109 of 119) | 100.0% (26 of 26) |
| S3 | Ordering | Same order | order: barycenter sweeps, edge order first | 95.2% (138 of 145) | 94.1% (112 of 119) | 100.0% (26 of 26) |
| S3 | Ordering | Same order | engine: barycenter sweeps down and up, model order ties | 94.5% (137 of 145) | 94.1% (112 of 119) | 96.2% (25 of 26) |
| S4 | Ports | Same route ends | ports: (w − 20) / (k + 1) apart | 96.8% (180 of 186) | 96.3% (156 of 162) | 100.0% (24 of 24) |
| S4 | Ports | Same route ends | engine: ends spread on a side in the order of their other ends | 100.0% (186 of 186) | 100.0% (162 of 162) | 100.0% (24 of 24) |
| S5 | Node placement | Boxes and canvas | placement: dagre's Brandes–Köpf, ELK spacing | 71.5% (269 of 376) | 80.3% (269 of 335) | 0.0% (0 of 41) |
| S5 | Node placement | Boxes and canvas | engine: balanced Brandes–Köpf on ports, a track per jog | 88.1% (364 of 413) | 98.6% (364 of 369) | 0.0% (0 of 44) |
| S6 | Edge routing | Same bends | routing: Z routes between ELK's ends | 94.1% (177 of 188) | 93.8% (152 of 162) | 96.2% (25 of 26) |
| S6 | Edge routing | Same bends | engine: orthogonal, a track per overlapping jog | 98.9% (186 of 188) | 100.0% (162 of 162) | 92.3% (24 of 26) |
| S7 | Self loops | Same self-loop bends | self loops: 2 bends | 100.0% (4 of 4) | 100.0% (4 of 4) | n/a |
| S7 | Self loops | Same self-loop bends | engine: before the node, nested in model order | 100.0% (4 of 4) | 100.0% (4 of 4) | n/a |
| S8 | Labels | Label boxes | labels: centre of the middle segment | 59.4% (63 of 106) | 55.2% (48 of 87) | 78.9% (15 of 19) |
| S8 | Labels | Label boxes | engine: centre label on its dummy, end labels at the ports | 100.0% (106 of 106) | 100.0% (87 of 87) | 100.0% (19 of 19) |
| S9 | Nested graphs | Cluster boxes | nested: children's box and padding | 93.2% (41 of 44) | n/a | 93.2% (41 of 44) |
| S9 | Nested graphs | Cluster boxes | engine: children's box grown by padding, header and minimum size | 100.0% (44 of 44) | n/a | 100.0% (44 of 44) |
| S0 | Components | Same component order | components: model order across | 89.8% (79 of 88) | 89.2% (74 of 83) | 100.0% (5 of 5) |
| S0 | Components | Same component order | engine: least source first | 100.0% (88 of 88) | 100.0% (83 of 83) | 100.0% (5 of 5) |
| E | Whole engine | All four | engine: graphs without edges | 99.6% (224 of 225) | 100.0% (207 of 207) | 94.4% (17 of 18) |

## Rules read from the recordings

The values the spikes' spacing and routing rules come from, counted over every recorded ELK call. Each table
gives the eight most common values.

### Gap between layers, flat graphs laid out down

| Value | Count |
|---|---:|
| 40 | 120 |
| 101 | 31 |
| 100 | 12 |
| 154 | 12 |
| 60 | 5 |
| 93 | 5 |
| 121.5 | 4 |
| 105 | 1 |
| **total** | 198 |

### Gap between neighbours in a layer, flat graphs laid out down

| Value | Count |
|---|---:|
| 40 | 247 |
| 191.85 | 9 |
| 46.83 | 8 |
| 41.55 | 6 |
| 182.98 | 4 |
| 43.89 | 4 |
| 46.72 | 4 |
| 47.06 | 4 |
| **total** | 377 |

### Least x and y of a leaf, flat graphs laid out down

| Value | Count |
|---|---:|
| 12 12 | 343 |
| 102.94 12 | 2 |
| 12.42 12 | 2 |
| 29.94 12 | 2 |
| 75.7 12 | 2 |
| 13.42 12 | 1 |
| 14.42 12 | 1 |
| 65.53 12 | 1 |
| **total** | 354 |

### Bends of a self loop

| Value | Count |
|---|---:|
| 2 | 4 |
| **total** | 4 |

### Bends of an edge that is not a self loop

| Value | Count |
|---|---:|
| 0 | 246 |
| 2 | 167 |
| 4 | 74 |
| **total** | 487 |
