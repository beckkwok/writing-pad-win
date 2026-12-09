using System.Collections.ObjectModel;
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;
using WritingPad.Core.Connectivity;
using WritingPad.Core.Editing;
using WritingPad.Core.Pages;

namespace WritingPad_Windows;

public sealed partial class LibraryPage : Page
{
    public ObservableCollection<PageCardItem> PageItems { get; } = [];

    private readonly List<PageCardItem> _allItems = [];
    private PageIndex _pageIndex = PageIndex.Build([]);
    private string _sortMode = "updated";
    private NotebookStore _notebooks = new();
    private string _notebookFilter = "__all";
    private string? _pendingNotebookFilter;
    private bool _updatingNotebookFilter;

    public LibraryPage()
    {
        InitializeComponent();
        SortBox.SelectedIndex = 0;
        Loaded += LibraryPage_Loaded;
        Unloaded += LibraryPage_Unloaded;
    }

    private async void LibraryPage_Loaded(object sender, RoutedEventArgs e)
    {
        ConnectionStatusService.Current.Changed += OnConnectionStatusChanged;
        BatteryStatusService.Current.Changed += OnBatteryChanged;
        UpdateStatusBar();
        await LoadAsync();
    }

    private void LibraryPage_Unloaded(object sender, RoutedEventArgs e)
    {
        ConnectionStatusService.Current.Changed -= OnConnectionStatusChanged;
        BatteryStatusService.Current.Changed -= OnBatteryChanged;
    }

    private void OnConnectionStatusChanged(ConnectionStatus status)
    {
        DispatcherQueue.TryEnqueue(UpdateStatusBar);
    }

    private void OnBatteryChanged()
    {
        DispatcherQueue.TryEnqueue(UpdateStatusBar);
    }

    private void UpdateStatusBar()
    {
        ConnectionStatusText.Text = ConnectionStatusService.Current.Status.Message;
        var reading = BatteryStatusService.Current.Reading;
        if (reading is null)
        {
            BatteryStatusText.Text = "Battery: unknown";
            return;
        }

        var charging = reading.Value.IsCharging switch
        {
            true => " · Charging",
            false => " · Not charging",
            _ => string.Empty
        };
        var updated = BatteryStatusService.Current.UpdatedAt is { } timestamp
            ? $" (last read {timestamp.LocalDateTime:HH:mm})"
            : string.Empty;
        BatteryStatusText.Text = $"Battery: {reading.Value.Level}%{charging}{updated}";
    }

    private async Task LoadAsync()
    {
        InfoText.Text = "Loading pages...";
        PageItems.Clear();
        _allItems.Clear();

        _notebooks = await NotebookStore.LoadAsync(PageCatalog.NotebooksPath);
        var catalog = await PageCatalog.LoadAsync();
        foreach (var page in catalog.Pages.OrderByDescending(page => page.UpdatedAt))
        {
            var segments = catalog.Resolve(page);
            var texts = await catalog.ResolveTextsAsync(page);
            if (segments.Count == 0)
            {
                continue;
            }

            var thumbnailPath = Path.Combine(PageCatalog.ThumbnailsDirectory, $"{page.Id}.png");
            var thumbnailFile = new FileInfo(thumbnailPath);
            if (!thumbnailFile.Exists
                || thumbnailFile.LastWriteTimeUtc < page.UpdatedAt.UtcDateTime)
            {
                if (thumbnailFile.Exists)
                {
                    thumbnailFile.Delete();
                }

                await PageRenderer.RenderPageToPngAsync(segments, 520, 360, thumbnailPath, texts);
            }

            var thumbnail = new BitmapImage(new Uri(thumbnailPath))
            {
                CreateOptions = BitmapCreateOptions.IgnoreImageCache
            };
            var title = string.IsNullOrWhiteSpace(page.Title)
                ? $"Page {page.Id[..8]}"
                : page.Title;
            var tags = page.Tags.Count == 0
                ? string.Empty
                : $" | tags: {string.Join(", ", page.Tags)}";
            _allItems.Add(new PageCardItem
            {
                Page = page,
                Segments = segments,
                Thumbnail = thumbnail,
                Title = title,
                Detail = $"{page.UpdatedAt.LocalDateTime:g} | {segments.Count} segments | {catalog.TotalPoints(page)} points{tags}"
            });
        }

        _pageIndex = PageIndex.Build(_allItems.Select(item => item.Page));
        BuildNotebookFilter();
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        var query = SearchBox.Text.Trim();
        var matchingIds = query.Length == 0
            ? null
            : _pageIndex.Search(query).Select(page => page.Id).ToHashSet(StringComparer.Ordinal);
        var filtered = _allItems
            .Where(item => MatchesNotebook(item.Page.Id))
            .Where(item => matchingIds is null || matchingIds.Contains(item.Page.Id))
            .ToList();
        var sorted = _sortMode switch
        {
            "created" => filtered.OrderByDescending(item => item.Page.CreatedAt),
            "title" => filtered.OrderBy(item => item.Title, StringComparer.OrdinalIgnoreCase),
            _ => filtered.OrderByDescending(item => item.Page.UpdatedAt)
        };

        PageItems.Clear();
        foreach (var item in sorted)
        {
            PageItems.Add(item);
        }

        InfoText.Text = $"{PageItems.Count} of {_allItems.Count} pages";
        EmptyText.Visibility = PageItems.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        PagesGrid.Visibility = PageItems.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        UpdateSelectionButtons();
    }

