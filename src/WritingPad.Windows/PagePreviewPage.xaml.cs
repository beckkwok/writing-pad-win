using System.Threading;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using Windows.System;
using WritingPad.Core.Editing;
using WritingPad.Core.Export;
using WritingPad.Core.Pages;

namespace WritingPad_Windows;

public sealed partial class PagePreviewPage : Page
{
    private string? _pageId;
    private IReadOnlyList<LoadedSegment> _segments = [];
    private PageDefinition? _pageDefinition;
    private IReadOnlyList<EditableTextRecord> _texts = [];
    private List<string> _tags = [];
    private NotebookStore _notebooks = new();
    private string _currentNotebookId = "__none";
    private bool _loading;
    private float _zoom = 1f;
    private readonly SemaphoreSlim _saveLock = new(1, 1);

    public PagePreviewPage()
    {
        InitializeComponent();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _loading = true;
        try
        {
            _pageId = e.Parameter as string;
            if (string.IsNullOrWhiteSpace(_pageId))
            {
                InfoText.Text = "No page selected.";
                return;
            }

            var catalog = await PageCatalog.LoadAsync();
            var page = catalog.Pages.FirstOrDefault(candidate => candidate.Id == _pageId);
            if (page is null)
            {
                InfoText.Text = "Page not found.";
                return;
            }

            _pageDefinition = page;
            _segments = catalog.Resolve(page);
            _texts = await catalog.ResolveTextsAsync(page);
            _tags = [.. page.Tags];
            TitleBox.Text = page.Title;
            RenderTags();
            await LoadNotebooksAsync(page.Id);
            UpdateDetails();
            InfoText.Text = string.Empty;
            Canvas.Invalidate();
        }
        finally
        {
            _loading = false;
        }
    }

    private async Task LoadNotebooksAsync(string pageId)
    {
        _notebooks = await NotebookStore.LoadAsync(PageCatalog.NotebooksPath);
        NotebookBox.Items.Clear();
        NotebookBox.Items.Add(new ComboBoxItem { Content = "Ungrouped", Tag = "__none" });
        foreach (var notebook in _notebooks.Notebooks.OrderBy(item => item.SortOrder))
        {
            NotebookBox.Items.Add(new ComboBoxItem
            {
                Content = notebook.Title,
                Tag = notebook.Id
            });
        }

        var current = _notebooks.FindByPage(pageId);
        var selected = NotebookBox.Items
            .OfType<ComboBoxItem>()
            .FirstOrDefault(item => Equals(item.Tag, current?.Id ?? "__none"))
            ?? NotebookBox.Items.OfType<ComboBoxItem>().First();
        NotebookBox.SelectedItem = selected;
        _currentNotebookId = current?.Id ?? "__none";
    }

    private void UpdateDetails()
    {
        if (_pageDefinition is null)
        {
            return;
        }

        PageIdText.Text = _pageDefinition.Id;
        ModifiedText.Text = _pageDefinition.UpdatedAt.LocalDateTime.ToString("g");
        SegmentsText.Text = _segments.Count.ToString();
        PointsText.Text = _segments.Sum(segment => segment.Page.Points.Count).ToString();
    }

    private void RenderTags()
    {
        TagsPanel.Children.Clear();
        foreach (var tag in _tags)
        {
            var button = new Button
            {
                Content = $"{tag}  ×",
                Padding = new Thickness(8, 2, 8, 2),
                Tag = tag
            };
            button.Click += RemoveTag_Click;
            TagsPanel.Children.Add(button);
        }
    }

