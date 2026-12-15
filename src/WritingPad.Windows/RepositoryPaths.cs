using System.Text.Json;

namespace WritingPad_Windows;

internal sealed record RepositorySettingsDocument
{
    public int SchemaVersion { get; init; } = 1;

    public string RepositoryRoot { get; init; } = string.Empty;
}

internal static class RepositoryPaths
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static string LocalDataDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WritingPad");

    public static string DefaultRepositoryRoot => LocalDataDirectory;

    public static string SettingsPath => Path.Combine(LocalDataDirectory, "settings.json");

    public static string RepositoryRoot { get; private set; } = DefaultRepositoryRoot;

    public static string? StartupWarning { get; private set; }

    public static string RawImportsDirectory => Path.Combine(RepositoryRoot, "raw-imports");

    public static string LiveSegmentsDirectory => Path.Combine(RepositoryRoot, "live-segments");

    public static string PagesPath => Path.Combine(RepositoryRoot, "pages.json");

    public static string NotebooksPath => Path.Combine(RepositoryRoot, "notebooks.json");

    public static string EditablePagesDirectory => Path.Combine(RepositoryRoot, "editable-pages");

    public static string EditHistoryDirectory => Path.Combine(LocalDataDirectory, "edit-history");

    public static string ExportsDirectory => Path.Combine(LocalDataDirectory, "exports");

    public static string ThumbnailsDirectory => Path.Combine(LocalDataDirectory, "cache", "page-thumbs");

    public static string LiveRecoveryDirectory => Path.Combine(LocalDataDirectory, "live");

    public static string LogsDirectory => Path.Combine(LocalDataDirectory, "logs");

    public static void Initialize()
    {
        StartupWarning = null;
        if (!File.Exists(SettingsPath))
        {
            RepositoryRoot = DefaultRepositoryRoot;
            return;
        }

        try
        {
            var settings = JsonSerializer.Deserialize<RepositorySettingsDocument>(
                File.ReadAllText(SettingsPath),
                JsonOptions);
            var configured = settings?.RepositoryRoot;
            if (string.IsNullOrWhiteSpace(configured))
            {
                RepositoryRoot = DefaultRepositoryRoot;
                return;
            }

            configured = Path.GetFullPath(configured);
            if (Directory.Exists(configured))
            {
                RepositoryRoot = configured;
                return;
            }

            RepositoryRoot = DefaultRepositoryRoot;
            StartupWarning =
                $"Configured repository folder was not found: {configured}. " +
                "Using the default local repository. Choose the folder again in Configuration.";
        }
        catch (Exception exception)
        {
            RepositoryRoot = DefaultRepositoryRoot;
            StartupWarning = $"Could not read repository configuration: {exception.Message}";
        }
    }

    public static void SetRoot(string path)
    {
        RepositoryRoot = Path.GetFullPath(path);
    }

    public static async Task SaveRootAsync(string path)
    {
        Directory.CreateDirectory(LocalDataDirectory);
        var settings = new RepositorySettingsDocument
        {
            SchemaVersion = 1,
            RepositoryRoot = Path.GetFullPath(path)
        };
        var temporaryPath = $"{SettingsPath}.tmp";
        await using (var stream = File.Create(temporaryPath))
        {
            await JsonSerializer.SerializeAsync(stream, settings, JsonOptions);
            await stream.FlushAsync();
        }

        File.Move(temporaryPath, SettingsPath, overwrite: true);
    }
}
