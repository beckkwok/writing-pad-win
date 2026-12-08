using System.Text.Json;
using WritingPad.Core.Recorded;
using WritingPad.Core.Storage;

namespace WritingPad.Core.Live;

public sealed record LiveSegmentFile(
    string Id,
    DateTimeOffset CreatedAt,
    List<RecordedPoint> Points)
{
    public int SchemaVersion { get; init; } = StorageSchema.CurrentVersion;
}

public static class LiveSegmentSerializer
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static async Task SaveAsync(string path, LiveSegmentFile segment)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await using var stream = File.Create(path);
        await JsonSerializer.SerializeAsync(stream, segment, JsonOptions);
    }

    public static async Task<LiveSegmentFile> LoadAsync(string path)
    {
        await using var stream = File.OpenRead(path);
        var segment = await JsonSerializer.DeserializeAsync<LiveSegmentFile>(stream, JsonOptions)
            ?? throw new InvalidDataException($"Could not read live segment {path}.");
        if (segment.SchemaVersion > StorageSchema.CurrentVersion)
        {
            throw new InvalidDataException(
                $"Live segment schema {segment.SchemaVersion} is newer than supported version " +
                $"{StorageSchema.CurrentVersion}.");
        }

        return segment;
    }
}