    private async void RemoveTag_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Tag is not string tag)
        {
            return;
        }

        _tags.RemoveAll(candidate => candidate.Equals(tag, StringComparison.OrdinalIgnoreCase));
        RenderTags();
        await SaveMetadataAsync();
    }

    private async void AddTag_Click(object sender, RoutedEventArgs e)
    {
        await AddTagAsync();
    }

    private async void TagBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            e.Handled = true;
            await AddTagAsync();
        }
    }

    private async Task AddTagAsync()
    {
        var entries = TagBox.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        TagBox.Text = string.Empty;
        var changed = false;
        foreach (var tag in entries)
        {
            if (_tags.Any(existing => existing.Equals(tag, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            _tags.Add(tag);
            changed = true;
        }

        if (!changed)
        {
            return;
        }

        RenderTags();
        await SaveMetadataAsync();
    }

    private async void TitleBox_LostFocus(object sender, RoutedEventArgs e)
    {
        await SaveMetadataAsync();
    }

    private async void TitleBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            e.Handled = true;
            await SaveMetadataAsync();
        }
    }

    private async void NotebookBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading
            || _pageDefinition is null
            || NotebookBox.SelectedItem is not ComboBoxItem item)
        {
            return;
        }

        var id = item.Tag?.ToString() ?? "__none";
        if (id == _currentNotebookId)
        {
            return;
        }

        _currentNotebookId = id;
        var notebookId = id == "__none" ? null : id;
        var now = DateTimeOffset.UtcNow;
        _notebooks.MovePage(_pageDefinition.Id, notebookId, now);
        await _notebooks.SaveAsync(PageCatalog.NotebooksPath);
        InfoText.Text = "Notebook updated.";
    }

    private async Task SaveMetadataAsync()
    {
        await _saveLock.WaitAsync();
        try
        {
            if (_loading || _pageDefinition is null)
            {
                return;
            }

            var title = TitleBox.Text.Trim();
            if (title == _pageDefinition.Title.Trim() && TagsMatch())
            {
                return;
            }

            var store = await PageStore.LoadAsync(PageCatalog.PagesPath);
            var page = store.Pages.FirstOrDefault(candidate => candidate.Id == _pageDefinition.Id);
            if (page is null)
            {
                InfoText.Text = "Page not found.";
                return;
            }

            _pageDefinition = store.UpdateMetadata(page, title, _tags, DateTimeOffset.UtcNow);
            await store.SaveAsync(PageCatalog.PagesPath);
            UpdateDetails();
            InfoText.Text = "Page details saved.";
        }
        finally
        {
            _saveLock.Release();
        }
    }

    private bool TagsMatch()
    {
        if (_pageDefinition is null)
        {
            return true;
        }

        var current = _pageDefinition.Tags
            .OrderBy(tag => tag, StringComparer.OrdinalIgnoreCase);
        var next = _tags
            .Where(tag => !string.IsNullOrWhiteSpace(tag))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(tag => tag, StringComparer.OrdinalIgnoreCase);
        return current.SequenceEqual(next, StringComparer.OrdinalIgnoreCase);
    }

    private void Info_Click(object sender, RoutedEventArgs e)
    {
        InfoPanel.Visibility = InfoButton.IsChecked == true
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private async void Back_Click(object sender, RoutedEventArgs e)
    {
        await SaveMetadataAsync();
        if (Frame.CanGoBack)
        {
            Frame.GoBack();
        }
    }

    private async void Edit_Click(object sender, RoutedEventArgs e)
    {
        await SaveMetadataAsync();
        if (_pageId is not null)
        {
            Frame.Navigate(typeof(EditPagePage), _pageId);
        }
    }

    private async void Replay_Click(object sender, RoutedEventArgs e)
    {
        await SaveMetadataAsync();
        if (_pageId is not null)
        {
            Frame.Navigate(typeof(ReplayPage), _pageId);
        }
    }

    private async void Duplicate_Click(object sender, RoutedEventArgs e)
    {
        if (_pageDefinition is null)
        {
            return;
        }

        var store = await PageStore.LoadAsync(PageCatalog.PagesPath);
        var page = store.Pages.FirstOrDefault(candidate => candidate.Id == _pageDefinition.Id);
        if (page is null)
        {
            InfoText.Text = "Page not found.";
            return;
        }

        var copy = store.DuplicatePage(page, DateTimeOffset.UtcNow);
        await EditablePageStore.CopyForPageAsync(
            Path.Combine(PageCatalog.EditablePagesDirectory, $"{page.Id}.json"),
            Path.Combine(PageCatalog.EditablePagesDirectory, $"{copy.Id}.json"),
            copy.Id);
        await store.SaveAsync(PageCatalog.PagesPath);
        Frame.Navigate(typeof(PagePreviewPage), copy.Id);
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (_pageDefinition is null)
        {
            return;
        }

        var dialog = new ContentDialog
        {
            Title = "Delete page?",
            Content = "Delete this page from the library? Segment files are kept.",
            PrimaryButtonText = "Delete",
            CloseButtonText = "Cancel",
            XamlRoot = XamlRoot
        };

        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        var store = await PageStore.LoadAsync(PageCatalog.PagesPath);
        store.DeletePage(_pageDefinition.Id);
        await store.SaveAsync(PageCatalog.PagesPath);
        if (Frame.CanGoBack)
        {
            Frame.GoBack();
        }
        else
        {
            Frame.Navigate(typeof(LibraryPage));
        }
    }

    private async void Export_Click(object sender, RoutedEventArgs e)
    {
        if (!CanExport())
        {
            return;
        }

        var path = Path.Combine(PageCatalog.ExportsDirectory, $"page-{_pageId![..8]}.png");
        await PageRenderer.RenderPageToPngAsync(_segments, 1400, 900, path, _texts);
        InfoText.Text = $"Exported {path}";
    }

    private async void ExportJpeg_Click(object sender, RoutedEventArgs e)
    {
        if (!CanExport())
        {
            return;
        }

        var path = Path.Combine(PageCatalog.ExportsDirectory, $"page-{_pageId![..8]}.jpg");
        await PageRenderer.RenderPageToImageAsync(
            _segments,
            1400,
            1900,
            path,
            CanvasBitmapFileFormat.Jpeg,
            _texts);
        InfoText.Text = $"Exported {path}";
    }

    private void ExportSvg_Click(object sender, RoutedEventArgs e)
    {
        if (!CanExport())
        {
            return;
        }

        var path = Path.Combine(PageCatalog.ExportsDirectory, $"page-{_pageId![..8]}.svg");
        Directory.CreateDirectory(PageCatalog.ExportsDirectory);
        var strokes = StrokeExtractor.Extract(_segments.Select(segment => segment.Page));
        File.WriteAllText(path, SvgExporter.Export(strokes));
        InfoText.Text = $"Exported {path}";
    }

    private async void ExportPdf_Click(object sender, RoutedEventArgs e)
    {
        if (!CanExport())
        {
            return;
        }

        var path = Path.Combine(PageCatalog.ExportsDirectory, $"page-{_pageId![..8]}.pdf");
        await PageRenderer.RenderPageToPdfAsync(_segments, 1400, 1900, path, _texts);
        InfoText.Text = $"Exported {path}";
    }

    private bool CanExport()
    {
        if (_pageId is null || _segments.Count == 0)
        {
            InfoText.Text = "Nothing to export.";
            return false;
        }

        return true;
    }

    private void ZoomIn_Click(object sender, RoutedEventArgs e)
    {
        SetZoom(_zoom + 0.1f);
    }

    private void ZoomOut_Click(object sender, RoutedEventArgs e)
    {
        SetZoom(_zoom - 0.1f);
    }

    private void ZoomFit_Click(object sender, RoutedEventArgs e)
    {
        SetZoom(1f);
    }

    private void SetZoom(float zoom)
    {
        _zoom = Math.Clamp(zoom, 0.25f, 3f);
        ZoomText.Text = $"{_zoom * 100:0}%";
        Canvas.Invalidate();
    }

    private void Canvas_Draw(CanvasControl sender, CanvasDrawEventArgs args)
    {
        PageRenderer.DrawSegments(
            args.DrawingSession,
            (float)sender.ActualWidth,
            (float)sender.ActualHeight,
            _segments,
            _texts,
            _zoom);
    }
}
