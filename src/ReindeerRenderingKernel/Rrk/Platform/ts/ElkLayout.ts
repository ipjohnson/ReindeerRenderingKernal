// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
// RRK's entry for elkjs's graph in TypeScript, written by hand: what RrkLayout, ElkGraphReader and ElkOptions are in C#.
// docs/api.md gives what it reads and what it refuses.
import { ContentAlignment } from './ContentAlignment.ts';
import { Direction } from './Direction.ts';
import { EdgeLabelPlacement } from './EdgeLabelPlacement.ts';
import { FixedAlignment } from './FixedAlignment.ts';
import { HierarchyHandling } from './HierarchyHandling.ts';
import { RrkGraphBuilder } from './RrkGraphBuilder.ts';

/** A value of `layoutOptions`. elkjs's type is a string. A number or a boolean is read as its string. */
export type ElkLayoutOptions = { [key: string]: string | number | boolean | null | undefined };

export interface ElkPoint {
	x: number;
	y: number;
}

export interface ElkLabel {
	id?: string;
	text?: string;
	x?: number;
	y?: number;
	width?: number;
	height?: number;
	layoutOptions?: ElkLayoutOptions;
}

export interface ElkEdgeSection {
	id: string;
	startPoint: ElkPoint;
	endPoint: ElkPoint;
	bendPoints?: ElkPoint[];
	incomingShape?: string;
	outgoingShape?: string;
}

export interface ElkEdge {
	id: string;
	sources: string[];
	targets: string[];
	labels?: ElkLabel[];
	layoutOptions?: ElkLayoutOptions;
	container?: string;
	sections?: ElkEdgeSection[];
}

export interface ElkNode {
	id: string;
	x?: number;
	y?: number;
	width?: number;
	height?: number;
	children?: ElkNode[];
	edges?: ElkEdge[];
	labels?: ElkLabel[];
	layoutOptions?: ElkLayoutOptions;
}

/** A graph RRK refuses to lay out, with what it refuses in the message. */
export class RrkException extends Error {
	constructor(message: string) {
		super(message);
		this.name = 'RrkException';
	}
}

/** An option key or value RRK does not support, or an option it needs and the graph leaves out. */
export class RrkOptionException extends RrkException {
	/** The key as the graph gives it, or as docs/api.md names it when the graph leaves it out. */
	readonly key: string;

	/** The value the graph gives the key, or null when it leaves the key out. */
	readonly value: string | null;

	constructor(key: string, value: string | null, message: string) {
		super(message);
		this.name = 'RrkOptionException';
		this.key = key;
		this.value = value;
	}
}

/**
 * The buffers a caller that lays out many graphs passes to each layout: the engine's arrays, and the collections that
 * index the graph. One instance serves one layout at a time.
 */
export class RrkBuffers {
	readonly builder: RrkGraphBuilder = new RrkGraphBuilder();
	readonly nodes: ElkNode[] = [];
	readonly edges: ElkEdge[] = [];
	readonly index: Map<string, number> = new Map();
	readonly edgeIds: Set<string> = new Set();
	readonly pendingNodes: ElkNode[] = [];
	readonly pendingParents: number[] = [];

	/** Lets go of the last graph's objects, and keeps the engine's arrays. */
	release(): void {
		this.builder.clear();
		this.nodes.length = 0;
		this.edges.length = 0;
		this.index.clear();
		this.edgeIds.clear();
		this.pendingNodes.length = 0;
		this.pendingParents.length = 0;
	}
}

let shared: RrkBuffers | null = null;

/**
 * Lays out `graph` and writes the result into it, as elkjs does: every node's position relative to its parent and its
 * size, each node label's position relative to its node, and each edge's `container`, its section and its labels'
 * positions relative to that container. Without `buffers` it uses buffers of the module's own, which JavaScript's one
 * thread makes safe.
 * @returns `graph`.
 * @throws RrkOptionException An option key or value RRK does not support, with the key named.
 * @throws RrkException The graph is one RRK refuses, as the message says.
 */
