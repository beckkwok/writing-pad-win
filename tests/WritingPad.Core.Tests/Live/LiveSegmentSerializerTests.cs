using WritingPad.Core.Live;
using WritingPad.Core.Recorded;

namespace WritingPad.Core.Tests.Live;

public sealed class LiveSegmentSerializerTests
{
    [Fact]
    public async Task SaveAndLoad_RoundTripsPoints()
    {
        var path = Path.Combine(Path.GetTempPath(), $"writingpad-live-{Guid.NewGuid():N}.json");
        var segment = new LiveSegmentFile(
            "segment-1",
            DateTimeOffset.UtcNow,
            [
                new RecordedPoint(1, 2, 3, RecordedPointPhase.Begin, 5),
                new RecordedPoint(4, 5, 6, RecordedPointPhase.Move, 10)
            ]);

        await LiveSegmentSerializer.SaveAsync(path, segment);
        var loaded = await LiveSegmentSerializer.LoadAsync(path);

        Assert.Equal(1, loaded.SchemaVersion);
        Assert.Equal(segment.Id, loaded.Id);
        Assert.Equal(2, loaded.Points.Count);
        Assert.Equal(4, loaded.Points[1].X);
        Assert.Equal(RecordedPointPhase.Move, loaded.Points[1].Phase);
        File.Delete(path);
    }

    [Fact]
    public async Task LoadAsync_AllowsMissingSchemaVersion()
    {
        var path = Path.Combine(Path.GetTempPath(), $"writingpad-live-old-{Guid.NewGuid():N}.json");
        await File.WriteAllTextAsync(
            path,
            """
            {
              "Id": "segment-1",
              "CreatedAt": "2026-12-03T00:00:00+00:00",
              "Points": []
            }
            """);

        var loaded = await LiveSegmentSerializer.LoadAsync(path);

        Assert.Equal(1, loaded.SchemaVersion);
        Assert.Empty(loaded.Points);
        File.Delete(path);
    }

    [Fact]
    public async Task LoadAsync_RejectsNewerSchemaVersion()
    {
        var path = Path.Combine(Path.GetTempPath(), $"writingpad-live-future-{Guid.NewGuid():N}.json");
        await File.WriteAllTextAsync(
            path,
            """
            {
              "SchemaVersion": 2,
              "Id": "segment-1",
              "CreatedAt": "2026-12-03T00:00:00+00:00",
              "Points": []
            }
            """);

        await Assert.ThrowsAsync<InvalidDataException>(() => LiveSegmentSerializer.LoadAsync(path));
        File.Delete(path);
    }
}

