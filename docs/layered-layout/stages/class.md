# Layered layout stages: class

Each stage of [the design](../design.md) scored alone on the 382 class cases with an `.elk.txt` recording of
mermaid.js 12.3.0, 43 of them nested. [README.md](README.md) gives each measure. `mise run stages`
writes this file. The input match leaves out the type's 50 hand-drawn recordings.

| # | Stage | Measure | Entry | All | Flat | Nested |
|---|---|---|---|---:|---:|---:|
| In | ELK input | Same input | FlowchartElk input | 99.4% (330 of 332) | 99.3% (291 of 293) | 100.0% (39 of 39) |
| S1 | Cycle breaking | Same reversed edges | cycles: depth first, sources first | 100.0% (1 of 1) | 100.0% (1 of 1) | n/a |
| S1 | Cycle breaking | Same reversed edges | cycles: depth first, model order | 100.0% (1 of 1) | 100.0% (1 of 1) | n/a |
| S1 | Cycle breaking | Same reversed edges | engine: depth first, sources first | 100.0% (1 of 1) | 100.0% (1 of 1) | n/a |
| S2 | Layering | Same layers | layers: network simplex, a label takes a layer | 98.9% (181 of 183) | 100.0% (159 of 159) | 91.7% (22 of 24) |
| S2 | Layering | Same layers | layers: network simplex | 83.1% (152 of 183) | 81.8% (130 of 159) | 91.7% (22 of 24) |
| S2 | Layering | Same layers | layers: longest path | 66.7% (122 of 183) | 62.9% (100 of 159) | 91.7% (22 of 24) |
| S2 | Layering | Same layers | engine: network simplex, a centre label takes a layer, balanced | 98.9% (181 of 183) | 100.0% (159 of 159) | 91.7% (22 of 24) |
| S3 | Ordering | Same order | order: barycenter sweeps | 95.2% (138 of 145) | 94.1% (112 of 119) | 100.0% (26 of 26) |
| S3 | Ordering | Same order | order: model order | 93.1% (135 of 145) | 91.6% (109 of 119) | 100.0% (26 of 26) |
| S3 | Ordering | Same order | order: barycenter sweeps, edge order first | 95.2% (138 of 145) | 94.1% (112 of 119) | 100.0% (26 of 26) |
| S3 | Ordering | Same order | engine: barycenter sweeps down and up, model order ties | 94.5% (137 of 145) | 94.1% (112 of 119) | 96.2% (25 of 26) |
| S4 | Ports | Same route ends | ports: (w − 20) / (k + 1) apart | 96.7% (177 of 183) | 96.2% (153 of 159) | 100.0% (24 of 24) |
| S4 | Ports | Same route ends | engine: ends spread on a side in the order of their other ends | 100.0% (183 of 183) | 100.0% (159 of 159) | 100.0% (24 of 24) |
| S5 | Node placement | Boxes and canvas | placement: dagre's Brandes–Köpf, ELK spacing | 69.4% (238 of 343) | 78.5% (238 of 303) | 0.0% (0 of 40) |
| S5 | Node placement | Boxes and canvas | engine: balanced Brandes–Köpf on ports, a track per jog | 87.4% (332 of 380) | 98.5% (332 of 337) | 0.0% (0 of 43) |
| S6 | Edge routing | Same bends | routing: Z routes between ELK's ends | 94.1% (174 of 185) | 93.7% (149 of 159) | 96.2% (25 of 26) |
| S6 | Edge routing | Same bends | engine: orthogonal, a track per overlapping jog | 98.9% (183 of 185) | 100.0% (159 of 159) | 92.3% (24 of 26) |
| S7 | Self loops | Same self-loop bends | self loops: 2 bends | 100.0% (4 of 4) | 100.0% (4 of 4) | n/a |
| S7 | Self loops | Same self-loop bends | engine: before the node, nested in model order | 100.0% (4 of 4) | 100.0% (4 of 4) | n/a |
| S8 | Labels | Label boxes | labels: centre of the middle segment | 59.0% (62 of 105) | 54.7% (47 of 86) | 78.9% (15 of 19) |
| S8 | Labels | Label boxes | engine: centre label on its dummy, end labels at the ports | 100.0% (105 of 105) | 100.0% (86 of 86) | 100.0% (19 of 19) |
| S9 | Nested graphs | Cluster boxes | nested: children's box and padding | 93.0% (40 of 43) | n/a | 93.0% (40 of 43) |
| S0 | Components | Same component order | components: model order across | 89.8% (79 of 88) | 89.2% (74 of 83) | 100.0% (5 of 5) |
| S0 | Components | Same component order | engine: least source first | 100.0% (88 of 88) | 100.0% (83 of 83) | 100.0% (5 of 5) |
| E | Whole engine | All four | engine: graphs without edges | 100.0% (195 of 195) | 100.0% (178 of 178) | 100.0% (17 of 17) |

## Rules read from the recordings

The values the spikes' spacing and routing rules come from, counted over every recorded ELK call. Each table
gives the eight most common values.

### Gap between layers, flat graphs laid out down

| Value | Count |
|---|---:|
| 40 | 118 |
| 101 | 31 |
| 100 | 12 |
| 154 | 12 |
| 60 | 5 |
| 93 | 5 |
| 121.5 | 4 |
| 105 | 1 |
| **total** | 195 |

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
| 12 12 | 312 |
| 102.94 12 | 2 |
| 12.42 12 | 2 |
| 29.94 12 | 2 |
| 75.7 12 | 2 |
| 13.42 12 | 1 |
| 14.42 12 | 1 |
| **total** | 322 |

### Bends of a self loop

| Value | Count |
|---|---:|
| 2 | 4 |
| **total** | 4 |

### Bends of an edge that is not a self loop

| Value | Count |
|---|---:|
| 0 | 243 |
| 2 | 167 |
| 4 | 74 |
| **total** | 484 |
