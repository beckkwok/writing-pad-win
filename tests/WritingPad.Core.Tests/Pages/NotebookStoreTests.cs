using WritingPad.Core.Pages;

namespace WritingPad.Core.Tests.Pages;

public sealed class NotebookStoreTests
{
    [Fact]
    public void CreateAndRename_TrimsAndRejectsDuplicateTitles()
    {
        var store = new NotebookStore();
        var now = DateTimeOffset.UtcNow;
        var notebook = store.Create(" Work ", now);

        Assert.Equal("Work", notebook.Title);
        Assert.Throws<InvalidOperationException>(() => store.Create("work", now));
        Assert.Throws<ArgumentException>(() => store.Create(" ", now));

        var renamed = store.Rename(notebook.Id, "Ideas", now.AddSeconds(1));
        Assert.Equal("Ideas", renamed.Title);
    }

    [Fact]
    public void MovePage_MovesBetweenNotebooksAndUngroups()
    {
        var store = new NotebookStore();
        var now = DateTimeOffset.UtcNow;
        var first = store.Create("First", now);
        var second = store.Create("Second", now);

        store.MovePage("page-1", first.Id, now);
        Assert.Equal(first.Id, store.FindByPage("page-1")?.Id);

        store.MovePage("page-1", second.Id, now);
        Assert.Empty(store.Find(first.Id)!.PageIds);
        Assert.Equal(second.Id, store.FindByPage("page-1")?.Id);

        store.MovePage("page-1", null, now);
        Assert.Null(store.FindByPage("page-1"));
    }

    [Fact]
    public void Delete_LeavesPagesUngrouped()
    {
        var store = new NotebookStore();
        var now = DateTimeOffset.UtcNow;
        var notebook = store.Create("Work", now);
        store.MovePage("page-1", notebook.Id, now);

        Assert.True(store.Delete(notebook.Id));
        Assert.Empty(store.Notebooks);
        Assert.Null(store.FindByPage("page-1"));
    }

    [Fact]
    public void Reorder_PersistsSortOrder()
    {
        var store = new NotebookStore();
        var now = DateTimeOffset.UtcNow;
        var first = store.Create("First", now);
        var second = store.Create("Second", now);
        var third = store.Create("Third", now);

        var ordered = store.Reorder([third.Id, first.Id, second.Id], now);

        Assert.Equal(new[] { third.Id, first.Id, second.Id }, ordered.Select(item => item.Id));
        Assert.Equal(0, store.Find(third.Id)!.SortOrder);
    }

    [Fact]
    public async Task SaveAndLoad_RoundTripsNotebooks()
    {
        var path = Path.Combine(Path.GetTempPath(), $"writingpad-notebooks-{Guid.NewGuid():N}.json");
        var store = new NotebookStore();
        var notebook = store.Create("Work", DateTimeOffset.UtcNow);
        store.MovePage("page-1", notebook.Id, DateTimeOffset.UtcNow);

        await store.SaveAsync(path);
        var loaded = await NotebookStore.LoadAsync(path);

        Assert.Equal(1, loaded.SchemaVersion);
        Assert.Equal("Work", loaded.Notebooks[0].Title);
        Assert.Equal(new[] { "page-1" }, loaded.Notebooks[0].PageIds);
        File.Delete(path);
    }

    [Fact]
    public async Task LoadAsync_AllowsOldFilesWithoutSchemaVersion()
    {
        var path = Path.Combine(Path.GetTempPath(), $"writingpad-notebooks-old-{Guid.NewGuid():N}.json");
        await File.WriteAllTextAsync(path, """{"Notebooks":[]}""");

        var loaded = await NotebookStore.LoadAsync(path);

        Assert.Equal(1, loaded.SchemaVersion);
        Assert.Empty(loaded.Notebooks);
        File.Delete(path);
    }

    [Fact]
    public async Task LoadAsync_RejectsNewerSchemaVersion()
    {
        var path = Path.Combine(Path.GetTempPath(), $"writingpad-notebooks-future-{Guid.NewGuid():N}.json");
        await File.WriteAllTextAsync(path, """{"SchemaVersion":2,"Notebooks":[]}""");

        await Assert.ThrowsAsync<InvalidDataException>(() => NotebookStore.LoadAsync(path));
        File.Delete(path);
    }
}