    private bool MatchesNotebook(string pageId)
    {
        if (_notebookFilter == "__all")
        {
            return true;
        }

        var notebook = _notebooks.FindByPage(pageId);
        return _notebookFilter == "__ungrouped"
            ? notebook is null
            : notebook?.Id == _notebookFilter;
    }

    private void BuildNotebookFilter()
    {
        _updatingNotebookFilter = true;
        var selected = _pendingNotebookFilter ?? _notebookFilter;
        NotebookFilterBox.Items.Clear();
        NotebookFilterBox.Items.Add(new ComboBoxItem { Content = "All Pages", Tag = "__all" });
        NotebookFilterBox.Items.Add(new ComboBoxItem { Content = "Ungrouped", Tag = "__ungrouped" });
        foreach (var notebook in _notebooks.Notebooks.OrderBy(item => item.SortOrder))
        {
            NotebookFilterBox.Items.Add(new ComboBoxItem
            {
                Content = notebook.Title,
                Tag = notebook.Id
            });
        }

        var item = NotebookFilterBox.Items
            .OfType<ComboBoxItem>()
            .FirstOrDefault(candidate => Equals(candidate.Tag, selected))
            ?? NotebookFilterBox.Items.OfType<ComboBoxItem>().First();
        NotebookFilterBox.SelectedItem = item;
        _notebookFilter = item.Tag?.ToString() ?? "__all";
        _pendingNotebookFilter = null;
        _updatingNotebookFilter = false;
        UpdateNotebookButtons();
    }

