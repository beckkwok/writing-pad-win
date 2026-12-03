using System.Text.Json;
using WritingPad.Core.Recorded;

namespace WritingPad.Core.Live;

public sealed record LiveSegmentFile(
    string Id,
    DateTimeOffset CreatedAt,
    List<RecordedPoint> Points);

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
        var segment = await JsonSerializer.DeserializeAsync<LiveSegmentFile>(stream, JsonOptions);
        return segment ?? throw new InvalidDataException($"Could not read live segment {path}.");
    }
}
