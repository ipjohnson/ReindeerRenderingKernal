// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
// RRK's entry for elkjs's graph in Dart, written by hand: what RrkLayout, ElkGraphReader and ElkOptions are in C#.
// docs/api.md gives what it reads and what it refuses.
import '../../rrk.dart';

/// A graph RRK refuses to lay out, with what it refuses in the message.
class RrkException implements Exception {
  RrkException(this.message);

  final String message;

  @override
  String toString() => 'RrkException: $message';
}

/// An option key or value RRK does not support, or an option it needs and the graph leaves out.
class RrkOptionException extends RrkException {
  RrkOptionException(this.key, this.value, String message) : super(message);

  /// The key as the graph gives it, or as docs/api.md names it when the graph leaves it out.
  final String key;

  /// The value the graph gives the key, or null when it leaves the key out.
  final String? value;

  @override
  String toString() => 'RrkOptionException: $message';
}

/// The buffers a caller that lays out many graphs passes to each layout: the engine's arrays, and the collections that
/// index the graph. One instance serves one layout at a time.
final class RrkBuffers {
  final RrkGraphBuilder builder = RrkGraphBuilder();
  final List<Map<String, dynamic>> _nodes = [];
  final List<Map<String, dynamic>> _edges = [];
  final Map<String, int> _index = {};
  final Set<String> _edgeIds = {};
  final List<Map<String, dynamic>> _pendingNodes = [];
  final List<int> _pendingParents = [];

  /// Lets go of the last graph's objects, and keeps the engine's arrays.
  void release() {
    builder.clear();
    _nodes.clear();
    _edges.clear();
    _index.clear();
    _edgeIds.clear();
    _pendingNodes.clear();
    _pendingParents.clear();
  }
}

RrkBuffers? _shared;

/// Lays out [graph] and writes the result into it, as elkjs does: every node's position relative to its parent and its
/// size, each node label's position relative to its node, and each edge's `container`, its section and its labels'
/// positions relative to that container. Without [buffers] it uses buffers of the isolate's own.
///
/// Returns [graph]. Throws [RrkOptionException] for an option key or value RRK does not support, with the key named,
/// and [RrkException] for a graph RRK refuses, as the message says.
Map<String, dynamic> layout(Map<String, dynamic> graph, [RrkBuffers? buffers]) {
  final used = buffers ?? (_shared ??= RrkBuffers());
  try {
    _fill(used, graph);
    try {
      used.builder.layout(null);
    } on StateError catch (e) {
      const prefix = 'InvalidOperationException: ';
      if (e.message.startsWith(prefix)) {
        throw RrkException('RRK does not lay out this graph: ${e.message.substring(prefix.length)}');
      }
      rethrow;
    }
    _write(used);
  } finally {
    if (buffers == null) {
      used.release();
    }
  }
  return graph;
}

/// [layout] after the caller's code has run, as a Future, as elkjs's `layout` gives its result.
Future<Map<String, dynamic>> layoutAsync(Map<String, dynamic> graph, [RrkBuffers? buffers]) =>
    Future(() => layout(graph, buffers));

void _fill(RrkBuffers buffers, Map<String, dynamic> root) {
  buffers.release();
  final builder = buffers.builder;
  final nodes = buffers._nodes;
  buffers._pendingNodes.add(root);
  buffers._pendingParents.add(-1);
  while (buffers._pendingNodes.isNotEmpty) {
    final node = buffers._pendingNodes.removeLast();
    final id = _addNode(builder, node, buffers._pendingParents.removeLast(), buffers);
    final children = _list(node['children']);
    for (var i = children.length - 1; i >= 0; i--) {
      buffers._pendingNodes.add(_object(children[i], 'A node of the graph is not an object.'));
      buffers._pendingParents.add(id);
    }
  }

  for (var node = 1; node < nodes.length; node++) {
    if (_list(nodes[node]['edges']).isNotEmpty) {
      throw RrkException("The node '${_idOf(nodes[node])}' holds edges. RRK reads the edges of the root alone.");
    }
  }

  for (final edge in _list(root['edges'])) {
    _addEdge(builder, _object(edge, 'An edge of the graph is not an object.'), buffers);
  }
}

