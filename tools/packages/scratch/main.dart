// SPDX-License-Identifier: MIT
// pack.sh's scratch project of the pub package: the layout of each graph of graphs.jsonl, one JSON line each, by the
// sync and the async entry in turn.
import 'dart:convert';
import 'dart:io';

import 'package:reindeer_rendering_kernel/reindeer_rendering_kernel.dart';

Future<void> main() async {
  final lines = File('graphs.jsonl').readAsLinesSync().where((line) => line.isNotEmpty).toList();
  for (var i = 0; i < lines.length; i++) {
    final graph = jsonDecode(lines[i]) as Map<String, dynamic>;
    final result = i.isEven ? layout(graph) : await layoutAsync(graph);
    print(jsonEncode(result));
  }
}
