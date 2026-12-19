using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.UI.Xaml.Media.Imaging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Upscaler_Pro___AI_Image___Video_Upscaler.Video;
using System.Threading.Tasks;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.FileProperties;
using Windows.Storage.Pickers;
using Upscaler_Pro___AI_Image___Video_Upscaler.Imaging;

namespace Upscaler_Pro___AI_Image___Video_Upscaler;

public sealed partial class MainPage : Page
{
    private sealed class Workspace(bool video)
    {
        internal bool Video => video;
        internal readonly List<MediaJob> Items = [];
        internal readonly HashSet<string> Paths = MediaImport.NewPaths();
        internal string? Folder;
        internal string Message = "";
        internal bool Recursive;
        internal int Scale = video ? 2 : 4;
        internal CancellationTokenSource? Import;
        internal string[] Extensions => Video ? MediaImport.Videos : MediaImport.Images;
    }

    private readonly Workspace images = new(false), videos = new(true);
    private readonly BatchScheduler scheduler = new();
    private readonly SemaphoreSlim thumbnails = new(3);
    private readonly Dictionary<MediaJob, ComparisonWindow> comparisons = [];
    private Workspace page = null!;
    private MainWindow host = null!;
    private bool closing;

    private readonly DispatcherTimer outputCheck = new() { Interval = TimeSpan.FromSeconds(2) };

    partial void AttachSmoke();
    partial void ObserveDialog(ContentDialog dialog);

    public MainPage()
    {
        InitializeComponent();
        AttachSmoke();
        outputCheck.Tick += (_, _) => CheckVisibleOutputs();
    }

    private readonly HashSet<Button> compareButtons = [];
    private void TrackCompare(object sender, RoutedEventArgs e)
    {
        compareButtons.Add((Button)sender);
        if (!closing && !outputCheck.IsEnabled) outputCheck.Start();
    }

    private void UntrackCompare(object sender, RoutedEventArgs e)
    {
        compareButtons.Remove((Button)sender);
        if (compareButtons.Count == 0) outputCheck.Stop();
    }

    private bool checking;
    private async void CheckVisibleOutputs()
    {
        if (checking || closing) return;
        checking = true;
        try
        {
            foreach (var button in compareButtons.ToArray())
            {
                if (closing) break;
                if (button.IsLoaded && button.DataContext is MediaJob job && job.Ready) await job.CheckOutputAsync();
            }
        }
        finally { checking = false; }
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        host = (MainWindow)e.Parameter;
        host.AppWindow.Closing += Closing;
        host.Activated += (_, args) =>
        {
            if (args.WindowActivationState != WindowActivationState.Deactivated) CheckVisibleOutputs();
        };
        foreach (var selector in new[] { Model, VideoModel })
        {
            void DescribeSelection()
            {
                if (selector.SelectedItem is not ComboBoxItem item) return;
                var description = ToolTipService.GetToolTip(item) as string ?? "";
                ToolTipService.SetToolTip(selector, description);
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetHelpText(selector, description);
            }
            DescribeSelection();
            selector.SelectionChanged += (_, _) => { DescribeSelection(); UpdateHardware(); };
        }
        host.Closed += (_, _) =>
        {
            // Window.Close() may bypass AppWindow.Closing on programmatic shutdown.
            CloseComparisons();
            probeLifetime.Cancel();
        };
        Nav.SelectedItem = Nav.MenuItems[0];
        if (page == null) Select(images);
    }

    private void CloseComparisons()
    {
        closing = true;
        outputCheck.Stop();
        compareButtons.Clear();
        var windows = comparisons.Values.ToArray();
        comparisons.Clear();
        foreach (var window in windows) window.Close();
    }