int _addNode(RrkGraphBuilder builder, Map<String, dynamic> node, int parent, RrkBuffers buffers) {
  final nodeId = _idOf(node);
  final nodes = buffers._nodes;
  final other = buffers._index[nodeId];
  if (other != null) {
    throw RrkException(identical(nodes[other], node)
        ? "The node '$nodeId' appears twice in the tree."
        : "Two nodes have the id '$nodeId'.");
  }

  final owner = "the node '$nodeId'";
  final width = _number(node['width']);
  final height = _number(node['height']);
  if (!_isSize(width) || !_isSize(height)) {
    throw RrkException("The node '$nodeId' has the size ${_text(width)} x ${_text(height)}.");
  }
  final id = builder.addNode(parent, width, height);
  nodes.add(node);
  buffers._index[nodeId] = id;

  var box = false;
  var depthFirst = false;
  var labelsPlacement = false;
  var minimumConstraint = false;
  var minimum = (0.0, 0.0);
  String? boxKey;
  var boxValue = '';
  for (final (key, value) in _options(node['layoutOptions'])) {
    switch (_nodeOption(key, value, owner)) {
      case _Option.algorithm:
        box = _oneOf(key, value, owner, ['layered', 'elk.layered', 'org.eclipse.elk.layered', 'box', 'elk.box', 'org.eclipse.elk.box'])
            .endsWith('box');
      case _Option.direction:
        builder.setDirection(
            id,
            switch (_oneOf(key, value, owner, ['UNDEFINED', 'RIGHT', 'LEFT', 'DOWN', 'UP'])) {
              'RIGHT' => Direction.Right,
              'LEFT' => Direction.Left,
              'DOWN' => Direction.Down,
              'UP' => Direction.Up,
              _ => Direction.Undefined,
            });
      case _Option.hierarchyHandling:
        builder.setHierarchy(
            id,
            switch (_oneOf(key, value, owner, ['INHERIT', 'INCLUDE_CHILDREN', 'SEPARATE_CHILDREN'])) {
              'INCLUDE_CHILDREN' => HierarchyHandling.IncludeChildren,
              'SEPARATE_CHILDREN' => HierarchyHandling.SeparateChildren,
              _ => HierarchyHandling.Inherit,
            });
      case _Option.spacingBaseValue:
        builder.setSpacingBase(id, _numberOption(key, value, owner));
      case _Option.spacingNodeNode:
        builder.setNodeNodeSpacing(id, _numberOption(key, value, owner));
      case _Option.spacingEdgeEdge:
        builder.setEdgeEdgeSpacing(id, _numberOption(key, value, owner));
      case _Option.spacingEdgeNodeBetweenLayers:
        builder.setEdgeNodeBetweenLayersSpacing(id, _numberOption(key, value, owner));
      case _Option.padding:
        final padding = _sides(key, value, owner);
        builder.setPadding(id, padding[0], padding[1], padding[2], padding[3]);
      case _Option.portsSurrounding:
        final ports = _sides(key, value, owner);
        if (ports[1] != ports[0] || ports[2] != ports[0] || ports[3] != ports[0]) {
          throw _unsupported(key, value, owner, 'the same value on every side');
        }
        builder.setPortsSurrounding(id, ports[0]);
      case _Option.nodeSizeMinimum:
        minimum = _vector(key, value, owner);
      case _Option.nodeSizeConstraints:
        if (_isSet(value, ['MINIMUM_SIZE', 'NODE_LABELS'])) {
          minimumConstraint = true;
        } else if (!_isSet(value, [])) {
          throw _unsupported(key, value, owner, '[MINIMUM_SIZE, NODE_LABELS] or []');
        }
      case _Option.nodeLabelsPlacement:
        if (!_isSet(value, ['H_CENTER', 'V_TOP', 'INSIDE'])) {
          throw _unsupported(key, value, owner, '[H_CENTER V_TOP, INSIDE]');
        }
        labelsPlacement = true;
      case _Option.layerConstraint:
        builder.setFirstLayer(id, _oneOf(key, value, owner, ['NONE', 'FIRST']) == 'FIRST');
      case _Option.portAlignmentDefault:
        builder.setCenterPorts(id, _oneOf(key, value, owner, ['DISTRIBUTED', 'CENTER']) == 'CENTER');
      case _Option.considerModelOrderStrategy:
        builder.setConsiderModelOrder(id, _oneOf(key, value, owner, ['NONE', 'NODES_AND_EDGES']) == 'NODES_AND_EDGES');
      case _Option.unnecessaryBendpoints:
        builder.setUnnecessaryBendpoints(id, _booleanOption(key, value, owner));
      case _Option.fixedAlignment:
        builder.setFixedAlignment(
            id,
            switch (_oneOf(key, value, owner, ['NONE', 'LEFTUP', 'RIGHTUP', 'LEFTDOWN', 'RIGHTDOWN', 'BALANCED'])) {
              'LEFTUP' => FixedAlignment.LeftUp,
              'RIGHTUP' => FixedAlignment.RightUp,
              'LEFTDOWN' => FixedAlignment.LeftDown,
              'RIGHTDOWN' => FixedAlignment.RightDown,
              'BALANCED' => FixedAlignment.Balanced,
              _ => FixedAlignment.None,
            });
      case _Option.forceNodeModelOrder:
      case _Option.mergeEdges:
        if (_booleanOption(key, value, owner)) {
          throw _unsupported(key, value, owner, 'false');
        }
      case _Option.mergeHierarchyEdges:
        if (!_booleanOption(key, value, owner)) {
          throw _unsupported(key, value, owner, 'true');
        }
      case _Option.cycleBreakingStrategy:
        depthFirst = _oneOf(key, value, owner, ['DEPTH_FIRST']) == 'DEPTH_FIRST';
      case _Option.layeringStrategy:
        _oneOf(key, value, owner, ['NETWORK_SIMPLEX']);
      case _Option.nodePlacementStrategy:
        _oneOf(key, value, owner, ['BRANDES_KOEPF']);
      case _Option.selfLoopDistribution:
        // The root has no self loop, so its value changes nothing. Every other node keeps ELK's default.
        if (parent < 0) {
          _oneOf(key, value, owner, ['NORTH', 'NORTH_SOUTH', 'EQUALLY']);
        } else {
          _oneOf(key, value, owner, ['NORTH']);
        }
      case _Option.coffmanGrahamLayerBound:
        _integerOption(key, value, owner);
      case _Option.nodeFlexibility:
        _oneOf(key, value, owner, ['NONE', 'PORT_POSITION', 'NODE_SIZE_WHERE_SPACE_PERMITS', 'NODE_SIZE']);
      case _Option.improveCuts:
      case _Option.improveWrappedEdges:
        _booleanOption(key, value, owner);
      case _Option.aspectRatio:
        if (boxKey == null) {
          boxKey = key;
          boxValue = value;
        }
        builder.setAspectRatio(id, _numberOption(key, value, owner));
      case _Option.expandNodes:
        if (boxKey == null) {
          boxKey = key;
          boxValue = value;
        }
        builder.setExpandNodes(id, _booleanOption(key, value, owner));
      case _Option.contentAlignment:
        if (boxKey == null) {
          boxKey = key;
          boxValue = value;
        }
        final (vertical, horizontal) = _contentAlignments(key, value, owner);
        builder.setContentAlignment(id, vertical, horizontal);
      default:
        throw _notRead(key, value, owner);
    }
  }

  if (box) {
    builder.setBox(id);
  } else if (boxKey != null) {
    throw RrkOptionException(boxKey, boxValue, "The node '$nodeId' sets the option '$boxKey', which RRK reads on a node of elk.box alone.");
  }
  if (_list(node['children']).isNotEmpty && !box && !depthFirst) {
    throw RrkOptionException(
        _cycleBreakingKey,
        null,
        "The node '$nodeId' has children that ELK Layered lays out, and leaves the option '$_cycleBreakingKey' at ELK's default GREEDY, which RRK does not have. Set it to DEPTH_FIRST.");
  }

  if (minimumConstraint) {
    builder.setMinimumSize(id, minimum.$1, minimum.$2);
  }

  final labels = _list(node['labels']);
  if (labels.length > 1) {
    throw RrkException("The node '$nodeId' has ${labels.length} labels. RRK lays out one label of a node.");
  }
  if (labels.length == 1) {
    final label = _object(labels[0], "A label of the node '$nodeId' is not an object.");
    if (!labelsPlacement) {
      throw RrkOptionException(
          _nodeLabelsPlacementKey,
          null,
          "The node '$nodeId' has a label and does not set the option '$_nodeLabelsPlacementKey' to [H_CENTER V_TOP, INSIDE], the one placement RRK lays out.");
    }

    for (final (key, value) in _options(label['layoutOptions'])) {
      throw _notRead(key, value, "the label of the node '$nodeId'");
    }
    final labelWidth = _number(label['width']);
    final labelHeight = _number(label['height']);
    if (!_isSize(labelWidth) || !_isSize(labelHeight)) {
      throw RrkException("The label of the node '$nodeId' has the size ${_text(labelWidth)} x ${_text(labelHeight)}.");
    }
    builder.setNodeLabel(id, labelWidth, labelHeight);
  }

  return id;
}

