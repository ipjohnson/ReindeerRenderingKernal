// SPDX-License-Identifier: MIT
namespace ReindeerRenderingKernel;

/// <summary>
/// The seeds and draws of the <see cref="JavaRandom"/>s that record in it, in the order they were made, each with the
/// source its generator was given in <see cref="JavaRandom.RecordIn"/>.
/// </summary>
internal sealed class JavaRandomLog
{
	private int[] _sources = new int[16];
	private int[] _draws = new int[16];
	private int _count;

	public int Count => _count;

	public int Source(int index) => _sources[index];

	public JavaRandomDraw Draw(int index) => (JavaRandomDraw)_draws[index];

	public void Clear() => _count = 0;

	public void Add(int source, JavaRandomDraw draw)
	{
		if (_count == _sources.Length)
		{
			var sources = new int[_count * 2];
			var draws = new int[_count * 2];
			Array.Copy(_sources, sources, _count);
			Array.Copy(_draws, draws, _count);
			_sources = sources;
			_draws = draws;
		}

		_sources[_count] = source;
		_draws[_count] = (int)draw;
		_count++;
	}
}
