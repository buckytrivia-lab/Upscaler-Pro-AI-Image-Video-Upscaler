using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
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
    private int _previousScale;
    private CancellationTokenSource? _active;
    private bool _closeRequested;

    public MainPage() => InitializeComponent();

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
            _source = null;
            Details.Text = "";
            string path = file.Path;
            var info = await Task.Run(() => ImageProcessor.InspectAsync(path, token), token);
            Details.Text = $"{file.Name}  ·  {info.Format}  ·  {info.Width} × {info.Height}  ·  {info.Bytes:N0} bytes";
            _source = path;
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
            UseAi.IsChecked = true;
            Status.Text = $"{file.Name} selected. Model and weights will be verified before use.";
        });
    }

    private void ModeChanged(object sender, RoutedEventArgs e)
    {
        bool ai = UseAi.IsChecked == true;
        if (ai) _previousScale = ScaleChoice.SelectedIndex;
        ScaleChoice.SelectedIndex = ai ? 2 : _previousScale;
        ScaleChoice.IsEnabled = !ai;
        CpuOnly.Visibility = ai ? Visibility.Visible : Visibility.Collapsed;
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
            int scale = ScaleChoice.SelectedIndex + 2;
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
            Status.Text = $"{result.Engine} · Saved {result.Width} × {result.Height} to {result.Path}";
        });
    }

    private void CancelResize(object sender, RoutedEventArgs e) => _active?.Cancel();

    private async Task RunAsync(Func<CancellationToken, Task> work)
    {
        if (_active is not null) return;
        using var operation = new CancellationTokenSource();
        _active = operation;
        Choose.IsEnabled = ScaleChoice.IsEnabled = Format.IsEnabled = Export.IsEnabled = false;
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
            Choose.IsEnabled = ModelButton.IsEnabled = CpuOnly.IsEnabled = Format.IsEnabled = true;
            UseAi.IsEnabled = _modelPath != null;
            ScaleChoice.IsEnabled = UseAi.IsChecked != true;
            Export.IsEnabled = _source is not null;
            _active = null;
            if (_closeRequested) _owner.Close();
        }
    }
}
