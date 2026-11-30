# Layered layout stages: flowchart

Each stage of [the design](../design.md) scored alone on the 805 flowchart cases with an `.elk.txt` recording of
mermaid.js 12.3.0, 161 of them nested. [README.md](README.md) gives each measure. `mise run stages`
writes this file. The input match leaves out the type's 50 hand-drawn recordings.

| # | Stage | Measure | Entry | All | Flat | Nested |
|---|---|---|---|---:|---:|---:|
| In | ELK input | Same input | FlowchartElk input | 98.7% (745 of 755) | 98.8% (595 of 602) | 98.0% (150 of 153) |
| S1 | Cycle breaking | Same reversed edges | cycles: depth first, sources first | 94.4% (17 of 18) | 94.4% (17 of 18) | n/a |
| S1 | Cycle breaking | Same reversed edges | cycles: depth first, model order | 88.9% (16 of 18) | 88.9% (16 of 18) | n/a |
| S1 | Cycle breaking | Same reversed edges | engine: depth first, sources first | 100.0% (18 of 18) | 100.0% (18 of 18) | n/a |
| S2 | Layering | Same layers | layers: network simplex, a label takes a layer | 89.3% (534 of 598) | 99.1% (457 of 461) | 56.2% (77 of 137) |
| S2 | Layering | Same layers | layers: network simplex | 87.6% (524 of 598) | 97.0% (447 of 461) | 56.2% (77 of 137) |
| S2 | Layering | Same layers | layers: longest path | 81.9% (490 of 598) | 92.2% (425 of 461) | 47.4% (65 of 137) |
| S2 | Layering | Same layers | engine: network simplex, a centre label takes a layer, balanced | 89.3% (534 of 598) | 99.1% (457 of 461) | 56.2% (77 of 137) |
| S3 | Ordering | Same order | order: barycenter sweeps | 85.1% (257 of 302) | 95.7% (201 of 210) | 60.9% (56 of 92) |
| S3 | Ordering | Same order | order: model order | 85.1% (257 of 302) | 96.2% (202 of 210) | 59.8% (55 of 92) |
| S3 | Ordering | Same order | order: barycenter sweeps, edge order first | 79.1% (239 of 302) | 94.8% (199 of 210) | 43.5% (40 of 92) |
| S3 | Ordering | Same order | engine: barycenter sweeps down and up, model order ties | 85.1% (257 of 302) | 96.2% (202 of 210) | 59.8% (55 of 92) |
| S4 | Ports | Same route ends | ports: (w − 20) / (k + 1) apart | 90.2% (523 of 580) | 89.3% (410 of 459) | 93.4% (113 of 121) |
| S4 | Ports | Same route ends | engine: ends spread on a side in the order of their other ends | 96.6% (560 of 580) | 100.0% (459 of 459) | 83.5% (101 of 121) |
| S5 | Node placement | Boxes and canvas | placement: dagre's Brandes–Köpf, ELK spacing | 59.7% (417 of 698) | 67.7% (417 of 616) | 0.0% (0 of 82) |
| S5 | Node placement | Boxes and canvas | engine: balanced Brandes–Köpf on ports, a track per jog | 76.8% (612 of 797) | 96.2% (612 of 636) | 0.0% (0 of 161) |
| S6 | Edge routing | Same bends | routing: Z routes between ELK's ends | 81.3% (487 of 599) | 83.7% (384 of 459) | 73.6% (103 of 140) |
| S6 | Edge routing | Same bends | engine: orthogonal, a track per overlapping jog | 95.2% (570 of 599) | 99.6% (457 of 459) | 80.7% (113 of 140) |
| S7 | Self loops | Same self-loop bends | self loops: 2 bends | 80.0% (4 of 5) | 100.0% (2 of 2) | 66.7% (2 of 3) |
| S8 | Labels | Label boxes | labels: centre of the middle segment | 54.7% (93 of 170) | 54.0% (75 of 139) | 58.1% (18 of 31) |
| S9 | Nested graphs | Cluster boxes | nested: children's box and padding | 50.9% (82 of 161) | n/a | 50.9% (82 of 161) |
| S0 | Components | Same component order | components: model order across | 98.3% (117 of 119) | 100.0% (83 of 83) | 94.4% (34 of 36) |
| S0 | Components | Same component order | engine: least source first | 100.0% (119 of 119) | 100.0% (83 of 83) | 100.0% (36 of 36) |
| E | Whole engine | All four | engine: graphs without edges | 100.0% (203 of 203) | 100.0% (183 of 183) | 100.0% (20 of 20) |

## Rules read from the recordings

The values the spikes' spacing and routing rules come from, counted over every recorded ELK call. Each table
gives the eight most common values.

### Gap between layers, flat graphs laid out down

| Value | Count |
|---|---:|
| 40 | 418 |
| 101 | 111 |
| 60 | 90 |
| 80 | 27 |
| 100 | 22 |
| 122 | 4 |
| 15 | 4 |
| 120 | 3 |
| **total** | 685 |

### Gap between neighbours in a layer, flat graphs laid out down

| Value | Count |
|---|---:|
| 40 | 355 |
| 232 | 3 |
| 54 | 3 |
| 109.25 | 2 |
| 136 | 2 |
| 40.43 | 2 |
| 40.89 | 2 |
| 41 | 2 |
| **total** | 436 |

### Least x and y of a leaf, flat graphs laid out down

| Value | Count |
|---|---:|
| 12 12 | 472 |
| 33 12 | 4 |
| 36 12 | 4 |
| 54 12 | 4 |
| 13.5 12 | 2 |
| 15 15 | 2 |
| 16 12 | 2 |
| 18.5 12 | 2 |
| **total** | 498 |

### Bends of a self loop

| Value | Count |
|---|---:|
| 2 | 12 |
| 0 | 1 |
| **total** | 13 |

### Bends of an edge that is not a self loop

| Value | Count |
|---|---:|
| 2 | 1020 |
| 0 | 1017 |
| 4 | 255 |
| 6 | 12 |
| 8 | 4 |
| **total** | 2308 |
