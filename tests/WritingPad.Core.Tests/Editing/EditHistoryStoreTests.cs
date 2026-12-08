using WritingPad.Core.Editing;
using WritingPad.Core.Recorded;

namespace WritingPad.Core.Tests.Editing;

public sealed class EditHistoryStoreTests
{
    [Fact]
    public async Task SaveAndLoad_RoundTripsSnapshots()
    {
        var path = Path.Combine(Path.GetTempPath(), $"writingpad-history-{Guid.NewGuid():N}.json");
        var snapshot = Document("state-1");
        var history = new EditHistoryDocument("page-1")
        {
            Undo = [snapshot],
            Redo = [Document("state-2")]
        };

        await EditHistoryStore.SaveAsync(path, history);
        var loaded = await EditHistoryStore.LoadAsync(path);

        Assert.NotNull(loaded);
        Assert.Equal(1, loaded.SchemaVersion);
        Assert.Single(loaded.Undo);
        Assert.Single(loaded.Redo);
        Assert.Equal("state-1", loaded.Undo[0].Layers[0].Name);
        File.Delete(path);
    }

    [Fact]
    public async Task Load_MissingFileReturnsNull()
    {
        var path = Path.Combine(Path.GetTempPath(), $"writingpad-history-{Guid.NewGuid():N}.json");

        Assert.Null(await EditHistoryStore.LoadAsync(path));
    }

    [Fact]
    public async Task Load_RejectsNewerSchema()
    {
        var path = Path.Combine(Path.GetTempPath(), $"writingpad-history-{Guid.NewGuid():N}.json");
        await File.WriteAllTextAsync(path, """{"SchemaVersion":2,"PageId":"page-1"}""");

        await Assert.ThrowsAsync<InvalidDataException>(() => EditHistoryStore.LoadAsync(path));
        File.Delete(path);
    }

    private static EditablePageDocument Document(string layerName)
    {
        return new EditablePageDocument("page-1")
        {
            Layers =
            [
                new EditableLayerRecord(
                    "layer-1",
                    layerName,
                    0,
                    [
                        new EditableStrokeRecord(
                            "stroke-1",
                            [
                                new RecordedPoint(1, 0, 1, RecordedPointPhase.Begin, 0),
                                new RecordedPoint(2, 0, 1, RecordedPointPhase.End, 1)
                            ])
                    ])
            ]
        };
    }
}
