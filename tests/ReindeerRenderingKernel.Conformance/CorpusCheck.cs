namespace ReindeerRenderingKernel.Conformance;

/// <summary>The folders the conformance tests read: the repository's root and the corpus of ELK recordings in it.</summary>
internal static class CorpusCheck
{
	public static string RepositoryRoot
	{
		get
		{
			var dir = new DirectoryInfo(AppContext.BaseDirectory);
			while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "ReindeerRenderingKernel.slnx")))
			{
				dir = dir.Parent;
			}

			return dir?.FullName ?? throw new InvalidOperationException("ReindeerRenderingKernel.slnx not found above " + AppContext.BaseDirectory);
		}
	}

	public static string CorpusRoot => Path.Combine(RepositoryRoot, "corpus");
}