export function layout<T extends ElkNode>(graph: T, buffers?: RrkBuffers): T {
	const used = buffers ?? (shared ??= new RrkBuffers());
	try {
		fill(used, graph);
		try {
			used.builder.layout(null);
		} catch (e) {
			const prefix = 'InvalidOperationException: ';
			if (e instanceof Error && e.message.startsWith(prefix)) {
				throw new RrkException('RRK does not lay out this graph: ' + e.message.substring(prefix.length));
			}
			throw e;
		}
		write(used);
	} finally {
		if (buffers === undefined) {
			used.release();
		}
	}
	return graph;
}

/** {@link layout} after the caller's code has run, as a Promise, as elkjs's `layout` gives its result. */
export function layoutAsync<T extends ElkNode>(graph: T, buffers?: RrkBuffers): Promise<T> {
	return Promise.resolve().then(() => layout(graph, buffers));
}

function fill(buffers: RrkBuffers, root: ElkNode): void {
	buffers.release();
	const { builder, nodes, pendingNodes, pendingParents } = buffers;
	pendingNodes.push(root);
	pendingParents.push(-1);
	while (pendingNodes.length > 0) {
		const node = pendingNodes.pop()!;
		const id = addNode(builder, node, pendingParents.pop()!, buffers);
		const children = list(node.children);
		for (let i = children.length - 1; i >= 0; i--) {
			pendingNodes.push(children[i]);
			pendingParents.push(id);
		}
	}

	for (let node = 1; node < nodes.length; node++) {
		if (list(nodes[node].edges).length > 0) {
			throw new RrkException(`The node '${idOf(nodes[node])}' holds edges. RRK reads the edges of the root alone.`);
		}
	}

	for (const edge of list(root.edges)) {
		addEdge(builder, edge, buffers);
	}
}

