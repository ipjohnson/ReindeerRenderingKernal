# Layered layout stages: er

Each stage of [the design](../design.md) scored alone on the 349 er cases with an `.elk.txt` recording of
mermaid.js 12.3.0, 37 of them nested. [README.md](README.md) gives each measure. `mise run stages`
writes this file. The input match leaves out the type's 43 hand-drawn recordings.

| # | Stage | Measure | Entry | All | Flat | Nested |
|---|---|---|---|---:|---:|---:|
| In | ELK input | Same input | FlowchartElk input | 95.1% (291 of 306) | 94.5% (256 of 271) | 100.0% (35 of 35) |
| S1 | Cycle breaking | Same reversed edges | cycles: depth first, sources first | 100.0% (7 of 7) | 100.0% (7 of 7) | n/a |
| S1 | Cycle breaking | Same reversed edges | cycles: depth first, model order | 100.0% (7 of 7) | 100.0% (7 of 7) | n/a |
| S1 | Cycle breaking | Same reversed edges | engine: depth first, sources first | 100.0% (7 of 7) | 100.0% (7 of 7) | n/a |
| S2 | Layering | Same layers | layers: network simplex, a label takes a layer | 97.5% (275 of 282) | 98.8% (255 of 258) | 83.3% (20 of 24) |
| S2 | Layering | Same layers | layers: network simplex | 97.5% (275 of 282) | 98.8% (255 of 258) | 83.3% (20 of 24) |
| S2 | Layering | Same layers | layers: longest path | 78.7% (222 of 282) | 78.3% (202 of 258) | 83.3% (20 of 24) |
| S2 | Layering | Same layers | engine: network simplex, a centre label takes a layer, balanced | 98.2% (277 of 282) | 99.6% (257 of 258) | 83.3% (20 of 24) |
| S3 | Ordering | Same order | order: barycenter sweeps | 90.1% (118 of 131) | 90.8% (109 of 120) | 81.8% (9 of 11) |
| S3 | Ordering | Same order | order: model order | 87.8% (115 of 131) | 88.3% (106 of 120) | 81.8% (9 of 11) |
| S3 | Ordering | Same order | order: barycenter sweeps, edge order first | 77.1% (101 of 131) | 77.5% (93 of 120) | 72.7% (8 of 11) |
| S3 | Ordering | Same order | engine: barycenter sweeps down and up, model order ties | 90.1% (118 of 131) | 90.8% (109 of 120) | 81.8% (9 of 11) |
| S4 | Ports | Same route ends | ports: (w − 20) / (k + 1) apart | 96.0% (263 of 274) | 96.1% (248 of 258) | 93.8% (15 of 16) |
| S4 | Ports | Same route ends | engine: ends spread on a side in the order of their other ends | 99.6% (273 of 274) | 100.0% (258 of 258) | 93.8% (15 of 16) |
| S5 | Node placement | Boxes and canvas | placement: dagre's Brandes–Köpf, ELK spacing | 16.1% (53 of 330) | 17.7% (53 of 299) | 0.0% (0 of 31) |
| S5 | Node placement | Boxes and canvas | engine: balanced Brandes–Köpf on ports, a track per jog | 86.5% (302 of 349) | 96.8% (302 of 312) | 0.0% (0 of 37) |
| S6 | Edge routing | Same bends | routing: Z routes between ELK's ends | 87.2% (245 of 281) | 87.2% (225 of 258) | 87.0% (20 of 23) |
| S6 | Edge routing | Same bends | engine: orthogonal, a track per overlapping jog | 98.9% (278 of 281) | 100.0% (258 of 258) | 87.0% (20 of 23) |
| S7 | Self loops | Same self-loop bends | self loops: 2 bends | 100.0% (19 of 19) | 100.0% (19 of 19) | n/a |
| S7 | Self loops | Same self-loop bends | engine: before the node, nested in model order | 100.0% (19 of 19) | 100.0% (19 of 19) | n/a |
| S8 | Labels | Label boxes | labels: centre of the middle segment | 72.2% (200 of 277) | 70.1% (178 of 254) | 95.7% (22 of 23) |
| S8 | Labels | Label boxes | engine: centre label on its dummy, end labels at the ports | 99.6% (276 of 277) | 100.0% (254 of 254) | 95.7% (22 of 23) |
| S9 | Nested graphs | Cluster boxes | nested: children's box and padding | 100.0% (37 of 37) | n/a | 100.0% (37 of 37) |
| S0 | Components | Same component order | components: model order across | 95.0% (57 of 60) | 94.9% (56 of 59) | 100.0% (1 of 1) |
| S0 | Components | Same component order | engine: least source first | 96.7% (58 of 60) | 96.6% (57 of 59) | 100.0% (1 of 1) |
| E | Whole engine | All four | engine: graphs without edges | 98.5% (65 of 66) | 100.0% (52 of 52) | 92.9% (13 of 14) |

## Rules read from the recordings

The values the spikes' spacing and routing rules come from, counted over every recorded ELK call. Each table
gives the eight most common values.

### Gap between layers, flat graphs laid out down

| Value | Count |
|---|---:|
| 101 | 330 |
| 100 | 38 |
| 121 | 16 |
| 40 | 8 |
| 122 | 7 |
| 104 | 3 |
| 141 | 3 |
| 226 | 3 |
| **total** | 415 |

### Gap between neighbours in a layer, flat graphs laid out down

| Value | Count |
|---|---:|
| 40 | 200 |
| 105.3 | 12 |
| 46.22 | 12 |
| 57.09 | 12 |
| 83.47 | 12 |
| 120.47 | 9 |
| 172.93 | 8 |
| 124.47 | 3 |
| **total** | 364 |

### Least x and y of a leaf, flat graphs laid out down

| Value | Count |
|---|---:|
| 12 12 | 274 |
| 93.59 12 | 7 |
| 22.65 12 | 6 |
| 44.5 12 | 3 |
| 71.8 12 | 3 |
| 39.79 12 | 2 |
| 14.47 12 | 1 |
| 174.57 12 | 1 |
| **total** | 302 |

### Bends of a self loop

| Value | Count |
|---|---:|
| 2 | 19 |
| **total** | 19 |

### Bends of an edge that is not a self loop

| Value | Count |
|---|---:|
| 0 | 389 |
| 2 | 336 |
| 4 | 84 |
| 6 | 1 |
| **total** | 810 |