    private void Closing(Microsoft.UI.Windowing.AppWindow sender, Microsoft.UI.Windowing.AppWindowClosingEventArgs args)
    {
        CloseComparisons();
        var cleanup = ComparisonWindow.PendingRelease;
        bool releasing = !cleanup.IsCompleted;
        if (!scheduler.Busy && activeBatch==null && images.Import == null && videos.Import == null &&
            !releasing && !waitingForRelease) return;
        if (releasing && !waitingForRelease)
        {
            waitingForRelease = true;
            _ = FinishClosingAsync(cleanup);
        }
        args.Cancel = true;
        scheduler.PauseRequested = true;
        scheduler.CancelCurrent();
        images.Import?.Cancel();
        videos.Import?.Cancel();
    }

    private bool waitingForRelease;
    private async Task FinishClosingAsync(Task cleanup)
    {
        await Task.Yield();
        await Task.WhenAny(cleanup, Task.Delay(TimeSpan.FromSeconds(5)));
        waitingForRelease = false;
        if (closing) Refresh();
    }

    private void Navigate(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (host != null) Select(args.SelectedItem == Nav.MenuItems[1] ? videos : images);
    }

    private void Select(Workspace target)
    {
        if (page != null) page.Recursive = Recursive.IsChecked == true;
        page = target;
        // Use WinUI's native item vector. A managed generic ItemsSource required
        // reflection-based collection projections missing from trimmed packages.
        Files.Items.Clear();
        foreach (var job in page.Items) Files.Items.Add(job);
        Recursive.IsChecked = page.Recursive;
        Formats.Visibility = page.Video ? Visibility.Visible : Visibility.Collapsed;
        Formats.Content = Media.Summary;
        Heading.Text = page.Video ? "Video Upscale" : "Image Upscale";
        HeadingIcon.Symbol = page.Video ? Symbol.Video : Symbol.Pictures;
        UpdateHardware();
        Add.Content = page.Video ? "＋ Add videos" : "＋ Add images";
        Empty.Text = page.Video ? "Drop videos or folders here" : "Drop PNG or JPEG images or folders here";
        Model.Visibility = Format.Visibility = Visible(!page.Video);
        VideoModel.Visibility = VideoFormat.Visibility = Visible(page.Video);
        OutputNote.Text = page.Video ? "H.264 · AAC when present · GPU required" :
            "8-bit sRGB · 96 DPI · Metadata omitted. Keep transparency with PNG. Existing files are preserved.";
        DisplayScale();
        Refresh();
    }

    private readonly CancellationTokenSource probeLifetime = new();
    private readonly Dictionary<Enhancement, Task<GraphicsDevice?>> probes = [];
    private int hardwareRequest;
    private bool videoGpu;
    private Workspace? activeBatch;