function addNode(builder: RrkGraphBuilder, node: ElkNode, parent: number, buffers: RrkBuffers): number {
	if (node === null || typeof node !== 'object') {
		throw new RrkException('A node of the graph is not an object.');
	}
	const nodeId = idOf(node);
	const nodes = buffers.nodes;
	const other = buffers.index.get(nodeId);
	if (other !== undefined) {
		throw new RrkException(nodes[other] === node ? `The node '${nodeId}' appears twice in the tree.` : `Two nodes have the id '${nodeId}'.`);
	}

	const owner = `the node '${nodeId}'`;
	const width = number(node.width);
	const height = number(node.height);
	if (!isSize(width) || !isSize(height)) {
		throw new RrkException(`The node '${nodeId}' has the size ${width} x ${height}.`);
	}
	const id = builder.addNode(parent, width, height);
	nodes.push(node);
	buffers.index.set(nodeId, id);

	let box = false;
	let depthFirst = false;
	let labelsPlacement = false;
	let minimumConstraint = false;
	let minimum: [number, number] = [0, 0];
	let boxKey: string | null = null;
	let boxValue = '';
	for (const [key, value] of options(node.layoutOptions)) {
		switch (nodeOption(key, value, owner)) {
			case Option.Algorithm:
				box = oneOf(key, value, owner, 'layered', 'elk.layered', 'org.eclipse.elk.layered', 'box', 'elk.box', 'org.eclipse.elk.box').endsWith('box');
				break;
			case Option.Direction:
				switch (oneOf(key, value, owner, 'UNDEFINED', 'RIGHT', 'LEFT', 'DOWN', 'UP')) {
					case 'RIGHT':
						builder.setDirection(id, Direction.Right);
						break;
					case 'LEFT':
						builder.setDirection(id, Direction.Left);
						break;
					case 'DOWN':
						builder.setDirection(id, Direction.Down);
						break;
					case 'UP':
						builder.setDirection(id, Direction.Up);
						break;
					default:
						builder.setDirection(id, Direction.Undefined);
						break;
				}
				break;
			case Option.HierarchyHandling: {
				const handling = oneOf(key, value, owner, 'INHERIT', 'INCLUDE_CHILDREN', 'SEPARATE_CHILDREN');
				builder.setHierarchy(
					id,
					handling === 'INCLUDE_CHILDREN'
						? HierarchyHandling.IncludeChildren
						: handling === 'SEPARATE_CHILDREN'
							? HierarchyHandling.SeparateChildren
							: HierarchyHandling.Inherit,
				);
				break;
			}
			case Option.SpacingBaseValue:
				builder.setSpacingBase(id, numberOption(key, value, owner));
				break;
			case Option.SpacingNodeNode:
				builder.setNodeNodeSpacing(id, numberOption(key, value, owner));
				break;
			case Option.SpacingEdgeEdge:
				builder.setEdgeEdgeSpacing(id, numberOption(key, value, owner));
				break;
			case Option.SpacingEdgeNodeBetweenLayers:
				builder.setEdgeNodeBetweenLayersSpacing(id, numberOption(key, value, owner));
				break;
			case Option.Padding: {
				const padding = sides(key, value, owner);
				builder.setPadding(id, padding[0], padding[1], padding[2], padding[3]);
				break;
			}
			case Option.PortsSurrounding: {
				const ports = sides(key, value, owner);
				if (ports[1] !== ports[0] || ports[2] !== ports[0] || ports[3] !== ports[0]) {
					throw unsupported(key, value, owner, 'the same value on every side');
				}
				builder.setPortsSurrounding(id, ports[0]);
				break;
			}
			case Option.NodeSizeMinimum:
				minimum = vector(key, value, owner);
				break;
			case Option.NodeSizeConstraints:
				if (isSet(value, 'MINIMUM_SIZE', 'NODE_LABELS')) {
					minimumConstraint = true;
				} else if (!isSet(value)) {
					throw unsupported(key, value, owner, '[MINIMUM_SIZE, NODE_LABELS] or []');
				}
				break;
			case Option.NodeLabelsPlacement:
				if (!isSet(value, 'H_CENTER', 'V_TOP', 'INSIDE')) {
					throw unsupported(key, value, owner, '[H_CENTER V_TOP, INSIDE]');
				}
				labelsPlacement = true;
				break;
			case Option.LayerConstraint:
				builder.setFirstLayer(id, oneOf(key, value, owner, 'NONE', 'FIRST') === 'FIRST');
				break;
			case Option.PortAlignmentDefault:
				builder.setCenterPorts(id, oneOf(key, value, owner, 'DISTRIBUTED', 'CENTER') === 'CENTER');
				break;
			case Option.ConsiderModelOrderStrategy:
				builder.setConsiderModelOrder(id, oneOf(key, value, owner, 'NONE', 'NODES_AND_EDGES') === 'NODES_AND_EDGES');
				break;
			case Option.UnnecessaryBendpoints:
				builder.setUnnecessaryBendpoints(id, booleanOption(key, value, owner));
				break;
			case Option.FixedAlignment: {
				const alignment = oneOf(key, value, owner, 'NONE', 'LEFTUP', 'RIGHTUP', 'LEFTDOWN', 'RIGHTDOWN', 'BALANCED');
				builder.setFixedAlignment(
					id,
					alignment === 'LEFTUP'
						? FixedAlignment.LeftUp
						: alignment === 'RIGHTUP'
							? FixedAlignment.RightUp
							: alignment === 'LEFTDOWN'
								? FixedAlignment.LeftDown
								: alignment === 'RIGHTDOWN'
									? FixedAlignment.RightDown
									: alignment === 'BALANCED'
										? FixedAlignment.Balanced
										: FixedAlignment.None,
				);
				break;
			}
			case Option.ForceNodeModelOrder:
			case Option.MergeEdges:
				if (booleanOption(key, value, owner)) {
					throw unsupported(key, value, owner, 'false');
				}
				break;
			case Option.MergeHierarchyEdges:
				if (!booleanOption(key, value, owner)) {
					throw unsupported(key, value, owner, 'true');
				}
				break;
			case Option.CycleBreakingStrategy:
				depthFirst = oneOf(key, value, owner, 'DEPTH_FIRST') === 'DEPTH_FIRST';
				break;
			case Option.LayeringStrategy:
				oneOf(key, value, owner, 'NETWORK_SIMPLEX');
				break;
			case Option.NodePlacementStrategy:
				oneOf(key, value, owner, 'BRANDES_KOEPF');
				break;
			case Option.SelfLoopDistribution:
				// The root has no self loop, so its value changes nothing. Every other node keeps ELK's default.
				if (parent < 0) {
					oneOf(key, value, owner, 'NORTH', 'NORTH_SOUTH', 'EQUALLY');
				} else {
					oneOf(key, value, owner, 'NORTH');
				}
				break;
			case Option.CoffmanGrahamLayerBound:
				integerOption(key, value, owner);
				break;
			case Option.NodeFlexibility:
				oneOf(key, value, owner, 'NONE', 'PORT_POSITION', 'NODE_SIZE_WHERE_SPACE_PERMITS', 'NODE_SIZE');
				break;
			case Option.ImproveCuts:
			case Option.ImproveWrappedEdges:
				booleanOption(key, value, owner);
				break;
			case Option.AspectRatio:
				if (boxKey === null) {
					boxKey = key;
					boxValue = value;
				}
				builder.setAspectRatio(id, numberOption(key, value, owner));
				break;
			case Option.ExpandNodes:
				if (boxKey === null) {
					boxKey = key;
					boxValue = value;
				}
				builder.setExpandNodes(id, booleanOption(key, value, owner));
				break;
			case Option.ContentAlignment: {
				if (boxKey === null) {
					boxKey = key;
					boxValue = value;
				}
				const alignments = contentAlignments(key, value, owner);
				builder.setContentAlignment(id, alignments[0], alignments[1]);
				break;
			}
			default:
				throw notRead(key, value, owner);
		}
	}

	if (box) {
		builder.setBox(id);
	} else if (boxKey !== null) {
		throw new RrkOptionException(boxKey, boxValue, `The node '${nodeId}' sets the option '${boxKey}', which RRK reads on a node of elk.box alone.`);
	}
	if (list(node.children).length > 0 && !box && !depthFirst) {
		throw new RrkOptionException(
			CycleBreakingKey,
			null,
			`The node '${nodeId}' has children that ELK Layered lays out, and leaves the option '${CycleBreakingKey}' at ELK's default GREEDY, which RRK does not have. Set it to DEPTH_FIRST.`,
		);
	}

	if (minimumConstraint) {
		builder.setMinimumSize(id, minimum[0], minimum[1]);
	}

	const labels = list(node.labels);
	if (labels.length > 1) {
		throw new RrkException(`The node '${nodeId}' has ${labels.length} labels. RRK lays out one label of a node.`);
	}
	if (labels.length === 1) {
		const label = labels[0];
		if (!labelsPlacement) {
			throw new RrkOptionException(
				NodeLabelsPlacementKey,
				null,
				`The node '${nodeId}' has a label and does not set the option '${NodeLabelsPlacementKey}' to [H_CENTER V_TOP, INSIDE], the one placement RRK lays out.`,
			);
		}

		for (const [key, value] of options(label.layoutOptions)) {
			throw notRead(key, value, `the label of the node '${nodeId}'`);
		}
		const labelWidth = number(label.width);
		const labelHeight = number(label.height);
		if (!isSize(labelWidth) || !isSize(labelHeight)) {
			throw new RrkException(`The label of the node '${nodeId}' has the size ${labelWidth} x ${labelHeight}.`);
		}
		builder.setNodeLabel(id, labelWidth, labelHeight);
	}

	return id;
}

