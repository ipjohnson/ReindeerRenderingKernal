// SPDX-License-Identifier: MIT
// run.sh's harness of the pub package, compiled with dart compile exe.
//
//   bench <graphs.jsonl> <warm-up passes> <measured passes>
//
// It times the sync layout(graph) as Program.cs times RrkLayout.Layout and writes the same lines.
import 'dart:convert';
import 'dart:io';

import 'package:reindeer_rendering_kernel/reindeer_rendering_kernel.dart';

void main(List<String> args) {
  if (args.length != 3) {
    stderr.writeln('usage: bench <graphs.jsonl> <warm-up passes> <measured passes>');
    exit(2);
  }
  final lines = File(args[0]).readAsLinesSync().where((line) => line.isNotEmpty).toList();
  final warmup = int.parse(args[1]);
  final passes = int.parse(args[2]);
  final times = List.generate(lines.length, (_) => <int>[]);
  final refused = List<String?>.filled(lines.length, null);
  final stopwatch = Stopwatch();
  for (var pass = 0; pass < warmup + passes; pass++) {
    for (var i = 0; i < lines.length; i++) {
      if (refused[i] != null) continue;
      final graph = jsonDecode(lines[i]) as Map<String, dynamic>;
      stopwatch
        ..reset()
        ..start();
      try {
        layout(graph);
      } on RrkException catch (e) {
        refused[i] = e.message;
        continue;
      } finally {
        stopwatch.stop();
      }
      if (pass >= warmup) times[i].add(stopwatch.elapsedTicks * 1000000000 ~/ stopwatch.frequency);
    }
  }

  final out = StringBuffer();
  for (var i = 0; i < lines.length; i++) {
    final message = refused[i];
    out.writeln(message != null ? '$i\trefused\t${message.replaceAll(RegExp(r'\s+'), ' ')}' : [i, ...times[i]].join('\t'));
  }
  stdout.write(out);
}
