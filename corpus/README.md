# Corpus

The ELK recordings the engine is checked against: each graph mermaid.js 12.3.0 passed to elkjs 0.12.1, and the layout
elkjs gave back. They come from the `corpus` folder of [SplashTheMusical](https://github.com/ipjohnson/SplashTheMusical)
at commit `9a12f6ce1`, where the mermaid.js oracle in `tools/oracle` writes them. The conformance tests in
`tests/ReindeerRenderingKernel.Conformance` read the input graph from each file, lay it out with the engine and compare
the result with elkjs's.

## Layout

A file is `<type>/<source>-<name>.elk.txt`. `<type>` is the folder of the diagram type under `packages/mermaid/src/diagrams`
in mermaid, such as `flowchart`, `state` or `class`.

| Source | What the diagram is |
|---|---|
| `docs` | An example of mermaid's syntax docs |
| `e2e` | A fixture of mermaid's rendering tests |
| `parser` | A diagram source of mermaid's parser tests |
| `mermaider` | A hand-written case, repro, gallery example or spec test source of ipjohnson/mermaider |
| `stm`, `issue`, `fuzz` | A case written for SplashTheMusical, by hand or from a fuzzer find |
| `gh`, `ms` | A diagram from a public GitHub repository under a permissive licence, `ms` from the microsoft, Azure, Azure-Samples, dotnet and MicrosoftDocs organizations |

`SOURCE.txt` names the mermaid tag and commit the `docs`, `e2e` and `parser` diagrams come from, and holds mermaid's MIT
license, which they are under.

The `gh` and `ms` files are `<type>/<source>-<owner>-<repo>-<n>.elk.txt`. Each row of `third-party.tsv` names the
repository, commit, path, Markdown fence index, SHA-256 of the dedented text, SPDX licence, licence file and URL of the
diagram one comes from. `third-party/<owner>/<repo>` holds the licence file of each of those repositories, and its
`NOTICE` file when the licence is Apache-2.0.

## ELK files

A file records every ELK call of the case's render in mermaid.js, in call order. It starts with three comment lines:
`# mermaid.js ELK layouts. Refresh with: mise run oracle`, the mermaid version, and `# source` with the first 16 hex
digits of the SHA-256 of the case's text. Its lines are not sorted. Fields are separated by tabs and trailing empty
fields are dropped. In ids and names, a backslash, tab, newline and carriage return are written `\\`, `\t`, `\n` and
`\r`. Numbers are written in full, as JavaScript's `String` writes them. A field that lists ids separates them with
spaces and writes a space in an id as `\s`. Points are `x,y` pairs separated by spaces.

Each call is a `layout` line, the lines of the graph mermaid gives ELK, a `result` line and the lines of the graph ELK
returns. Both graphs are walked in the same order: a node, its options, labels and ports, its children, then the edges
it holds. Only the fields of ELK's JSON graph format are written. The fields mermaid adds to its nodes and edges that
ELK does not read are left out.

| Line | Fields |
|---|---|
| `layout` | the call's number, from 1 |
| `node` | id, parent id or empty for the root, width, height, x, y. A field mermaid does not set is empty |
| `port` | id, node id, width, height, x, y |
| `edge` | id, id of the node whose `edges` holds it, source ids, target ids |
| `label` | owner kind (`node`, `port` or `edge`), owner id, index, text, width, height, x, y |
| `option` | owner kind (`node`, `port`, `edge`, `node-label`, `port-label` or `edge-label`), owner id, label index or empty, key, value. One per key of the owner's `layoutOptions`, in key order. A key whose value is `undefined` is left out, as ELK never sees it |
| `property` | the same fields, for a key of the owner's `properties` |
| `result` | none. The lines after it, up to the next `layout`, are ELK's output |
| `place` | id, parent id or empty for the root, x, y, width, height. x and y are relative to the parent, as ELK gives them |
| `place-port` | id, node id, x, y, width, height |
| `place-label` | owner kind, owner id, index, x, y, width, height |
| `route` | edge id, id of the node whose `edges` holds it, the edge's `container`, junction points |
| `section` | edge id, section id, start point, end point, bend points, incoming shape, outgoing shape, incoming section ids, outgoing section ids. One per section of the `route` before it |

`ElkRecords` in `tests/ReindeerRenderingKernel.Conformance` reads the files, and `ElkRecordsTests` reads every one.

The files come from macOS, because label sizes depend on the fonts Chromium falls back to. SplashTheMusical writes them
again when mermaid.js or the oracle changes, and this folder takes them from there.
