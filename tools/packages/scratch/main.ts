// SPDX-License-Identifier: MIT
// pack.sh's scratch project of the npm package: the layout of each graph of graphs.jsonl, one JSON line each, by the
// sync and the async entry in turn.
import { readFileSync } from 'node:fs';
import { layout, layoutAsync, type ElkNode } from 'reindeer-rendering-kernel';

const lines = readFileSync('graphs.jsonl', 'utf8').split('\n').filter((line) => line.length > 0);
for (let i = 0; i < lines.length; i++) {
	const graph = JSON.parse(lines[i]) as ElkNode;
	const result = i % 2 === 0 ? layout(graph) : await layoutAsync(graph);
	console.log(JSON.stringify(result));
}
