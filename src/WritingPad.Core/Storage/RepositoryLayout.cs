namespace WritingPad.Core.Storage;

public sealed class RepositoryLayout
{
    public RepositoryLayout(string localDataDirectory, string repositoryRoot)
    {
        LocalDataDirectory = Path.GetFullPath(localDataDirectory);
        RepositoryRoot = Path.GetFullPath(repositoryRoot);
    }

    public string LocalDataDirectory { get; }

    public string RepositoryRoot { get; }

    public string SettingsPath => Path.Combine(LocalDataDirectory, "settings.json");

    public string RawImportsDirectory => Path.Combine(RepositoryRoot, "raw-imports");

    public string LiveSegmentsDirectory => Path.Combine(RepositoryRoot, "live-segments");

    public string PagesPath => Path.Combine(RepositoryRoot, "pages.json");

    public string NotebooksPath => Path.Combine(RepositoryRoot, "notebooks.json");

    public string EditablePagesDirectory => Path.Combine(RepositoryRoot, "editable-pages");

    public string RecognitionDirectory => Path.Combine(RepositoryRoot, "recognition");

    public string EditHistoryDirectory => Path.Combine(LocalDataDirectory, "edit-history");

    public string ExportsDirectory => Path.Combine(LocalDataDirectory, "exports");

    public string ThumbnailsDirectory => Path.Combine(LocalDataDirectory, "cache", "page-thumbs");

    public string LiveRecoveryDirectory => Path.Combine(LocalDataDirectory, "live");

    public string LogsDirectory => Path.Combine(LocalDataDirectory, "logs");

    public static RepositoryLayout Create(string localDataDirectory, string? repositoryRoot = null)
    {
        var local = Path.GetFullPath(localDataDirectory);
        var root = string.IsNullOrWhiteSpace(repositoryRoot)
            ? local
            : Path.GetFullPath(repositoryRoot);
        return new RepositoryLayout(local, root);
    }

    public RepositoryLayout WithRoot(string repositoryRoot)
    {
        return new RepositoryLayout(LocalDataDirectory, repositoryRoot);
    }
}