function addEdge(builder: RrkGraphBuilder, edge: ElkEdge, buffers: RrkBuffers): void {
	if (edge === null || typeof edge !== 'object') {
		throw new RrkException('An edge of the graph is not an object.');
	}
	const edgeId = idOf(edge);
	if (buffers.edgeIds.has(edgeId)) {
		throw new RrkException(`Two edges have the id '${edgeId}'.`);
	}
	buffers.edgeIds.add(edgeId);
	const sources = list(edge.sources);
	const targets = list(edge.targets);
	if (sources.length !== 1 || targets.length !== 1) {
		throw new RrkException(`The edge '${edgeId}' has ${sources.length} sources and ${targets.length} targets. RRK lays out an edge of one source and one target.`);
	}
	const source = end(edgeId, sources[0], buffers);
	const target = end(edgeId, targets[0], buffers);
	for (const [key, value] of options(edge.layoutOptions)) {
		throw notRead(key, value, `the edge '${edgeId}'`);
	}
	builder.addEdge(source, target);
	buffers.edges.push(edge);

	const owner = `a label of the edge '${edgeId}'`;
	for (const label of list(edge.labels)) {
		let placement = EdgeLabelPlacement.Center;
		let inline = false;
		for (const [key, value] of options(label.layoutOptions)) {
			if (edgeLabelOption(key, value, owner) === Option.EdgeLabelsPlacement) {
				const given = oneOf(key, value, owner, 'CENTER', 'HEAD', 'TAIL');
				placement = given === 'HEAD' ? EdgeLabelPlacement.Head : given === 'TAIL' ? EdgeLabelPlacement.Tail : EdgeLabelPlacement.Center;
			} else {
				inline = booleanOption(key, value, owner);
			}
		}

		const width = number(label.width);
		const height = number(label.height);
		if (!isSize(width) || !isSize(height)) {
			throw new RrkException(`A label of the edge '${edgeId}' has the size ${width} x ${height}.`);
		}
		builder.addEdgeLabel(width, height, placement, inline, label.text != null && String(label.text).length > 0);
	}
}

