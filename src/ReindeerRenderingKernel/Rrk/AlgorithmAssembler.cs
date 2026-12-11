// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>AlgorithmAssembler</c> with its <c>LayoutProcessorConfiguration</c>, for the five phases of
/// <see cref="LayeredPhases"/>: a set of intermediate processors before each phase and one after the last, and the
/// phase each slot comes before. <see cref="Build"/> lists each slot's processors in the order of
/// <see cref="LayoutProcessor"/>, as <c>EnumBasedFactoryComparator</c> sorts them, then the slot's phase.
/// </summary>
internal sealed class AlgorithmAssembler
{
	private const int Phases = 5;
	private const int Slots = Phases + 1;
	private const int Processors = (int)LayoutProcessor.CompoundGraphPostprocessor + 1;

	private readonly bool[] _slots = new bool[Slots * Processors];
	private readonly int[] _phases = new int[Phases];

	public AlgorithmAssembler()
	{
		Reset();
	}

	/// <summary>Forgets the phases and every processor added.</summary>
	public void Reset()
	{
		Array.Clear(_slots);
		Array.Fill(_phases, -1);
	}

	public void SetPhase(LayeredPhases phase, LayoutProcessor implementation) => _phases[(int)phase] = (int)implementation;

	/// <summary>Adds the processor to the slot before the phase. A slot is a set, so a second add changes nothing.</summary>
	public void AddBefore(LayeredPhases phase, LayoutProcessor processor) => _slots[(int)phase * Processors + (int)processor] = true;

	public void AddAfter(LayeredPhases phase, LayoutProcessor processor) => _slots[((int)phase + 1) * Processors + (int)processor] = true;

	/// <summary>Fills <paramref name="list"/> of <paramref name="model"/> with the processors in the order they run.</summary>
	public void Build(RrkModel model, int list)
	{
		for (var phase = 0; phase < Phases; phase++)
		{
			if (_phases[phase] < 0)
				throw new InvalidOperationException("Expected 5 phases to be configured.");
		}

		var lists = model.Lists;
		lists.Clear(list);
		for (var phase = 0; phase < Phases; phase++)
		{
			AddSlot(lists, list, phase);
			lists.Add(list, _phases[phase]);
		}

		AddSlot(lists, list, Phases);
	}

	private void AddSlot(RrkLists lists, int list, int slot)
	{
		for (var processor = 0; processor < Processors; processor++)
		{
			if (_slots[slot * Processors + processor])
				lists.Add(list, processor);
		}
	}
}
