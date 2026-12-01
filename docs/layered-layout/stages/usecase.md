# Layered layout stages: usecase

Each stage of [the design](../design.md) scored alone on the 112 usecase cases with an `.elk.txt` recording of
mermaid.js 12.3.0, 35 of them nested. [README.md](README.md) gives each measure. `mise run stages`
writes this file. The type has no module, so the input match does not apply.

| # | Stage | Measure | Entry | All | Flat | Nested |
|---|---|---|---|---:|---:|---:|
| In | ELK input | Same input | FlowchartElk input | n/a | n/a | n/a |
| S1 | Cycle breaking | Same reversed edges | cycles: depth first, sources first | n/a | n/a | n/a |
| S1 | Cycle breaking | Same reversed edges | cycles: depth first, model order | n/a | n/a | n/a |
| S1 | Cycle breaking | Same reversed edges | engine: depth first, sources first | n/a | n/a | n/a |
| S2 | Layering | Same layers | layers: network simplex, a label takes a layer | 90.0% (72 of 80) | 100.0% (52 of 52) | 71.4% (20 of 28) |
| S2 | Layering | Same layers | layers: network simplex | 72.5% (58 of 80) | 90.4% (47 of 52) | 39.3% (11 of 28) |
| S2 | Layering | Same layers | layers: longest path | 67.5% (54 of 80) | 82.7% (43 of 52) | 39.3% (11 of 28) |
| S2 | Layering | Same layers | engine: network simplex, a centre label takes a layer, balanced | 98.8% (79 of 80) | 100.0% (52 of 52) | 96.4% (27 of 28) |
| S3 | Ordering | Same order | order: barycenter sweeps | 90.0% (54 of 60) | 100.0% (36 of 36) | 75.0% (18 of 24) |
| S3 | Ordering | Same order | order: model order | 70.0% (42 of 60) | 97.2% (35 of 36) | 29.2% (7 of 24) |
| S3 | Ordering | Same order | order: barycenter sweeps, edge order first | 86.7% (52 of 60) | 88.9% (32 of 36) | 83.3% (20 of 24) |
| S3 | Ordering | Same order | engine: barycenter sweeps down and up, model order ties | 86.7% (52 of 60) | 97.2% (35 of 36) | 70.8% (17 of 24) |
| S4 | Ports | Same route ends | ports: (w − 20) / (k + 1) apart | 67.5% (54 of 80) | 73.1% (38 of 52) | 57.1% (16 of 28) |
| S4 | Ports | Same route ends | engine: ends spread on a side in the order of their other ends | 67.5% (54 of 80) | 73.1% (38 of 52) | 57.1% (16 of 28) |
| S5 | Node placement | Boxes and canvas | placement: dagre's Brandes–Köpf, ELK spacing | 59.5% (50 of 84) | 74.6% (50 of 67) | 0.0% (0 of 17) |
| S5 | Node placement | Boxes and canvas | engine: balanced Brandes–Köpf on ports, a track per jog | 67.6% (73 of 108) | 100.0% (73 of 73) | 0.0% (0 of 35) |
| S6 | Edge routing | Same bends | routing: Z routes between ELK's ends | 86.3% (69 of 80) | 90.4% (47 of 52) | 78.6% (22 of 28) |
| S6 | Edge routing | Same bends | engine: orthogonal, a track per overlapping jog | 98.8% (79 of 80) | 100.0% (52 of 52) | 96.4% (27 of 28) |
| S7 | Self loops | Same self-loop bends | self loops: 2 bends | 100.0% (1 of 1) | n/a | 100.0% (1 of 1) |
| S7 | Self loops | Same self-loop bends | engine: before the node, nested in model order | 100.0% (1 of 1) | n/a | 100.0% (1 of 1) |
| S8 | Labels | Label boxes | labels: centre of the middle segment | 53.8% (14 of 26) | 83.3% (10 of 12) | 28.6% (4 of 14) |
| S8 | Labels | Label boxes | engine: centre label on its dummy, end labels at the ports | 100.0% (26 of 26) | 100.0% (12 of 12) | 100.0% (14 of 14) |
| S9 | Nested graphs | Cluster boxes | nested: children's box and padding | 85.7% (30 of 35) | n/a | 85.7% (30 of 35) |
| S9 | Nested graphs | Cluster boxes | engine: children's box grown by padding, header and minimum size | 97.1% (34 of 35) | n/a | 97.1% (34 of 35) |
| S0 | Components | Same component order | components: model order across | 95.7% (22 of 23) | 94.4% (17 of 18) | 100.0% (5 of 5) |
| S0 | Components | Same component order | engine: least source first | 100.0% (23 of 23) | 100.0% (18 of 18) | 100.0% (5 of 5) |
| E | Whole engine | All four | engine: graphs without edges | 100.0% (32 of 32) | 100.0% (25 of 25) | 100.0% (7 of 7) |

## Rules read from the recordings

The values the spikes' spacing and routing rules come from, counted over every recorded ELK call. Each table
gives the eight most common values.

### Gap between layers, flat graphs laid out down

| Value | Count |
|---|---:|
| **total** | 0 |

### Gap between neighbours in a layer, flat graphs laid out down

| Value | Count |
|---|---:|
| **total** | 0 |

### Least x and y of a leaf, flat graphs laid out down

| Value | Count |
|---|---:|
| 12 12 | 2 |
| **total** | 2 |

### Bends of a self loop

| Value | Count |
|---|---:|
| 2 | 1 |
| **total** | 1 |

### Bends of an edge that is not a self loop

| Value | Count |
|---|---:|
| 2 | 112 |
| 0 | 111 |
| 4 | 21 |
| 6 | 1 |
| **total** | 245 |