function end(edgeId: string, id: unknown, buffers: RrkBuffers): number {
	const node = buffers.index.get(String(id));
	if (node === undefined) {
		throw new RrkException(`The edge '${edgeId}' ends on '${String(id)}', which is not a node of the graph.`);
	}
	if (node === 0) {
		throw new RrkException(`The edge '${edgeId}' ends on the root '${String(id)}'. RRK lays out edges between the root's descendants.`);
	}
	return node;
}

/** Writes the laid-out graph of the builder into the nodes and edges it was filled from. */
function write(buffers: RrkBuffers): void {
	const { builder, nodes, edges } = buffers;
	for (let node = 0; node < nodes.length; node++) {
		const elk = nodes[node];
		elk.x = builder.x(node);
		elk.y = builder.y(node);
		elk.width = builder.width(node);
		elk.height = builder.height(node);
		const label = builder.nodeLabel(node);
		if (label >= 0) {
			writeLabel(builder, label, elk.labels![0]);
		}
	}

	for (let edge = 0; edge < edges.length; edge++) {
		const elk = edges[edge];
		const container = builder.container(edge);
		if (container < 0) {
			delete elk.container;
		} else {
			elk.container = nodes[container].id;
		}
		const count = builder.sectionPointCount(edge);
		const sections: ElkEdgeSection[] = [];
		if (count >= 2) {
			const bendPoints: ElkPoint[] = [];
			for (let i = 1; i < count - 1; i++) {
				bendPoints.push({ x: builder.sectionX(edge, i), y: builder.sectionY(edge, i) });
			}
			sections.push({
				id: idOf(elk) + '_s0',
				startPoint: { x: builder.sectionX(edge, 0), y: builder.sectionY(edge, 0) },
				endPoint: { x: builder.sectionX(edge, count - 1), y: builder.sectionY(edge, count - 1) },
				bendPoints,
				incomingShape: elk.sources[0],
				outgoingShape: elk.targets[0],
			});
		}

		elk.sections = sections;
		const first = builder.edgeFirstLabel(edge);
		const labels = list(elk.labels);
		for (let i = 0; i < builder.edgeLabelCount(edge); i++) {
			writeLabel(builder, first + i, labels[i]);
		}
	}
}

function writeLabel(builder: RrkGraphBuilder, label: number, elk: ElkLabel): void {
	elk.x = builder.labelX(label);
	elk.y = builder.labelY(label);
	elk.width = builder.labelWidth(label);
	elk.height = builder.labelHeight(label);
}

function idOf(element: { id?: unknown }): string {
	return element.id == null ? '' : String(element.id);
}

function list<T>(items: T[] | undefined | null): T[] {
	return items == null ? [] : items;
}

/** A size or a coordinate: 0 when it is left out, as elkjs reads it, and NaN, which is refused, when it is not a number. */
function number(value: unknown): number {
	return value == null ? 0 : typeof value === 'number' ? value : NaN;
}

function isSize(value: number): boolean {
	return Number.isFinite(value) && value >= 0;
}

