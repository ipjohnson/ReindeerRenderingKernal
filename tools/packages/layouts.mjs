// SPDX-License-Identifier: MIT
// The graphs pack.sh lays out with each package, and the comparison of their layouts with C#'s.
//
//   node layouts.mjs graphs <recording.elk.txt>...  writes the input graph of each call, one JSON line each
//   node layouts.mjs compare <csharp.jsonl> <other.jsonl> <name> [--no-shapes]  fails on any number that differs from C#'s
//
// --no-shapes leaves out the sections' incomingShape and outgoingShape, which SplashTheMusical's ElkEdgeSection does not
// have.
//
// graphs reads a recording as corpus/README.md gives its lines, as ElkJsonGraphs.Calls in the tests does. compare
// checks the fields ElkJsonGraphs.Differences checks, every number exactly.
import { readFileSync } from 'node:fs';

const [command, ...args] = process.argv.slice(2);
if (command === 'graphs' && args.length > 0) {
	for (const file of args) {
		for (const graph of calls(readFileSync(file, 'utf8').split('\n'))) {
			console.log(JSON.stringify(graph));
		}
	}
} else if (command === 'compare' && (args.length === 3 || (args.length === 4 && args[3] === '--no-shapes'))) {
	process.exit(compare(args[0], args[1], args[2], args.length === 4));
} else {
	console.error('usage: node layouts.mjs graphs <recording.elk.txt>... | compare <csharp.jsonl> <other.jsonl> <name> [--no-shapes]');
	process.exit(2);
}

function calls(lines) {
	const graphs = [];
	for (let at = 0; at < lines.length; at++) {
		if (!lines[at].startsWith('layout\t')) {
			continue;
		}
		const input = [];
		for (at++; at < lines.length && lines[at] !== 'result'; at++) {
			input.push(lines[at].split('\t'));
		}
		graphs.push(graph(input));
	}
	return graphs;
}

function graph(lines) {
	const nodes = new Map();
	const edges = new Map();
	let root = null;
	for (const fields of lines.filter((fields) => fields[0] === 'node')) {
		const node = { id: unescape(fields[1]) };
		if (field(fields, 3) !== '') node.width = Number(fields[3]);
		if (field(fields, 4) !== '') node.height = Number(fields[4]);
		if (field(fields, 2) !== '') (nodes.get(unescape(fields[2])).children ??= []).push(node);
		else root = node;
		nodes.set(node.id, node);
	}
	for (const fields of lines.filter((fields) => fields[0] === 'edge')) {
		const edge = { id: unescape(fields[1]), sources: ids(field(fields, 3)), targets: ids(field(fields, 4)) };
		(nodes.get(unescape(fields[2])).edges ??= []).push(edge);
		edges.set(edge.id, edge);
	}
	const labels = lines.filter((fields) => fields[0] === 'label').sort((a, b) => Number(a[3]) - Number(b[3]));
	for (const fields of labels) {
		const label = { text: unescape(field(fields, 4)) };
		if (field(fields, 5) !== '') label.width = Number(fields[5]);
		if (field(fields, 6) !== '') label.height = Number(fields[6]);
		const owner = fields[1] === 'node' ? nodes.get(unescape(fields[2])) : edges.get(unescape(fields[2]));
		(owner.labels ??= []).push(label);
	}
	for (const fields of lines.filter((fields) => fields[0] === 'option')) {
		let owner = fields[1] === 'node' || fields[1] === 'node-label' ? nodes.get(unescape(fields[2])) : edges.get(unescape(fields[2]));
		if (fields[1].endsWith('-label')) owner = owner.labels[Number(fields[3])];
		(owner.layoutOptions ??= {})[unescape(fields[4])] = unescape(field(fields, 5));
	}
	if (root === null) throw new Error('The call has no root node.');
	return root;
}

function field(fields, index) {
	return index < fields.length ? fields[index] : '';
}

