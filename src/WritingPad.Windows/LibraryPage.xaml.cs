using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;
using Windows.UI;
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
        if (LibraryNav.SettingsItem is NavigationViewItem settingsItem)
        {
            settingsItem.Content = "Configuration";
        }
        Loaded += LibraryPage_Loaded;
        Unloaded += LibraryPage_Unloaded;
    }

    private async void LibraryPage_Loaded(object sender, RoutedEventArgs e)
    {
        ConnectionStatusService.Current.Changed += OnConnectionStatusChanged;
        BatteryStatusService.Current.Changed += OnBatteryChanged;
        UpdateStatusBar();
        UpdateRepositoryWarning();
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

    private void UpdateRepositoryWarning()
    {
        var warning = RepositoryPaths.StartupWarning;
        RepositoryWarningText.Text = warning ?? string.Empty;
        RepositoryWarningText.Visibility = string.IsNullOrWhiteSpace(warning)
            ? Visibility.Collapsed
            : Visibility.Visible;
    }
    private void UpdateStatusBar()
    {
        var status = ConnectionStatusService.Current.Status;
        var connected = status.IsConnected;
        ConnectionLight.Fill = new SolidColorBrush(
            connected ? Color.FromArgb(255, 46, 125, 50) : Color.FromArgb(255, 150, 150, 150));
        ConnectionStatusText.Text = connected ? "Connected" : "Not connected";

        var reading = BatteryStatusService.Current.Reading;
        if (reading is null)
        {
            BatteryFill.Visibility = Visibility.Collapsed;
            BatteryStatusText.Text = "--";
            return;
        }

        var level = reading.Value.Level;
        BatteryFill.Visibility = Visibility.Visible;
        BatteryFill.Width = Math.Clamp(level / 100.0 * 24.0, 0, 24);
        BatteryFill.Background = new SolidColorBrush(level switch
        {
            <= 15 => Color.FromArgb(255, 198, 40, 40),
            <= 35 => Color.FromArgb(255, 230, 145, 20),
            _ => Color.FromArgb(255, 46, 125, 50)
        });
        BatteryStatusText.Text = $"{level}%";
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
                Detail = $"{page.UpdatedAt.LocalDateTime:MMM d, yyyy} · {segments.Count} segment{(segments.Count == 1 ? string.Empty : "s")}",
                TechnicalDetail = $"{page.UpdatedAt.LocalDateTime:g} | {segments.Count} segments | {catalog.TotalPoints(page)} points{tags}"
            });
        }

        _pageIndex = PageIndex.Build(_allItems.Select(item => item.Page));
        BuildNavigation();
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
        UpdateHeader();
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

    private void BuildNavigation()
    {
        _updatingNotebookFilter = true;
        var selected = _pendingNotebookFilter ?? _notebookFilter;
        LibraryNav.MenuItems.Clear();
        LibraryNav.MenuItems.Add(new NavigationViewItem
        {
            Content = "All Pages",
            Tag = "__all",
            Icon = new SymbolIcon(Symbol.Library)
        });
        LibraryNav.MenuItems.Add(new NavigationViewItem
        {
            Content = "Ungrouped",
            Tag = "__ungrouped",
            Icon = new SymbolIcon(Symbol.List)
        });

        foreach (var notebook in _notebooks.Notebooks.OrderBy(item => item.SortOrder))
        {
            var menu = new MenuFlyout();
            var rename = new MenuFlyoutItem { Text = "Rename notebook" };
            rename.Click += async (_, _) => await RenameNotebookAsync(notebook.Id);
            var delete = new MenuFlyoutItem { Text = "Delete notebook" };
            delete.Click += async (_, _) => await DeleteNotebookAsync(notebook.Id);
            menu.Items.Add(rename);
            menu.Items.Add(delete);

            var moreButton = new Button
            {
                Content = "…",
                Flyout = menu,
                Padding = new Thickness(6, 0, 6, 0),
                Background = null,
                BorderThickness = new Thickness(0)
            };
            ToolTipService.SetToolTip(moreButton, "Notebook actions");
            var content = new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition(),
                    new ColumnDefinition { Width = GridLength.Auto }
                }
            };
            var label = new TextBlock
            {
                Text = notebook.Title,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(moreButton, 1);
            content.Children.Add(label);
            content.Children.Add(moreButton);

            var item = new NavigationViewItem
            {
                Content = content,
                Tag = notebook.Id,
                Icon = new SymbolIcon(Symbol.Folder)
            };
            AutomationProperties.SetName(item, notebook.Title);
            item.ContextFlyout = menu;
            LibraryNav.MenuItems.Add(item);
        }

        var target = LibraryNav.MenuItems
            .OfType<NavigationViewItem>()
            .FirstOrDefault(item => Equals(item.Tag, selected))
            ?? LibraryNav.MenuItems.OfType<NavigationViewItem>().First();
        LibraryNav.SelectedItem = target;
        _notebookFilter = target.Tag?.ToString() ?? "__all";
        _pendingNotebookFilter = null;
        _updatingNotebookFilter = false;
    }

    private void LibraryNav_SelectionChanged(
        NavigationView sender,
        NavigationViewSelectionChangedEventArgs args)
    {
        if (_updatingNotebookFilter)
        {
            return;
        }

        if (args.IsSettingsSelected)
        {
            Frame.Navigate(typeof(ConfigurationPage));
            return;
        }

        if (args.SelectedItem is not NavigationViewItem item)
        {
            return;
        }

        _notebookFilter = item.Tag?.ToString() ?? "__all";
        ClearSelection();
        ApplyFilter();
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

    private async Task RenameNotebookAsync(string notebookId)
    {
        var notebook = _notebooks.Find(notebookId);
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

    private async Task DeleteNotebookAsync(string notebookId)
    {
        var notebook = _notebooks.Find(notebookId);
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
        ShowMoveFlyout(MoveButton, SelectedCards());
    }

    private void ShowMoveFlyout(FrameworkElement anchor, IReadOnlyList<PageCardItem> selected)
    {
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

        flyout.ShowAt(anchor);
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

    private void PageCard_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element
            && element.DataContext is PageCardItem item)
        {
            OpenPage(item);
        }
    }

    private void PagesGrid_GotFocus(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is FrameworkElement element
            && element.DataContext is PageCardItem item)
        {
            ShowCardActions(item);
        }
    }

    private void PagesGrid_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is PageCardItem item)
        {
            OpenPage(item);
        }
    }

    private void PageCard_GotFocus(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element
            && element.DataContext is PageCardItem item)
        {
            ShowCardActions(item);
        }
    }

    private void ShowCardActions(PageCardItem item)
    {
        foreach (var card in PageItems)
        {
            if (card != item && !card.IsSelected)
            {
                card.CheckboxVisibility = Visibility.Collapsed;
            }
        }

        item.CheckboxVisibility = Visibility.Visible;
    }

    private void PageCard_PointerEntered(object sender, PointerRoutedEventArgs e)
    {
        if (sender is FrameworkElement element
            && element.DataContext is PageCardItem item)
        {
            item.CheckboxVisibility = Visibility.Visible;
        }
    }

    private void PageCard_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (sender is FrameworkElement element
            && element.DataContext is PageCardItem item
            && !item.IsSelected
            && !PageItems.Any(card => card.IsSelected))
        {
            item.CheckboxVisibility = Visibility.Collapsed;
        }
    }

    private void PageCard_SelectionChanged(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox checkBox
            && checkBox.DataContext is PageCardItem item)
        {
            item.IsSelected = checkBox.IsChecked == true;
            UpdateSelectionButtons();
        }
    }

    private void PageCardMenu_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement anchor
            || anchor.DataContext is not PageCardItem item)
        {
            return;
        }

        var flyout = new MenuFlyout();
        var open = new MenuFlyoutItem { Text = "Open" };
        open.Click += (_, _) => OpenPage(item);
        var edit = new MenuFlyoutItem { Text = "Edit" };
        edit.Click += (_, _) => EditPage(item);
        var duplicate = new MenuFlyoutItem { Text = "Duplicate" };
        duplicate.Click += async (_, _) => await DuplicatePagesAsync([item]);
        var export = new MenuFlyoutItem { Text = "Export as PNG" };
        export.Click += async (_, _) => await ExportPagesAsync([item]);
        var move = new MenuFlyoutItem { Text = "Move to notebook" };
        move.Click += (_, _) => ShowMoveFlyout(anchor, [item]);
        var delete = new MenuFlyoutItem { Text = "Delete" };
        delete.Click += async (_, _) => await DeletePagesAsync([item]);
        flyout.Items.Add(open);
        flyout.Items.Add(edit);
        flyout.Items.Add(duplicate);
        flyout.Items.Add(export);
        flyout.Items.Add(move);
        flyout.Items.Add(delete);
        flyout.ShowAt(anchor);
    }

    private void EditPage(PageCardItem item)
    {
        Frame.Navigate(typeof(EditPagePage), item.Page.Id);
    }

    private void OpenPage(PageCardItem item)
    {
        Frame.Navigate(typeof(PagePreviewPage), item.Page.Id);
    }

    private IReadOnlyList<PageCardItem> SelectedCards()
    {
        return PageItems.Where(item => item.IsSelected).ToList();
    }

    private void ClearSelection()
    {
        foreach (var item in PageItems)
        {
            item.IsSelected = false;
        }

        UpdateSelectionButtons();
    }

    private void UpdateCheckboxVisibility()
    {
        var hasSelection = PageItems.Any(item => item.IsSelected);
        foreach (var item in PageItems)
        {
            item.CheckboxVisibility = item.IsSelected || hasSelection
                ? Visibility.Visible
                : Visibility.Collapsed;
        }
    }
    private void UpdateHeader()
    {
        var title = _notebookFilter switch
        {
            "__all" => "All Pages",
            "__ungrouped" => "Ungrouped",
            _ => _notebooks.Find(_notebookFilter)?.Title ?? "Notebook"
        };

        HeaderTitleText.Text = title;
        HeaderCountText.Text = PageItems.Count == 1
            ? "1 page"
            : $"{PageItems.Count} pages";
    }

    private void UpdateSelectionButtons()
    {
        var count = PageItems.Count(item => item.IsSelected);
        var visibleCount = PageItems.Count;
        SelectionCommandBar.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
        UpdateCheckboxVisibility();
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

    private async void Duplicate_Click(object sender, RoutedEventArgs e)
    {
        await DuplicatePagesAsync(SelectedCards());
    }

    private async Task DuplicatePagesAsync(IReadOnlyList<PageCardItem> selected)
    {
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
                var copy = store.DuplicatePage(page, DateTimeOffset.UtcNow);
                await EditablePageStore.CopyForPageAsync(
                    Path.Combine(PageCatalog.EditablePagesDirectory, $"{page.Id}.json"),
                    Path.Combine(PageCatalog.EditablePagesDirectory, $"{copy.Id}.json"),
                    copy.Id);
            }
        }

        await store.SaveAsync(PageCatalog.PagesPath);
        await LoadAsync();
    }

    private async void Merge_Click(object sender, RoutedEventArgs e)
    {
        var selected = SelectedCards();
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
        await DeletePagesAsync(SelectedCards());
    }

    private async Task DeletePagesAsync(IReadOnlyList<PageCardItem> selected)
    {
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
        await ExportPagesAsync(SelectedCards());
    }

    private async Task ExportPagesAsync(IReadOnlyList<PageCardItem> selected)
    {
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
        var selectAll = PageItems.Count > 0 && PageItems.All(item => item.IsSelected);
        foreach (var item in PageItems)
        {
            item.IsSelected = !selectAll;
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

public sealed class PageCardItem : INotifyPropertyChanged
{
    private bool _isSelected;
    private Visibility _checkboxVisibility = Visibility.Collapsed;

    public PageDefinition Page { get; set; } = null!;
    public IReadOnlyList<LoadedSegment> Segments { get; set; } = [];
    public BitmapImage Thumbnail { get; set; } = null!;
    public string Title { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
    public string TechnicalDetail { get; set; } = string.Empty;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value)
            {
                return;
            }

            _isSelected = value;
            OnPropertyChanged();
        }
    }

    public Visibility CheckboxVisibility
    {
        get => _checkboxVisibility;
        set
        {
            if (_checkboxVisibility == value)
            {
                return;
            }

            _checkboxVisibility = value;
            OnPropertyChanged();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
