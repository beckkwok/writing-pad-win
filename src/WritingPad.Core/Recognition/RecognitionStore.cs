using System.Text.Json;
using System.Text.Json.Serialization;
using WritingPad.Core.Storage;

namespace WritingPad.Core.Recognition;

public static class RecognitionStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string GetPath(string recognitionDirectory, string pageId)
    {
        if (string.IsNullOrWhiteSpace(pageId))
        {
            throw new ArgumentException("Page ID is required.", nameof(pageId));
        }

        return Path.Combine(recognitionDirectory, $"{pageId}.json");
    }

    public static async Task<RecognitionResult?> LoadAsync(
        string path,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        RecognitionResult? result;
        try
        {
            await using var stream = File.OpenRead(path);
            result = await JsonSerializer.DeserializeAsync<RecognitionResult>(
                stream,
                JsonOptions,
                cancellationToken);
        }
        catch (JsonException)
        {
            return null;
        }
        catch (NotSupportedException)
        {
            return null;
        }

        if (result is null)
        {
            return null;
        }

        if (result.SchemaVersion > StorageSchema.CurrentVersion)
        {
            throw new InvalidDataException(
                $"Recognition schema {result.SchemaVersion} is newer than supported version " +
                $"{StorageSchema.CurrentVersion}.");
        }

        return result;
    }

    public static async Task SaveAsync(
        string path,
        RecognitionResult result,
        CancellationToken cancellationToken = default)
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
                await JsonSerializer.SerializeAsync(
                    stream,
                    result,
                    JsonOptions,
                    cancellationToken);
                await stream.FlushAsync(cancellationToken);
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
