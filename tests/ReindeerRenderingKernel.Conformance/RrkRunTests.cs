
namespace ReindeerRenderingKernel.Conformance;

/// <summary>
/// <see cref="RrkLayout.Layout(ElkNode, RrkBuffers?, RrkCheck?)"/>, the public entry, on every recorded call whose runs
/// it lays out without the recording: with new buffers it gives what the driver gives the call, and with one
/// <see cref="RrkBuffers"/> that every call before it used it gives the same again, so the arrays and holders the
/// buffers keep carry nothing from one call to the next.
/// </summary>
public sealed class RrkRunTests
{
	[VerifyTest]
	public void EveryCallLaysOutAlikeWithNewBuffersAndReusedBuffers()
	{
		var buffers = new RrkBuffers();
		var problems = new List<string>();
		var calls = 0;
		foreach (var (name, record) in RrkCall.Records())
		{
			var call = new RrkCall(record);
			if (!call.NeedsNoRecording)
				continue;
			calls++;
			call.Drive(null, (_, _) => { });
			var driven = call.Export();
			var fresh = ElkGraphs.Layout(RrkLayout.Layout(ElkGraphs.From(record.Input)));
			var reused = ElkGraphs.Layout(RrkLayout.Layout(ElkGraphs.From(record.Input), buffers));
			if (RrkImportTests.FirstDifference(fresh, driven) is { } freshDifference)
				problems.Add($"{name} layout {record.Number}, new buffers: {freshDifference}");
			if (RrkImportTests.FirstDifference(reused, fresh) is { } reusedDifference)
				problems.Add($"{name} layout {record.Number}, reused buffers: {reusedDifference}");
		}

		calls.Should().BeGreaterThan(0);
		problems.Should().BeEmpty($"{string.Join('\n', problems)}");
	}
}
