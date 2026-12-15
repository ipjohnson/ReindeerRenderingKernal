// Writes graph files for elk-probe.mjs: graphs with cycles whose root, or whose containers, leave cycle breaking at GREEDY.
// Usage: node gen.mjs <seed> <count> > graphs.txt
const [seedArg, countArg] = process.argv.slice(2)
let state = Number(seedArg) >>> 0
const rand = () => {
	state = (state + 0x6d2b79f5) >>> 0
	let t = state
	t = Math.imul(t ^ (t >>> 15), t | 1)
	t ^= t + Math.imul(t ^ (t >>> 7), t | 61)
	return ((t ^ (t >>> 14)) >>> 0) / 4294967296
}
const int = n => Math.floor(rand() * n)
const pick = a => a[int(a.length)]
const widths = [60, 80, 95.5, 120, 152, 41.234375]
const heights = [30, 40, 45, 54, 62]

const subgraphOptions = [
	['spacing.baseValue', '24'],
	['elk.layered.spacing.edgeNodeBetweenLayers', '30'],
	['elk.spacing.edgeEdge', '20'],
	['spacing.nodeNode', '50'],
	['elk.padding', '[top=24,left=24,bottom=24,right=24]'],
	['nodeLabels.placement', '[H_CENTER V_TOP, INSIDE]'],
	['elk.layered.mergeEdges', 'false'],
	['elk.layered.nodePlacement.bk.fixedAlignment', 'BALANCED'],
	['elk.layered.nodePlacement.strategy', 'BRANDES_KOEPF'],
	['elk.layered.nodePlacement.networkSimplex.nodeFlexibility', 'PORT_POSITION'],
	['elk.spacing.portsSurrounding', '[top=12,left=12,bottom=12,right=12]'],
]

const out = []
const count = Number(countArg)
for (let g = 0; g < count; g++) {
	const kind = g % 3 // 0 flat, root GREEDY; 1 nested, root GREEDY; 2 nested, root DEPTH_FIRST and containers GREEDY
	const lines = [`layout\t${g + 1}`, 'node\troot']
	lines.push(`option\tnode\troot\t\telk.direction\t${pick(['DOWN', 'DOWN', 'RIGHT', 'UP', 'LEFT'])}`)
	if (kind !== 2) lines.push('option\tnode\troot\t\telk.layered.cycleBreaking.strategy\tGREEDY')

	const leaves = []
	const containers = []
	const nodeCount = 3 + int(kind === 0 ? 10 : 9)
	const containerCount = kind === 0 ? 0 : 1 + int(3)
	for (let c = 0; c < containerCount; c++) {
		const parent = c > 0 && rand() < 0.4 ? containers[int(c)].id : 'root'
		const separate = parent === 'root' && rand() < 0.3
		containers.push({ id: `g${c}`, parent, separate, children: [] })
	}
	for (let n = 0; n < nodeCount; n++) {
		const parent = containers.length && rand() < 0.7 ? pick(containers).id : 'root'
		leaves.push({ id: `n${n}`, parent })
	}
	// A container with no leaf below it gets one.
	for (const c of containers)
		if (!leaves.some(l => holds(c.id, l.id))) leaves.push({ id: `n${leaves.length}`, parent: c.id })

	function parentOf(id) {
		return leaves.find(l => l.id === id)?.parent ?? containers.find(c => c.id === id)?.parent ?? 'root'
	}
	function holds(ancestor, id) {
		for (let p = parentOf(id); ; p = parentOf(p)) {
			if (p === ancestor) return true
			if (p === 'root') return false
		}
	}
	const separateOf = id => containers.find(c => c.separate && holds(c.id, id))?.id ?? null

	function write(parent) {
		for (const c of containers.filter(c => c.parent === parent)) {
			lines.push(`node\t${c.id}\t${parent}`)
			const option = (k, v) => lines.push(`option\tnode\t${c.id}\t\t${k}\t${v}`)
			const title = 20 + int(60)
			option('nodeSize.constraints', '[MINIMUM_SIZE, NODE_LABELS]')
			option('nodeSize.minimum', `(${title + 8}, 0)`)
			for (const [k, v] of subgraphOptions) option(k, v)
			if (c.separate) {
				option('elk.algorithm', 'elk.layered')
				option('elk.direction', pick(['RIGHT', 'DOWN', 'LEFT']))
				option('elk.hierarchyHandling', 'SEPARATE_CHILDREN')
			} else {
				option('elk.hierarchyHandling', 'INCLUDE_CHILDREN')
			}
			lines.push(`label\tnode\t${c.id}\t0\t${c.id}\t${title}\t19`)
			write(c.id)
		}
		for (const l of leaves.filter(l => l.parent === parent))
			lines.push(`node\t${l.id}\t${parent}\t${pick(widths)}\t${pick(heights)}`)
	}
	write('root')

	const edgeCount = Math.max(2, Math.round(leaves.length * (1 + rand())))
	let e = 0
	for (let tries = 0; e < edgeCount && tries < 200; tries++) {
		const a = pick(leaves).id
		const b = rand() < 0.05 ? a : pick(leaves).id
		if (separateOf(a) !== separateOf(b)) continue
		lines.push(`edge\te${e}\troot\t${a}\t${b}`)
		if (rand() < 0.2) lines.push(`label\tedge\te${e}\t0\tl${e}\t${20 + int(40)}\t19`)
		e++
	}
	out.push(...lines)
}
console.log(out.join('\n'))