void _addEdge(RrkGraphBuilder builder, Map<String, dynamic> edge, RrkBuffers buffers) {
  final edgeId = _idOf(edge);
  if (!buffers._edgeIds.add(edgeId)) {
    throw RrkException("Two edges have the id '$edgeId'.");
  }
  final sources = _list(edge['sources']);
  final targets = _list(edge['targets']);
  if (sources.length != 1 || targets.length != 1) {
    throw RrkException(
        "The edge '$edgeId' has ${sources.length} sources and ${targets.length} targets. RRK lays out an edge of one source and one target.");
  }
  final source = _end(edgeId, sources[0], buffers);
  final target = _end(edgeId, targets[0], buffers);
  for (final (key, value) in _options(edge['layoutOptions'])) {
    throw _notRead(key, value, "the edge '$edgeId'");
  }
  builder.addEdge(source, target);
  buffers._edges.add(edge);

  final owner = "a label of the edge '$edgeId'";
  for (final item in _list(edge['labels'])) {
    final label = _object(item, "A label of the edge '$edgeId' is not an object.");
    var placement = EdgeLabelPlacement.Center;
    var inline = false;
    for (final (key, value) in _options(label['layoutOptions'])) {
      if (_edgeLabelOption(key, value, owner) == _Option.edgeLabelsPlacement) {
        placement = switch (_oneOf(key, value, owner, ['CENTER', 'HEAD', 'TAIL'])) {
          'HEAD' => EdgeLabelPlacement.Head,
          'TAIL' => EdgeLabelPlacement.Tail,
          _ => EdgeLabelPlacement.Center,
        };
      } else {
        inline = _booleanOption(key, value, owner);
      }
    }

    final width = _number(label['width']);
    final height = _number(label['height']);
    if (!_isSize(width) || !_isSize(height)) {
      throw RrkException("A label of the edge '$edgeId' has the size ${_text(width)} x ${_text(height)}.");
    }
    final text = label['text'];
    builder.addEdgeLabel(width, height, placement, inline, text != null && '$text'.isNotEmpty);
  }
}

