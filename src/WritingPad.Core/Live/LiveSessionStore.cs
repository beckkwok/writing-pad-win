using System.Text.Json;
using WritingPad.Core.Recorded;

namespace WritingPad.Core.Live;

public enum LiveSessionLoadStatus
{
    Missing,
    Loaded,
    Corrupt,
    Unreadable
}

public sealed record LiveSessionLoadResult(
    LiveSessionLoadStatus Status,
    IReadOnlyList<RecordedPoint> Points,
    Exception? Exception);

public static class LiveSessionStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false
    };

    public static async Task<LiveSessionLoadResult> LoadAsync(
        string path,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(path))
        {
            return new LiveSessionLoadResult(LiveSessionLoadStatus.Missing, [], null);
        }

        try
        {
            await using var stream = File.OpenRead(path);
            var points = await JsonSerializer.DeserializeAsync<List<RecordedPoint>>(
                stream,
                JsonOptions,
                cancellationToken);
            if (points is null)
            {
                return new LiveSessionLoadResult(
                    LiveSessionLoadStatus.Corrupt,
                    [],
                    new InvalidDataException($"Live session {path} contained no point array."));
            }

            return new LiveSessionLoadResult(LiveSessionLoadStatus.Loaded, points, null);
        }
        catch (JsonException exception)
        {
            return new LiveSessionLoadResult(LiveSessionLoadStatus.Corrupt, [], exception);
        }
        catch (IOException exception)
        {
            return new LiveSessionLoadResult(LiveSessionLoadStatus.Unreadable, [], exception);
        }
        catch (UnauthorizedAccessException exception)
        {
            return new LiveSessionLoadResult(LiveSessionLoadStatus.Unreadable, [], exception);
        }
    }

    public static async Task SaveAsync(
        string path,
        IReadOnlyList<RecordedPoint> points,
        CancellationToken cancellationToken = default)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var temporaryPath = $"{path}.tmp";
        try
        {
            await using (var stream = new FileStream(
                temporaryPath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 16 * 1024,
                FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await JsonSerializer.SerializeAsync(
                    stream,
                    points,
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
