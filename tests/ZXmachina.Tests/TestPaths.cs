namespace ZXmachina.Tests;

/// <summary>Finds repository folders (testdata, roms) by walking up to the solution file.</summary>
public static class TestPaths
{
    public static string RepoRoot { get; } = FindRoot();

    public static string TestData => Path.Combine(RepoRoot, "testdata");

    public static string Roms => Path.Combine(RepoRoot, "roms");

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "ZXmachina.slnx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("ZXmachina.slnx not found above " + AppContext.BaseDirectory);
    }
}