int _end(String edgeId, Object? id, RrkBuffers buffers) {
  final node = buffers._index['$id'];
  if (node == null) {
    throw RrkException("The edge '$edgeId' ends on '$id', which is not a node of the graph.");
  }
  if (node == 0) {
    throw RrkException("The edge '$edgeId' ends on the root '$id'. RRK lays out edges between the root's descendants.");
  }
  return node;
}

/// Writes the laid-out graph of the builder into the nodes and edges it was filled from.
void _write(RrkBuffers buffers) {
  final builder = buffers.builder;
  final nodes = buffers._nodes;
  final edges = buffers._edges;
  for (var node = 0; node < nodes.length; node++) {
    final elk = nodes[node];
    elk['x'] = builder.x(node);
    elk['y'] = builder.y(node);
    elk['width'] = builder.width(node);
    elk['height'] = builder.height(node);
    final label = builder.nodeLabel(node);
    if (label >= 0) {
      _writeLabel(builder, label, _list(elk['labels'])[0] as Map<String, dynamic>);
    }
  }

  for (var edge = 0; edge < edges.length; edge++) {
    final elk = edges[edge];
    final container = builder.container(edge);
    if (container < 0) {
      elk.remove('container');
    } else {
      elk['container'] = nodes[container]['id'];
    }
    final count = builder.sectionPointCount(edge);
    final sections = <Map<String, dynamic>>[];
    if (count >= 2) {
      sections.add(<String, dynamic>{
        'id': '${_idOf(elk)}_s0',
        'startPoint': _point(builder.sectionX(edge, 0), builder.sectionY(edge, 0)),
        'endPoint': _point(builder.sectionX(edge, count - 1), builder.sectionY(edge, count - 1)),
        'bendPoints': [for (var i = 1; i < count - 1; i++) _point(builder.sectionX(edge, i), builder.sectionY(edge, i))],
        'incomingShape': _list(elk['sources'])[0],
        'outgoingShape': _list(elk['targets'])[0],
      });
    }

    elk['sections'] = sections;
    final first = builder.edgeFirstLabel(edge);
    final labels = _list(elk['labels']);
    for (var i = 0; i < builder.edgeLabelCount(edge); i++) {
      _writeLabel(builder, first + i, labels[i] as Map<String, dynamic>);
    }
  }
}

