namespace Rag.Tests.Shared;

internal static class TestPaths
{
    /// <summary>Walks up from the test binary to the repository root (the folder containing Rag.slnx).</summary>
    public static string RepositoryRoot { get; } = FindRoot();

    public static string SampleDocs => Path.Combine(RepositoryRoot, "samples", "docs");

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Rag.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Could not locate the repository root (Rag.slnx).");
    }
}
