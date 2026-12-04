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

            Assert.Equal(LiveSessionLoadStatus.Loaded, loaded.Status);
            Assert.Null(loaded.Exception);
            Assert.Equal(points, loaded.Points);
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

            Assert.Equal(LiveSessionLoadStatus.Loaded, loaded.Status);
            Assert.Single(loaded.Points);
            Assert.Equal(2, loaded.Points[0].X);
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
    public async Task Load_MissingFileReturnsMissingResult()
    {
        var path = Path.Combine(Path.GetTempPath(), $"writingpad-missing-{Guid.NewGuid():N}.json");

        var loaded = await LiveSessionStore.LoadAsync(path);

        Assert.Equal(LiveSessionLoadStatus.Missing, loaded.Status);
        Assert.Empty(loaded.Points);
        Assert.Null(loaded.Exception);
    }

    [Fact]
    public async Task Load_CorruptFileReturnsCorruptResultWithException()
    {
        var path = Path.Combine(Path.GetTempPath(), $"writingpad-corrupt-{Guid.NewGuid():N}.json");
        try
        {
            await File.WriteAllTextAsync(path, "{not-json");

            var loaded = await LiveSessionStore.LoadAsync(path);

            Assert.Equal(LiveSessionLoadStatus.Corrupt, loaded.Status);
            Assert.Empty(loaded.Points);
            Assert.IsType<System.Text.Json.JsonException>(loaded.Exception);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public async Task Load_NullJsonReturnsCorruptResult()
    {
        var path = Path.Combine(Path.GetTempPath(), $"writingpad-null-{Guid.NewGuid():N}.json");
        try
        {
            await File.WriteAllTextAsync(path, "null");

            var loaded = await LiveSessionStore.LoadAsync(path);

            Assert.Equal(LiveSessionLoadStatus.Corrupt, loaded.Status);
            Assert.Empty(loaded.Points);
            Assert.NotNull(loaded.Exception);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public async Task Load_LockedFileReturnsUnreadableResultWithException()
    {
        var path = Path.Combine(Path.GetTempPath(), $"writingpad-locked-{Guid.NewGuid():N}.json");
        try
        {
            await File.WriteAllTextAsync(path, "[]");
            await using var locked = new FileStream(
                path,
                FileMode.Open,
                FileAccess.ReadWrite,
                FileShare.None);

            var loaded = await LiveSessionStore.LoadAsync(path);

            Assert.Equal(LiveSessionLoadStatus.Unreadable, loaded.Status);
            Assert.Empty(loaded.Points);
            Assert.IsAssignableFrom<IOException>(loaded.Exception);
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
