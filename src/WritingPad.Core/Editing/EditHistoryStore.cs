using System.Text.Json;
using WritingPad.Core.Storage;

namespace WritingPad.Core.Editing;

public sealed record EditHistoryDocument(string PageId)
{
    public int SchemaVersion { get; init; } = StorageSchema.CurrentVersion;

    public List<EditablePageDocument> Undo { get; init; } = [];

    public List<EditablePageDocument> Redo { get; init; } = [];
}

public static class EditHistoryStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false
    };

    public static async Task<EditHistoryDocument?> LoadAsync(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        await using var stream = File.OpenRead(path);
        var history = await JsonSerializer.DeserializeAsync<EditHistoryDocument>(
            stream,
            JsonOptions);
        if (history is null)
        {
            throw new InvalidDataException($"Could not read edit history {path}.");
        }

        if (history.SchemaVersion > StorageSchema.CurrentVersion)
        {
            throw new InvalidDataException(
                $"Edit history schema {history.SchemaVersion} is newer than supported version " +
                $"{StorageSchema.CurrentVersion}.");
        }

        return history;
    }

    public static void Delete(string path)
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    public static async Task SaveAsync(string path, EditHistoryDocument history)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            await using (var stream = File.Create(temporaryPath))
            {
                await JsonSerializer.SerializeAsync(stream, history, JsonOptions);
                await stream.FlushAsync();
            }

            File.Move(temporaryPath, path, overwrite: true);
        }
        catch
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }

            throw;
        }
    }
}