Map<String, dynamic> _point(double x, double y) => <String, dynamic>{'x': x, 'y': y};

void _writeLabel(RrkGraphBuilder builder, int label, Map<String, dynamic> elk) {
  elk['x'] = builder.labelX(label);
  elk['y'] = builder.labelY(label);
  elk['width'] = builder.labelWidth(label);
  elk['height'] = builder.labelHeight(label);
}

String _idOf(Map<String, dynamic> element) {
  final id = element['id'];
  return id == null ? '' : '$id';
}

List<dynamic> _list(Object? items) => items == null ? const [] : items as List<dynamic>;

Map<String, dynamic> _object(Object? item, String message) =>
    item is Map<String, dynamic> ? item : throw RrkException(message);

/// A size or a coordinate: 0 when it is left out, as elkjs reads it, and NaN, which is refused, when it is not a number.
double _number(Object? value) => value == null ? 0.0 : value is num ? value.toDouble() : double.nan;

bool _isSize(double value) => value.isFinite && value >= 0;

/// A number as JavaScript and .NET write it, without the `.0` Dart gives a whole double.
String _text(double value) =>
    value == value.truncateToDouble() && value.abs() < 1e21 ? value.toInt().toString() : value.toString();

/// The keys and values of `layoutOptions` in their order, each value as a string. A key whose value is null is left out.
List<(String, String)> _options(Object? given) {
  final found = <(String, String)>[];
  if (given != null) {
    (given as Map<String, dynamic>).forEach((key, value) {
      if (value != null) {
        found.add((key, value is String ? value : '$value'));
      }
    });
  }
  return found;
}