    private void NotebookFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updatingNotebookFilter || NotebookFilterBox.SelectedItem is not ComboBoxItem item)
        {
            return;
        }

        _notebookFilter = item.Tag?.ToString() ?? "__all";
        UpdateNotebookButtons();
        ApplyFilter();
    }

    private void UpdateNotebookButtons()
    {
        var isSpecificNotebook = _notebookFilter != "__all"
            && _notebookFilter != "__ungrouped";
        RenameNotebookButton.IsEnabled = isSpecificNotebook;
        DeleteNotebookButton.IsEnabled = isSpecificNotebook;
    }

    private async void NewNotebook_Click(object sender, RoutedEventArgs e)
    {
        var nameBox = new TextBox { PlaceholderText = "Notebook name" };
        var dialog = new ContentDialog
        {
            Title = "New notebook",
            Content = nameBox,
            PrimaryButtonText = "Create",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = XamlRoot
        };

        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        try
        {
            var notebook = _notebooks.Create(nameBox.Text, DateTimeOffset.UtcNow);
            await _notebooks.SaveAsync(PageCatalog.NotebooksPath);
            _pendingNotebookFilter = notebook.Id;
            await LoadAsync();
        }
        catch (Exception exception)
        {
            InfoText.Text = exception.Message;
        }
    }

    private async void RenameNotebook_Click(object sender, RoutedEventArgs e)
    {
        var notebook = _notebooks.Find(_notebookFilter);
        if (notebook is null)
        {
            return;
        }

        var nameBox = new TextBox { Text = notebook.Title };
        var dialog = new ContentDialog
        {
            Title = "Rename notebook",
            Content = nameBox,
            PrimaryButtonText = "Rename",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = XamlRoot
        };

        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        try
        {
            _notebooks.Rename(notebook.Id, nameBox.Text, DateTimeOffset.UtcNow);
            await _notebooks.SaveAsync(PageCatalog.NotebooksPath);
            _pendingNotebookFilter = notebook.Id;
            await LoadAsync();
        }
        catch (Exception exception)
        {
            InfoText.Text = exception.Message;
        }
    }

    private async void DeleteNotebook_Click(object sender, RoutedEventArgs e)
    {
        var notebook = _notebooks.Find(_notebookFilter);
        if (notebook is null)
        {
            return;
        }

        var dialog = new ContentDialog
        {
            Title = "Delete notebook?",
            Content = $"Delete \"{notebook.Title}\"? Its pages will remain in the library as ungrouped.",
            PrimaryButtonText = "Delete",
            CloseButtonText = "Cancel",
            XamlRoot = XamlRoot
        };

        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        _notebooks.Delete(notebook.Id);
        await _notebooks.SaveAsync(PageCatalog.NotebooksPath);
        _pendingNotebookFilter = "__all";
        await LoadAsync();
    }

    private void Move_Click(object sender, RoutedEventArgs e)
    {
        var selected = PagesGrid.SelectedItems.OfType<PageCardItem>().ToList();
        if (selected.Count == 0)
        {
            return;
        }

        var flyout = new MenuFlyout();
        var ungrouped = new MenuFlyoutItem { Text = "Ungrouped", Tag = null };
        ungrouped.Click += async (_, _) => await MoveSelectedAsync(selected, null);
        flyout.Items.Add(ungrouped);
        foreach (var notebook in _notebooks.Notebooks.OrderBy(item => item.SortOrder))
        {
            var item = new MenuFlyoutItem { Text = notebook.Title, Tag = notebook.Id };
            item.Click += async (_, _) => await MoveSelectedAsync(selected, notebook.Id);
            flyout.Items.Add(item);
        }

        flyout.ShowAt(MoveButton);
    }

    private async Task MoveSelectedAsync(
        IReadOnlyList<PageCardItem> selected,
        string? notebookId)
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var item in selected)
        {
            _notebooks.MovePage(item.Page.Id, notebookId, now);
        }

        await _notebooks.SaveAsync(PageCatalog.NotebooksPath);
        await LoadAsync();
    }

    private void Search_TextChanged(object sender, TextChangedEventArgs e)
    {
        ApplyFilter();
    }

    private void Sort_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SortBox.SelectedItem is ComboBoxItem item)
        {
            _sortMode = item.Tag?.ToString() ?? "updated";
            ApplyFilter();
        }
    }

    private async void Reload_Click(object sender, RoutedEventArgs e)
    {
        await LoadAsync();
    }

    private void LiveMode_Click(object sender, RoutedEventArgs e)
    {
        Frame.Navigate(typeof(LiveModePage));
    }

    private void PagesGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateSelectionButtons();
    }

    private void PagesGrid_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if (PagesGrid.SelectedItems.Count == 1
            && PagesGrid.SelectedItems[0] is PageCardItem item)
        {
            e.Handled = true;
            Frame.Navigate(typeof(PagePreviewPage), item.Page.Id);
        }
    }

    private void UpdateSelectionButtons()
    {
        var count = PagesGrid.SelectedItems.Count;
        var visibleCount = PageItems.Count;
        OpenButton.IsEnabled = count == 1;
        DuplicateButton.IsEnabled = count > 0;
        MergeButton.IsEnabled = count >= 2;
        DeleteButton.IsEnabled = count > 0;
        ExportButton.IsEnabled = count > 0;
        MoveButton.IsEnabled = count > 0;
        SelectAllButton.IsEnabled = visibleCount > 0;
        SelectAllButton.Content = visibleCount > 0 && count >= visibleCount
            ? "Select none"
            : "Select all";
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        if (PagesGrid.SelectedItems.Count == 1 && PagesGrid.SelectedItems[0] is PageCardItem item)
        {
            Frame.Navigate(typeof(PagePreviewPage), item.Page.Id);
        }
    }

    private async void Duplicate_Click(object sender, RoutedEventArgs e)
    {
        var selected = PagesGrid.SelectedItems.OfType<PageCardItem>().ToList();
        if (selected.Count == 0)
        {
            return;
        }

        var store = await PageStore.LoadAsync(PageCatalog.PagesPath);
        foreach (var item in selected)
        {
            var page = store.Pages.FirstOrDefault(candidate => candidate.Id == item.Page.Id);
            if (page is not null)
            {
                store.DuplicatePage(page, DateTimeOffset.UtcNow);
            }
        }

        await store.SaveAsync(PageCatalog.PagesPath);
        await LoadAsync();
    }

    private async void Merge_Click(object sender, RoutedEventArgs e)
    {
        var selected = PagesGrid.SelectedItems
            .OfType<PageCardItem>()
            .OrderBy(item => PageItems.IndexOf(item))
            .ToList();
        if (selected.Count < 2)
        {
            return;
        }

        var store = await PageStore.LoadAsync(PageCatalog.PagesPath);
        var pages = selected
            .Select(item => store.Pages.FirstOrDefault(candidate => candidate.Id == item.Page.Id))
            .Where(page => page is not null)
            .Cast<PageDefinition>()
            .ToList();
        if (pages.Count < 2)
        {
            InfoText.Text = "Could not load the selected pages.";
            return;
        }

        var merged = store.MergePages(pages, DateTimeOffset.UtcNow);
        await store.SaveAsync(PageCatalog.PagesPath);
        await LoadAsync();
        InfoText.Text = $"Merged {pages.Count} pages into {merged.Id[..8]}";
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        var selected = PagesGrid.SelectedItems.OfType<PageCardItem>().ToList();
        if (selected.Count == 0)
        {
            return;
        }

        var dialog = new ContentDialog
        {
            Title = "Delete pages?",
            Content = $"Delete {selected.Count} page(s) from the library? Segment files are kept.",
            PrimaryButtonText = "Delete",
            CloseButtonText = "Cancel",
            XamlRoot = XamlRoot
        };

        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        var store = await PageStore.LoadAsync(PageCatalog.PagesPath);
        foreach (var item in selected)
        {
            store.DeletePage(item.Page.Id);
        }

        await store.SaveAsync(PageCatalog.PagesPath);
        await LoadAsync();
    }

    private async void ExportSelected_Click(object sender, RoutedEventArgs e)
    {
        var selected = PagesGrid.SelectedItems.OfType<PageCardItem>().ToList();
        if (selected.Count == 0)
        {
            return;
        }

        foreach (var item in selected)
        {
            var path = Path.Combine(
                PageCatalog.ExportsDirectory,
                $"page-{item.Page.Id[..8]}.png");
            var editable = await EditablePageStore.LoadAsync(
                Path.Combine(PageCatalog.EditablePagesDirectory, $"{item.Page.Id}.json"));
            await PageRenderer.RenderPageToPngAsync(
                item.Segments,
                1400,
                900,
                path,
                editable?.Texts);
        }

        InfoText.Text = $"Exported {selected.Count} page(s)";
    }

    private void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        if (PageItems.Count > 0 && PagesGrid.SelectedItems.Count >= PageItems.Count)
        {
            PagesGrid.SelectedItems.Clear();
        }
        else
        {
            PagesGrid.SelectAll();
        }

        UpdateSelectionButtons();
    }

    private async void Sync_Click(object sender, RoutedEventArgs e)
    {
        if (!ulong.TryParse(
                SlateAddressBox.Text.Replace(":", string.Empty),
                NumberStyles.HexNumber,
                CultureInfo.InvariantCulture,
                out var address))
        {
            InfoText.Text = "Invalid Slate Bluetooth address.";
            ConnectionStatusService.Current.Set(
                ConnectionStatus.Failed(ConnectionFailureReason.ConnectFailed) with
                {
                    Message = "Invalid Slate Bluetooth address."
                });
            return;
        }

        SyncButton.IsEnabled = false;
        SyncProgress.IsActive = true;
        var service = new SlateSyncService();
        service.StatusChanged += message =>
            DispatcherQueue.TryEnqueue(() => InfoText.Text = message);
        service.StateChanged += status =>
            DispatcherQueue.TryEnqueue(() => ConnectionStatusService.Current.Set(status));
        service.BatteryChanged += reading =>
            DispatcherQueue.TryEnqueue(() => BatteryStatusService.Current.Set(reading));

        try
        {
            var result = await service.SyncAllAsync(address);
            BatteryStatusService.Current.Set(result.Battery);
            var pageStore = await PageStore.LoadAsync(PageCatalog.PagesPath);
            var reviewSegments = result.Segments
                .Where(segment => pageStore.FindPageForSegment(segment.Id) is null)
                .ToList();
            if (reviewSegments.Count > 0)
            {
                ConnectionStatusService.Current.Reset();
                Frame.Navigate(
                    typeof(MainPage),
                    new SyncReviewRequest(reviewSegments.Select(segment => segment.Id).ToList()));
                return;
            }

            await LoadAsync();
            InfoText.Text =
                $"Sync complete | {result.Imported} imported, " +
                $"{result.Skipped} already present, {result.Failed} failed";
            ConnectionStatusService.Current.Reset();
        }
        catch (SlateSyncException exception)
        {
            await LoadAsync();
            InfoText.Text = exception.Message;
            ConnectionStatusService.Current.Set(
                ConnectionStatus.Failed(exception.Reason) with
                {
                    Message = exception.Message
                });
        }
        catch (OperationCanceledException)
        {
            InfoText.Text = "Sync cancelled.";
            ConnectionStatusService.Current.Reset();
        }
        catch (Exception exception)
        {
            await LoadAsync();
            InfoText.Text = exception.Message;
            ConnectionStatusService.Current.Set(
                ConnectionStatus.Failed(ConnectionFailureReason.SyncFailed) with
                {
                    Message = exception.Message
                });
        }
        finally
        {
            SyncButton.IsEnabled = true;
            SyncProgress.IsActive = false;
        }
    }
}

public sealed class PageCardItem
{
    public PageDefinition Page { get; set; } = null!;
    public IReadOnlyList<LoadedSegment> Segments { get; set; } = [];
    public BitmapImage Thumbnail { get; set; } = null!;
    public string Title { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
}
