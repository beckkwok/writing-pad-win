using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Text;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Windows.Foundation;
using Windows.System;
using Windows.UI;
using Windows.UI.Text;
using WritingPad.Core.Editing;
using WritingPad.Core.Live;
using WritingPad.Core.Pages;
using WritingPad.Core.Recorded;

namespace WritingPad_Windows;

public sealed partial class EditPagePage : Page
{
    private const int RawMaxX = 29700;
    private const int RawMaxY = 21600;
    private const double NoteWidth = RawMaxY;
    private const double NoteHeight = RawMaxX;

    private static readonly Color InkColor = Color.FromArgb(255, 24, 72, 140);
    private static readonly Color SelectedColor = Color.FromArgb(255, 198, 80, 24);
    private static readonly Color BorderColor = Color.FromArgb(255, 210, 210, 210);
    private static readonly Color SelectionColor = Color.FromArgb(180, 24, 72, 140);
    private static readonly Color LassoColor = Color.FromArgb(255, 40, 160, 80);
    private static readonly Color EraserColor = Color.FromArgb(180, 200, 40, 40);

    private readonly HashSet<int> _selected = [];
    private readonly Stack<EditablePageDocument> _undo = [];
    private readonly Stack<EditablePageDocument> _redo = [];
    private readonly List<(EditableLayerRecord Layer, EditableStrokeRecord Stroke)> _strokeRefs = [];
    private readonly List<Point> _lassoPoints = [];
    private readonly List<Point> _eraserPoints = [];
    private readonly List<RecordedPoint> _penPoints = [];
    private double _textFontSize = 1200;
    private string _textColor = "#FF18488C";
    private bool _textIsBold;
    private bool _textIsItalic;
    private bool _updatingTextFormat;
    private bool _inlineEditActive;
    private string? _inlineTextId;
    private SelectionPoint _inlineTextPoint;
    private ComboBox? PopupTextSizePresetBox;
    private NumberBox? PopupTextSizeBox;
    private ToggleButton? TextBoldToggle;
    private ToggleButton? TextItalicToggle;
    private Flyout? TextFormatFlyout;

    private PageDefinition? _page;
    private EditablePageDocument? _document;
    private EditableLayerRecord? _layerClipboard;
    private List<EditableStrokeRecord>? _strokeClipboard;
    private readonly SemaphoreSlim _historySaveLock = new(1, 1);
    private string? _historyPath;
    private const int MaxHistorySize = 50;
    private string? _selectedLayerId;
    private List<EditableStroke> _strokes = [];
    private bool _penDrawing;
    private bool _draggingText;
    private bool _textEditStarted;
    private double _textDragOffsetX;
    private double _textDragOffsetY;
    private string? _selectedTextId;
    private bool _dragging;
    private bool _erasing;
    private bool _movingSelection;
    private bool _scalingSelection;
    private bool _rotatingSelection;
    private double _transformStartDistance;
    private double _transformStartAngle;
    private SelectionPoint _transformCenter;
    private bool _hasSelectionRect;
    private Point _dragStart;
    private Point _dragCurrent;
    private Point _moveStartNote;
    private Vector2 _moveDelta;

    public EditPagePage()
    {
        InitializeComponent();
        _updatingTextFormat = true;
        TextSizePresetBox.SelectedIndex = 1;
        TextSizeBox.Value = _textFontSize;
        TextColorBox.SelectedIndex = 0;
        _updatingTextFormat = false;
        Unloaded += async (_, _) => await SaveHistoryAsync();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        var pageId = e.Parameter as string;
        if (string.IsNullOrWhiteSpace(pageId))
        {
            InfoText.Text = "No page selected.";
            return;
        }

        var catalog = await PageCatalog.LoadAsync();
        _page = catalog.Pages.FirstOrDefault(page => page.Id == pageId);
        if (_page is null)
        {
            InfoText.Text = "Page not found.";
            return;
        }

        var segments = catalog.Resolve(_page);
        var editablePath = Path.Combine(PageCatalog.EditablePagesDirectory, $"{_page.Id}.json");
        _document = await EditablePageStore.LoadAsync(editablePath)
            ?? EditablePageFactory.FromPages(_page.Id, segments.Select(segment => segment.Page));
        _historyPath = Path.Combine(PageCatalog.EditHistoryDirectory, $"{_page.Id}.json");
        await LoadHistoryAsync();
        RebuildStrokes();
        RefreshLayerList();
        UpdateButtons();
        UpdateInfo();
        Canvas.Invalidate();
    }

    private async void Back_Click(object sender, RoutedEventArgs e)
    {
        await CommitInlineTextAsync();
        if (Frame.CanGoBack)
        {
            Frame.GoBack();
        }
    }

    private void Undo_Click(object sender, RoutedEventArgs e)
    {
        if (_undo.Count == 0 || _document is null)
        {
            return;
        }

        _redo.Push(_document.DeepClone());
        TrimHistory(_redo);
        _document = _undo.Pop();
        RebuildStrokes();
        RefreshLayerList();
        UpdateButtons();
        UpdateInfo();
        Canvas.Invalidate();
    }

    private void Redo_Click(object sender, RoutedEventArgs e)
    {
        if (_redo.Count == 0 || _document is null)
        {
            return;
        }

        _undo.Push(_document.DeepClone());
        TrimHistory(_undo);
        _document = _redo.Pop();
        RebuildStrokes();
        RefreshLayerList();
        UpdateButtons();
        UpdateInfo();
        Canvas.Invalidate();
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (TextButton.IsChecked == true && _selectedTextId is not null)
        {
            DeleteSelectedText();
            return;
        }

        if (_selected.Count == 0 || _document is null)
        {
            return;
        }

        _undo.Push(_document.DeepClone());
        _redo.Clear();
        var ids = _selected
            .Where(index => index >= 0 && index < _strokeRefs.Count)
            .Select(index => _strokeRefs[index].Stroke.Id)
            .ToHashSet(StringComparer.Ordinal);
        foreach (var layer in _document.Layers)
        {
            layer.Strokes.RemoveAll(stroke => ids.Contains(stroke.Id));
        }

        RebuildStrokes();
        RefreshLayerList();
        UpdateButtons();
        UpdateInfo();
        Canvas.Invalidate();
    }

    private void RefreshLayerList(string? selectLayerId = null)
    {
        var items = _document is null
            ? []
            : _document.Layers
                .OrderBy(layer => layer.SortOrder)
                .Select(layer => new LayerListItem(layer)
                {
                    DisplayName = $"{layer.Name} ({layer.Strokes.Count}){(layer.IsVisible ? string.Empty : " - hidden")}"
                })
                .ToList();
        LayerList.ItemsSource = items;
        var targetId = selectLayerId ?? _selectedLayerId;
        var selected = items.FirstOrDefault(item => item.Layer.Id == targetId)
            ?? items.FirstOrDefault();
        LayerList.SelectedItem = selected;
        _selectedLayerId = selected?.Layer.Id;
        UpdateLayerButtons();
        ScheduleHistorySave();
    }

