// SPDX-License-Identifier: MIT
// run.sh's harness in node, of RRK's npm package or of elkjs.
//
//   node bench.mjs <rrk | elkjs> <graphs.jsonl> <warm-up passes> <measured passes>
//
// It times as Program.cs does and writes the same lines. RRK is its sync layout(graph). elkjs is its ELK constructor
// given the FakeWorker that elkjs's main.js uses in node, and the constructor registers elkjs's default algorithms.
// elk.layout(graph) posts the graph to that worker and the answer back with a setTimeout(0) each way, which adds at
// least 2 ms to a call in node. The harness calls the worker's dispatcher itself, so that the time is the layout's alone.
import { readFileSync } from 'node:fs';
import { createRequire } from 'node:module';

class ElkjsRefusal extends Error {
	constructor(error) {
		super(String(error?.message ?? error));
	}
}

const [engine, file, warmupText, passesText] = process.argv.slice(2);
if (!['rrk', 'elkjs'].includes(engine) || passesText === undefined) {
	console.error('usage: node bench.mjs <rrk | elkjs> <graphs.jsonl> <warm-up passes> <measured passes>');
	process.exit(2);
}

const { layout, isRefusal } = engine === 'rrk' ? await rrk() : await elkjs();
const lines = readFileSync(file, 'utf8').split('\n').filter((line) => line.length > 0);
const warmup = Number(warmupText);
const passes = Number(passesText);
const times = lines.map(() => []);
const refused = lines.map(() => null);
for (let pass = 0; pass < warmup + passes; pass++) {
	for (let i = 0; i < lines.length; i++) {
		if (refused[i] !== null) continue;
		const graph = JSON.parse(lines[i]);
		const start = process.hrtime.bigint();
		try {
			layout(graph);
		} catch (e) {
			if (!isRefusal(e)) throw e;
			refused[i] = String(e?.message ?? e);
			continue;
		}
		const elapsed = process.hrtime.bigint() - start;
		if (pass >= warmup) times[i].push(elapsed);
	}
}

const out = [];
for (let i = 0; i < lines.length; i++) {
	out.push(refused[i] !== null ? `${i}\trefused\t${refused[i].replace(/\s+/g, ' ')}` : [i, ...times[i]].join('\t'));
}
process.stdout.write(out.join('\n') + '\n');

async function rrk() {
	const { layout, RrkException } = await import('reindeer-rendering-kernel');
	return { layout, isRefusal: (e) => e instanceof RrkException };
}

async function elkjs() {
	const require = createRequire(import.meta.url);
	const ELK = require('elkjs');
	const { Worker } = require('elkjs/lib/elk-worker.min.js');
	let worker = null;
	const elk = new ELK({ workerFactory: (url) => (worker = new Worker(url)) });
	await elk.knownLayoutAlgorithms();
	let answer = null;
	worker.onmessage = (message) => {
		answer = message.data;
	};
	return {
		layout(graph) {
			answer = null;
			worker.dispatcher.saveDispatch({ data: { cmd: 'layout', id: 0, graph, layoutOptions: {}, options: {} } });
			if (answer === null) throw new Error('The elkjs worker gave no answer.');
			if (answer.error !== undefined) throw new ElkjsRefusal(answer.error);
			return answer.data;
		},
		isRefusal: (e) => e instanceof ElkjsRefusal,
	};
}
