# Layered layout stages: state

Each stage of [the design](../design.md) scored alone on the 284 state cases with an `.elk.txt` recording of
mermaid.js 12.3.0, 134 of them nested. [README.md](README.md) gives each measure. `mise run stages`
writes this file. The input match leaves out the type's 5 hand-drawn recordings.

| # | Stage | Measure | Entry | All | Flat | Nested |
|---|---|---|---|---:|---:|---:|
| In | ELK input | Same input | FlowchartElk input | 98.9% (276 of 279) | 98.0% (146 of 149) | 100.0% (130 of 130) |
| S1 | Cycle breaking | Same reversed edges | cycles: depth first, sources first | 100.0% (62 of 62) | 100.0% (17 of 17) | 100.0% (45 of 45) |
| S1 | Cycle breaking | Same reversed edges | cycles: depth first, model order | 98.4% (61 of 62) | 100.0% (17 of 17) | 97.8% (44 of 45) |
| S1 | Cycle breaking | Same reversed edges | engine: depth first, sources first | 100.0% (62 of 62) | 100.0% (17 of 17) | 100.0% (45 of 45) |
| S2 | Layering | Same layers | layers: network simplex, a label takes a layer | 65.1% (157 of 241) | 99.1% (112 of 113) | 35.2% (45 of 128) |
| S2 | Layering | Same layers | layers: network simplex | 59.8% (144 of 241) | 92.0% (104 of 113) | 31.3% (40 of 128) |
| S2 | Layering | Same layers | layers: longest path | 59.8% (144 of 241) | 89.4% (101 of 113) | 33.6% (43 of 128) |
| S2 | Layering | Same layers | engine: network simplex, a centre label takes a layer, balanced | 65.6% (158 of 241) | 100.0% (113 of 113) | 35.2% (45 of 128) |
| S3 | Ordering | Same order | order: barycenter sweeps | 94.0% (94 of 100) | 97.2% (35 of 36) | 92.2% (59 of 64) |
| S3 | Ordering | Same order | order: model order | 93.0% (93 of 100) | 94.4% (34 of 36) | 92.2% (59 of 64) |
| S3 | Ordering | Same order | order: barycenter sweeps, edge order first | 55.0% (55 of 100) | 97.2% (35 of 36) | 31.3% (20 of 64) |
| S3 | Ordering | Same order | engine: barycenter sweeps down and up, model order ties | 94.0% (94 of 100) | 97.2% (35 of 36) | 92.2% (59 of 64) |
| S4 | Ports | Same route ends | ports: (w − 20) / (k + 1) apart | 15.3% (36 of 236) | 7.1% (8 of 113) | 22.8% (28 of 123) |
| S4 | Ports | Same route ends | engine: ends spread on a side in the order of their other ends | 60.6% (143 of 236) | 100.0% (113 of 113) | 24.4% (30 of 123) |
| S5 | Node placement | Boxes and canvas | placement: dagre's Brandes–Köpf, ELK spacing | 18.0% (32 of 178) | 24.6% (32 of 130) | 0.0% (0 of 48) |
| S5 | Node placement | Boxes and canvas | engine: balanced Brandes–Köpf on ports, a track per jog | 48.7% (134 of 275) | 95.0% (134 of 141) | 0.0% (0 of 134) |
| S6 | Edge routing | Same bends | routing: Z routes between ELK's ends | 65.4% (157 of 240) | 64.6% (73 of 113) | 66.1% (84 of 127) |
| S6 | Edge routing | Same bends | engine: orthogonal, a track per overlapping jog | 77.1% (185 of 240) | 100.0% (113 of 113) | 56.7% (72 of 127) |
| S7 | Self loops | Same self-loop bends | self loops: 2 bends | 75.0% (6 of 8) | 100.0% (3 of 3) | 60.0% (3 of 5) |
| S7 | Self loops | Same self-loop bends | engine: before the node, nested in model order | 75.0% (6 of 8) | 100.0% (3 of 3) | 60.0% (3 of 5) |
| S8 | Labels | Label boxes | labels: centre of the middle segment | 54.8% (46 of 84) | 47.4% (18 of 38) | 60.9% (28 of 46) |
| S8 | Labels | Label boxes | engine: centre label on its dummy, end labels at the ports | 88.1% (74 of 84) | 100.0% (38 of 38) | 78.3% (36 of 46) |
| S9 | Nested graphs | Cluster boxes | nested: children's box and padding | 59.0% (79 of 134) | n/a | 59.0% (79 of 134) |
| S0 | Components | Same component order | components: model order across | 100.0% (18 of 18) | 100.0% (7 of 7) | 100.0% (11 of 11) |
| S0 | Components | Same component order | engine: least source first | 100.0% (18 of 18) | 100.0% (7 of 7) | 100.0% (11 of 11) |
| E | Whole engine | All four | engine: graphs without edges | 97.7% (43 of 44) | 100.0% (37 of 37) | 85.7% (6 of 7) |

## Rules read from the recordings

The values the spikes' spacing and routing rules come from, counted over every recorded ELK call. Each table
gives the eight most common values.

### Gap between layers, flat graphs laid out down

| Value | Count |
|---|---:|
| 40 | 252 |
| 101 | 53 |
| 60 | 37 |
| 47 | 7 |
| 122 | 4 |
| 143 | 1 |
| **total** | 354 |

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
| 12 12 | 122 |
| 14.5 12 | 8 |
| 22.5 12 | 2 |
| 43.5 12 | 2 |
| 38.5 12 | 1 |
| 44 12 | 1 |
| 45.34 12 | 1 |
| 458.5 12 | 1 |
| **total** | 139 |

### Bends of a self loop

| Value | Count |
|---|---:|
| 2 | 11 |
| 4 | 2 |
| **total** | 13 |

### Bends of an edge that is not a self loop

| Value | Count |
|---|---:|
| 0 | 730 |
| 2 | 278 |
| 4 | 239 |
| **total** | 1247 |
