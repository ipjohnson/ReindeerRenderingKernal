// SPDX-License-Identifier: MIT
// run.sh's sizes and report.
//
//   node report.mjs size <file or folder>       the bytes of the file, or of every file under the folder
//   node report.mjs report <results folder>     docs/benchmarks.md from the results run.sh writes there
//
// A graph's time is the median of its measured passes. The total, median and p95 of an engine are over the graphs every
// engine laid out, and p95 is the nearest rank.
import { lstatSync, readFileSync, readdirSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';

const engines = [
	{ name: 'rrk-dotnet-jit', label: 'RRK, .NET JIT' },
	{ name: 'rrk-dotnet-aot', label: 'RRK, .NET native AOT' },
	{ name: 'rrk-node', label: 'RRK, node' },
	{ name: 'rrk-dart-aot', label: 'RRK, Dart AOT' },
	{ name: 'elkjs-node', label: 'elkjs, node' },
];

const [command, path] = process.argv.slice(2);
if (command === 'size' && path !== undefined) {
	console.log(bytes(path));
} else if (command === 'report' && path !== undefined) {
	process.stdout.write(report(path));
} else {
	console.error('usage: node report.mjs size <file or folder> | report <results folder>');
	process.exit(2);
}

function bytes(path) {
	const stat = lstatSync(path);
	if (!stat.isDirectory()) return stat.size;
	return readdirSync(path).reduce((sum, name) => sum + bytes(join(path, name)), 0);
}

function report(folder) {
	const machine = table(join(folder, 'machine.tsv'));
	const sizes = Object.fromEntries(Object.entries(table(join(folder, 'sizes.tsv'))).map(([key, value]) => [key, Number(value)]));
	const graphs = readFileSync(join(folder, 'graphs.jsonl'), 'utf8').split('\n').filter((line) => line.length > 0).map((line) => JSON.parse(line));
	const runs = engines.map((engine) => ({
		...engine,
		...times(join(folder, `${engine.name}.tsv`), graphs.length),
		peak: peakRss(join(folder, `${engine.name}.time`)),
		idle: peakRss(join(folder, `${engine.name}.idle.time`)),
	}));
	const common = graphs.map((_, i) => i).filter((i) => runs.every((run) => run.medians[i] !== null));
	for (const run of runs) {
		const medians = common.map((i) => run.medians[i]).sort((a, b) => a - b);
		run.total = medians.reduce((sum, t) => sum + t, 0);
		run.median = median(medians);
		run.p95 = medians[Math.max(0, Math.ceil(0.95 * medians.length) - 1)];
	}
	const elkjs = runs.find((run) => run.name === 'elkjs-node');
	const nodes = graphs.map((graph) => count(graph, 'children') - 1).sort((a, b) => a - b);
	const edges = graphs.map((graph) => count(graph, 'edges')).sort((a, b) => a - b);
	const gib = (Number(machine.memory) / 2 ** 30).toFixed(0);

	const lines = [
		'# Benchmarks',
		'',
		`RRK ${machine.version} beside elkjs ${machine.elkjs} on the ${graphs.length} graphs of the recordings in \`corpus\`. Each RRK`,
		'package is the one `tools/packages/pack.sh` builds, installed into a scratch project from its packed file.',
		'`tools/benchmarks/run.sh` wrote this file from one run. CI does not run it.',
		'',
		`The run was on ${machine.date}, at commit \`${machine.commit}\`, on ${machine.os}, ${machine.cpu} and ${gib} GiB of memory,`,
		`with .NET SDK ${machine.dotnet}, node ${machine.node} and Dart ${machine.dart}. elkjs runs in node alone, so its one row`,
		'stands beside RRK on every platform.',
		'',
		`A graph has from ${nodes[0]} to ${nodes.at(-1)} nodes, ${median(nodes)} at the median, and from ${edges[0]} to ${edges.at(-1)} edges,`,
		`${median(edges)} at the median. The root is not counted.`,
		'',
		'## Time',
		'',
		`Each engine laid out every graph in ${machine.warmup} warm-up passes and then ${machine.passes} measured passes. A graph's time`,
		"is the median of its measured passes. Total is the sum of the graphs' times, and median and p95 are over the graphs.",
		`The times are over the ${common.length} graphs every engine laid out.`,
		'',
		'The engines run one after another, so other work on the machine falls on some rows and not others. Two runs of',
		'the same commit on a laptop can differ by half in a total. The ratio to elkjs holds to its order of magnitude.',
		'',
		'| Engine | Total | Median | p95 | elkjs total / total |',
		'|---|--:|--:|--:|--:|',
		...runs.map((run) => `| ${run.label} | ${duration(run.total)} | ${duration(run.median)} | ${duration(run.p95)} | ${(elkjs.total / run.total).toFixed(2)} |`),
		'',
		'## Memory',
		'',
		'Peak RSS is the maximum resident set size of the process that ran the passes. The second column is the peak RSS of',
		"the same process when it reads the graphs' text and lays out none: the runtime, the engine's code and the input.",
		'',
		'| Engine | Peak RSS | Peak RSS with no layout |',
		'|---|--:|--:|',
		...runs.map((run) => `| ${run.label} | ${mib(run.peak)} | ${mib(run.idle)} |`),
		'',
		'## Size',
		'',
		'Packed is the file the package manager downloads. Installed is the folder it writes: the NuGet folder holds a copy',
		'of the `.nupkg` beside the files it extracts. Code is the file the engine runs from.',
		'',
		'| Package | Packed | Installed | Code |',
		'|---|--:|--:|--:|',
		`| NuGet \`ReindeerRenderingKernel\` | ${kib(sizes['nuget-packed'])} | ${kib(sizes['nuget-installed'])} | ${kib(sizes['nuget-dll'])} \`ReindeerRenderingKernel.dll\` |`,
		`| npm \`reindeer-rendering-kernel\` | ${kib(sizes['npm-packed'])} | ${kib(sizes['npm-installed'])} | |`,
		`| pub \`reindeer_rendering_kernel\` | ${kib(sizes['pub-packed'])} | ${kib(sizes['pub-installed'])} | |`,
		`| npm \`elkjs\` ${machine.elkjs} | ${kib(sizes['elkjs-packed'])} | ${kib(sizes['elkjs-installed'])} | ${kib(sizes['elkjs-loaded'])} \`lib/elk-worker.min.js\` |`,
		'',
		`The native AOT harness of .NET is ${kib(sizes['dotnet-aot-exe'])} and the AOT harness of Dart is ${kib(sizes['dart-aot-exe'])}. Each holds its`,
		'runtime, the engine and the harness.',
		'',
	];
	const refused = graphs.map((_, i) => i).filter((i) => runs.some((run) => run.refused.has(i)));
	if (refused.length > 0) {
		const recordings = recordingOfGraph(folder);
		lines.push(
			'## Refused graphs',
			'',
			'These graphs are left out of every engine\'s times, because an engine refused them. The reason is the message of',
			'the first engine that refused the graph.',
			'',
			'| Recording | Refused by | Reason |',
			'|---|---|---|',
			...refused.map((i) => {
				const by = runs.filter((run) => run.refused.has(i));
				return `| \`${recordings[i]}\` | ${by.map((run) => run.label).join('; ')} | ${by[0].refused.get(i).replaceAll('|', '\\|')} |`;
			}),
			'',
		);
	}
	lines.push(
		'## How it was measured',
		'',
		'Each pass lays out every graph once, in the order of the recordings. Before each layout the harness reads the graph',
		"from its JSON line, because the layout writes into the graph, and only the engine's layout call is timed:",
		"`RrkLayout.Layout` in .NET, and `layout(graph)`, the sync entry, in node and Dart. The .NET harness reads the graph",
		'with a source-generated `JsonSerializerContext`, so the same code runs under JIT and native AOT.',
		'',
		"elkjs's `elk.layout(graph)` posts the graph to the worker that node's `ELK` constructor makes, and the answer back,",
		'with a `setTimeout(0)` each way. That adds at least 2 ms to a call in node. The harness calls the worker\'s dispatcher',
		'itself, which runs the same layout with no timer, so the time is the layout\'s alone.',
		'',
		'`/usr/bin/time` gives the peak RSS. The harnesses are `tools/benchmarks/Program.cs`, `bench.mjs` and `bench.dart`.',
		'',
		'## Run it again',
		'',
		'```sh',
		'bash tools/benchmarks/run.sh [warm-up passes] [measured passes]',
		'```',
		'',
		'It needs the .NET SDK of `global.json`, node 18 or later with npm, and the Dart SDK, and fetches elkjs and the',
		'ILCompiler package of native AOT. It leaves its results in `.artifacts/benchmarks` and writes this file.',
		'',
	);
	return lines.join('\n');
}

function table(file) {
	return Object.fromEntries(readFileSync(file, 'utf8').split('\n').filter((line) => line.length > 0).map((line) => {
		const at = line.indexOf('\t');
		return [line.slice(0, at), line.slice(at + 1)];
	}));
}

function times(file, count) {
	const medians = new Array(count).fill(null);
	const refused = new Map();
	for (const line of readFileSync(file, 'utf8').split('\n').filter((line) => line.length > 0)) {
		const [index, ...fields] = line.split('\t');
		if (fields[0] === 'refused') {
			refused.set(Number(index), fields.slice(1).join(' '));
		} else {
			medians[Number(index)] = median(fields.map(Number).sort((a, b) => a - b));
		}
	}
	if (medians.filter((t) => t !== null).length + refused.size !== count) {
		throw new Error(`${file} does not give every graph a time or a refusal.`);
	}
	return { medians, refused };
}

// The recording of each graph of graphs.jsonl, which holds the layout calls of recordings.txt in order.
function recordingOfGraph(folder) {
	const repo = fileURLToPath(new URL('../..', import.meta.url));
	return readFileSync(join(folder, 'recordings.txt'), 'utf8').split('\n').filter((line) => line.length > 0).flatMap((file) => {
		const calls = readFileSync(join(repo, file), 'utf8').split('\n').filter((line) => line.startsWith('layout\t')).length;
		return new Array(calls).fill(file);
	});
}

function median(sorted) {
	const middle = sorted.length >> 1;
	return sorted.length % 2 === 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
}

function peakRss(file) {
	const text = readFileSync(file, 'utf8');
	const bsd = text.match(/(\d+)\s+maximum resident set size/);
	if (bsd) return Number(bsd[1]);
	const gnu = text.match(/Maximum resident set size \(kbytes\): (\d+)/);
	if (gnu) return Number(gnu[1]) * 1024;
	throw new Error(`${file} gives no maximum resident set size.`);
}

function count(node, field) {
	const own = field === 'children' ? 1 : (node.edges ?? []).length;
	return (node.children ?? []).reduce((sum, child) => sum + count(child, field), own);
}

function duration(ns) {
	if (ns >= 1e9) return `${(ns / 1e9).toFixed(2)} s`;
	if (ns >= 1e6) return `${(ns / 1e6).toFixed(ns >= 1e8 ? 0 : 1)} ms`;
	return `${(ns / 1e3).toFixed(0)} µs`;
}

function mib(bytes) {
	return `${(bytes / 2 ** 20).toFixed(0)} MiB`;
}

function kib(bytes) {
	return bytes >= 2 ** 20 ? `${(bytes / 2 ** 20).toFixed(1)} MiB` : `${(bytes / 2 ** 10).toFixed(0)} KiB`;
}
