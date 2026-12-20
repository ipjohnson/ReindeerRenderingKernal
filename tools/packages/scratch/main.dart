// SPDX-License-Identifier: MIT
// compare.sh's scratch project of the pub package: the layout of each graph of graphs.jsonl, by the sync and the async
// entry in turn, or RRK's refusal of it as {"error", "key", "message"}, one JSON line each.
import 'dart:convert';
import 'dart:io';

import 'package:reindeer_rendering_kernel/reindeer_rendering_kernel.dart';

Future<void> main() async {
  final lines = File('graphs.jsonl').readAsLinesSync().where((line) => line.isNotEmpty).toList();
  final out = StringBuffer();
  for (var i = 0; i < lines.length; i++) {
    final graph = jsonDecode(lines[i]) as Map<String, dynamic>;
    try {
      out.writeln(jsonEncode(i.isEven ? layout(graph) : await layoutAsync(graph)));
    } on RrkOptionException catch (e) {
      out.writeln(jsonEncode({'error': 'RrkOptionException', 'key': e.key, 'message': e.message}));
    } on RrkException catch (e) {
      out.writeln(jsonEncode({'error': 'RrkException', 'key': null, 'message': e.message}));
    }
  }
  stdout.write(out);
}
