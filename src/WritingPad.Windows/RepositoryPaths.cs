using System.Text.Json;
using WritingPad.Core.Storage;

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

    private static RepositoryLayout _layout = RepositoryLayout.Create(LocalDataDirectory);

    public static string RepositoryRoot => _layout.RepositoryRoot;

    public static string? StartupWarning { get; private set; }

    public static string RawImportsDirectory => _layout.RawImportsDirectory;
    public static string LiveSegmentsDirectory => _layout.LiveSegmentsDirectory;
    public static string PagesPath => _layout.PagesPath;
    public static string NotebooksPath => _layout.NotebooksPath;
    public static string EditablePagesDirectory => _layout.EditablePagesDirectory;

    public static string RecognitionDirectory => _layout.RecognitionDirectory;


    public static string EditHistoryDirectory => _layout.EditHistoryDirectory;
    public static string ExportsDirectory => _layout.ExportsDirectory;
    public static string ThumbnailsDirectory => _layout.ThumbnailsDirectory;
    public static string LiveRecoveryDirectory => _layout.LiveRecoveryDirectory;
    public static string LogsDirectory => _layout.LogsDirectory;

    public static void Initialize()
    {
        StartupWarning = null;
        if (!File.Exists(SettingsPath))
        {
            _layout = RepositoryLayout.Create(LocalDataDirectory);
            return;
        }

        try
        {
            var settings = JsonSerializer.Deserialize<RepositorySettingsDocument>(
                File.ReadAllText(SettingsPath),
                JsonOptions);
            if (settings is not null && settings.SchemaVersion > 1)
            {
                StartupWarning = $"Repository settings schema {settings.SchemaVersion} is newer than supported version 1. Using the default local repository.";
                _layout = RepositoryLayout.Create(LocalDataDirectory);
                return;
            }

            var configured = settings?.RepositoryRoot;
            if (string.IsNullOrWhiteSpace(configured))
            {
                _layout = RepositoryLayout.Create(LocalDataDirectory);
                return;
            }

            configured = Path.GetFullPath(configured);
            if (Directory.Exists(configured))
            {
                _layout = RepositoryLayout.Create(LocalDataDirectory, configured);
                return;
            }

            _layout = RepositoryLayout.Create(LocalDataDirectory);
            StartupWarning =
                $"Configured repository folder was not found: {configured}. " +
                "Using the default local repository. Choose the folder again in Configuration.";
        }
        catch (Exception exception)
        {
            _layout = RepositoryLayout.Create(LocalDataDirectory);
            StartupWarning = $"Could not read repository configuration: {exception.Message}";
        }
    }

    public static void SetRoot(string path)
    {
        _layout = RepositoryLayout.Create(LocalDataDirectory, path);
        StartupWarning = null;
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
