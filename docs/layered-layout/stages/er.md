# Layered layout stages: er

Each stage of [the design](../design.md) scored alone on the 362 er cases with an `.elk.txt` recording of
mermaid.js 12.3.0, 37 of them nested. [README.md](README.md) gives each measure. `mise run stages`
writes this file. The input match leaves out the type's 43 hand-drawn recordings.

| # | Stage | Measure | Entry | All | Flat | Nested |
|---|---|---|---|---:|---:|---:|
| In | ELK input | Same input | FlowchartElk input | 91.8% (293 of 319) | 90.8% (258 of 284) | 100.0% (35 of 35) |
| S1 | Cycle breaking | Same reversed edges | cycles: depth first, sources first | 100.0% (7 of 7) | 100.0% (7 of 7) | n/a |
| S1 | Cycle breaking | Same reversed edges | cycles: depth first, model order | 100.0% (7 of 7) | 100.0% (7 of 7) | n/a |
| S1 | Cycle breaking | Same reversed edges | engine: depth first, sources first | 100.0% (7 of 7) | 100.0% (7 of 7) | n/a |
| S2 | Layering | Same layers | layers: network simplex, a label takes a layer | 97.6% (283 of 290) | 98.9% (263 of 266) | 83.3% (20 of 24) |
| S2 | Layering | Same layers | layers: network simplex | 97.6% (283 of 290) | 98.9% (263 of 266) | 83.3% (20 of 24) |
| S2 | Layering | Same layers | layers: longest path | 79.0% (229 of 290) | 78.6% (209 of 266) | 83.3% (20 of 24) |
| S2 | Layering | Same layers | engine: network simplex, a centre label takes a layer, balanced | 99.7% (289 of 290) | 99.6% (265 of 266) | 100.0% (24 of 24) |
| S3 | Ordering | Same order | order: barycenter sweeps | 90.2% (119 of 132) | 90.9% (110 of 121) | 81.8% (9 of 11) |
| S3 | Ordering | Same order | order: model order | 87.9% (116 of 132) | 88.4% (107 of 121) | 81.8% (9 of 11) |
| S3 | Ordering | Same order | order: barycenter sweeps, edge order first | 77.3% (102 of 132) | 77.7% (94 of 121) | 72.7% (8 of 11) |
| S3 | Ordering | Same order | engine: barycenter sweeps down and up, model order ties | 90.9% (120 of 132) | 90.9% (110 of 121) | 90.9% (10 of 11) |
| S4 | Ports | Same route ends | ports: (w − 20) / (k + 1) apart | 96.1% (271 of 282) | 96.2% (256 of 266) | 93.8% (15 of 16) |
| S4 | Ports | Same route ends | engine: ends spread on a side in the order of their other ends | 99.6% (281 of 282) | 100.0% (266 of 266) | 93.8% (15 of 16) |
| S5 | Node placement | Boxes and canvas | placement: dagre's Brandes–Köpf, ELK spacing | 16.7% (57 of 342) | 18.3% (57 of 311) | 0.0% (0 of 31) |
| S5 | Node placement | Boxes and canvas | engine: balanced Brandes–Köpf on ports, a track per jog | 87.0% (314 of 361) | 96.9% (314 of 324) | 0.0% (0 of 37) |
| S6 | Edge routing | Same bends | routing: Z routes between ELK's ends | 87.5% (253 of 289) | 87.6% (233 of 266) | 87.0% (20 of 23) |
| S6 | Edge routing | Same bends | engine: orthogonal, a track per overlapping jog | 99.0% (286 of 289) | 100.0% (266 of 266) | 87.0% (20 of 23) |
| S7 | Self loops | Same self-loop bends | self loops: 2 bends | 100.0% (19 of 19) | 100.0% (19 of 19) | n/a |
| S7 | Self loops | Same self-loop bends | engine: before the node, nested in model order | 100.0% (19 of 19) | 100.0% (19 of 19) | n/a |
| S8 | Labels | Label boxes | labels: centre of the middle segment | 73.0% (208 of 285) | 71.0% (186 of 262) | 95.7% (22 of 23) |
| S8 | Labels | Label boxes | engine: centre label on its dummy, end labels at the ports | 99.6% (284 of 285) | 100.0% (262 of 262) | 95.7% (22 of 23) |
| S9 | Nested graphs | Cluster boxes | nested: children's box and padding | 100.0% (37 of 37) | n/a | 100.0% (37 of 37) |
| S9 | Nested graphs | Cluster boxes | engine: children's box grown by padding, header and minimum size | 100.0% (37 of 37) | n/a | 100.0% (37 of 37) |
| S0 | Components | Same component order | components: model order across | 95.1% (58 of 61) | 95.0% (57 of 60) | 100.0% (1 of 1) |
| S0 | Components | Same component order | engine: least source first | 96.7% (59 of 61) | 96.7% (58 of 60) | 100.0% (1 of 1) |
| E | Whole engine | All four | engine: graphs without edges | 98.6% (70 of 71) | 100.0% (57 of 57) | 92.9% (13 of 14) |

## Rules read from the recordings

The values the spikes' spacing and routing rules come from, counted over every recorded ELK call. Each table
gives the eight most common values.

### Gap between layers, flat graphs laid out down

| Value | Count |
|---|---:|
| 101 | 335 |
| 100 | 38 |
| 121 | 16 |
| 122 | 10 |
| 40 | 8 |
| 104 | 3 |
| 141 | 3 |
| 226 | 3 |
| **total** | 423 |

### Gap between neighbours in a layer, flat graphs laid out down

| Value | Count |
|---|---:|
| 40 | 201 |
| 105.3 | 12 |
| 46.22 | 12 |
| 57.09 | 12 |
| 83.47 | 12 |
| 120.47 | 9 |
| 172.93 | 8 |
| 124.47 | 3 |
| **total** | 365 |

### Least x and y of a leaf, flat graphs laid out down

| Value | Count |
|---|---:|
| 12 12 | 286 |
| 93.59 12 | 7 |
| 22.65 12 | 6 |
| 44.5 12 | 3 |
| 71.8 12 | 3 |
| 39.79 12 | 2 |
| 14.47 12 | 1 |
| 174.57 12 | 1 |
| **total** | 314 |

### Bends of a self loop

| Value | Count |
|---|---:|
| 2 | 19 |
| **total** | 19 |

### Bends of an edge that is not a self loop

| Value | Count |
|---|---:|
| 0 | 397 |
| 2 | 336 |
| 4 | 84 |
| 6 | 1 |
| **total** | 818 |
