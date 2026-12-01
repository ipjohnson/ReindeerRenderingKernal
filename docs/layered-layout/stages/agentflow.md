# Layered layout stages: agentflow

Each stage of [the design](../design.md) scored alone on the 194 agentflow cases with an `.elk.txt` recording of
mermaid.js 12.3.0, 77 of them nested. [README.md](README.md) gives each measure. `mise run stages`
writes this file. The type has no module, so the input match does not apply.

| # | Stage | Measure | Entry | All | Flat | Nested |
|---|---|---|---|---:|---:|---:|
| In | ELK input | Same input | FlowchartElk input | n/a | n/a | n/a |
| S1 | Cycle breaking | Same reversed edges | cycles: depth first, sources first | 66.7% (2 of 3) | 100.0% (2 of 2) | 0.0% (0 of 1) |
| S1 | Cycle breaking | Same reversed edges | cycles: depth first, model order | 66.7% (2 of 3) | 100.0% (2 of 2) | 0.0% (0 of 1) |
| S1 | Cycle breaking | Same reversed edges | engine: depth first, sources first | 66.7% (2 of 3) | 100.0% (2 of 2) | 0.0% (0 of 1) |
| S2 | Layering | Same layers | layers: network simplex, a label takes a layer | 91.5% (118 of 129) | 100.0% (65 of 65) | 82.8% (53 of 64) |
| S2 | Layering | Same layers | layers: network simplex | 89.9% (116 of 129) | 96.9% (63 of 65) | 82.8% (53 of 64) |
| S2 | Layering | Same layers | layers: longest path | 78.3% (101 of 129) | 73.8% (48 of 65) | 82.8% (53 of 64) |
| S2 | Layering | Same layers | engine: network simplex, a centre label takes a layer, balanced | 100.0% (129 of 129) | 100.0% (65 of 65) | 100.0% (64 of 64) |
| S3 | Ordering | Same order | order: barycenter sweeps | 87.0% (40 of 46) | 100.0% (26 of 26) | 70.0% (14 of 20) |
| S3 | Ordering | Same order | order: model order | 87.0% (40 of 46) | 100.0% (26 of 26) | 70.0% (14 of 20) |
| S3 | Ordering | Same order | order: barycenter sweeps, edge order first | 84.8% (39 of 46) | 100.0% (26 of 26) | 65.0% (13 of 20) |
| S3 | Ordering | Same order | engine: barycenter sweeps down and up, model order ties | 87.0% (40 of 46) | 100.0% (26 of 26) | 70.0% (14 of 20) |
| S4 | Ports | Same route ends | ports: (w − 20) / (k + 1) apart | 100.0% (124 of 124) | 100.0% (65 of 65) | 100.0% (59 of 59) |
| S4 | Ports | Same route ends | engine: ends spread on a side in the order of their other ends | 92.7% (115 of 124) | 100.0% (65 of 65) | 84.7% (50 of 59) |
| S5 | Node placement | Boxes and canvas | placement: dagre's Brandes–Köpf, ELK spacing | 59.7% (105 of 176) | 92.1% (105 of 114) | 0.0% (0 of 62) |
| S5 | Node placement | Boxes and canvas | engine: balanced Brandes–Köpf on ports, a track per jog | 59.1% (114 of 193) | 98.3% (114 of 116) | 0.0% (0 of 77) |
| S6 | Edge routing | Same bends | routing: Z routes between ELK's ends | 89.8% (115 of 128) | 100.0% (65 of 65) | 79.4% (50 of 63) |
| S6 | Edge routing | Same bends | engine: orthogonal, a track per overlapping jog | 93.0% (119 of 128) | 100.0% (65 of 65) | 85.7% (54 of 63) |
| S7 | Self loops | Same self-loop bends | self loops: 2 bends | 100.0% (2 of 2) | 100.0% (2 of 2) | n/a |
| S7 | Self loops | Same self-loop bends | engine: before the node, nested in model order | 100.0% (2 of 2) | 100.0% (2 of 2) | n/a |
| S8 | Labels | Label boxes | labels: centre of the middle segment | 30.8% (4 of 13) | 50.0% (4 of 8) | 0.0% (0 of 5) |
| S8 | Labels | Label boxes | engine: centre label on its dummy, end labels at the ports | 100.0% (13 of 13) | 100.0% (8 of 8) | 100.0% (5 of 5) |
| S9 | Nested graphs | Cluster boxes | nested: children's box and padding | 93.5% (72 of 77) | n/a | 93.5% (72 of 77) |
| S9 | Nested graphs | Cluster boxes | engine: children's box grown by padding, header and minimum size | 100.0% (77 of 77) | n/a | 100.0% (77 of 77) |
| S0 | Components | Same component order | components: model order across | 96.4% (27 of 28) | 94.1% (16 of 17) | 100.0% (11 of 11) |
| S0 | Components | Same component order | engine: least source first | 100.0% (28 of 28) | 100.0% (17 of 17) | 100.0% (11 of 11) |
| E | Whole engine | All four | engine: graphs without edges | 98.4% (60 of 61) | 100.0% (51 of 51) | 90.0% (9 of 10) |

## Rules read from the recordings

The values the spikes' spacing and routing rules come from, counted over every recorded ELK call. Each table
gives the eight most common values.

### Gap between layers, flat graphs laid out down

| Value | Count |
|---|---:|
| 40 | 72 |
| 101 | 6 |
| **total** | 78 |

### Gap between neighbours in a layer, flat graphs laid out down

| Value | Count |
|---|---:|
| 40 | 24 |
| 128.8 | 1 |
| **total** | 25 |

### Least x and y of a leaf, flat graphs laid out down

| Value | Count |
|---|---:|
| 12 12 | 105 |
| 32 12 | 2 |
| **total** | 107 |

### Bends of a self loop

| Value | Count |
|---|---:|
| 0 | 5 |
| 2 | 2 |
| **total** | 7 |

### Bends of an edge that is not a self loop

| Value | Count |
|---|---:|
| 0 | 206 |
| 2 | 72 |
| 4 | 13 |
| **total** | 291 |