    private async void UpdateHardware()
    {
        if (page == null || probeLifetime.IsCancellationRequested) return;
        int request = ++hardwareRequest;
        bool video = page.Video;
        var kind = video ? (VideoModel.SelectedIndex == 1 ? Enhancement.General : Enhancement.Fast)
                         : (Model.SelectedIndex == 1 ? Enhancement.Fast : Enhancement.General);
        if (video) { videoGpu=false; Refresh(); }
        HardwareWarning.Visibility = Visibility.Collapsed;
        HardwareStatus.Text = HardwareDetail.Text = "Checking graphics hardware…";
        try
        {
            if (!probes.TryGetValue(kind, out var pending))
                probes[kind] = pending = ImageProcessor.ProbeAsync(kind, probeLifetime.Token);
            var gpu = await pending;
            if (request != hardwareRequest || probeLifetime.IsCancellationRequested) return;
            if (gpu != null)
            {
                if (video) { videoGpu=true; Refresh(); }
                HardwareStatus.Text = "Hardware acceleration available · " + gpu.Name;
                HardwareDetail.Text = "AI upscaling is accelerated by your graphics hardware.";
            }
            else
            {
                probes.Remove(kind);
                HardwareStatus.Text = video ? "Compatible GPU required" : "CPU processing available";
                HardwareDetail.Text = video ? NoVideoGpuException.Guidance
                    : "Images can still be upscaled on the CPU. Processing may take longer.";
                HardwareWarning.Text = HardwareDetail.Text;
                HardwareWarning.Visibility = Visibility.Visible;
            }
        }
        catch (OperationCanceledException) when (probeLifetime.IsCancellationRequested) { }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            probes.Remove(kind);
            if (request != hardwareRequest || probeLifetime.IsCancellationRequested) return;
            HardwareStatus.Text = "Graphics acceleration unavailable";
            HardwareWarning.Text = HardwareDetail.Text = "Unable to verify the AI model or graphics device. Check the installation and graphics drivers.";
            HardwareWarning.Visibility = Visibility.Visible;
        }
    }

    private static Visibility Visible(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;
    private void LayoutChanged(object sender, SizeChangedEventArgs e)
    {
        if (Panel == null) return;
        bool stack = e.NewSize.Width < 720;
        Grid.SetRow(Panel, stack ? 1 : 0);
        Grid.SetColumn(Panel, stack ? 0 : 1);
        Side.Width = new GridLength(stack ? 0 : 340);
        Lower.Height = stack ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
    }

    private bool wideList;
    private void ListSize(object sender, SizeChangedEventArgs e)
    {
        wideList = e.NewSize.Width >= 760;
        UpdateHeadings();
    }

    private void UpdateHeadings() => ColumnHeadings.Visibility = Visible(wideList && Files.Items.Count > 0);

    private void RowSize(object sender, SizeChangedEventArgs e)
    {
        var row = (Grid)sender;
        bool narrow = e.NewSize.Width < 742;
        var metadata = (Grid)row.FindName("Metadata");
        Grid.SetRow(metadata, narrow ? 1 : 0);
        Grid.SetColumn(metadata, narrow ? 0 : 2);
        Grid.SetColumnSpan(metadata, narrow ? 6 : 1);
        row.ColumnDefinitions[2].Width = new GridLength(narrow ? 0 : 364);
        row.ColumnDefinitions[0].Width = new GridLength(e.NewSize.Width < 420 ? 0 : 76);
        ((FrameworkElement)row.FindName("Photo")).Visibility = Visible(e.NewSize.Width >= 420);
        ((FrameworkElement)row.FindName("LocalHeadings")).Visibility = Visible(narrow);
        row.RowSpacing = narrow ? 8 : 0;
    }

    private void Refresh()
    {
        if (closing && !waitingForRelease && !scheduler.Busy && activeBatch==null && images.Import == null && videos.Import == null)
        {
            host.Close();
            return;
        }
        var items = page.Items;
        int waiting = items.Count(j => j.State == JobState.Waiting);
        int complete = items.Count(j => j.Ready);
        bool running = scheduler.Busy && page == activeBatch;
        int cancelled = items.Count(j => j.State == JobState.Cancelled);
        int processing = items.Count(j => j.State == JobState.Processing);
        int failed = items.Count(j => j.State == JobState.Failed);
        int unsupported = items.Count(j => j.State == JobState.Unsupported);
        var counts = new List<string> { items.Count == 1 ? "1 file" : $"{items.Count} files" };
        if (complete > 0) counts.Add($"{complete} completed");
        if (processing > 0) counts.Add($"{processing} processing");
        if (waiting > 0) counts.Add($"{waiting} queued");
        if (failed > 0) counts.Add($"{failed} failed");
        if (cancelled > 0) counts.Add($"{cancelled} cancelled");
        if (unsupported > 0) counts.Add(page.Video ? $"{unsupported} unavailable" : $"{unsupported} exceed buffer capacity · reduce scale");
        Summary.Text = string.Join("  ·  ", counts);
        Empty.Visibility = Visible(items.Count == 0);
        UpdateHeadings();
        Add.IsEnabled = Folder.IsEnabled = Recursive.IsEnabled = page.Import == null;
        StopImport.Visibility = Visible(page.Import != null);
        Clear.IsEnabled = page.Import == null && items.Any(j => j.State != JobState.Processing);
        Start.Content = page.Video ? "▷  Upscale videos" : "▷  Upscale images";
        Start.IsEnabled = (!page.Video || videoGpu) && !scheduler.Busy && activeBatch==null && waiting > 0 && page.Import == null;
        Pause.Visibility = Visible(running);
        Pause.Content = scheduler.PauseRequested ? "Keep processing" : "Pause after current";
        Overall.Visibility = Visible(running);
        OverallBar.Maximum = Math.Max(1, scheduler.Total);
        OverallBar.Value = scheduler.Settled;
        BatchCount.Text = $"{scheduler.Settled} of {scheduler.Total} jobs finished" +
            (scheduler.PauseRequested ? running ? " · Pausing" : " · Paused" : "");
        Status.Text = page.Message;
        ToolTipService.SetToolTip(Status, page.Message);
        string path = page.Folder ?? host.Destination;
        Destination.Text = path.Length > 0 ? path : "Choose a folder";
        ToolTipService.SetToolTip(Destination, Destination.Text);
        ResetFolder.Visibility = Visible(page.Folder != null);
    }

    private void DisplayScale()
    {
        foreach (ToggleButton button in Scales.Children)
            button.IsChecked = Grid.GetColumn(button) + 2 == page.Scale;
    }

    private void ScaleClick(object sender, RoutedEventArgs e)
    {
        page.Scale = Grid.GetColumn((ToggleButton)sender) + 2;
        DisplayScale();
        foreach (var job in page.Items.Where(j => j.State is JobState.Waiting or JobState.Unsupported))
        {
            job.Scale = page.Scale;
            job.Update(job.State, job.Label);
        }
        Refresh();
    }

    private async void Settings(object sender, RoutedEventArgs e)
    {
        await dialogs.WaitAsync();
        try { if (!closing && await host.SettingsAsync()) Refresh(); }
        finally { dialogs.Release(); }
    }

    private async void Browse(object sender, RoutedEventArgs e)
    {
        var target = page;
        try
        {
            if (await host.BrowseAsync() is not string path) return;
            target.Folder = await Task.Run(() => OutputFolder.Validate(path));
            target.Message = "";
        }
        catch (Exception) { target.Message = "Choose an available, writable folder."; }
        Refresh();
    }

    private void UseDefault(object sender, RoutedEventArgs e)
    {
        page.Folder = null;
        Refresh();
    }

    private async void PickFiles(object sender, RoutedEventArgs e)
    {
        var target = page;
        try
        {
            var picker = new FileOpenPicker();
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(host));
            if (target.Video) picker.FileTypeFilter.Add("*");
            else foreach (string ext in target.Extensions) picker.FileTypeFilter.Add(ext);
            var files = await picker.PickMultipleFilesAsync();
            if (files.Count > 0) await Import(target, files.Select(f => f.Path).ToArray());
        }
        catch (Exception) { target.Message = "Could not import files. Try dropping local files here."; Refresh(); }
    }

    private async void PickFolder(object sender, RoutedEventArgs e)
    {
        var target = page;
        try
        {
            if (await host.BrowseAsync() is string path) await Import(target, [path]);
        }
        catch (Exception) { target.Message = "Choose an accessible folder."; Refresh(); }
    }

    private void DragFiles(object sender, DragEventArgs e) =>
        e.AcceptedOperation = page.Import == null && e.DataView.Contains(StandardDataFormats.StorageItems)
            ? DataPackageOperation.Copy : DataPackageOperation.None;

    private async void DropFiles(object sender, DragEventArgs e)
    {
        var target = page;
        var hold = e.GetDeferral();
        string[] paths;
        try { paths = await DropPaths(e.DataView); }
        catch (Exception) { target.Message = "Choose local files or folders."; Refresh(); return; }
        finally { hold.Complete(); }
        await Import(target, paths);
    }

    private static async Task<string[]> DropPaths(DataPackageView data) =>
        (await data.GetStorageItemsAsync()).Select(i => i.Path).ToArray();

    private void StopAdding(object sender, RoutedEventArgs e) => page.Import?.Cancel();

    private void ThumbnailLoaded(object sender, RoutedEventArgs e) => LoadThumb((Image)sender);
    private void ThumbnailChanged(FrameworkElement sender, DataContextChangedEventArgs args)
    {
        if (sender.IsLoaded) LoadThumb((Image)sender);
    }

    private async void LoadThumb(Image image)
    {
        if (closing || !image.IsLoaded) return;
        image.Source = null;
        if (image.DataContext is not MediaJob job) return;
        await thumbnails.WaitAsync();
        try
        {
            if (closing || !image.IsLoaded || image.DataContext != job) return;
            var file = await StorageFile.GetFileFromPathAsync(job.Source);
            using var stream = await file.GetThumbnailAsync(ThumbnailMode.SingleItem, 100);
            if (stream == null || closing || !image.IsLoaded || image.DataContext != job) return;
            var bitmap = new BitmapImage { DecodePixelWidth = 100 };
            await bitmap.SetSourceAsync(stream);
            if (!closing && image.IsLoaded && image.DataContext == job) image.Source = bitmap;
        }
        catch (Exception) { /* Windows may not have a thumbnail handler for this file. */ }
        finally { thumbnails.Release(); }
    }

    private static MediaJob Item(object sender) => (MediaJob)((FrameworkElement)sender).DataContext;

    private void Forget(Workspace workspace, MediaJob job)
    {
        workspace.Paths.Remove(job.Source);
        workspace.Items.Remove(job);
        if (page == workspace) Files.Items.Remove(job);
        job.Update(JobState.Removed, "");
    }

    private void Remove(object sender, RoutedEventArgs e)
    {
        var job = Item(sender);
        if (job.State == JobState.Processing)
        {
            job.Update(JobState.Processing, "Cancelling…");
            scheduler.CancelCurrent();
        }
        else Forget(page, job);
        Refresh();
    }

    private void ClearList(object sender, RoutedEventArgs e)
    {
        var active = page.Items.FirstOrDefault(j => j.State == JobState.Processing);
        foreach (var job in page.Items)
            if (job != active) job.Update(JobState.Removed, "");
        page.Items.Clear();
        Files.Items.Clear();
        page.Paths.Clear();
        if (active != null) { page.Items.Add(active); page.Paths.Add(active.Source); Files.Items.Add(active); }
        page.Message = active == null ? "" : "The current job will finish.";
        Refresh();
    }

    private void Retry(object sender, RoutedEventArgs e)
    {
        var job = Item(sender);
        job.Update(JobState.Waiting, "Queued for retry");
        job.Scale = page.Scale;
        Refresh();
    }

    private void PauseClick(object sender, RoutedEventArgs e)
    {
        scheduler.PauseRequested = !scheduler.PauseRequested;
        Refresh();
    }

    private async void Process(object sender, RoutedEventArgs e) => await RunBatch();

    private async Task RunBatch()
    {
        if (closing || activeBatch!=null || scheduler.Busy || (page.Video && !videoGpu)) return;
        activeBatch = page;
        var batch = page.Items.Where(j => j.State == JobState.Waiting).ToArray();
        page.Message = "";
        try { await scheduler.RunAsync(batch, j => j.State == JobState.Waiting, Execute, Refresh); }
        finally
        {
            try { await ImageProcessor.EndBatchAsync(); }
            finally { activeBatch=null; Refresh(); }
        }
    }

    private async Task Execute(MediaJob job, CancellationToken token)
    {
        if (job.Clip != null)
        {
            await ExecuteVideo(job,token);
            return;
        }
        var settings = new JobSettings(images.Scale, Model.SelectedIndex == 1 ? Enhancement.Fast : Enhancement.General,
            Format.SelectedIndex == 0 ? OutputFormat.Png : OutputFormat.Jpeg,
            images.Folder ?? host.Destination, images.Folder == null && host.Preferences.Folder == "");
        job.Snapshot = settings;
        job.Scale = settings.Scale;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        job.TilePercent = 0;
        job.Update(JobState.Processing, "Preparing AI…");
        Refresh();
        long lastUpdate = -100;
        var tiles = new Progress<TileProgress>(p =>
        {
            if (job.State != JobState.Processing || token.IsCancellationRequested) return;
            if (p.Completed > 0 && p.Completed < p.Total && clock.ElapsedMilliseconds - lastUpdate < 100) return;
            lastUpdate = clock.ElapsedMilliseconds;
            job.TilePercent = 100d * p.Completed / p.Total;
            job.Update(JobState.Processing, $"{job.TilePercent:F1}% · {p.Provider} · {p.Completed}/{p.Total} tiles · {clock.Elapsed.TotalSeconds:F1}s");
        });
        var progress = new Progress<string>(stage =>
        {
            if (job.State == JobState.Processing && !token.IsCancellationRequested)
                job.Update(JobState.Processing, stage);
        });
        try
        {
            job.Result = await Task.Run(() =>
            {
                job.VerifySource();
                var folder = OutputFolder.Validate(settings.Folder, settings.DefaultFolder);
                return ImageProcessor.UpscaleAsync(job.Source, folder, settings.Scale, settings.Format, token, settings.Model, progress, tiles);
            }, token);
            job.OutputRevision = File.GetLastWriteTimeUtc(job.Saved).Ticks;
            job.Elapsed = $"{clock.Elapsed.TotalSeconds:F1}s";
            job.Update(JobState.Completed, $"{job.Elapsed} · {job.DisplayEngine}");
            if (job.Result.Stats?.Provider == "CPU fallback")
            {
                probes.Remove(settings.Model);
                if (!page.Video && (Model.SelectedIndex == 1 ? Enhancement.Fast : Enhancement.General) == settings.Model)
                {
                    hardwareRequest++;
                    HardwareStatus.Text = "Graphics acceleration unavailable";
                    HardwareWarning.Text = HardwareDetail.Text = "Image upscaling switched to the CPU. Processing may take longer.";
                    HardwareWarning.Visibility = Visibility.Visible;
                }
            }
            await job.CheckOutputAsync();
        }
        catch (OperationCanceledException) { Forget(images, job); images.Message = "Job cancelled."; }
        catch (Exception ex)
        {
            job.Update(JobState.Failed, ex switch
            {
                NotSupportedException => ex.Message,
                IOException or UnauthorizedAccessException => "Failed · Check source, disk space and folder permissions.",
                OutOfMemoryException => "Failed · Free memory and retry.",
                _ => "AI export failed. Check the file and installation, then retry."
            });
        }
    }

    private async Task ExecuteVideo(MediaJob job, CancellationToken token)
    {
        var settings = new JobSettings(videos.Scale, VideoModel.SelectedIndex==0 ? Enhancement.Fast : Enhancement.General,
            default, videos.Folder ?? host.Destination, videos.Folder==null && host.Preferences.Folder=="",
            VideoQuality.SelectedIndex);
        job.Snapshot=settings;
        job.Scale=settings.Scale;
        job.TilePercent=0;
        job.Update(JobState.Processing,"Checking video and graphics hardware…");
        Refresh();
        var clock=System.Diagnostics.Stopwatch.StartNew();
        var progress=new Progress<VideoProgress>(p =>
        {
            if(job.State!=JobState.Processing || token.IsCancellationRequested || !ReferenceEquals(job.Snapshot,settings)) return;
            job.TilePercent=p.Percent;
            var percent = p.Percent is > 0 and < 100 ? $"{p.Percent:F1}% · " : "";
            job.Update(JobState.Processing,$"{percent}{clock.Elapsed.TotalSeconds:F1}s · {p.Stage}");
        });
        try
        {
            job.Result=await Task.Run(() =>
            {
                job.VerifySource();
                string folder=OutputFolder.Validate(settings.Folder,settings.DefaultFolder);
                return VideoProcessor.ExportAsync(job.Source,folder,new(settings.Scale,settings.Model,settings.Quality),token,progress);
            },token);
            job.Elapsed=$"{clock.Elapsed.TotalSeconds:F1}s";
            job.TilePercent=100;
            job.OutputRevision = File.GetLastWriteTimeUtc(job.Saved).Ticks;
            job.Update(JobState.Completed,$"{job.Elapsed} · {job.DisplayEngine}");
            await job.CheckOutputAsync();
        }
        catch(OperationCanceledException)
        {
            job.Update(JobState.Cancelled,"Cancelled · no video published");
        }
        catch(Exception error)
        {
            if(error is GraphicsFailure or NoVideoGpuException)
            {
                probes.Remove(settings.Model);
                videoGpu=false;
                if(page.Video) UpdateHardware();
            }
            if(error is VideoTimingException)
            {
                job.RejectVideo(error.Message);
                return;
            }
            job.Update(JobState.Failed,error switch
            {
                GraphicsFailure or NotSupportedException => error.Message,
                OutOfMemoryException => "Not enough available memory. Reduce the scale and retry.",
                InvalidDataException => "Video or audio validation failed. Check the source timing and format.",
                IOException or UnauthorizedAccessException => "Check access to the source and destination, and available disk space.",
                System.Runtime.InteropServices.COMException => "Windows could not decode or encode this video. Check the codec and try a smaller scale.",
                _ => "AI video export failed. Check the video, graphics drivers and output settings."
            });
        }
    }

    private async void OpenOutput(object sender, RoutedEventArgs e)
    {
        string path = Item(sender).Saved;
        try
        {
            if (await Windows.System.Launcher.LaunchFolderAsync(await StorageFolder.GetFolderFromPathAsync(Path.GetDirectoryName(path)!))) return;
        }
        catch (Exception) { }
        page.Message = $"Could not open the output folder for {Path.GetFileName(path)}. Check that the folder is still accessible.";
        Refresh();
    }

    private async void Compare(object sender, RoutedEventArgs e)
    {
        var job = Item(sender);
        await job.CheckOutputAsync();
        if (closing || !job.Ready) return;
        if (!job.CanCompare)
        {
            await ShowNotice("Comparison unavailable", "Restore the original and exported files to their previous locations.");
            return;
        }
        if (comparisons.TryGetValue(job, out var existing)) { existing.Activate(); return; }
        ComparisonWindow? window = null;
        try
        {
            job.VerifySource();
            if (File.GetLastWriteTimeUtc(job.Saved).Ticks != job.OutputRevision) throw new IOException();
            window = new ComparisonWindow(job, host.Content is FrameworkElement shell ? shell.RequestedTheme : ElementTheme.Default);
            comparisons.Add(job, window);
            window.Closed += OnClosed;
            void OnClosed(object closed, WindowEventArgs args)
            {
                window.Closed -= OnClosed;
                if (comparisons.TryGetValue(job, out var current) && current == window)
                    comparisons.Remove(job);
            }
            window.Activate();
            await window.LoadAsync(job);
        }
        catch (Exception)
        {
            // Failure of a previous async load must never close a replacement window.
            if (window != null)
            {
                if (!comparisons.TryGetValue(job, out var current) || current != window) return;
                window.Close();
            }
            if (closing) return;
            page.Message = ComparisonWindow.PendingRelease.IsCompleted
                ? "Comparison unavailable. Check that the original and output are unchanged and readable."
                : "The previous comparison is still closing. Try again in a moment.";
            Refresh();
        }
    }
}
