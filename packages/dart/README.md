![Reindeer with graph nodes on its antlers](https://raw.githubusercontent.com/ipjohnson/ReindeerRenderingKernal/main/docs/branding/logo.svg)

# reindeer_rendering_kernel

ReindeerRenderingKernel (RRK) is a layered graph layout engine. It is a port of the layered algorithm of the
[Eclipse Layout Kernel](https://github.com/eclipse-elk/elk) (ELK) 0.12.1, and it gives elkjs's numbers for the graphs
mermaid.js gives ELK. This package is RRK's engine transpiled from C# to Dart by
[InauguralSwim](https://github.com/ipjohnson/InauguralSwim).

```dart
import 'dart:convert';

import 'package:reindeer_rendering_kernel/reindeer_rendering_kernel.dart';

final graph = jsonDecode(json) as Map<String, dynamic>;
layout(graph);
// graph['children'][1]['y'], graph['edges'][0]['sections'][0]['bendPoints'], ...
await layoutAsync(graph);
```

`layout(graph)` takes elkjs's JSON graph as `jsonDecode` gives it and writes the layout into the same maps.
`layoutAsync(graph)` gives it as a `Future`. A map of the graph takes a `double`, so a map literal of a child is typed
`<String, dynamic>{...}`. [docs/api.md](https://github.com/ipjohnson/ReindeerRenderingKernal/blob/main/docs/api.md)
gives the options RRK reads and what it refuses.

## License

`EPL-2.0 OR GPL-3.0-or-later`, ELK's licence. `LICENSE` and `NOTICE` are ELK's. The files transpiled from
`src/ReindeerRenderingKernel/Common` and InauguralSwim's runtime under `lib/src/runtime` are MIT, under `LICENSE-MIT`.
