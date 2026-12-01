# Layered layout stages: state

Each stage of [the design](../design.md) scored alone on the 324 state cases with an `.elk.txt` recording of
mermaid.js 12.3.0, 164 of them nested. [README.md](README.md) gives each measure. `mise run stages`
writes this file. The input match leaves out the type's 5 hand-drawn recordings.

| # | Stage | Measure | Entry | All | Flat | Nested |
|---|---|---|---|---:|---:|---:|
| In | ELK input | Same input | FlowchartElk input | 97.2% (310 of 319) | 96.2% (153 of 159) | 98.1% (157 of 160) |
| S1 | Cycle breaking | Same reversed edges | cycles: depth first, sources first | 100.0% (63 of 63) | 100.0% (18 of 18) | 100.0% (45 of 45) |
| S1 | Cycle breaking | Same reversed edges | cycles: depth first, model order | 98.4% (62 of 63) | 100.0% (18 of 18) | 97.8% (44 of 45) |
| S1 | Cycle breaking | Same reversed edges | engine: depth first, sources first | 100.0% (63 of 63) | 100.0% (18 of 18) | 100.0% (45 of 45) |
| S2 | Layering | Same layers | layers: network simplex, a label takes a layer | 61.4% (167 of 272) | 99.1% (113 of 114) | 34.2% (54 of 158) |
| S2 | Layering | Same layers | layers: network simplex | 56.6% (154 of 272) | 92.1% (105 of 114) | 31.0% (49 of 158) |
| S2 | Layering | Same layers | layers: longest path | 56.6% (154 of 272) | 89.5% (102 of 114) | 32.9% (52 of 158) |
| S2 | Layering | Same layers | engine: network simplex, a centre label takes a layer, balanced | 99.6% (271 of 272) | 100.0% (114 of 114) | 99.4% (157 of 158) |
| S3 | Ordering | Same order | order: barycenter sweeps | 94.0% (94 of 100) | 97.2% (35 of 36) | 92.2% (59 of 64) |
| S3 | Ordering | Same order | order: model order | 93.0% (93 of 100) | 94.4% (34 of 36) | 92.2% (59 of 64) |
| S3 | Ordering | Same order | order: barycenter sweeps, edge order first | 55.0% (55 of 100) | 97.2% (35 of 36) | 31.3% (20 of 64) |
| S3 | Ordering | Same order | engine: barycenter sweeps down and up, model order ties | 94.0% (94 of 100) | 97.2% (35 of 36) | 92.2% (59 of 64) |
| S4 | Ports | Same route ends | ports: (w − 20) / (k + 1) apart | 17.6% (45 of 255) | 7.0% (8 of 114) | 26.2% (37 of 141) |
| S4 | Ports | Same route ends | engine: ends spread on a side in the order of their other ends | 60.0% (153 of 255) | 100.0% (114 of 114) | 27.7% (39 of 141) |
| S5 | Node placement | Boxes and canvas | placement: dagre's Brandes–Köpf, ELK spacing | 20.4% (40 of 196) | 28.8% (40 of 139) | 0.0% (0 of 57) |
| S5 | Node placement | Boxes and canvas | engine: balanced Brandes–Köpf on ports, a track per jog | 45.2% (142 of 314) | 94.7% (142 of 150) | 0.0% (0 of 164) |
| S6 | Edge routing | Same bends | routing: Z routes between ELK's ends | 67.7% (176 of 260) | 64.0% (73 of 114) | 70.5% (103 of 146) |
| S6 | Edge routing | Same bends | engine: orthogonal, a track per overlapping jog | 78.8% (205 of 260) | 100.0% (114 of 114) | 62.3% (91 of 146) |
| S7 | Self loops | Same self-loop bends | self loops: 2 bends | 77.8% (7 of 9) | 100.0% (4 of 4) | 60.0% (3 of 5) |
| S7 | Self loops | Same self-loop bends | engine: before the node, nested in model order | 77.8% (7 of 9) | 100.0% (4 of 4) | 60.0% (3 of 5) |
| S8 | Labels | Label boxes | labels: centre of the middle segment | 54.1% (46 of 85) | 46.2% (18 of 39) | 60.9% (28 of 46) |
| S8 | Labels | Label boxes | engine: centre label on its dummy, end labels at the ports | 88.2% (75 of 85) | 100.0% (39 of 39) | 78.3% (36 of 46) |
| S9 | Nested graphs | Cluster boxes | nested: children's box and padding | 62.2% (102 of 164) | n/a | 62.2% (102 of 164) |
| S9 | Nested graphs | Cluster boxes | engine: children's box grown by padding, header and minimum size | 86.0% (141 of 164) | n/a | 86.0% (141 of 164) |
| S0 | Components | Same component order | components: model order across | 100.0% (18 of 18) | 100.0% (7 of 7) | 100.0% (11 of 11) |
| S0 | Components | Same component order | engine: least source first | 100.0% (18 of 18) | 100.0% (7 of 7) | 100.0% (11 of 11) |
| E | Whole engine | All four | engine: graphs without edges | 81.3% (52 of 64) | 100.0% (46 of 46) | 33.3% (6 of 18) |

## Rules read from the recordings

The values the spikes' spacing and routing rules come from, counted over every recorded ELK call. Each table
gives the eight most common values.

### Gap between layers, flat graphs laid out down

| Value | Count |
|---|---:|
| 40 | 252 |
| 101 | 54 |
| 60 | 37 |
| 47 | 7 |
| 122 | 6 |
| 143 | 2 |
| 124.5 | 1 |
| 145.5 | 1 |
| **total** | 360 |

### Gap between neighbours in a layer, flat graphs laid out down

| Value | Count |
|---|---:|
| 40 | 42 |
| 152.62 | 6 |
| 232.99 | 1 |
| **total** | 49 |

### Least x and y of a leaf, flat graphs laid out down

| Value | Count |
|---|---:|
| 12 12 | 130 |
| 14.5 12 | 8 |
| 22.5 12 | 2 |
| 43.5 12 | 2 |
| 150.17 12 | 1 |
| 38.5 12 | 1 |
| 44 12 | 1 |
| 45.34 12 | 1 |
| **total** | 148 |

### Bends of a self loop

| Value | Count |
|---|---:|
| 2 | 12 |
| 4 | 2 |
| **total** | 14 |

### Bends of an edge that is not a self loop

| Value | Count |
|---|---:|
| 0 | 752 |
| 2 | 280 |
| 4 | 243 |
| **total** | 1275 |
