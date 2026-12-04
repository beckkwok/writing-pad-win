using WritingPad.Core.Live;
using WritingPad.Core.Recorded;

namespace WritingPad.Core.Tests.Live;

public sealed class LiveSessionStoreTests
{
    [Fact]
    public async Task SaveAndLoad_RoundTripsPoints()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"writingpad-live-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "last-session.json");
        var points = new List<RecordedPoint>
        {
            new(1, 2, 300, RecordedPointPhase.Begin, 100),
            new(3, 4, 500, RecordedPointPhase.End, 105)
        };

        try
        {
            await LiveSessionStore.SaveAsync(path, points);
            var loaded = await LiveSessionStore.LoadAsync(path);

            Assert.NotNull(loaded);
            Assert.Equal(points, loaded);
            Assert.False(File.Exists($"{path}.tmp"));
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public async Task Save_OverwritesPreviousSnapshot()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"writingpad-live-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "last-session.json");

        try
        {
            await LiveSessionStore.SaveAsync(path, [new RecordedPoint(1, 1, 1, RecordedPointPhase.Begin, 1)]);
            await LiveSessionStore.SaveAsync(path, [new RecordedPoint(2, 2, 2, RecordedPointPhase.End, 2)]);

            var loaded = await LiveSessionStore.LoadAsync(path);

            Assert.NotNull(loaded);
            Assert.Single(loaded);
            Assert.Equal(2, loaded[0].X);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public async Task Load_MissingFileReturnsNull()
    {
        var path = Path.Combine(Path.GetTempPath(), $"writingpad-missing-{Guid.NewGuid():N}.json");

        var loaded = await LiveSessionStore.LoadAsync(path);

        Assert.Null(loaded);
    }

    [Fact]
    public async Task Load_CorruptFileReturnsNull()
    {
        var path = Path.Combine(Path.GetTempPath(), $"writingpad-corrupt-{Guid.NewGuid():N}.json");
        try
        {
            await File.WriteAllTextAsync(path, "{not-json");

            var loaded = await LiveSessionStore.LoadAsync(path);

            Assert.Null(loaded);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
