using System.Text.Json;
using WritingPad.Core.Storage;

namespace WritingPad.Core.Editing;

public static class EditablePageStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static async Task<EditablePageDocument?> LoadAsync(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        await using var stream = File.OpenRead(path);
        var document = await JsonSerializer.DeserializeAsync<EditablePageDocument>(
            stream,
            JsonOptions);
        if (document is null)
        {
            throw new InvalidDataException($"Could not read editable page {path}.");
        }

        if (document.SchemaVersion > StorageSchema.CurrentVersion)
        {
            throw new InvalidDataException(
                $"Editable page schema {document.SchemaVersion} is newer than supported version " +
                $"{StorageSchema.CurrentVersion}.");
        }

        return document;
    }

    public static async Task<bool> CopyForPageAsync(
        string sourcePath,
        string destinationPath,
        string newPageId)
    {
        var document = await LoadAsync(sourcePath);
        if (document is null)
        {
            return false;
        }

        await SaveAsync(destinationPath, document with { PageId = newPageId });
        return true;
    }
    public static async Task SaveAsync(string path, EditablePageDocument document)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var temporaryPath = $"{path}.tmp";
        try
        {
            await using (var stream = File.Create(temporaryPath))
            {
                await JsonSerializer.SerializeAsync(stream, document, JsonOptions);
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
