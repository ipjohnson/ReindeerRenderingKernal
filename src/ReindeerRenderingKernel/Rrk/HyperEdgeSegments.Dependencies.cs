// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>ELK's <c>HyperEdgeSegmentDependency</c>: the dependencies between the segments, regular or critical.</summary>
internal sealed partial class HyperEdgeSegments
{
	/// <summary>The weight of a critical dependency, ELK's <c>CRITICAL_DEPENDENCY_WEIGHT</c>.</summary>
	public const int CriticalDependencyWeight = 1;

	private int _dependencyCount;
	private bool[] _dependencyCritical = new bool[FirstLength];
	private int[] _dependencySource = new int[FirstLength];
	private int[] _dependencyTarget = new int[FirstLength];
	private int[] _dependencyWeight = new int[FirstLength];

	/// <summary>The number of dependencies made since the last <see cref="Reset"/>, removed ones included.</summary>
	public int DependencyCount => _dependencyCount;

	/// <summary>
	/// A regular dependency of the given weight from <paramref name="source"/> to <paramref name="target"/>, added to
	/// their lists, as <c>createAndAddRegular</c>: ignored, it may cause crossings.
	/// </summary>
	public int CreateRegular(int source, int target, int weight) => CreateDependency(false, source, target, weight);

	/// <summary>
	/// A critical dependency from <paramref name="source"/> to <paramref name="target"/>, added to their lists, as
	/// <c>createAndAddCritical</c>: ignored, it makes edges overlap.
	/// </summary>
	public int CreateCritical(int source, int target) => CreateDependency(true, source, target, CriticalDependencyWeight);

	private int CreateDependency(bool critical, int source, int target, int weight)
	{
		var dependency = _dependencyCount;
		if (dependency == _dependencySource.Length)
		{
			_dependencyCritical = RrkScratch.GrowBools(_dependencyCritical, dependency + 1);
			_dependencySource = RrkScratch.GrowInts(_dependencySource, dependency + 1);
			_dependencyTarget = RrkScratch.GrowInts(_dependencyTarget, dependency + 1);
			_dependencyWeight = RrkScratch.GrowInts(_dependencyWeight, dependency + 1);
		}

		_dependencyCritical[dependency] = critical;
		_dependencyWeight[dependency] = weight;
		_dependencySource[dependency] = -1;
		_dependencyTarget[dependency] = -1;
		_dependencyCount = dependency + 1;
		SetDependencySource(dependency, source);
		SetDependencyTarget(dependency, target);
		return dependency;
	}

	public bool IsCritical(int dependency) => _dependencyCritical[dependency];

	public int DependencySource(int dependency) => _dependencySource[dependency];

	public int DependencyTarget(int dependency) => _dependencyTarget[dependency];

	public int DependencyWeight(int dependency) => _dependencyWeight[dependency];

	/// <summary>Takes the dependency out of both segments' lists, as <c>remove</c>.</summary>
	public void RemoveDependency(int dependency)
	{
		SetDependencySource(dependency, -1);
		SetDependencyTarget(dependency, -1);
	}

	/// <summary>Turns the dependency round, at the end of each segment's other list, as <c>reverse</c>.</summary>
	public void ReverseDependency(int dependency)
	{
		var oldSource = _dependencySource[dependency];
		var oldTarget = _dependencyTarget[dependency];
		SetDependencySource(dependency, oldTarget);
		SetDependencyTarget(dependency, oldSource);
	}

	/// <summary>Moves the dependency from its source's outgoing list to the end of the new source's, as <c>setSource</c>.</summary>
	public void SetDependencySource(int dependency, int source)
	{
		var old = _dependencySource[dependency];
		if (old >= 0)
			Lists.Remove(_outgoingDependencies[old], dependency);
		_dependencySource[dependency] = source;
		if (source >= 0)
			Lists.Add(_outgoingDependencies[source], dependency);
	}

	/// <summary>Moves the dependency from its target's incoming list to the end of the new target's, as <c>setTarget</c>.</summary>
	public void SetDependencyTarget(int dependency, int target)
	{
		var old = _dependencyTarget[dependency];
		if (old >= 0)
			Lists.Remove(_incomingDependencies[old], dependency);
		_dependencyTarget[dependency] = target;
		if (target >= 0)
			Lists.Add(_incomingDependencies[target], dependency);
	}
}
