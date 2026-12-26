using WritingPad.Core.Editing;
using WritingPad.Core.Pages;
using WritingPad.Core.Storage;

namespace WritingPad.Core.Tests.Storage;

public sealed class RepositoryLayoutTests
{
    [Fact]
    public void Create_RoutesCanonicalDataToRepositoryRootAndDerivedDataToLocalRoot()
    {
        var temp = Path.Combine(Path.GetTempPath(), $"writingpad-layout-{Guid.NewGuid():N}");
        var local = Path.Combine(temp, "local");
        var repository = Path.Combine(temp, "drive-repository");

        var layout = RepositoryLayout.Create(local, repository);

        Assert.Equal(Path.GetFullPath(repository), layout.RepositoryRoot);
        Assert.Equal(Path.Combine(layout.RepositoryRoot, "pages.json"), layout.PagesPath);
        Assert.Equal(Path.Combine(layout.RepositoryRoot, "notebooks.json"), layout.NotebooksPath);
        Assert.Equal(Path.Combine(layout.RepositoryRoot, "editable-pages"), layout.EditablePagesDirectory);
        Assert.Equal(Path.Combine(layout.RepositoryRoot, "recognition"), layout.RecognitionDirectory);
        Assert.Equal(Path.Combine(layout.RepositoryRoot, "raw-imports"), layout.RawImportsDirectory);
        Assert.Equal(Path.Combine(layout.RepositoryRoot, "live-segments"), layout.LiveSegmentsDirectory);
        Assert.Equal(Path.Combine(layout.LocalDataDirectory, "settings.json"), layout.SettingsPath);
        Assert.Equal(Path.Combine(layout.LocalDataDirectory, "exports"), layout.ExportsDirectory);
        Assert.Equal(Path.Combine(layout.LocalDataDirectory, "cache", "page-thumbs"), layout.ThumbnailsDirectory);
        Assert.Equal(Path.Combine(layout.LocalDataDirectory, "logs"), layout.LogsDirectory);
    }

    [Fact]
    public void Create_DefaultsRepositoryRootToLocalRoot()
    {
        var local = Path.Combine(Path.GetTempPath(), $"writingpad-local-{Guid.NewGuid():N}");

        var layout = RepositoryLayout.Create(local);

        Assert.Equal(Path.GetFullPath(local), layout.RepositoryRoot);
        Assert.Equal(Path.GetFullPath(local), layout.LocalDataDirectory);
    }

    [Fact]
    public async Task CustomLayout_RoundTripsPagesNotebooksAndEditableDocument()
    {
        var temp = Path.Combine(Path.GetTempPath(), $"writingpad-roundtrip-{Guid.NewGuid():N}");
        var local = Path.Combine(temp, "local");
        var repository = Path.Combine(temp, "repository");
        var layout = RepositoryLayout.Create(local, repository);
        Directory.CreateDirectory(repository);
        var now = DateTimeOffset.UtcNow;
        try
        {
            var pages = new PageStore();
            var page = pages.CreatePage("segment-a", now);
            page = pages.UpdateMetadata(page, "Notes", ["work"], now);
            await pages.SaveAsync(layout.PagesPath);

            var notebooks = new NotebookStore();
            var notebook = notebooks.Create("Notebook", now);
            notebooks.MovePage(page.Id, notebook.Id, now);
            await notebooks.SaveAsync(layout.NotebooksPath);

            var editablePath = Path.Combine(layout.EditablePagesDirectory, $"{page.Id}.json");
            await EditablePageStore.SaveAsync(
                editablePath,
                new EditablePageDocument(page.Id)
                {
                    Texts =
                    [
                        new EditableTextRecord("text-1", "hello", 10, 20, 1200, "Segoe UI", "#FF000000")
                    ]
                });

            var loadedPages = await PageStore.LoadAsync(layout.PagesPath);
            var loadedNotebooks = await NotebookStore.LoadAsync(layout.NotebooksPath);
            var loadedEditable = await EditablePageStore.LoadAsync(editablePath);

            Assert.Equal("Notes", Assert.Single(loadedPages.Pages).Title);
            Assert.Equal(page.Id, Assert.Single(Assert.Single(loadedNotebooks.Notebooks).PageIds));
            Assert.Equal("hello", Assert.Single(loadedEditable!.Texts).Text);
            Assert.False(File.Exists(Path.Combine(local, "pages.json")));
        }
        finally
        {
            if (Directory.Exists(temp))
            {
                Directory.Delete(temp, recursive: true);
            }
        }
    }
}