    private void LayerList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selectedLayerId = (LayerList.SelectedItem as LayerListItem)?.Layer.Id;
        UpdateLayerButtons();
    }

    private void UpdateLayerButtons()
    {
        var layer = _document?.Layers.FirstOrDefault(item => item.Id == _selectedLayerId);
        var index = layer is null || _document is null
            ? -1
            : _document.Layers.OrderBy(item => item.SortOrder).ToList().FindIndex(item => item.Id == layer.Id);
        var count = _document?.Layers.Count ?? 0;
        DeleteLayerButton.IsEnabled = layer is not null;
        MoveLayerUpButton.IsEnabled = index > 0;
        MoveLayerDownButton.IsEnabled = index >= 0 && index < count - 1;
        MergeLayerButton.IsEnabled = index > 0;
        SplitLayerButton.IsEnabled = layer is not null && layer.Strokes.Count >= 2;
        CopyLayerButton.IsEnabled = layer is not null;
        PasteLayerButton.IsEnabled = _layerClipboard is not null;
    }

    private void Layers_Click(object sender, RoutedEventArgs e)
    {
        var visible = LayersPanel.Visibility != Visibility.Visible;
        LayersPanel.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        LayersText.Text = visible ? "Layers" : "Show layers";
    }

    private void LayerVisibility_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton toggle
            || toggle.DataContext is not LayerListItem item
            || _document is null
            || !BeginLayerEdit())
        {
            return;
        }

        if (!LayerOperations.ToggleVisibility(_document, item.Layer.Id))
        {
            _undo.Pop();
            return;
        }

        AfterLayerChange(item.Layer.Id);
    }

    private void TextSizePresetBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updatingTextFormat
            || TextSizePresetBox.SelectedItem is not ComboBoxItem item
            || !double.TryParse(item.Tag?.ToString(), out var size))
        {
            return;
        }

        SetTextFontSize(size);
    }

    private void TextSizeBox_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (_updatingTextFormat || double.IsNaN(args.NewValue))
        {
            return;
        }

        SetTextFontSize(args.NewValue);
    }

    private void PopupTextSizePresetBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updatingTextFormat
            || PopupTextSizePresetBox?.SelectedItem is not ComboBoxItem item
            || !double.TryParse(item.Tag?.ToString(), out var size))
        {
            return;
        }

        SetTextFontSize(size);
    }

    private void PopupTextSizeBox_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (_updatingTextFormat || double.IsNaN(args.NewValue))
        {
            return;
        }

        SetTextFontSize(args.NewValue);
    }

    private void SetTextFontSize(double size)
    {
        EnsureTextFormatPopup();
        _textFontSize = size;
        _updatingTextFormat = true;
        TextSizeBox.Value = size;
        PopupTextSizeBox!.Value = size;
        var matching = TextSizePresetBox.Items
            .OfType<ComboBoxItem>()
            .FirstOrDefault(item => item.Tag?.ToString() == size.ToString("0"));
        TextSizePresetBox.SelectedItem = matching;
        var popupMatching = PopupTextSizePresetBox!.Items
            .OfType<ComboBoxItem>()
            .FirstOrDefault(item => item.Tag?.ToString() == size.ToString("0"));
        PopupTextSizePresetBox.SelectedItem = popupMatching;
        _updatingTextFormat = false;
        ApplyTextFormatToSelection();
    }

    private void TextColorBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updatingTextFormat
            || TextColorBox.SelectedItem is not ComboBoxItem item)
        {
            return;
        }

        _textColor = item.Tag?.ToString() ?? "#FF18488C";
        ApplyTextFormatToSelection();
    }

    private void TextBold_Click(object sender, RoutedEventArgs e)
    {
        _textIsBold = TextBoldToggle?.IsChecked == true;
        ApplyTextFormatToSelection();
    }

    private void TextItalic_Click(object sender, RoutedEventArgs e)
    {
        _textIsItalic = TextItalicToggle?.IsChecked == true;
        ApplyTextFormatToSelection();
    }

    private void ApplyTextFormatToSelection()
    {
        if (_document is null || _selectedTextId is null)
        {
            return;
        }

        var text = _document.Texts.FirstOrDefault(item => item.Id == _selectedTextId);
        if (text is null
            || (text.FontSize == _textFontSize
                && text.Color.Equals(_textColor, StringComparison.OrdinalIgnoreCase)
                && text.IsBold == _textIsBold
                && text.IsItalic == _textIsItalic))
        {
            return;
        }

        if (!BeginLayerEdit())
        {
            return;
        }

        var index = _document.Texts.FindIndex(item => item.Id == text.Id);
        _document.Texts[index] = text with
        {
            FontSize = _textFontSize,
            Color = _textColor,
            IsBold = _textIsBold,
            IsItalic = _textIsItalic
        };
        UpdateInfo();
        Canvas.Invalidate();
    }

    private void SyncTextFormatControls(EditableTextRecord? text)
    {
        EnsureTextFormatPopup();
        _updatingTextFormat = true;
        _textFontSize = text?.FontSize ?? 1200;
        _textColor = text?.Color ?? "#FF18488C";
        _textIsBold = text?.IsBold ?? false;
        _textIsItalic = text?.IsItalic ?? false;
        TextSizeBox.Value = _textFontSize;
        PopupTextSizeBox!.Value = _textFontSize;
        var preset = TextSizePresetBox.Items
            .OfType<ComboBoxItem>()
            .FirstOrDefault(item => item.Tag?.ToString() == _textFontSize.ToString("0"));
        TextSizePresetBox.SelectedItem = preset;
        var popupPreset = PopupTextSizePresetBox!.Items
            .OfType<ComboBoxItem>()
            .FirstOrDefault(item => item.Tag?.ToString() == _textFontSize.ToString("0"));
        PopupTextSizePresetBox.SelectedItem = popupPreset;
        TextColorBox.SelectedItem = TextColorBox.Items
            .OfType<ComboBoxItem>()
            .FirstOrDefault(item => string.Equals(
                item.Tag?.ToString(),
                _textColor,
                StringComparison.OrdinalIgnoreCase));
        TextBoldToggle!.IsChecked = _textIsBold;
        TextItalicToggle!.IsChecked = _textIsItalic;
        _updatingTextFormat = false;
    }
    private void EnsureTextFormatPopup()
    {
        if (TextFormatFlyout is not null)
        {
            return;
        }

        PopupTextSizePresetBox = new ComboBox { Width = 76 };
        PopupTextSizePresetBox.Items.Add(new ComboBoxItem { Content = "S", Tag = "800" });
        PopupTextSizePresetBox.Items.Add(new ComboBoxItem { Content = "M", Tag = "1200" });
        PopupTextSizePresetBox.Items.Add(new ComboBoxItem { Content = "L", Tag = "1600" });
        PopupTextSizePresetBox.Items.Add(new ComboBoxItem { Content = "XL", Tag = "2200" });
        PopupTextSizePresetBox.SelectionChanged += PopupTextSizePresetBox_SelectionChanged;

        PopupTextSizeBox = new NumberBox
        {
            Width = 96,
            Minimum = 400,
            Maximum = 3200,
            SmallChange = 100,
            Value = _textFontSize
        };
        PopupTextSizeBox.ValueChanged += PopupTextSizeBox_ValueChanged;

        TextBoldToggle = new ToggleButton { Content = "B" };
        TextBoldToggle.Click += TextBold_Click;
        TextItalicToggle = new ToggleButton { Content = "I" };
        TextItalicToggle.Click += TextItalic_Click;

        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        panel.Children.Add(PopupTextSizePresetBox);
        panel.Children.Add(PopupTextSizeBox);
        panel.Children.Add(TextBoldToggle);
        panel.Children.Add(TextItalicToggle);
        TextFormatFlyout = new Flyout
        {
            Content = panel,
            OverlayInputPassThroughElement = SelectionPill
        };
        var editButton = new Button { Content = "Edit" };
        editButton.Click += (_, _) =>
        {
            var selected = _selectedTextId is null
                ? null
                : _document?.Texts.FirstOrDefault(text => text.Id == _selectedTextId);
            if (selected is not null)
            {
                BeginInlineTextEdit(selected, new SelectionPoint(selected.X, selected.Y));
            }
        };
        panel.Children.Add(editButton);
    }

    private void UpdateTextFormatPopup()
    {
        if (_selectedTextId is null
            || _document is null
            || TextButton.IsChecked != true
            || _dragging
            || _inlineEditActive)
        {
            TextFormatFlyout?.Hide();
            return;
        }

        var text = _document.Texts.FirstOrDefault(item => item.Id == _selectedTextId);
        if (text is null || Canvas.ActualWidth <= 0 || Canvas.ActualHeight <= 0)
        {
            TextFormatFlyout?.Hide();
            return;
        }

        EnsureTextFormatPopup();
        if (TextFormatFlyout!.IsOpen)
        {
            return;
        }

        var (scale, offsetX, offsetY) = GetTransform((float)Canvas.ActualWidth, (float)Canvas.ActualHeight);
        var x = offsetX + ((float)text.X * scale);
        var y = offsetY + ((float)(text.Y + (text.FontSize * 1.2)) * scale) + 8;
        TextFormatFlyout.ShowAt(
            Canvas,
            new FlyoutShowOptions
            {
                Placement = FlyoutPlacementMode.BottomEdgeAlignedLeft,
                Position = new Point(x, y)
            });
    }
    private bool BeginLayerEdit()
    {
        if (_document is null)
        {
            return false;
        }

        _undo.Push(_document.DeepClone());
        TrimHistory(_undo);
        _redo.Clear();
        return true;
    }

    private void AddLayer_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null || !BeginLayerEdit())
        {
            return;
        }

        var layer = LayerOperations.AddLayer(_document, $"Layer {_document.Layers.Count + 1}");
        AfterLayerChange(layer.Id);
    }

    private void DeleteLayer_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null || _selectedLayerId is null || !BeginLayerEdit())
        {
            return;
        }

        LayerOperations.DeleteLayer(_document, _selectedLayerId);
        _selectedLayerId = null;
        AfterLayerChange();
    }

    private void MoveLayerUp_Click(object sender, RoutedEventArgs e)
    {
        MoveSelectedLayer(-1);
    }

    private void MoveLayerDown_Click(object sender, RoutedEventArgs e)
    {
        MoveSelectedLayer(1);
    }

    private void MoveSelectedLayer(int delta)
    {
        if (_document is null || _selectedLayerId is null || !BeginLayerEdit())
        {
            return;
        }

        if (!LayerOperations.MoveLayer(_document, _selectedLayerId, delta))
        {
            _undo.Pop();
            return;
        }

        AfterLayerChange(_selectedLayerId);
    }

    private void MergeLayer_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null || _selectedLayerId is null || !BeginLayerEdit())
        {
            return;
        }

        if (!LayerOperations.MergeWithPrevious(_document, _selectedLayerId))
        {
            _undo.Pop();
            return;
        }

        AfterLayerChange();
    }

    private void SplitLayer_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null || _selectedLayerId is null || !BeginLayerEdit())
        {
            return;
        }

        var layer = _document.Layers.FirstOrDefault(item => item.Id == _selectedLayerId);
        if (layer is null || !LayerOperations.SplitLayer(_document, layer.Id, layer.Strokes.Count / 2))
        {
            _undo.Pop();
            return;
        }

        AfterLayerChange(layer.Id);
    }

    private void CopyLayer_Click(object sender, RoutedEventArgs e)
    {
        var layer = _document?.Layers.FirstOrDefault(item => item.Id == _selectedLayerId);
        if (layer is null)
        {
            return;
        }

        _layerClipboard = LayerOperations.CloneLayer(layer);
        InfoText.Text = $"Copied layer \"{layer.Name}\".";
        UpdateLayerButtons();
    }

    private void PasteLayer_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null || _layerClipboard is null || !BeginLayerEdit())
        {
            return;
        }

        var layer = LayerOperations.PasteLayer(_document, _layerClipboard);
        AfterLayerChange(layer.Id);
    }

    private void ToggleVisibility_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null || _selectedLayerId is null || !BeginLayerEdit())
        {
            return;
        }

        if (!LayerOperations.ToggleVisibility(_document, _selectedLayerId))
        {
            _undo.Pop();
            return;
        }

        AfterLayerChange(_selectedLayerId);
    }

    private void AfterLayerChange(string? selectLayerId = null)
    {
        RebuildStrokes();
        RefreshLayerList(selectLayerId);
        UpdateButtons();
        UpdateInfo();
        Canvas.Invalidate();
    }

    private async Task LoadHistoryAsync()
    {
        if (_historyPath is null || _page is null)
        {
            return;
        }

        try
        {
            var history = await EditHistoryStore.LoadAsync(_historyPath);
            _undo.Clear();
            _redo.Clear();
            if (history is null || history.PageId != _page.Id)
            {
                return;
            }

            foreach (var snapshot in history.Undo.AsEnumerable().Reverse())
            {
                _undo.Push(snapshot);
            }

            foreach (var snapshot in history.Redo.AsEnumerable().Reverse())
            {
                _redo.Push(snapshot);
            }

            TrimHistory(_undo);
            TrimHistory(_redo);
        }
        catch (Exception exception)
        {
            _undo.Clear();
            _redo.Clear();
            InfoText.Text = $"Could not load edit history: {exception.Message}";
        }
    }

    private async Task SaveHistoryAsync()
    {
        if (_historyPath is null || _page is null)
        {
            return;
        }

        var history = new EditHistoryDocument(_page.Id)
        {
            Undo = _undo.ToList(),
            Redo = _redo.ToList()
        };
        await _historySaveLock.WaitAsync();
        try
        {
            await EditHistoryStore.SaveAsync(_historyPath, history);
        }
        catch (Exception exception)
        {
            InfoText.Text = $"Could not save edit history: {exception.Message}";
        }
        finally
        {
            _historySaveLock.Release();
        }
    }

    private void ScheduleHistorySave()
    {
        _ = SaveHistoryAsync();
    }

    private static void TrimHistory(Stack<EditablePageDocument> stack)
    {
        if (stack.Count <= MaxHistorySize)
        {
            return;
        }

        var keep = stack.Take(MaxHistorySize).Reverse().ToList();
        stack.Clear();
        foreach (var snapshot in keep)
        {
            stack.Push(snapshot);
        }
    }

    private void ClearHistory_Click(object sender, RoutedEventArgs e)
    {
        _undo.Clear();
        _redo.Clear();
        if (_historyPath is not null)
        {
            EditHistoryStore.Delete(_historyPath);
        }

        UpdateButtons();
        InfoText.Text = "Edit history cleared.";
    }

    private static RecordedPoint CreatePenPoint(
        Point screen,
        float scale,
        float offsetX,
        float offsetY,
        float pressure,
        RecordedPointPhase phase)
    {
        var note = ScreenToNote(screen, scale, offsetX, offsetY);
        var normalized = pressure > 0 ? Math.Clamp(pressure, 0, 1) : 1f;
        return new RecordedPoint(
            (ushort)Math.Clamp(note.Y, 0, RawMaxX),
            (ushort)Math.Clamp(RawMaxY - note.X, 0, RawMaxY),
            (ushort)(334 + (normalized * (2047 - 334))),
            phase,
            DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
    }

    private void CommitPenStroke()
    {
        if (_document is null || _penPoints.Count == 0 || !BeginLayerEdit())
        {
            _penPoints.Clear();
            return;
        }

        var layer = _document.Layers.FirstOrDefault(item => item.Id == _selectedLayerId)
            ?? _document.Layers.Where(item => item.IsVisible).OrderBy(item => item.SortOrder).FirstOrDefault()
            ?? LayerOperations.AddLayer(_document, "Ink");
        layer.Strokes.Add(new EditableStrokeRecord(
            Guid.NewGuid().ToString("N"),
            [.. _penPoints]));
        _penPoints.Clear();
        RebuildStrokes();
        RefreshLayerList(layer.Id);
        UpdateButtons();
        UpdateInfo();
        Canvas.Invalidate();
    }

    private EditableTextRecord? FindTextAt(SelectionPoint point)
    {
        if (_document is null)
        {
            return null;
        }

        return _document.Texts.LastOrDefault(text =>
        {
            var width = Math.Max(1, TextMetrics.MeasureWidth(text));
            var height = text.FontSize * 1.2;
            return point.X >= text.X
                && point.X <= text.X + width
                && point.Y >= text.Y
                && point.Y <= text.Y + height;
        });
    }

    private void BeginInlineTextEdit(EditableTextRecord? existing, SelectionPoint point)
    {
        if (_document is null || _inlineEditActive)
        {
            return;
        }

        if (existing is null
            && (point.X < 0 || point.X > NoteWidth || point.Y < 0 || point.Y > NoteHeight))
        {
            return;
        }

        _inlineEditActive = true;
        _inlineTextId = existing?.Id;
        _inlineTextPoint = point;
        _selectedTextId = existing?.Id;
        if (existing is not null)
        {
            SyncTextFormatControls(existing);
        }

        TextFormatFlyout?.Hide();
        InlineTextBox.Text = existing?.Text ?? string.Empty;
        PositionInlineTextEditor();
        InlineTextBox.Visibility = Visibility.Visible;
        InlineTextBox.Focus(FocusState.Programmatic);
        InlineTextBox.SelectionStart = InlineTextBox.Text.Length;
        UpdateButtons();
        UpdateInfo();
        Canvas.Invalidate();
    }

    private void PositionInlineTextEditor()
    {
        if (!_inlineEditActive)
        {
            return;
        }

        var existing = _inlineTextId is null
            ? null
            : _document?.Texts.FirstOrDefault(text => text.Id == _inlineTextId);
        var fontSize = existing?.FontSize ?? _textFontSize;
        var color = existing?.Color ?? _textColor;
        var (scale, offsetX, offsetY) = GetTransform((float)Canvas.ActualWidth, (float)Canvas.ActualHeight);
        var width = _inlineTextId is null
            ? 220
            : Math.Clamp(
                TextMetrics.MeasureWidth(
                    InlineTextBox.Text,
                    existing?.FontFamily ?? "Segoe UI",
                    fontSize,
                    existing?.IsBold ?? _textIsBold,
                    existing?.IsItalic ?? _textIsItalic) * scale + 20,
                140,
                420);
        InlineTextBox.FontSize = Math.Clamp(fontSize * scale, 12, 72);
        InlineTextBox.Foreground = new SolidColorBrush(ParseTextColor(color));
        InlineTextBox.Width = width;
        double x = offsetX + ((float)_inlineTextPoint.X * scale);
        double y = offsetY + ((float)_inlineTextPoint.Y * scale);
        x = Math.Clamp(x, 8, Math.Max(8, (float)Canvas.ActualWidth - width - 8));
        y = Math.Clamp(y, 8, Math.Max(8, (float)Canvas.ActualHeight - 80));
        InlineTextBox.Margin = new Thickness(x, y, 0, 0);
    }

    private void Canvas_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_inlineEditActive)
        {
            PositionInlineTextEditor();
        }
    }

    private async Task CommitInlineTextAsync()
    {
        if (!_inlineEditActive || _document is null)
        {
            return;
        }

        var targetId = _inlineTextId;
        var content = InlineTextBox.Text.Trim();
        _inlineEditActive = false;
        InlineTextBox.Visibility = Visibility.Collapsed;
        if (content.Length == 0)
        {
            _selectedTextId = targetId;
            UpdateButtons();
            UpdateInfo();
            Canvas.Invalidate();
            return;
        }

        if (targetId is null)
        {
            if (!BeginLayerEdit())
            {
                return;
            }

            var id = Guid.NewGuid().ToString("N");
            var (x, y) = ClampTextToPage(
                _inlineTextPoint.X,
                _inlineTextPoint.Y,
                content,
                _textFontSize,
                _textIsBold,
                _textIsItalic);
            _document.Texts.Add(new EditableTextRecord(
                id,
                content,
                x,
                y,
                _textFontSize,
                "Segoe UI",
                _textColor)
            {
                IsBold = _textIsBold,
                IsItalic = _textIsItalic
            });
            _selectedTextId = id;
        }
        else
        {
            var existing = _document.Texts.FirstOrDefault(text => text.Id == targetId);
            if (existing is not null && !existing.Text.Equals(content, StringComparison.Ordinal))
            {
                if (!BeginLayerEdit())
                {
                    return;
                }

                var index = _document.Texts.FindIndex(text => text.Id == targetId);
                var (x, y) = ClampTextToPage(
                    existing.X,
                    existing.Y,
                    content,
                    existing.FontSize,
                    existing.IsBold,
                    existing.IsItalic);
                _document.Texts[index] = existing with { Text = content, X = x, Y = y };
            }

            _selectedTextId = targetId;
        }

        UpdateButtons();
        UpdateInfo();
        Canvas.Invalidate();
        await Task.CompletedTask;
    }

    private void CancelInlineText()
    {
        if (!_inlineEditActive)
        {
            return;
        }

        _inlineEditActive = false;
        InlineTextBox.Visibility = Visibility.Collapsed;
        _selectedTextId = _inlineTextId;
        UpdateButtons();
        UpdateInfo();
        Canvas.Invalidate();
    }

    private async void InlineTextBox_LostFocus(object sender, RoutedEventArgs e)
    {
        await CommitInlineTextAsync();
    }

    private async void InlineTextBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape)
        {
            e.Handled = true;
            CancelInlineText();
            return;
        }

        if (e.Key == VirtualKey.Enter)
        {
            var shiftDown = (Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift)
                & Windows.UI.Core.CoreVirtualKeyStates.Down) != 0;
            if (!shiftDown)
            {
                e.Handled = true;
                await CommitInlineTextAsync();
            }
        }
    }

    private void Canvas_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if (TextButton.IsChecked != true || _document is null || _inlineEditActive)
        {
            return;
        }

        var (scale, offsetX, offsetY) = GetTransform((float)Canvas.ActualWidth, (float)Canvas.ActualHeight);
        var position = e.GetPosition(Canvas);
        var point = ScreenToNote(position, scale, offsetX, offsetY);
        var hit = FindTextAt(new SelectionPoint(point.X, point.Y));
        if (hit is not null)
        {
            e.Handled = true;
            BeginInlineTextEdit(hit, new SelectionPoint(hit.X, hit.Y));
        }
    }
    private static (double X, double Y) ClampTextToPage(
        double x,
        double y,
        string content,
        double fontSize,
        bool isBold,
        bool isItalic)
    {
        var width = Math.Max(1, TextMetrics.MeasureWidth(
            content,
            "Segoe UI",
            fontSize,
            isBold,
            isItalic));
        var height = fontSize * 1.2;
        return (
            Math.Clamp(x, 0, Math.Max(0, NoteWidth - width)),
            Math.Clamp(y, 0, Math.Max(0, NoteHeight - height)));
    }
    private void DeleteSelectedText()
    {
        if (_document is null || _selectedTextId is null || !BeginLayerEdit())
        {
            return;
        }

        _document.Texts.RemoveAll(text => text.Id == _selectedTextId);
        _selectedTextId = null;
        UpdateButtons();
        UpdateInfo();
        Canvas.Invalidate();
    }

    private static void DrawTexts(
        CanvasDrawingSession session,
        IReadOnlyList<EditableTextRecord> texts,
        float offsetX,
        float offsetY,
        float scale)
    {
        foreach (var text in texts)
        {
            using var format = new CanvasTextFormat
            {
                FontFamily = text.FontFamily,
                FontSize = (float)(text.FontSize * scale),
                FontWeight = text.IsBold ? Microsoft.UI.Text.FontWeights.Bold : Microsoft.UI.Text.FontWeights.Normal,
                FontStyle = text.IsItalic ? FontStyle.Italic : FontStyle.Normal,
                WordWrapping = CanvasWordWrapping.NoWrap
            };
            session.DrawText(
                text.Text,
                offsetX + ((float)text.X * scale),
                offsetY + ((float)text.Y * scale),
                ParseTextColor(text.Color),
                format);
        }
    }

    private static Color ParseTextColor(string value)
    {
        var hex = value.TrimStart('#');
        if (hex.Length == 6 && uint.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out var rgb))
        {
            return Color.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        }

        if (hex.Length == 8 && uint.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out var argb))
        {
            return Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);
        }

        return InkColor;
    }

    private void RebuildStrokes(IReadOnlyCollection<string>? keepSelectedIds = null)
    {
        _strokes.Clear();
        _strokeRefs.Clear();
        _selected.Clear();
        if (_document is null)
        {
            return;
        }

        foreach (var layer in _document.Layers.Where(layer => layer.IsVisible).OrderBy(layer => layer.SortOrder))
        {
            foreach (var stroke in layer.Strokes)
            {
                _strokes.Add(new EditableStroke(stroke.Points));
                _strokeRefs.Add((layer, stroke));
                if (keepSelectedIds is not null && keepSelectedIds.Contains(stroke.Id))
                {
                    _selected.Add(_strokes.Count - 1);
                }
            }
        }
    }

    private async void SaveInPlace_Click(object sender, RoutedEventArgs e)
    {
        await CommitInlineTextAsync();
        if (_page is null || _document is null)
        {
            InfoText.Text = "Nothing to save.";
            return;
        }

        var store = await PageStore.LoadAsync(PageCatalog.PagesPath);
        await EditablePageInPlaceSaver.SaveAsync(
            _document,
            store,
            PageCatalog.LiveSegmentsDirectory,
            PageCatalog.EditablePagesDirectory,
            PageCatalog.PagesPath,
            DateTimeOffset.UtcNow);
        if (Frame.CanGoBack)
        {
            Frame.GoBack();
        }
        else
        {
            Frame.Navigate(typeof(PagePreviewPage), _page.Id);
        }
    }

    private async void SaveAsNewPage_Click(object sender, RoutedEventArgs e)
    {
        await CommitInlineTextAsync();
        if (_page is null
            || _document is null
            || (_strokes.Count == 0 && _document.Texts.Count == 0))
        {
            InfoText.Text = "Nothing to save.";
            return;
        }

        var points = _strokes.SelectMany(stroke => stroke.Points).ToList();
        var id = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(points))))
            .ToLowerInvariant();
        var segmentPath = Path.Combine(PageCatalog.LiveSegmentsDirectory, $"{id}.json");
        await LiveSegmentSerializer.SaveAsync(
            segmentPath,
            new LiveSegmentFile(id, DateTimeOffset.UtcNow, points));

        var store = await PageStore.LoadAsync(PageCatalog.PagesPath);
        var newPage = store.CreatePage(id, DateTimeOffset.UtcNow);
        var title = string.IsNullOrWhiteSpace(_page.Title)
            ? "Edited page"
            : $"{_page.Title} edited";
        newPage = store.UpdateMetadata(newPage, title, _page.Tags, DateTimeOffset.UtcNow);
        await store.SaveAsync(PageCatalog.PagesPath);

        var newDocument = _document.DeepClone() with { PageId = newPage.Id };
        await EditablePageStore.SaveAsync(
            Path.Combine(PageCatalog.EditablePagesDirectory, $"{newPage.Id}.json"),
            newDocument);

        Frame.Navigate(typeof(PagePreviewPage), newPage.Id);
        while (Frame.BackStack.Count > 1)
        {
            Frame.BackStack.RemoveAt(Frame.BackStack.Count - 1);
        }
    }

    private void Canvas_Draw(CanvasControl sender, CanvasDrawEventArgs args)
    {
        var session = args.DrawingSession;
        session.Clear(Color.FromArgb(255, 255, 255, 255));

        var width = (float)sender.ActualWidth;
        var height = (float)sender.ActualHeight;
        var (scale, offsetX, offsetY) = GetTransform(width, height);
        session.DrawRectangle(
            offsetX,
            offsetY,
            (float)NoteWidth * scale,
            (float)NoteHeight * scale,
            BorderColor,
            1f);

        if (_penDrawing && _penPoints.Count > 1)
        {
            DrawStroke(
                session,
                new EditableStroke([.. _penPoints]),
                false,
                offsetX,
                offsetY,
                scale,
                Vector2.Zero);
        }

        if (_document is not null)
        {
            DrawTexts(session, _document.Texts, offsetX, offsetY, scale);
            var selectedText = _document.Texts.FirstOrDefault(text => text.Id == _selectedTextId);
            if (selectedText is not null)
            {
                var textWidth = Math.Max(1, TextMetrics.MeasureWidth(selectedText));
                var textHeight = selectedText.FontSize * 1.2;
                session.DrawRectangle(
                    offsetX + ((float)selectedText.X * scale),
                    offsetY + ((float)selectedText.Y * scale),
                    (float)textWidth * scale,
                    (float)textHeight * scale,
                    SelectedColor,
                    1.5f);
            }
        }

        var (previewFactor, previewAngle) = GetPreviewTransform(scale, offsetX, offsetY);
        for (var i = 0; i < _strokes.Count; i++)
        {
            var selected = _selected.Contains(i);
            Func<RecordedPoint, RecordedPoint>? previewTransform = null;
            if (selected && (_scalingSelection || _rotatingSelection))
            {
                previewTransform = point => FromNote(
                    point,
                    _scalingSelection
                        ? ScalePoint(ToNote(point), _transformCenter, previewFactor)
                        : Rotate(ToNote(point), _transformCenter, previewAngle));
            }

            DrawStroke(
                session,
                _strokes[i],
                selected,
                offsetX,
                offsetY,
                scale,
                _movingSelection && selected
                    ? new Vector2(_moveDelta.X * scale, _moveDelta.Y * scale)
                    : Vector2.Zero,
                previewTransform);
        }

        if (_selected.Count > 0
            && _lassoPoints.Count == 0
            && _eraserPoints.Count == 0
            && !_hasSelectionRect)
        {
            var bounds = GetSelectionBounds();
            if (!bounds.IsEmpty)
            {
                var screenBounds = new Rect(
                    offsetX + (bounds.X * scale),
                    offsetY + (bounds.Y * scale),
                    bounds.Width * scale,
                    bounds.Height * scale);
                var scaleHandle = new Vector2(
                    (float)(screenBounds.X + screenBounds.Width + 10),
                    (float)(screenBounds.Y + screenBounds.Height + 10));
                var rotateHandle = new Vector2(
                    (float)(screenBounds.X + (screenBounds.Width / 2)),
                    (float)(screenBounds.Y - 24));
                session.DrawRectangle(screenBounds, LassoColor, 1f);
                session.DrawLine(
                    new Vector2((float)(screenBounds.X + (screenBounds.Width / 2)), (float)screenBounds.Y),
                    rotateHandle,
                    LassoColor,
                    1.5f);
                session.FillCircle(rotateHandle, 6f, LassoColor);
                session.FillRectangle(
                    scaleHandle.X - 6,
                    scaleHandle.Y - 6,
                    12,
                    12,
                    LassoColor);
            }
        }

        if (_lassoPoints.Count >= 2)
        {
            for (var i = 1; i < _lassoPoints.Count; i++)
            {
                session.DrawLine(
                    new Vector2((float)_lassoPoints[i - 1].X, (float)_lassoPoints[i - 1].Y),
                    new Vector2((float)_lassoPoints[i].X, (float)_lassoPoints[i].Y),
                    LassoColor,
                    2.5f);
            }
        }

        if (_eraserPoints.Count >= 2)
        {
            for (var i = 1; i < _eraserPoints.Count; i++)
            {
                session.DrawLine(
                    new Vector2((float)_eraserPoints[i - 1].X, (float)_eraserPoints[i - 1].Y),
                    new Vector2((float)_eraserPoints[i].X, (float)_eraserPoints[i].Y),
                    EraserColor,
                    8f);
            }
        }

        if (_hasSelectionRect)
        {
            var left = (float)Math.Min(_dragStart.X, _dragCurrent.X);
            var top = (float)Math.Min(_dragStart.Y, _dragCurrent.Y);
            var rectWidth = (float)Math.Abs(_dragStart.X - _dragCurrent.X);
            var rectHeight = (float)Math.Abs(_dragStart.Y - _dragCurrent.Y);
            session.FillRectangle(left, top, rectWidth, rectHeight, SelectionColor);
            session.DrawRectangle(left, top, rectWidth, rectHeight, InkColor, 1f);
        }
    }

    private static void DrawStroke(
        CanvasDrawingSession session,
        EditableStroke stroke,
        bool selected,
        float offsetX,
        float offsetY,
        float scale,
        Vector2 screenOffset,
        Func<RecordedPoint, RecordedPoint>? previewTransform = null)
    {
        Vector2? previous = null;
        var drawing = false;
        foreach (var point in stroke.Points)
        {
            var mapped = Map(previewTransform?.Invoke(point) ?? point, offsetX, offsetY, scale) + screenOffset;
            if (point.Phase == RecordedPointPhase.Begin)
            {
                previous = mapped;
                drawing = true;
                continue;
            }

            if (point.Phase is RecordedPointPhase.Move or RecordedPointPhase.End)
            {
                if (drawing && previous.HasValue)
                {
                    var pressure = Math.Clamp((point.Pressure - 334f) / (2047f - 334f), 0f, 1f);
                    var thickness = 0.75f + (pressure * 1.5f) + (selected ? 1f : 0f);
                    session.DrawLine(
                        previous.Value,
                        mapped,
                        selected ? SelectedColor : InkColor,
                        thickness);
                }

                previous = mapped;
                if (point.Phase == RecordedPointPhase.End)
                {
                    drawing = false;
                }
            }
        }
    }

    private void Canvas_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (_inlineEditActive)
        {
            return;
        }

        _dragStart = e.GetCurrentPoint(Canvas).Position;
        _dragCurrent = _dragStart;
        _erasing = EraserButton.IsChecked == true;
        var lasso = LassoButton.IsChecked == true;

        if (TextButton.IsChecked == true && _document is not null)
        {
            var (textScale, textOffsetX, textOffsetY) = GetTransform((float)Canvas.ActualWidth, (float)Canvas.ActualHeight);
            var notePoint = ScreenToNote(_dragStart, textScale, textOffsetX, textOffsetY);
            var selection = new SelectionPoint(notePoint.X, notePoint.Y);
            var hit = FindTextAt(selection);
            if (hit is not null)
            {
                _selectedTextId = hit.Id;
                SyncTextFormatControls(hit);
                _textDragOffsetX = hit.X - selection.X;
                _textDragOffsetY = hit.Y - selection.Y;
                _draggingText = true;
                _textEditStarted = false;
                _dragging = true;
                _hasSelectionRect = false;
                Canvas.CapturePointer(e.Pointer);
                UpdateButtons();
                Canvas.Invalidate();
                e.Handled = true;
                return;
            }

            _selectedTextId = null;
            BeginInlineTextEdit(null, selection);
            e.Handled = true;
            return;
        }

        if (PenButton.IsChecked == true)
        {
            _penDrawing = true;
            _dragging = true;
            _hasSelectionRect = false;
            _penPoints.Clear();
            _selected.Clear();
            var (penScale, penOffsetX, penOffsetY) = GetTransform((float)Canvas.ActualWidth, (float)Canvas.ActualHeight);
            _penPoints.Add(CreatePenPoint(
                _dragStart,
                penScale,
                penOffsetX,
                penOffsetY,
                e.GetCurrentPoint(Canvas).Properties.Pressure,
                RecordedPointPhase.Begin));
            Canvas.CapturePointer(e.Pointer);
            Canvas.Invalidate();
            e.Handled = true;
            return;
        }

        if (!_erasing && _selected.Count > 0)
        {
            var (scale, offsetX, offsetY) = GetTransform((float)Canvas.ActualWidth, (float)Canvas.ActualHeight);
            var notePoint = ScreenToNote(_dragStart, scale, offsetX, offsetY);
            var bounds = GetSelectionBounds();
            if (!bounds.IsEmpty)
            {
                var screenBounds = new Rect(
                    offsetX + (bounds.X * scale),
                    offsetY + (bounds.Y * scale),
                    bounds.Width * scale,
                    bounds.Height * scale);
                var scaleHandle = new Point(screenBounds.X + screenBounds.Width + 10, screenBounds.Y + screenBounds.Height + 10);
                var rotateHandle = new Point(screenBounds.X + (screenBounds.Width / 2), screenBounds.Y - 24);
                _transformCenter = new SelectionPoint(
                    bounds.X + (bounds.Width / 2),
                    bounds.Y + (bounds.Height / 2));
                var noteSelection = new SelectionPoint(notePoint.X, notePoint.Y);

                if (Distance(_dragStart, scaleHandle) <= 14)
                {
                    _scalingSelection = true;
                    _transformStartDistance = Math.Max(1, Distance(noteSelection, _transformCenter));
                    _dragging = true;
                    _hasSelectionRect = false;
                    Canvas.CapturePointer(e.Pointer);
                    Canvas.Invalidate();
                    e.Handled = true;
                    return;
                }

                if (Distance(_dragStart, rotateHandle) <= 14)
                {
                    _rotatingSelection = true;
                    _transformStartAngle = Math.Atan2(
                        notePoint.Y - _transformCenter.Y,
                        notePoint.X - _transformCenter.X);
                    _dragging = true;
                    _hasSelectionRect = false;
                    Canvas.CapturePointer(e.Pointer);
                    Canvas.Invalidate();
                    e.Handled = true;
                    return;
                }

                if (Contains(bounds, notePoint))
                {
                    _movingSelection = true;
                    _moveStartNote = notePoint;
                    _moveDelta = Vector2.Zero;
                    _dragging = true;
                    _hasSelectionRect = false;
                    Canvas.CapturePointer(e.Pointer);
                    Canvas.Invalidate();
                    e.Handled = true;
                    return;
                }
            }
        }

        _dragging = true;
        _movingSelection = false;
        _hasSelectionRect = !_erasing && !lasso;
        _selected.Clear();
        _lassoPoints.Clear();
        _eraserPoints.Clear();
        if (_erasing)
        {
            _eraserPoints.Add(_dragStart);
        }
        else if (!_hasSelectionRect)
        {
            _lassoPoints.Add(_dragStart);
        }

        Canvas.CapturePointer(e.Pointer);
        UpdateButtons();
        Canvas.Invalidate();
        e.Handled = true;
    }

    private void Canvas_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_dragging)
        {
            return;
        }

        _dragCurrent = e.GetCurrentPoint(Canvas).Position;
        if (_draggingText)
        {
            var (textScale, textOffsetX, textOffsetY) = GetTransform((float)Canvas.ActualWidth, (float)Canvas.ActualHeight);
            var notePoint = ScreenToNote(_dragCurrent, textScale, textOffsetX, textOffsetY);
            if (_document is not null && _selectedTextId is not null)
            {
                if (!_textEditStarted)
                {
                    BeginLayerEdit();
                    _textEditStarted = true;
                }

                var text = _document.Texts.FirstOrDefault(item => item.Id == _selectedTextId);
                if (text is not null)
                {
                    var (x, y) = ClampTextToPage(
                        notePoint.X + _textDragOffsetX,
                        notePoint.Y + _textDragOffsetY,
                        text.Text,
                        text.FontSize,
                        text.IsBold,
                        text.IsItalic);
                    var index = _document.Texts.FindIndex(item => item.Id == text.Id);
                    _document.Texts[index] = text with { X = x, Y = y };
                }
            }

            Canvas.Invalidate();
            e.Handled = true;
            return;
        }

        if (_penDrawing)
        {
            var (penScale, penOffsetX, penOffsetY) = GetTransform((float)Canvas.ActualWidth, (float)Canvas.ActualHeight);
            _penPoints.Add(CreatePenPoint(
                _dragCurrent,
                penScale,
                penOffsetX,
                penOffsetY,
                e.GetCurrentPoint(Canvas).Properties.Pressure,
                RecordedPointPhase.Move));
            Canvas.Invalidate();
            e.Handled = true;
            return;
        }

        if (_scalingSelection || _rotatingSelection)
        {
            Canvas.Invalidate();
            e.Handled = true;
            return;
        }

        if (_movingSelection)
        {
            var (scale, offsetX, offsetY) = GetTransform((float)Canvas.ActualWidth, (float)Canvas.ActualHeight);
            var currentNote = ScreenToNote(_dragCurrent, scale, offsetX, offsetY);
            _moveDelta = new Vector2(
                (float)(currentNote.X - _moveStartNote.X),
                (float)(currentNote.Y - _moveStartNote.Y));
        }
        else if (_erasing)
        {
            _eraserPoints.Add(_dragCurrent);
        }
        else if (_lassoPoints.Count > 0)
        {
            _lassoPoints.Add(_dragCurrent);
        }

        Canvas.Invalidate();
        e.Handled = true;
    }

    private void Canvas_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!_dragging)
        {
            return;
        }

        _dragCurrent = e.GetCurrentPoint(Canvas).Position;
        if (_draggingText)
        {
            _draggingText = false;
            _dragging = false;
            _hasSelectionRect = false;
            Canvas.ReleasePointerCapture(e.Pointer);
            UpdateButtons();
            UpdateInfo();
            Canvas.Invalidate();
            e.Handled = true;
            return;
        }

        if (_penDrawing)
        {
            var (penScale, penOffsetX, penOffsetY) = GetTransform((float)Canvas.ActualWidth, (float)Canvas.ActualHeight);
            _penPoints.Add(CreatePenPoint(
                _dragCurrent,
                penScale,
                penOffsetX,
                penOffsetY,
                e.GetCurrentPoint(Canvas).Properties.Pressure,
                RecordedPointPhase.End));
            _penDrawing = false;
            _dragging = false;
            _hasSelectionRect = false;
            Canvas.ReleasePointerCapture(e.Pointer);
            CommitPenStroke();
            e.Handled = true;
            return;
        }

        if (_scalingSelection || _rotatingSelection)
        {
            var (frameScale, frameOffsetX, frameOffsetY) = GetTransform((float)Canvas.ActualWidth, (float)Canvas.ActualHeight);
            var currentNote = ScreenToNote(_dragCurrent, frameScale, frameOffsetX, frameOffsetY);
            var wasScaling = _scalingSelection;
            var wasRotating = _rotatingSelection;
            _scalingSelection = false;
            _rotatingSelection = false;
            _dragging = false;
            _hasSelectionRect = false;
            Canvas.ReleasePointerCapture(e.Pointer);

            if (wasScaling)
            {
                var factor = Distance(
                    new SelectionPoint(currentNote.X, currentNote.Y),
                    _transformCenter) / _transformStartDistance;
                if (factor > 0.01)
                {
                    TransformSelection((point, center) => ScalePoint(point, center, factor), _transformCenter);
                }
            }
            else if (wasRotating)
            {
                var angle = Math.Atan2(
                    currentNote.Y - _transformCenter.Y,
                    currentNote.X - _transformCenter.X) - _transformStartAngle;
                TransformSelection((point, center) => Rotate(point, center, angle), _transformCenter);
            }

            e.Handled = true;
            return;
        }

        if (_movingSelection)
        {
            var moved = _moveDelta;
            _movingSelection = false;
            _dragging = false;
            _hasSelectionRect = false;
            Canvas.ReleasePointerCapture(e.Pointer);
            if (_document is not null
                && (moved.X != 0 || moved.Y != 0)
                && _selected.Count > 0
                && BeginLayerEdit())
            {
                var ids = SelectedStrokeIds();
                SelectionOperations.Transform(
                    _document,
                    ids,
                    point =>
                    {
                        var note = ToNote(point);
                        return FromNote(point, new SelectionPoint(note.X + moved.X, note.Y + moved.Y));
                    });
                RebuildStrokes(ids);
                RefreshLayerList();
                UpdateButtons();
                UpdateInfo();
                Canvas.Invalidate();
            }

            e.Handled = true;
            return;
        }

        _dragging = false;
        _hasSelectionRect = false;
        var lassoPoints = _lassoPoints.ToList();
        var eraserPoints = _eraserPoints.ToList();
        var wasErasing = _erasing;
        _erasing = false;

        var (scale, offsetX, offsetY) = GetTransform((float)Canvas.ActualWidth, (float)Canvas.ActualHeight);
        if (wasErasing)
        {
            var path = eraserPoints
                .Select(point => ScreenToNote(point, scale, offsetX, offsetY))
                .Select(point => new SelectionPoint(point.X, point.Y))
                .ToList();
            if (_document is not null && path.Count > 0)
            {
                _undo.Push(_document.DeepClone());
                _redo.Clear();
                StrokeEraser.Erase(
                    _document,
                    path,
                    radius: 350,
                    point => new SelectionPoint(RawMaxY - point.Y, point.X));
                RebuildStrokes();
                RefreshLayerList();
            }

            _eraserPoints.Clear();
        }
        else if (LassoButton.IsChecked == true)
        {
            if (lassoPoints.Count < 3)
            {
                lassoPoints =
                [
                    _dragStart,
                    new Point(_dragCurrent.X, _dragStart.Y),
                    _dragCurrent,
                    new Point(_dragStart.X, _dragCurrent.Y)
                ];
            }

            var polygon = lassoPoints
                .Select(point => ScreenToNote(point, scale, offsetX, offsetY))
                .Select(point => new SelectionPoint(point.X, point.Y))
                .ToList();
            foreach (var index in LassoSelection.SelectByPolygon(
                         _strokes,
                         polygon,
                         point => new SelectionPoint(RawMaxY - point.Y, point.X)))
            {
                _selected.Add(index);
            }

            _lassoPoints.Clear();
        }
        else
        {
            var start = ScreenToNote(_dragStart, scale, offsetX, offsetY);
            var end = ScreenToNote(_dragCurrent, scale, offsetX, offsetY);
            var selection = Normalize(start, end);
            var isClick = Math.Abs(_dragStart.X - _dragCurrent.X) < 4
                && Math.Abs(_dragStart.Y - _dragCurrent.Y) < 4;
            if (isClick)
            {
                selection = new Rect(selection.X - 500, selection.Y - 500, 1000, 1000);
            }

            for (var i = 0; i < _strokes.Count; i++)
            {
                if (Intersects(GetBounds(_strokes[i]), selection))
                {
                    _selected.Add(i);
                }
            }
        }

        Canvas.ReleasePointerCapture(e.Pointer);
        UpdateButtons();
        UpdateInfo();
        Canvas.Invalidate();
        e.Handled = true;
    }

    private void Pen_Click(object sender, RoutedEventArgs e)
    {
        if (PenButton.IsChecked == true)
        {
            LassoButton.IsChecked = false;
            EraserButton.IsChecked = false;
            TextButton.IsChecked = false;
            TextFormatPanel.Visibility = Visibility.Collapsed;
            _selectedTextId = null;
            UpdateButtons();
        }
    }

    private void Lasso_Click(object sender, RoutedEventArgs e)
    {
        if (LassoButton.IsChecked == true)
        {
            EraserButton.IsChecked = false;
            PenButton.IsChecked = false;
            TextButton.IsChecked = false;
            TextFormatPanel.Visibility = Visibility.Collapsed;
            _selectedTextId = null;
            UpdateButtons();
        }
    }

    private void Eraser_Click(object sender, RoutedEventArgs e)
    {
        if (EraserButton.IsChecked == true)
        {
            LassoButton.IsChecked = false;
            PenButton.IsChecked = false;
            TextButton.IsChecked = false;
            TextFormatPanel.Visibility = Visibility.Collapsed;
            _selectedTextId = null;
            UpdateButtons();
        }
    }

    private void Text_Click(object sender, RoutedEventArgs e)
    {
        if (TextButton.IsChecked == true)
        {
            PenButton.IsChecked = false;
            LassoButton.IsChecked = false;
            EraserButton.IsChecked = false;
            TextFormatPanel.Visibility = Visibility.Visible;
            SyncTextFormatControls(null);
        }
        else
        {
            TextFormatPanel.Visibility = Visibility.Collapsed;
            _selectedTextId = null;
            UpdateButtons();
        }
    }

    private void Canvas_PointerCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        _dragging = false;
        _erasing = false;
        _movingSelection = false;
        _scalingSelection = false;
        _rotatingSelection = false;
        _hasSelectionRect = false;
        _lassoPoints.Clear();
        _eraserPoints.Clear();
        Canvas.Invalidate();
    }

    private static (float Scale, float OffsetX, float OffsetY) GetTransform(float width, float height)
    {
        var margin = 24f;
        var scale = (float)Math.Min(
            (width - (2 * margin)) / NoteWidth,
            (height - (2 * margin)) / NoteHeight);
        var offsetX = (width - ((float)NoteWidth * scale)) / 2f;
        var offsetY = (height - ((float)NoteHeight * scale)) / 2f;
        return (scale, offsetX, offsetY);
    }

    private static Vector2 Map(RecordedPoint point, float offsetX, float offsetY, float scale)
    {
        var noteX = RawMaxY - point.Y;
        var noteY = point.X;
        return new Vector2(
            offsetX + ((float)noteX * scale),
            offsetY + ((float)noteY * scale));
    }

    private static Point ScreenToNote(Point point, float scale, float offsetX, float offsetY)
    {
        return new Point(
            (point.X - offsetX) / scale,
            (point.Y - offsetY) / scale);
    }

    private static Rect Normalize(Point a, Point b)
    {
        var x = Math.Min(a.X, b.X);
        var y = Math.Min(a.Y, b.Y);
        return new Rect(x, y, Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
    }

    private Rect GetSelectionBounds()
    {
        if (_selected.Count == 0)
        {
            return Rect.Empty;
        }

        var minX = double.MaxValue;
        var minY = double.MaxValue;
        var maxX = double.MinValue;
        var maxY = double.MinValue;
        foreach (var index in _selected)
        {
            if (index < 0 || index >= _strokes.Count)
            {
                continue;
            }

            var bounds = GetBounds(_strokes[index]);
            minX = Math.Min(minX, bounds.X);
            minY = Math.Min(minY, bounds.Y);
            maxX = Math.Max(maxX, bounds.X + bounds.Width);
            maxY = Math.Max(maxY, bounds.Y + bounds.Height);
        }

        return minX == double.MaxValue
            ? Rect.Empty
            : new Rect(minX, minY, maxX - minX, maxY - minY);
    }

    private static double Distance(Point a, Point b)
    {
        return Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));
    }

    private static double Distance(SelectionPoint point, SelectionPoint center)
    {
        return Math.Sqrt(Math.Pow(point.X - center.X, 2) + Math.Pow(point.Y - center.Y, 2));
    }

    private static bool Contains(Rect rect, Point point)
    {
        return point.X >= rect.X
            && point.X <= rect.X + rect.Width
            && point.Y >= rect.Y
            && point.Y <= rect.Y + rect.Height;
    }

    private static Rect GetBounds(EditableStroke stroke)
    {
        var minX = double.MaxValue;
        var minY = double.MaxValue;
        var maxX = double.MinValue;
        var maxY = double.MinValue;
        foreach (var point in stroke.Points)
        {
            var noteX = RawMaxY - point.Y;
            var noteY = point.X;
            minX = Math.Min(minX, noteX);
            minY = Math.Min(minY, noteY);
            maxX = Math.Max(maxX, noteX);
            maxY = Math.Max(maxY, noteY);
        }

        return new Rect(minX, minY, Math.Max(1, maxX - minX), Math.Max(1, maxY - minY));
    }

    private static bool Intersects(Rect a, Rect b)
    {
        return a.X < b.X + b.Width
            && a.X + a.Width > b.X
            && a.Y < b.Y + b.Height
            && a.Y + a.Height > b.Y;
    }

    private IReadOnlyList<string> SelectedStrokeIds()
    {
        return _selected
            .Where(index => index >= 0 && index < _strokeRefs.Count)
            .Select(index => _strokeRefs[index].Stroke.Id)
            .ToList();
    }

    private void CopySelection_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null)
        {
            return;
        }

        var ids = SelectedStrokeIds();
        if (ids.Count == 0)
        {
            return;
        }

        _strokeClipboard = SelectionOperations.Copy(_document, ids);
        InfoText.Text = $"Copied {_strokeClipboard.Count} stroke(s).";
        UpdateButtons();
    }

    private void CutSelection_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null || !BeginLayerEdit())
        {
            return;
        }

        var ids = SelectedStrokeIds();
        _strokeClipboard = SelectionOperations.Copy(_document, ids);
        SelectionOperations.Delete(_document, ids);
        RebuildStrokes();
        RefreshLayerList();
        UpdateButtons();
        UpdateInfo();
        Canvas.Invalidate();
    }

    private void PasteSelection_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null || _strokeClipboard is null || !BeginLayerEdit())
        {
            return;
        }

        var layerId = _selectedLayerId
            ?? _document.Layers.OrderBy(layer => layer.SortOrder).FirstOrDefault()?.Id;
        if (layerId is null)
        {
            _undo.Pop();
            return;
        }

        SelectionOperations.Paste(_document, layerId, _strokeClipboard);
        RebuildStrokes();
        RefreshLayerList(layerId);
        UpdateButtons();
        UpdateInfo();
        Canvas.Invalidate();
    }

    private void TransformSelection(
        Func<SelectionPoint, SelectionPoint, SelectionPoint> transform,
        SelectionPoint? centerOverride = null)
    {
        if (_document is null || _selected.Count == 0 || !BeginLayerEdit())
        {
            return;
        }

        var ids = SelectedStrokeIds();
        var notePoints = _strokeRefs
            .Where((_, index) => _selected.Contains(index))
            .SelectMany(item => item.Stroke.Points)
            .Select(ToNote)
            .ToList();
        var center = centerOverride ?? new SelectionPoint(
            notePoints.Average(point => point.X),
            notePoints.Average(point => point.Y));

        SelectionOperations.Transform(
            _document,
            ids,
            point => FromNote(point, transform(ToNote(point), center)));
        RebuildStrokes(ids);
        RefreshLayerList();
        UpdateButtons();
        UpdateInfo();
        Canvas.Invalidate();
    }

    private (double Factor, double Angle) GetPreviewTransform(
        float scale,
        float offsetX,
        float offsetY)
    {
        if (!_scalingSelection && !_rotatingSelection)
        {
            return (1, 0);
        }

        var currentPoint = ScreenToNote(_dragCurrent, scale, offsetX, offsetY);
        var currentNote = new SelectionPoint(currentPoint.X, currentPoint.Y);
        if (_scalingSelection)
        {
            var factor = Distance(currentNote, _transformCenter) / _transformStartDistance;
            return (Math.Max(0.01, factor), 0);
        }

        var angle = Math.Atan2(
            currentNote.Y - _transformCenter.Y,
            currentNote.X - _transformCenter.X) - _transformStartAngle;
        return (1, angle);
    }

    private static SelectionPoint ToNote(RecordedPoint point)
    {
        return new SelectionPoint(RawMaxY - point.Y, point.X);
    }

    private static RecordedPoint FromNote(RecordedPoint original, SelectionPoint point)
    {
        return original with
        {
            X = (ushort)Math.Clamp(point.Y, 0, RawMaxX),
            Y = (ushort)Math.Clamp(RawMaxY - point.X, 0, RawMaxY)
        };
    }

    private static SelectionPoint ScalePoint(SelectionPoint point, SelectionPoint center, double factor)
    {
        return new SelectionPoint(
            center.X + ((point.X - center.X) * factor),
            center.Y + ((point.Y - center.Y) * factor));
    }

    private static SelectionPoint Rotate(SelectionPoint point, SelectionPoint center, double angle)
    {
        var dx = point.X - center.X;
        var dy = point.Y - center.Y;
        var cos = Math.Cos(angle);
        var sin = Math.Sin(angle);
        return new SelectionPoint(
            center.X + (dx * cos) - (dy * sin),
            center.Y + (dx * sin) + (dy * cos));
    }

    private void UpdateButtons()
    {
        var hasSelection = _selected.Count > 0;
        UndoButton.IsEnabled = _undo.Count > 0;
        RedoButton.IsEnabled = _redo.Count > 0;
        DeleteButton.IsEnabled = hasSelection || _selectedTextId is not null;
        SaveButton.IsEnabled = _strokes.Count > 0 || (_document?.Texts.Count ?? 0) > 0;
        CutSelectionButton.IsEnabled = hasSelection;
        CopySelectionButton.IsEnabled = hasSelection;
        PasteSelectionButton.IsEnabled = _strokeClipboard is not null;
        SelectionPill.Visibility = hasSelection
            || _selectedTextId is not null
            || _strokeClipboard is not null
            ? Visibility.Visible
            : Visibility.Collapsed;
        UpdateTextFormatPopup();
    }

    private void UpdateInfo()
    {
        InfoText.Text = $"{_strokes.Count} strokes | {_selected.Count} selected";
    }
}

public sealed class LayerListItem
{
    public LayerListItem(EditableLayerRecord layer)
    {
        Layer = layer;
    }

    public EditableLayerRecord Layer { get; }
    public bool IsVisible => Layer.IsVisible;
    public string DisplayName { get; init; } = string.Empty;

    public override string ToString() => DisplayName;
}