/** The keys and values of `layoutOptions` in their order, each value as a string. A key whose value is null or undefined is left out. */
function options(given: ElkLayoutOptions | undefined | null): [string, string][] {
	const found: [string, string][] = [];
	if (given != null) {
		for (const key of Object.keys(given)) {
			const value = given[key];
			if (value != null) {
				found.push([key, typeof value === 'string' ? value : String(value)]);
			}
		}
	}
	return found;
}

/** The options RRK reads, which docs/api.md lists with their values. */
class Option {
	static readonly Algorithm = 0;
	static readonly Direction = 1;
	static readonly HierarchyHandling = 2;
	static readonly SpacingBaseValue = 3;
	static readonly SpacingNodeNode = 4;
	static readonly SpacingEdgeEdge = 5;
	static readonly SpacingEdgeNodeBetweenLayers = 6;
	static readonly Padding = 7;
	static readonly PortsSurrounding = 8;
	static readonly NodeSizeMinimum = 9;
	static readonly NodeSizeConstraints = 10;
	static readonly NodeLabelsPlacement = 11;
	static readonly LayerConstraint = 12;
	static readonly PortAlignmentDefault = 13;
	static readonly ConsiderModelOrderStrategy = 14;
	static readonly UnnecessaryBendpoints = 15;
	static readonly FixedAlignment = 16;
	static readonly ForceNodeModelOrder = 17;
	static readonly CycleBreakingStrategy = 18;
	static readonly LayeringStrategy = 19;
	static readonly NodePlacementStrategy = 20;
	static readonly MergeEdges = 21;
	static readonly MergeHierarchyEdges = 22;
	static readonly SelfLoopDistribution = 23;
	static readonly CoffmanGrahamLayerBound = 24;
	static readonly NodeFlexibility = 25;
	static readonly ImproveCuts = 26;
	static readonly ImproveWrappedEdges = 27;
	static readonly AspectRatio = 28;
	static readonly ExpandNodes = 29;
	static readonly ContentAlignment = 30;
	static readonly EdgeLabelsPlacement = 31;
	static readonly EdgeLabelsInline = 32;
}

const CycleBreakingKey = 'elk.layered.cycleBreaking.strategy';

const NodeLabelsPlacementKey = 'elk.nodeLabels.placement';

const NodeOptions: [string, number][] = [
	['org.eclipse.elk.algorithm', Option.Algorithm],
	['org.eclipse.elk.direction', Option.Direction],
	['org.eclipse.elk.hierarchyHandling', Option.HierarchyHandling],
	['org.eclipse.elk.layered.spacing.baseValue', Option.SpacingBaseValue],
	['org.eclipse.elk.spacing.nodeNode', Option.SpacingNodeNode],
	['org.eclipse.elk.spacing.edgeEdge', Option.SpacingEdgeEdge],
	['org.eclipse.elk.layered.spacing.edgeNodeBetweenLayers', Option.SpacingEdgeNodeBetweenLayers],
	['org.eclipse.elk.padding', Option.Padding],
	['org.eclipse.elk.spacing.portsSurrounding', Option.PortsSurrounding],
	['org.eclipse.elk.nodeSize.minimum', Option.NodeSizeMinimum],
	['org.eclipse.elk.nodeSize.constraints', Option.NodeSizeConstraints],
	['org.eclipse.elk.nodeLabels.placement', Option.NodeLabelsPlacement],
	['org.eclipse.elk.layered.layering.layerConstraint', Option.LayerConstraint],
	['org.eclipse.elk.portAlignment.default', Option.PortAlignmentDefault],
	['org.eclipse.elk.layered.considerModelOrder.strategy', Option.ConsiderModelOrderStrategy],
	['org.eclipse.elk.layered.unnecessaryBendpoints', Option.UnnecessaryBendpoints],
	['org.eclipse.elk.layered.nodePlacement.bk.fixedAlignment', Option.FixedAlignment],
	['org.eclipse.elk.layered.crossingMinimization.forceNodeModelOrder', Option.ForceNodeModelOrder],
	['org.eclipse.elk.layered.cycleBreaking.strategy', Option.CycleBreakingStrategy],
	['org.eclipse.elk.layered.layering.strategy', Option.LayeringStrategy],
	['org.eclipse.elk.layered.nodePlacement.strategy', Option.NodePlacementStrategy],
	['org.eclipse.elk.layered.mergeEdges', Option.MergeEdges],
	['org.eclipse.elk.layered.mergeHierarchyEdges', Option.MergeHierarchyEdges],
	['org.eclipse.elk.layered.edgeRouting.selfLoopDistribution', Option.SelfLoopDistribution],
	['org.eclipse.elk.layered.layering.coffmanGraham.layerBound', Option.CoffmanGrahamLayerBound],
	['org.eclipse.elk.layered.nodePlacement.networkSimplex.nodeFlexibility', Option.NodeFlexibility],
	['org.eclipse.elk.layered.wrapping.multiEdge.improveCuts', Option.ImproveCuts],
	['org.eclipse.elk.layered.wrapping.multiEdge.improveWrappedEdges', Option.ImproveWrappedEdges],
	['org.eclipse.elk.aspectRatio', Option.AspectRatio],
	['org.eclipse.elk.expandNodes', Option.ExpandNodes],
	['org.eclipse.elk.contentAlignment', Option.ContentAlignment],
];

