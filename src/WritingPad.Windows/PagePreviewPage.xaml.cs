using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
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

    public PagePreviewPage()
    {
        InitializeComponent();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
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
        TitleBox.Text = page.Title;
        TagsBox.Text = string.Join(", ", page.Tags);
        InfoText.Text =
            $"Page {page.Id[..8]} | {page.UpdatedAt.LocalDateTime:g} | " +
            $"{_segments.Count} segments | {_segments.Sum(segment => segment.Page.Points.Count)} points";
        Canvas.Invalidate();
    }

    private async void SaveMetadata_Click(object sender, RoutedEventArgs e)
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

        var tags = TagsBox.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        _pageDefinition = store.UpdateMetadata(page, TitleBox.Text, tags, DateTimeOffset.UtcNow);
        await store.SaveAsync(PageCatalog.PagesPath);
        InfoText.Text = "Metadata saved.";
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        if (Frame.CanGoBack)
        {
            Frame.GoBack();
        }
    }

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (_pageId is not null)
        {
            Frame.Navigate(typeof(EditPagePage), _pageId);
        }
    }

    private void Replay_Click(object sender, RoutedEventArgs e)
    {
        if (_pageId is not null)
        {
            Frame.Navigate(typeof(ReplayPage), _pageId);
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

    private void Canvas_Draw(CanvasControl sender, CanvasDrawEventArgs args)
    {
        PageRenderer.DrawSegments(
            args.DrawingSession,
            (float)sender.ActualWidth,
            (float)sender.ActualHeight,
            _segments,
            _texts);
    }
}









