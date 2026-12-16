using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Windows.Storage.Pickers;

namespace WritingPad_Windows;

public sealed partial class ConfigurationPage : Page
{
    public ConfigurationPage()
    {
        InitializeComponent();
        Loaded += (_, _) => Refresh();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        Refresh();
    }

    private void Refresh()
    {
        RepositoryPathText.Text = RepositoryPaths.RepositoryRoot;
        WarningText.Text = RepositoryPaths.StartupWarning ?? string.Empty;
        WarningText.Visibility = string.IsNullOrWhiteSpace(WarningText.Text)
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        if (Frame.CanGoBack)
        {
            Frame.GoBack();
        }
        else
        {
            Frame.Navigate(typeof(LibraryPage));
        }
    }

    private async void ChooseFolder_Click(object sender, RoutedEventArgs e)
    {
        if (App.MainWindowInstance is null)
        {
            StatusText.Text = "Could not open the folder picker: no active window.";
            return;
        }

        var picker = new FolderPicker();
        picker.FileTypeFilter.Add("*");
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindowInstance);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);
        var folder = await picker.PickSingleFolderAsync();
        if (folder is null)
        {
            return;
        }

        await ApplyRootAsync(folder.Path);
    }

    private async void UseDefault_Click(object sender, RoutedEventArgs e)
    {
        await ApplyRootAsync(RepositoryPaths.DefaultRepositoryRoot);
    }

    private async Task ApplyRootAsync(string path)
    {
        string newRoot;
        try
        {
            newRoot = Path.GetFullPath(path);
        }
        catch (Exception exception)
        {
            StatusText.Text = $"Invalid folder: {exception.Message}";
            return;
        }

        var oldRoot = RepositoryPaths.RepositoryRoot;
        if (string.Equals(newRoot, oldRoot, StringComparison.OrdinalIgnoreCase))
        {
            StatusText.Text = "Already using this folder.";
            return;
        }

        if (!await ValidateFolderAsync(newRoot))
        {
            return;
        }

        var oldHasRepository = HasRepository(oldRoot);
        var newHasRepository = HasRepository(newRoot);
        var copyCurrent = false;

        if (oldHasRepository && newHasRepository)
        {
            var dialog = new ContentDialog
            {
                Title = "Use existing repository?",
                Content = $"The selected folder already contains WritingPad data. Switch to it without copying the current repository? The current data remains in {oldRoot}.",
                PrimaryButtonText = "Use this folder",
                CloseButtonText = "Cancel",
                XamlRoot = XamlRoot
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            {
                return;
            }
        }
        else if (oldHasRepository)
        {
            var dialog = new ContentDialog
            {
                Title = "Copy current repository?",
                Content = $"Copy the current pages, notebooks, editable documents, and segments to {newRoot}? The original data remains in {oldRoot}.",
                PrimaryButtonText = "Copy and switch",
                SecondaryButtonText = "Switch without copying",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = XamlRoot
            };
            var result = await dialog.ShowAsync();
            if (result == ContentDialogResult.None)
            {
                return;
            }

            copyCurrent = result == ContentDialogResult.Primary;
        }

        try
        {
            if (copyCurrent)
            {
                await Task.Run(() => CopyRepository(oldRoot, newRoot));
            }

            await RepositoryPaths.SaveRootAsync(newRoot);
            RepositoryPaths.SetRoot(newRoot);
            Refresh();
            StatusText.Text = copyCurrent
                ? "Copied and switched repository folder."
                : "Switched repository folder.";
        }
        catch (Exception exception)
        {
            StatusText.Text = $"Could not switch repository folder: {exception.Message}";
        }
    }

    private async Task<bool> ValidateFolderAsync(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            var probe = Path.Combine(path, $".writingpad-write-{Guid.NewGuid():N}.tmp");
            await File.WriteAllTextAsync(probe, string.Empty);
            File.Delete(probe);
            return true;
        }
        catch (Exception exception)
        {
            StatusText.Text = $"Repository folder is not writable: {exception.Message}";
            return false;
        }
    }

    private static bool HasRepository(string path)
    {
        return Directory.Exists(path)
            && (File.Exists(Path.Combine(path, "pages.json"))
                || File.Exists(Path.Combine(path, "notebooks.json"))
                || Directory.Exists(Path.Combine(path, "editable-pages"))
                || Directory.Exists(Path.Combine(path, "raw-imports"))
                || Directory.Exists(Path.Combine(path, "live-segments")));
    }

    private static void CopyRepository(string sourceRoot, string destinationRoot)
    {
        Directory.CreateDirectory(destinationRoot);
        foreach (var fileName in new[] { "pages.json", "notebooks.json" })
        {
            var source = Path.Combine(sourceRoot, fileName);
            if (File.Exists(source))
            {
                File.Copy(source, Path.Combine(destinationRoot, fileName), overwrite: true);
            }
        }

        foreach (var directoryName in new[] { "editable-pages", "raw-imports", "live-segments" })
        {
            var source = Path.Combine(sourceRoot, directoryName);
            if (!Directory.Exists(source))
            {
                continue;
            }

            var destination = Path.Combine(destinationRoot, directoryName);
            Directory.CreateDirectory(destination);
            foreach (var sourceFile in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(source, sourceFile);
                var destinationFile = Path.Combine(destination, relative);
                var destinationDirectory = Path.GetDirectoryName(destinationFile);
                if (!string.IsNullOrWhiteSpace(destinationDirectory))
                {
                    Directory.CreateDirectory(destinationDirectory);
                }

                File.Copy(sourceFile, destinationFile, overwrite: true);
            }
        }

    }
}