/// The options RRK reads, which docs/api.md lists with their values.
abstract final class _Option {
  static const int algorithm = 0;
  static const int direction = 1;
  static const int hierarchyHandling = 2;
  static const int spacingBaseValue = 3;
  static const int spacingNodeNode = 4;
  static const int spacingEdgeEdge = 5;
  static const int spacingEdgeNodeBetweenLayers = 6;
  static const int padding = 7;
  static const int portsSurrounding = 8;
  static const int nodeSizeMinimum = 9;
  static const int nodeSizeConstraints = 10;
  static const int nodeLabelsPlacement = 11;
  static const int layerConstraint = 12;
  static const int portAlignmentDefault = 13;
  static const int considerModelOrderStrategy = 14;
  static const int unnecessaryBendpoints = 15;
  static const int fixedAlignment = 16;
  static const int forceNodeModelOrder = 17;
  static const int cycleBreakingStrategy = 18;
  static const int layeringStrategy = 19;
  static const int nodePlacementStrategy = 20;
  static const int mergeEdges = 21;
  static const int mergeHierarchyEdges = 22;
  static const int selfLoopDistribution = 23;
  static const int coffmanGrahamLayerBound = 24;
  static const int nodeFlexibility = 25;
  static const int improveCuts = 26;
  static const int improveWrappedEdges = 27;
  static const int aspectRatio = 28;
  static const int expandNodes = 29;
  static const int contentAlignment = 30;
  static const int edgeLabelsPlacement = 31;
  static const int edgeLabelsInline = 32;
}

const String _cycleBreakingKey = 'elk.layered.cycleBreaking.strategy';

const String _nodeLabelsPlacementKey = 'elk.nodeLabels.placement';

const List<(String, int)> _nodeOptions = [
  ('org.eclipse.elk.algorithm', _Option.algorithm),
  ('org.eclipse.elk.direction', _Option.direction),
  ('org.eclipse.elk.hierarchyHandling', _Option.hierarchyHandling),
  ('org.eclipse.elk.layered.spacing.baseValue', _Option.spacingBaseValue),
  ('org.eclipse.elk.spacing.nodeNode', _Option.spacingNodeNode),
  ('org.eclipse.elk.spacing.edgeEdge', _Option.spacingEdgeEdge),
  ('org.eclipse.elk.layered.spacing.edgeNodeBetweenLayers', _Option.spacingEdgeNodeBetweenLayers),
  ('org.eclipse.elk.padding', _Option.padding),
  ('org.eclipse.elk.spacing.portsSurrounding', _Option.portsSurrounding),
  ('org.eclipse.elk.nodeSize.minimum', _Option.nodeSizeMinimum),
  ('org.eclipse.elk.nodeSize.constraints', _Option.nodeSizeConstraints),
  ('org.eclipse.elk.nodeLabels.placement', _Option.nodeLabelsPlacement),
  ('org.eclipse.elk.layered.layering.layerConstraint', _Option.layerConstraint),
  ('org.eclipse.elk.portAlignment.default', _Option.portAlignmentDefault),
  ('org.eclipse.elk.layered.considerModelOrder.strategy', _Option.considerModelOrderStrategy),
  ('org.eclipse.elk.layered.unnecessaryBendpoints', _Option.unnecessaryBendpoints),
  ('org.eclipse.elk.layered.nodePlacement.bk.fixedAlignment', _Option.fixedAlignment),
  ('org.eclipse.elk.layered.crossingMinimization.forceNodeModelOrder', _Option.forceNodeModelOrder),
  ('org.eclipse.elk.layered.cycleBreaking.strategy', _Option.cycleBreakingStrategy),
  ('org.eclipse.elk.layered.layering.strategy', _Option.layeringStrategy),
  ('org.eclipse.elk.layered.nodePlacement.strategy', _Option.nodePlacementStrategy),
  ('org.eclipse.elk.layered.mergeEdges', _Option.mergeEdges),
  ('org.eclipse.elk.layered.mergeHierarchyEdges', _Option.mergeHierarchyEdges),
  ('org.eclipse.elk.layered.edgeRouting.selfLoopDistribution', _Option.selfLoopDistribution),
  ('org.eclipse.elk.layered.layering.coffmanGraham.layerBound', _Option.coffmanGrahamLayerBound),
  ('org.eclipse.elk.layered.nodePlacement.networkSimplex.nodeFlexibility', _Option.nodeFlexibility),
  ('org.eclipse.elk.layered.wrapping.multiEdge.improveCuts', _Option.improveCuts),
  ('org.eclipse.elk.layered.wrapping.multiEdge.improveWrappedEdges', _Option.improveWrappedEdges),
  ('org.eclipse.elk.aspectRatio', _Option.aspectRatio),
  ('org.eclipse.elk.expandNodes', _Option.expandNodes),
  ('org.eclipse.elk.contentAlignment', _Option.contentAlignment),
];

