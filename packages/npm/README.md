![Reindeer with graph nodes on its antlers](https://raw.githubusercontent.com/ipjohnson/ReindeerRenderingKernal/main/docs/branding/logo.svg)

# reindeer-rendering-kernel

ReindeerRenderingKernel (RRK) is a layered graph layout engine. It is a port of the layered algorithm of the
[Eclipse Layout Kernel](https://github.com/eclipse-elk/elk) (ELK) 0.12.1, and it gives elkjs's numbers for the graphs
mermaid.js gives ELK. This package is RRK's engine transpiled from C# to TypeScript by
[InauguralSwim](https://github.com/ipjohnson/InauguralSwim), as ES modules with type declarations.

```ts
import { layout, layoutAsync } from 'reindeer-rendering-kernel';

const graph = {
  id: 'root',
  layoutOptions: { 'elk.direction': 'DOWN', 'elk.layered.cycleBreaking.strategy': 'DEPTH_FIRST' },
  children: [{ id: 'a', width: 80, height: 40 }, { id: 'b', width: 80, height: 40 }],
  edges: [{ id: 'e', sources: ['a'], targets: ['b'] }],
};
layout(graph);
// graph.children[1].y, graph.edges[0].sections[0].bendPoints, ...
await layoutAsync(graph);
```

`layout(graph)` takes elkjs's JSON graph and writes the layout into the same objects. `layoutAsync(graph)` gives it as a
`Promise`, as elkjs's `layout` does. [docs/api.md](https://github.com/ipjohnson/ReindeerRenderingKernal/blob/main/docs/api.md)
gives the options RRK reads and what it refuses.

## License

`EPL-2.0 OR GPL-3.0-or-later`, ELK's licence. `LICENSE.md` and `NOTICE.md` are ELK's. The files transpiled from
`src/ReindeerRenderingKernel/Common` and InauguralSwim's runtime under `dist/runtime` are MIT, under `LICENSE-MIT.md`.
