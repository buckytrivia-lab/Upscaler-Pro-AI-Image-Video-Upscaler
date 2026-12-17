using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Controls.Primitives;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Foundation;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Windows.Storage.Pickers;
using Upscaler_Pro___AI_Image___Video_Upscaler.Imaging;

namespace Upscaler_Pro___AI_Image___Video_Upscaler;

public sealed partial class MainPage : Page
{
    private Window _owner = null!;
    private string? _source;
    private int _scale = 4;
    private CancellationTokenSource? _active;
    private bool _closeRequested;

    private ImageInfo? _info;
    public MainPage()
    {
        InitializeComponent();
        Status.RegisterPropertyChangedCallback(TextBlock.TextProperty, (_, _) =>
        {
            Status.Visibility = string.IsNullOrEmpty(Status.Text) ? Visibility.Collapsed : Visibility.Visible;
            ToolTipService.SetToolTip(Status, Status.Text);
        });
        Nav.SelectedItem = Nav.MenuItems[0];
    }

    private void Navigate(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is not NavigationViewItem item || Home is null) return;
        var tag = (string)item.Tag;
        Home.Visibility = tag == "0" ? Visibility.Visible : Visibility.Collapsed;
        Workspace.Visibility = tag == "1" ? Visibility.Visible : Visibility.Collapsed;
        Video.Visibility = tag == "2" ? Visibility.Visible : Visibility.Collapsed;
        QueueView.Visibility = tag == "3" ? Visibility.Visible : Visibility.Collapsed;
        Heading.Text = tag == "0" ? "Upscale with AI" : (string)item.Content;
        Subtitle.Text = tag switch
        {
            "1" => Compare.Visibility == Visibility.Visible ? "Drag the divider to compare before and after." : "Choose an image to upscale. Compare it after exporting.",
            "2" => "Video processing is not available yet.",
            "3" => "0 jobs",
            _ => "Enlarge your images locally on this PC."
        };
        Status.Text = "";
        Viewport.ChangeView(null, 0, null);
    }

    private void Adapt(object sender, SizeChangedEventArgs e)
    {
        var width = e.NewSize.Width;
        void Arrange(Grid layout, FrameworkElement side, bool narrow)
        {
            Grid.SetRow(side, narrow ? 1 : 0);
            Grid.SetColumn(side, narrow ? 0 : 1);
            layout.RowSpacing = narrow ? 16 : 0;
            layout.ColumnSpacing = narrow ? 0 : 20;
            layout.ColumnDefinitions[1].Width = narrow ? new GridLength(0) :
                layout == Features ? new GridLength(1, GridUnitType.Star) : new GridLength(340);
        }
        Arrange(Features, MovieCard, width < 660);
        Arrange(Workspace, Controls, width < 750);
        Arrange(Video, VideoControls, width < 750);
        Arrange(Jobs, JobControls, width < 750);
        DropHint.Visibility = MovieDrop.Visibility = width < 320 ? Visibility.Collapsed : Visibility.Visible;
        double available = width < 660 ? width : (width - 20) / 2;
        PhotoCard.MinHeight = MovieCard.MinHeight = Math.Clamp(available * 1.07, 360, Math.Max(440, ActualHeight - 240));
        Stage.Height = Math.Clamp((width < 750 ? width : width - 360) * .56, 210, 540);
        Nav.IsPaneToggleButtonVisible = Nav.DisplayMode != NavigationViewDisplayMode.Expanded;
    }

    private void Slide(object sender, RangeBaseValueChangedEventArgs e) => UpdateDivider();
    private void StageChanged(object sender, SizeChangedEventArgs e) => UpdateDivider();
    private void UpdateDivider()
    {
        if (Position == null || Stage.ActualWidth < 2) return;
        double x = 14 + Math.Max(0, Stage.ActualWidth - 30) * Position.Value / 100;
        Grip.Margin = new Thickness(x - 14, 0, 0, 0);
        Slice.Rect = new Rect(x, 0, Stage.ActualWidth - x, Stage.ActualHeight);
        Divider.Margin = new Thickness(x, 0, 0, 0);
    }

    private void OutputChanged(object sender, SelectionChangedEventArgs e) => ResetResult();
    private void ModelChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ModelHint == null) return;
        ModelHint.Text = Model.SelectedIndex == 1 ? "Lightweight AI for quicker processing." : "Local AI for detailed photos and graphics.";
        ResetResult();
    }
    private void SelectScale(object sender, RoutedEventArgs e) => SetScale(Grid.GetColumn((ToggleButton)sender) + 2);
    private void SetScale(int value)
    {
        foreach (ToggleButton choice in ScaleChoice.Children)
            choice.IsChecked = Grid.GetColumn(choice) + 2 == value;
        if (_scale == value) return;
        _scale = value;
        ResetResult();
    }
    private void ResetResult()
    {
        if (_info == null) return;
        Compare.Visibility = Enhanced.Visibility = Visibility.Collapsed;
        Enhanced.Source = null;
        OpenFolder.Visibility = Visibility.Collapsed;
        Status.Text = "";
        Resolution.Visibility = Visibility.Visible;
        Resolution.Text = $"{_info.Width * _scale} × {_info.Height * _scale} pixels";
        Subtitle.Text = _info.Width > 128 || _info.Height > 128 ? "Choose an image up to 128 × 128 for AI processing." : "Upscale the image to compare before and after.";
    }

    private void DragImage(object sender, DragEventArgs e)
    {
        e.AcceptedOperation = _active == null && e.DataView.Contains(StandardDataFormats.StorageItems)
            ? DataPackageOperation.Copy : DataPackageOperation.None;
    }

    private async void DropImage(object sender, DragEventArgs e)
    {
        var data = e.DataView;
        var deferral = e.GetDeferral();
        try
        {
            await RunAsync(async token =>
            {
                var items = await data.GetStorageItemsAsync().AsTask(token);
                if (items.Count != 1 || items[0] is not StorageFile file)
                    throw new NotSupportedException("Drop one PNG or JPEG at a time.");
                await LoadImage(file.Path, token);
            });
        }
        finally { deferral.Complete(); }
    }

    private static async Task<BitmapImage> Preview(string path, uint width, uint height, CancellationToken token)
    {
        using var file = File.OpenRead(path);
        using var stream = file.AsRandomAccessStream();
        var image = new BitmapImage();
        if (width >= height) image.DecodePixelWidth = (int)Math.Min(width, 1280u);
        else image.DecodePixelHeight = (int)Math.Min(height, 1280u);
        await image.SetSourceAsync(stream).AsTask(token);
        return image;
    }

    private async Task LoadImage(string path, CancellationToken token)
    {
        var info = await Task.Run(() => ImageProcessor.InspectAsync(path, token), token);
        var image = await Preview(path, info.Width, info.Height, token);
        _source = path;
        _info = info;
        Original.Source = Thumb.Source = image;
        Before.Text = $"Original · {info.Width}×{info.Height}";
        BeforeBadge.Visibility = Thumbnail.Visibility = Visibility.Visible;
        Prompt.Visibility = Visibility.Collapsed;
        Replace.Content = "+  Change image";
        Details.Text = $"{Path.GetFileName(path)}  ·  {info.Format}  ·  {info.Width} × {info.Height}  ·  {info.Bytes:N0} bytes";
        ToolTipService.SetToolTip(Details, path);
        Nav.SelectedItem = Nav.MenuItems[1];
        ResetResult();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _owner = (Window)e.Parameter;
        RefreshPaths();
        _owner.AppWindow.Closing += OnClosing;
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        _owner.AppWindow.Closing -= OnClosing;
        base.OnNavigatedFrom(e);
    }

    private void OnClosing(Microsoft.UI.Windowing.AppWindow sender, Microsoft.UI.Windowing.AppWindowClosingEventArgs args)
    {
        if (_active is null) return;
        args.Cancel = true;
        _closeRequested = true;
        _active.Cancel();
    }

    private void Attach(object picker) =>
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(_owner));

    private async void ChooseImage(object sender, RoutedEventArgs e)
    {
        await RunAsync(async token =>
        {
            var picker = new FileOpenPicker();
            Attach(picker);
            foreach (var ext in new[] { ".png", ".jpg", ".jpeg" }) picker.FileTypeFilter.Add(ext);
            var file = await picker.PickSingleFileAsync().AsTask(token);
            if (file is null) return;
            await LoadImage(file.Path, token);
        });
    }

    private MainWindow Host => (MainWindow)_owner;
    private string? _imageFolder, _videoFolder, _savedFolder;

    private void RefreshPaths()
    {
        void Show(TextBlock label, HyperlinkButton reset, string? folder)
        {
            string path = folder ?? Host.Destination;
            label.Text = path == "" ? "Choose an output folder" : path;
            ToolTipService.SetToolTip(label, label.Text);
            reset.Visibility = folder == null ? Visibility.Collapsed : Visibility.Visible;
        }
        Show(ImagePath, ImageReset, _imageFolder);
        Show(VideoPath, VideoReset, _videoFolder);
    }

    private async void ShowSettings(object sender, RoutedEventArgs e)
    {
        if (_active == null && await Host.SettingsAsync()) RefreshPaths();
    }

    private void SetDestination(object sender, string? folder)
    {
        if (((FrameworkElement)sender).Tag is "Image") _imageFolder = folder;
        else _videoFolder = folder;
        RefreshPaths();
    }

    private void UseDefault(object sender, RoutedEventArgs e)
    {
        if (_active == null) SetDestination(sender, null);
    }

    private async void BrowseDestination(object sender, RoutedEventArgs e)
    {
        await RunAsync(async token =>
        {
            if (await Host.BrowseAsync() is not string path) return;
            var folder = await Task.Run(() => OutputFolder.Validate(path), token);
            token.ThrowIfCancellationRequested();
            SetDestination(sender, folder);
        });
    }

    private async void OpenSaved(object sender, RoutedEventArgs e)
    {
        if (_savedFolder == null) return;
        try
        {
            if (await Windows.System.Launcher.LaunchFolderAsync(await StorageFolder.GetFolderFromPathAsync(_savedFolder))) return;
        }
        catch (Exception) { }
        Status.Text = "Could not open the saved output folder. Check that it still exists.";
    }

    private async void Resize(object sender, RoutedEventArgs e)
    {
        if (_source is not string path) return;
        await RunAsync(async token =>
        {
            string selected = _imageFolder ?? Host.Destination;
            bool useDefault = _imageFolder == null && Host.Preferences.Folder == "";
            string destination = await Task.Run(() => OutputFolder.Validate(selected, useDefault), token);
            int scale = _scale;
            var kind = Model.SelectedIndex == 1 ? Enhancement.Fast : Enhancement.General;
            var format = Format.SelectedIndex == 0 ? OutputFormat.Png : OutputFormat.Jpeg;
            Cancel.Visibility = Visibility.Visible;
            Cancel.Focus(FocusState.Programmatic);
            Status.Text = "Preparing local AI…";
            var progress = new Progress<string>(message =>
            {
                if (_active?.Token == token && !token.IsCancellationRequested) Status.Text = message;
            });
            var result = await Task.Run(() => ImageProcessor.UpscaleAsync(path, destination, scale, format, token, kind, progress), token);
            _savedFolder = Path.GetDirectoryName(result.Path);
            ToolTipService.SetToolTip(OpenFolder, _savedFolder);
            OpenFolder.Visibility = Visibility.Visible;
            var recent = new Button { Content = $"{Path.GetFileName(result.Path)}   ·   {scale}×   ·   {result.Engine}",
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left };
            ToolTipService.SetToolTip(recent, result.Path);
            recent.Click += async (_, _) => await RunAsync(t => LoadImage(result.Path, t));
            Recent.Children.Insert(0, recent);
            if (Recent.Children.Count > 3) Recent.Children.RemoveAt(3);
            EmptyRecent.Visibility = Visibility.Collapsed;
            Cancel.Visibility = Visibility.Collapsed;
            try
            {
                Enhanced.Source = await Preview(result.Path, result.Width, result.Height, CancellationToken.None);
                After.Text = $"Upscaled · {result.Width}×{result.Height}";
                Compare.Visibility = Enhanced.Visibility = Visibility.Visible;
                Position.Value = 50;
                UpdateDivider();
                Subtitle.Text = "Drag the divider to compare before and after.";
            }
            catch (Exception)
            {
                ResetResult();
                Status.Text = $"Saved to {result.Path}. Preview unavailable.";
                return;
            }
            Status.Text = $"{result.Engine} · Saved {result.Width} × {result.Height} to {result.Path}";
        });
    }

    private void CancelResize(object sender, RoutedEventArgs e) => _active?.Cancel();

    private async Task RunAsync(Func<CancellationToken, Task> work)
    {
        if (_active is not null) return;
        using var operation = new CancellationTokenSource();
        _active = operation;
        Nav.IsPaneToggleButtonVisible = Nav.DisplayMode != NavigationViewDisplayMode.Expanded;
        foreach (NavigationViewItem item in Nav.MenuItems) item.IsEnabled = false;
        Home.IsHitTestVisible = false;
        Replace.IsEnabled = false;
        Model.IsEnabled = Choose.IsEnabled = Format.IsEnabled = Export.IsEnabled = false;
        foreach (ToggleButton choice in ScaleChoice.Children) choice.IsEnabled = false;
        Status.Text = "";
        try { await work(operation.Token); }
        catch (OperationCanceledException) { Status.Text = "Cancelled."; }
        catch (Microsoft.ML.OnnxRuntime.OnnxRuntimeException) { Status.Text = "AI processing failed. Close other apps and retry. If the problem continues, repair Upscaler Pro."; }
        catch (FileNotFoundException) { Status.Text = "Check that the image still exists. If it does, repair Upscaler Pro to restore the built-in AI."; }
        catch (NotSupportedException ex) { Status.Text = ex.Message; }
        catch (OutOfMemoryException) { Status.Text = "Insufficient memory. Try a smaller image or scale."; }
        catch (UnauthorizedAccessException) { Status.Text = "Access denied. Choose a readable image and writable folder."; }
        catch (IOException) { Status.Text = "Check the source, available disk space and destination folder."; }
        catch (Exception) { Status.Text = "Unable to complete this operation. Try a valid local PNG or JPEG."; }
        finally
        {
            Cancel.Visibility = Visibility.Collapsed;
            for (int i = 0; i < 4; i++) ((NavigationViewItem)Nav.MenuItems[i]).IsEnabled = true;
            Home.IsHitTestVisible = true;
            Replace.IsEnabled = true;
            Model.IsEnabled = Choose.IsEnabled = Format.IsEnabled = true;
            foreach (ToggleButton choice in ScaleChoice.Children) choice.IsEnabled = true;
            Export.IsEnabled = _source is not null && _info is { Width: <= 128, Height: <= 128 };
            _active = null;
            if (_closeRequested) _owner.Close();
        }
    }
}