const EdgeLabelOptions: [string, number][] = [
	['org.eclipse.elk.edgeLabels.placement', Option.EdgeLabelsPlacement],
	['org.eclipse.elk.edgeLabels.inline', Option.EdgeLabelsInline],
];

/** A finite number in JavaScript's notation, as .NET's NumberStyles.Float reads it. */
const NumberPattern = /^[+-]?(\d+\.?\d*|\.\d+)([eE][+-]?\d+)?$/;

function nodeOption(key: string, value: string, owner: string): number {
	return find(NodeOptions, key, value, owner);
}

function edgeLabelOption(key: string, value: string, owner: string): number {
	return find(EdgeLabelOptions, key, value, owner);
}

/** Matches a key to an option as ELK does, by its full id or by any part of the id after a dot. */
function find(table: [string, number][], key: string, value: string, owner: string): number {
	let found = -1;
	for (let i = 0; i < table.length; i++) {
		const id = table[i][0];
		if (id === key || (id.length > key.length && id.endsWith(key) && id[id.length - key.length - 1] === '.')) {
			if (found >= 0) {
				throw new RrkOptionException(key, value, `The option '${key}' of ${owner} names more than one option RRK reads. Give more of its id.`);
			}
			found = i;
		}
	}
	if (found < 0) {
		throw notRead(key, value, owner);
	}
	return table[found][1];
}

function notRead(key: string, value: string, owner: string): RrkOptionException {
	return new RrkOptionException(key, value, `RRK does not read the option '${key}' of ${owner}.`);
}

function unsupported(key: string, value: string, owner: string, accepted: string): RrkOptionException {
	return new RrkOptionException(key, value, `${capital(owner)} sets the option '${key}' to '${value}', which RRK does not support. RRK takes ${accepted}.`);
}

function oneOf(key: string, value: string, owner: string, ...accepted: string[]): string {
	if (accepted.indexOf(value) < 0) {
		throw unsupported(key, value, owner, join(accepted));
	}
	return value;
}

function booleanOption(key: string, value: string, owner: string): boolean {
	const lower = asciiLower(value);
	if (lower === 'true') {
		return true;
	}
	if (lower === 'false') {
		return false;
	}
	throw unsupported(key, value, owner, 'true or false');
}

function numberOption(key: string, value: string, owner: string): number {
	const number = tryNumber(value.trim());
	if (number === null) {
		throw unsupported(key, value, owner, 'a finite number');
	}
	return number;
}

function integerOption(key: string, value: string, owner: string): number {
	const text = value.trim();
	const number = /^[+-]?\d+$/.test(text) ? Number(text) : NaN;
	if (!(number >= -2147483648 && number <= 2147483647)) {
		throw unsupported(key, value, owner, 'an integer');
	}
	return number;
}

/** The words of a set such as `[H_CENTER V_TOP, INSIDE]`, in their order. */
function words(value: string): string[] {
	return value.split(/[ ,[\]]/).filter((word) => word.length > 0);
}

