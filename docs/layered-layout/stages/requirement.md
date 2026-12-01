# Layered layout stages: requirement

Each stage of [the design](../design.md) scored alone on the 180 requirement cases with an `.elk.txt` recording of
mermaid.js 12.3.0, 0 of them nested. [README.md](README.md) gives each measure. `mise run stages`
writes this file. The input match leaves out the type's 24 hand-drawn recordings.

| # | Stage | Measure | Entry | All | Flat | Nested |
|---|---|---|---|---:|---:|---:|
| In | ELK input | Same input | FlowchartElk input | 98.7% (154 of 156) | 98.7% (154 of 156) | n/a |
| S1 | Cycle breaking | Same reversed edges | cycles: depth first, sources first | n/a | n/a | n/a |
| S1 | Cycle breaking | Same reversed edges | cycles: depth first, model order | n/a | n/a | n/a |
| S1 | Cycle breaking | Same reversed edges | engine: depth first, sources first | n/a | n/a | n/a |
| S2 | Layering | Same layers | layers: network simplex, a label takes a layer | 100.0% (141 of 141) | 100.0% (141 of 141) | n/a |
| S2 | Layering | Same layers | layers: network simplex | 100.0% (141 of 141) | 100.0% (141 of 141) | n/a |
| S2 | Layering | Same layers | layers: longest path | 95.0% (134 of 141) | 95.0% (134 of 141) | n/a |
| S2 | Layering | Same layers | engine: network simplex, a centre label takes a layer, balanced | 100.0% (141 of 141) | 100.0% (141 of 141) | n/a |
| S3 | Ordering | Same order | order: barycenter sweeps | 90.0% (54 of 60) | 90.0% (54 of 60) | n/a |
| S3 | Ordering | Same order | order: model order | 76.7% (46 of 60) | 76.7% (46 of 60) | n/a |
| S3 | Ordering | Same order | order: barycenter sweeps, edge order first | 81.7% (49 of 60) | 81.7% (49 of 60) | n/a |
| S3 | Ordering | Same order | engine: barycenter sweeps down and up, model order ties | 100.0% (60 of 60) | 100.0% (60 of 60) | n/a |
| S4 | Ports | Same route ends | ports: (w − 20) / (k + 1) apart | 100.0% (141 of 141) | 100.0% (141 of 141) | n/a |
| S4 | Ports | Same route ends | engine: ends spread on a side in the order of their other ends | 100.0% (141 of 141) | 100.0% (141 of 141) | n/a |
| S5 | Node placement | Boxes and canvas | placement: dagre's Brandes–Köpf, ELK spacing | 23.0% (37 of 161) | 23.0% (37 of 161) | n/a |
| S5 | Node placement | Boxes and canvas | engine: balanced Brandes–Köpf on ports, a track per jog | 100.0% (178 of 178) | 100.0% (178 of 178) | n/a |
| S6 | Edge routing | Same bends | routing: Z routes between ELK's ends | 87.9% (124 of 141) | 87.9% (124 of 141) | n/a |
| S6 | Edge routing | Same bends | engine: orthogonal, a track per overlapping jog | 100.0% (141 of 141) | 100.0% (141 of 141) | n/a |
| S7 | Self loops | Same self-loop bends | self loops: 2 bends | n/a | n/a | n/a |
| S7 | Self loops | Same self-loop bends | engine: before the node, nested in model order | n/a | n/a | n/a |
| S8 | Labels | Label boxes | labels: centre of the middle segment | 87.2% (123 of 141) | 87.2% (123 of 141) | n/a |
| S8 | Labels | Label boxes | engine: centre label on its dummy, end labels at the ports | 100.0% (141 of 141) | 100.0% (141 of 141) | n/a |
| S9 | Nested graphs | Cluster boxes | nested: children's box and padding | n/a | n/a | n/a |
| S9 | Nested graphs | Cluster boxes | engine: children's box grown by padding, header and minimum size | n/a | n/a | n/a |
| S0 | Components | Same component order | components: model order across | 100.0% (42 of 42) | 100.0% (42 of 42) | n/a |
| S0 | Components | Same component order | engine: least source first | 100.0% (42 of 42) | 100.0% (42 of 42) | n/a |
| E | Whole engine | All four | engine: graphs without edges | 100.0% (39 of 39) | 100.0% (39 of 39) | n/a |

## Rules read from the recordings

The values the spikes' spacing and routing rules come from, counted over every recorded ELK call. Each table
gives the eight most common values.

### Gap between layers, flat graphs laid out down

| Value | Count |
|---|---:|
| 101 | 120 |
| 100 | 36 |
| 104 | 1 |
| **total** | 157 |

### Gap between neighbours in a layer, flat graphs laid out down

| Value | Count |
|---|---:|
| 40 | 118 |
| 68.8 | 36 |
| 105.2 | 4 |
| 107.2 | 2 |
| 52.18 | 2 |
| 104.46 | 1 |
| 106.45 | 1 |
| 50.2 | 1 |
| **total** | 165 |

### Least x and y of a leaf, flat graphs laid out down

| Value | Count |
|---|---:|
| 12 12 | 147 |
| 15.88 12 | 2 |
| 14.52 12 | 1 |
| **total** | 150 |

### Bends of a self loop

| Value | Count |
|---|---:|
| **total** | 0 |

### Bends of an edge that is not a self loop

| Value | Count |
|---|---:|
| 0 | 187 |
| 2 | 50 |
| 4 | 29 |
| **total** | 266 |