const List<(String, int)> _edgeLabelOptions = [
  ('org.eclipse.elk.edgeLabels.placement', _Option.edgeLabelsPlacement),
  ('org.eclipse.elk.edgeLabels.inline', _Option.edgeLabelsInline),
];

/// A finite number in JavaScript's notation, as .NET's NumberStyles.Float reads it.
final RegExp _numberPattern = RegExp(r'^[+-]?(\d+\.?\d*|\.\d+)([eE][+-]?\d+)?$');

final RegExp _integerPattern = RegExp(r'^[+-]?\d+$');

final RegExp _setSeparators = RegExp(r'[ ,\[\]]');

int _nodeOption(String key, String value, String owner) => _find(_nodeOptions, key, value, owner);

int _edgeLabelOption(String key, String value, String owner) => _find(_edgeLabelOptions, key, value, owner);

/// Matches a key to an option as ELK does, by its full id or by any part of the id after a dot.
int _find(List<(String, int)> table, String key, String value, String owner) {
  var found = -1;
  for (var i = 0; i < table.length; i++) {
    final id = table[i].$1;
    if (id == key || (id.length > key.length && id.endsWith(key) && id[id.length - key.length - 1] == '.')) {
      if (found >= 0) {
        throw RrkOptionException(key, value, "The option '$key' of $owner names more than one option RRK reads. Give more of its id.");
      }
      found = i;
    }
  }
  if (found < 0) {
    throw _notRead(key, value, owner);
  }
  return table[found].$2;
}

RrkOptionException _notRead(String key, String value, String owner) =>
    RrkOptionException(key, value, "RRK does not read the option '$key' of $owner.");

RrkOptionException _unsupported(String key, String value, String owner, String accepted) => RrkOptionException(
    key, value, "${_capital(owner)} sets the option '$key' to '$value', which RRK does not support. RRK takes $accepted.");

String _oneOf(String key, String value, String owner, List<String> accepted) =>
    accepted.contains(value) ? value : throw _unsupported(key, value, owner, _join(accepted));

bool _booleanOption(String key, String value, String owner) {
  final lower = _asciiLower(value);
  if (lower == 'true') {
    return true;
  }
  if (lower == 'false') {
    return false;
  }
  throw _unsupported(key, value, owner, 'true or false');
}

double _numberOption(String key, String value, String owner) =>
    _tryNumber(value.trim()) ?? (throw _unsupported(key, value, owner, 'a finite number'));

int _integerOption(String key, String value, String owner) {
  final text = value.trim();
  final number = _integerPattern.hasMatch(text) ? int.tryParse(text) : null;
  if (number == null || number < -2147483648 || number > 2147483647) {
    throw _unsupported(key, value, owner, 'an integer');
  }
  return number;
}

/// The words of a set such as `[H_CENTER V_TOP, INSIDE]`, in their order.
List<String> _words(String value) => value.split(_setSeparators).where((word) => word.isNotEmpty).toList();

/// Whether the set holds exactly [expected], in any order.
bool _isSet(String value, List<String> expected) {
  final given = _words(value);
  return given.length == expected.length && given.toSet().length == given.length && given.every(expected.contains);
}