function ids(text) {
	return text.split(' ').filter((id) => id.length > 0).map((id) => unescape(id.replaceAll('\\s', ' ')));
}

function unescape(text) {
	return text.replace(/\\(.)/g, (_, c) => (c === 't' ? '\t' : c === 'n' ? '\n' : c === 'r' ? '\r' : c));
}

function compare(expectedFile, actualFile, name, noShapes) {
	const expected = jsonLines(expectedFile);
	const actual = jsonLines(actualFile);
	const differences = [];
	if (expected.length === 0) differences.push(`${expectedFile} holds no layout`);
	if (actual.length !== expected.length) differences.push(`${expected.length} layouts in C# and ${actual.length} in ${name}`);
	for (let i = 0; i < Math.min(expected.length, actual.length); i++) {
		node(`${name} call ${i + 1}: node '${expected[i].id}'`, expected[i], actual[i], differences, noShapes);
	}
	for (const difference of differences.slice(0, 40)) console.error(difference);
	if (differences.length > 0) {
		console.error(`${name} gives ${differences.length} numbers or fields other than C#'s.`);
		return 1;
	}
	console.log(`${name} gives C#'s layout of ${expected.length} graphs.`);
	return 0;
}

function jsonLines(file) {
	return readFileSync(file, 'utf8').split('\n').filter((line) => line.trim().length > 0).map((line) => JSON.parse(line));
}

function node(at, expected, actual, differences, noShapes) {
	box(at, expected, actual, differences);
	pairs(`${at} labels`, expected.labels, actual.labels, differences, (i, e, a) => box(`${at} label ${i}`, e, a, differences));
	pairs(`${at} children`, expected.children, actual.children, differences, (i, e, a) => node(`${at} > '${e.id}'`, e, a, differences, noShapes));
	pairs(`${at} edges`, expected.edges, actual.edges, differences, (i, e, a) => edge(`${at} edge '${e.id}'`, e, a, differences, noShapes));
}

function edge(at, expected, actual, differences, noShapes) {
	same(`${at} container`, expected.container ?? null, actual.container ?? null, differences);
	pairs(`${at} sections`, expected.sections, actual.sections, differences, (i, e, a) => {
		for (const name of noShapes ? ['id'] : ['id', 'incomingShape', 'outgoingShape']) {
			same(`${at} section ${name}`, e[name] ?? null, a[name] ?? null, differences);
		}
		point(`${at} start`, e.startPoint, a.startPoint, differences);
		point(`${at} end`, e.endPoint, a.endPoint, differences);
		pairs(`${at} bend points`, e.bendPoints, a.bendPoints, differences, (b, eb, ab) => point(`${at} bend ${b}`, eb, ab, differences));
	});
	pairs(`${at} labels`, expected.labels, actual.labels, differences, (i, e, a) => box(`${at} label ${i}`, e, a, differences));
}

function pairs(at, expected, actual, differences, each) {
	const e = expected ?? [];
	const a = actual ?? [];
	if (e.length !== a.length) differences.push(`${at}: ${e.length} in C# and ${a.length}`);
	for (let i = 0; i < Math.min(e.length, a.length); i++) each(i, e[i], a[i]);
}

function box(at, expected, actual, differences) {
	for (const name of ['x', 'y', 'width', 'height']) number(`${at} ${name}`, expected[name], actual?.[name], differences);
}

function point(at, expected, actual, differences) {
	number(`${at} x`, expected?.x, actual?.x, differences);
	number(`${at} y`, expected?.y, actual?.y, differences);
}

function number(at, expected, actual, differences) {
	if (typeof expected !== 'number' || typeof actual !== 'number' || !Object.is(expected, actual)) {
		differences.push(`${at}: ${expected} in C# and ${actual}`);
	}
}

function same(at, expected, actual, differences) {
	if (expected !== actual) differences.push(`${at}: ${expected} in C# and ${actual}`);
}
