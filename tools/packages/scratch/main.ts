// SPDX-License-Identifier: MIT
// compare.sh's scratch project of the npm package: the layout of each graph of graphs.jsonl, by the sync and the async
// entry in turn, or RRK's refusal of it as {"error", "key", "message"}, one JSON line each.
import { readFileSync } from 'node:fs';
import { layout, layoutAsync, RrkException, RrkOptionException, type ElkNode } from 'reindeer-rendering-kernel';

const lines = readFileSync('graphs.jsonl', 'utf8').split('\n').filter((line) => line.length > 0);
const out: string[] = [];
for (let i = 0; i < lines.length; i++) {
	const graph = JSON.parse(lines[i]) as ElkNode;
	try {
		out.push(JSON.stringify(i % 2 === 0 ? layout(graph) : await layoutAsync(graph)));
	} catch (e) {
		if (!(e instanceof RrkException)) throw e;
		out.push(JSON.stringify({ error: e.name, key: e instanceof RrkOptionException ? e.key : null, message: e.message }));
	}
}
process.stdout.write(out.map((line) => line + '\n').join(''));