/// ELK's padding or spacing of the form `[top=24,left=24,bottom=24,right=24]`, as top, left, bottom and right.
List<double> _sides(String key, String value, String owner) {
  const accepted = '[top=t,left=l,bottom=b,right=r] with each side once';
  final found = <double>[0, 0, 0, 0];
  var seen = 0;
  for (final part in _trimEnd(_trimStart(value.trim(), '['), ']').split(',')) {
    final pair = part.split('=');
    final side = pair.length != 2
        ? -1
        : switch (pair[0].trim()) {
            'top' => 0,
            'left' => 1,
            'bottom' => 2,
            'right' => 3,
            _ => -1,
          };
    final number = side < 0 ? null : _tryNumber(pair[1].trim());
    if (side < 0 || (seen & (1 << side)) != 0 || number == null) {
      throw _unsupported(key, value, owner, accepted);
    }
    found[side] = number;
    seen |= 1 << side;
  }
  if (seen != 15) {
    throw _unsupported(key, value, owner, accepted);
  }
  return found;
}

/// ELK's KVector of the form `(48.6875, 39)`, the parentheses optional.
(double, double) _vector(String key, String value, String owner) {
  final parts = _trimEnd(_trimStart(value.trim(), '('), ')').split(',');
  final x = parts.length == 2 ? _tryNumber(parts[0].trim()) : null;
  final y = parts.length == 2 ? _tryNumber(parts[1].trim()) : null;
  if (x == null || y == null) {
    throw _unsupported(key, value, owner, 'a pair of finite numbers (x, y)');
  }
  return (x, y);
}

/// A value of `elk.contentAlignment` such as `H_CENTER V_TOP`: one vertical and one horizontal alignment.
(int, int) _contentAlignments(String key, String value, String owner) {
  const accepted = 'one of V_TOP, V_CENTER and V_BOTTOM with one of H_LEFT, H_CENTER and H_RIGHT';
  var vertical = -1;
  var horizontal = -1;
  for (final word in _words(value)) {
    if ((word == 'V_TOP' || word == 'V_CENTER' || word == 'V_BOTTOM') && vertical < 0) {
      vertical = word == 'V_TOP'
          ? ContentAlignment.VTop
          : word == 'V_CENTER'
              ? ContentAlignment.VCenter
              : ContentAlignment.VBottom;
    } else if ((word == 'H_LEFT' || word == 'H_CENTER' || word == 'H_RIGHT') && horizontal < 0) {
      horizontal = word == 'H_LEFT'
          ? ContentAlignment.HLeft
          : word == 'H_CENTER'
              ? ContentAlignment.HCenter
              : ContentAlignment.HRight;
    } else {
      throw _unsupported(key, value, owner, accepted);
    }
  }
  if (vertical < 0 || horizontal < 0) {
    throw _unsupported(key, value, owner, accepted);
  }
  return (vertical, horizontal);
}

double? _tryNumber(String text) {
  if (!_numberPattern.hasMatch(text)) {
    return null;
  }
  final number = double.parse(text);
  return number.isFinite ? number : null;
}

String _join(List<String> values) => values.length == 1
    ? values[0]
    : '${values.sublist(0, values.length - 1).join(', ')} or ${values[values.length - 1]}';

String _capital(String text) => text.isEmpty ? text : text[0].toUpperCase() + text.substring(1);

String _asciiLower(String text) =>
    text.replaceAllMapped(RegExp('[A-Z]'), (match) => String.fromCharCode(match[0]!.codeUnitAt(0) + 32));

String _trimStart(String text, String unit) {
  var start = 0;
  while (start < text.length && text[start] == unit) {
    start++;
  }
  return text.substring(start);
}

String _trimEnd(String text, String unit) {
  var end = text.length;
  while (end > 0 && text[end - 1] == unit) {
    end--;
  }
  return text.substring(0, end);
}
