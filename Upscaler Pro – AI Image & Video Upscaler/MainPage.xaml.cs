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
    private string? _modelPath;
    private int _previousScale = 2;
    private int _scale = 2;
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
        Status.Text = "";
        Resolution.Visibility = Visibility.Visible;
        Resolution.Text = $"{_info.Width * _scale} × {_info.Height * _scale} pixels";
        Subtitle.Text = "Upscale the image to compare before and after.";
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

    private async void ChooseModel(object sender, RoutedEventArgs e)
    {
        await RunAsync(async token =>
        {
            var picker = new FileOpenPicker();
            Attach(picker);
            picker.FileTypeFilter.Add(".onnx");
            var file = await picker.PickSingleFileAsync().AsTask(token);
            if (file is null) return;
            _modelPath = file.Path;
            UseAi.Visibility = Visibility.Visible;
            ResetResult();
            UseAi.IsChecked = true;
            Status.Text = $"{file.Name} selected. Model and weights will be verified before use.";
        });
    }

    private void ModeChanged(object sender, RoutedEventArgs e)
    {
        bool ai = UseAi.IsChecked == true;
        if (ai) _previousScale = _scale;
        SetScale(ai ? 4 : _previousScale);
        foreach (ToggleButton choice in ScaleChoice.Children) choice.IsEnabled = !ai || Grid.GetColumn(choice) == 2;
        CpuOnly.Visibility = ai ? Visibility.Visible : Visibility.Collapsed;
        Mode.Text = ai ? "QuickSRNetSmall · AI" : "Conventional resizing";
        ResetResult();
    }

    private async void Resize(object sender, RoutedEventArgs e)
    {
        if (_source is not string path) return;
        await RunAsync(async token =>
        {
            var picker = new FolderPicker();
            Attach(picker);
            picker.FileTypeFilter.Add("*");
            var folder = await picker.PickSingleFolderAsync().AsTask(token);
            if (folder is null) return;
            string destination = folder.Path;
            int scale = _scale;
            var format = Format.SelectedIndex == 0 ? OutputFormat.Png : OutputFormat.Jpeg;
            Cancel.Visibility = Visibility.Visible;
            Cancel.Focus(FocusState.Programmatic);
            Status.Text = "Resizing…";
            var ai = UseAi.IsChecked == true && _modelPath != null ? new AiOptions(_modelPath, CpuOnly.IsChecked != true) : null;
            var progress = new Progress<string>(message =>
            {
                if (_active?.Token == token && !token.IsCancellationRequested) Status.Text = message;
            });
            var result = await Task.Run(() => ImageProcessor.ResizeAsync(path, destination, scale, format, token, progress, ai), token);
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
        Choose.IsEnabled = Format.IsEnabled = Export.IsEnabled = false;
        foreach (ToggleButton choice in ScaleChoice.Children) choice.IsEnabled = false;
        ModelButton.IsEnabled = UseAi.IsEnabled = CpuOnly.IsEnabled = false;
        Status.Text = "";
        try { await work(operation.Token); }
        catch (OperationCanceledException) { Status.Text = "Cancelled."; }
        catch (Microsoft.ML.OnnxRuntime.OnnxRuntimeException) { Status.Text = "AI inference failed. Check the model or choose conventional resizing."; }
        catch (FileNotFoundException) { Status.Text = "Check the source image and, for AI, keep quicksrnetsmall.data beside the model."; }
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
            Choose.IsEnabled = ModelButton.IsEnabled = CpuOnly.IsEnabled = Format.IsEnabled = true;
            UseAi.IsEnabled = _modelPath != null;
            foreach (ToggleButton choice in ScaleChoice.Children) choice.IsEnabled = UseAi.IsChecked != true || Grid.GetColumn(choice) == 2;
            Export.IsEnabled = _source is not null;
            _active = null;
            if (_closeRequested) _owner.Close();
        }
    }
}