/** Whether the set holds exactly `expected`, in any order. */
function isSet(value: string, ...expected: string[]): boolean {
	const given = words(value);
	return given.length === expected.length && new Set(given).size === given.length && given.every((word) => expected.indexOf(word) >= 0);
}

/** ELK's padding or spacing of the form `[top=24,left=24,bottom=24,right=24]`, as top, left, bottom and right. */
function sides(key: string, value: string, owner: string): [number, number, number, number] {
	const found: [number, number, number, number] = [0, 0, 0, 0];
	let seen = 0;
	for (const part of trimEnd(trimStart(value.trim(), '['), ']').split(',')) {
		const pair = part.split('=');
		const name = pair.length === 2 ? pair[0].trim() : '';
		const side: number = name === 'top' ? 0 : name === 'left' ? 1 : name === 'bottom' ? 2 : name === 'right' ? 3 : -1;
		const number = side < 0 ? null : tryNumber(pair[1].trim());
		if (side < 0 || (seen & (1 << side)) !== 0 || number === null) {
			throw unsupported(key, value, owner, '[top=t,left=l,bottom=b,right=r] with each side once');
		}
		found[side] = number;
		seen |= 1 << side;
	}
	if (seen !== 15) {
		throw unsupported(key, value, owner, '[top=t,left=l,bottom=b,right=r] with each side once');
	}
	return found;
}

/** ELK's KVector of the form `(48.6875, 39)`, the parentheses optional. */
function vector(key: string, value: string, owner: string): [number, number] {
	const parts = trimEnd(trimStart(value.trim(), '('), ')').split(',');
	const x = parts.length === 2 ? tryNumber(parts[0].trim()) : null;
	const y = parts.length === 2 ? tryNumber(parts[1].trim()) : null;
	if (x === null || y === null) {
		throw unsupported(key, value, owner, 'a pair of finite numbers (x, y)');
	}
	return [x, y];
}

/** A value of `elk.contentAlignment` such as `H_CENTER V_TOP`: one vertical and one horizontal alignment. */
function contentAlignments(key: string, value: string, owner: string): [number, number] {
	const accepted = 'one of V_TOP, V_CENTER and V_BOTTOM with one of H_LEFT, H_CENTER and H_RIGHT';
	let vertical = -1;
	let horizontal = -1;
	for (const word of words(value)) {
		if ((word === 'V_TOP' || word === 'V_CENTER' || word === 'V_BOTTOM') && vertical < 0) {
			vertical = word === 'V_TOP' ? ContentAlignment.VTop : word === 'V_CENTER' ? ContentAlignment.VCenter : ContentAlignment.VBottom;
		} else if ((word === 'H_LEFT' || word === 'H_CENTER' || word === 'H_RIGHT') && horizontal < 0) {
			horizontal = word === 'H_LEFT' ? ContentAlignment.HLeft : word === 'H_CENTER' ? ContentAlignment.HCenter : ContentAlignment.HRight;
		} else {
			throw unsupported(key, value, owner, accepted);
		}
	}
	if (vertical < 0 || horizontal < 0) {
		throw unsupported(key, value, owner, accepted);
	}
	return [vertical, horizontal];
}

function tryNumber(text: string): number | null {
	if (!NumberPattern.test(text)) {
		return null;
	}
	const number = Number(text);
	return Number.isFinite(number) ? number : null;
}

function join(values: string[]): string {
	return values.length === 1 ? values[0] : values.slice(0, -1).join(', ') + ' or ' + values[values.length - 1];
}

function capital(text: string): string {
	return text.length === 0 ? text : text[0].toUpperCase() + text.substring(1);
}

function asciiLower(text: string): string {
	return text.replace(/[A-Z]/g, (letter) => String.fromCharCode(letter.charCodeAt(0) + 32));
}

function trimStart(text: string, unit: string): string {
	let start = 0;
	while (start < text.length && text[start] === unit) {
		start++;
	}
	return text.substring(start);
}

function trimEnd(text: string, unit: string): string {
	let end = text.length;
	while (end > 0 && text[end - 1] === unit) {
		end--;
	}
	return text.substring(0, end);
}
