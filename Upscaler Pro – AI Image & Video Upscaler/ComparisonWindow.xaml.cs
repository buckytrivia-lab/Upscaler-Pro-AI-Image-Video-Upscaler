using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Foundation;
using Windows.System;

namespace Upscaler_Pro___AI_Image___Video_Upscaler;

public sealed partial class ComparisonWindow : Window
{
    private readonly double width, height;
    private double zoom, dx, dy;
    private bool dragging, splitting;
    private Point start;
    private bool SideBySide => Mode.SelectedIndex == 1;

    internal ComparisonWindow(MediaJob job, ElementTheme theme)
    {
        InitializeComponent();
        Mode.SelectedIndex = 1;
        Surface.RequestedTheme = theme;
        Title = "Compare · " + job.Name;
        var result = job.Result!;
        width = result.Width;
        height = result.Height;
        Before.Text = $"Original · {job.Width} × {job.Height} · {job.Name}";
        After.Text = $"Upscaled · {width} × {height} · {Path.GetFileName(job.Saved)}";
        ToolTipService.SetToolTip(Before, job.Source);
        ToolTipService.SetToolTip(After, job.Saved);
        Engine.Text = job.DisplayEngine + " · Generated details may differ from the original.";
        Closed += CloseComparison;
        Surface.KeyDown += EscapeFullscreen;
    }

    private void EscapeFullscreen(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape && AppWindow.Presenter.Kind == AppWindowPresenterKind.FullScreen)
            AppWindow.SetPresenter(AppWindowPresenterKind.Default);
    }

    internal async Task LoadAsync(MediaJob job)
    {
        if (disposed) return;
        if (job.Clip != null)
        {
            await OpenVideo(job);
            return;
        }
        static async Task<BitmapImage> Load(string path)
        {
            using var stream = File.OpenRead(path);
            using var input = stream.AsRandomAccessStream();
            var bitmap = new BitmapImage();
            await bitmap.SetSourceAsync(input);
            return bitmap;
        }
        var original = await Load(job.Source);
        if (disposed) return;
        var enhanced = await Load(job.Saved);
        if (disposed) return;
        Original.Source = original;
        Enhanced.Source = enhanced;
        Draw();
    }

    private double FitScale => Math.Min(Stage.ActualWidth / (SideBySide ? 2 : 1) / width, Stage.ActualHeight / height);
    private double Dpi => Surface.XamlRoot?.RasterizationScale ?? 1;
    private void Draw()
    {
        if (disposed || width == 0 || Split == null || Stage.ActualWidth < 2 || Stage.ActualHeight < 2) return;
        double area = Stage.ActualWidth, h = Stage.ActualHeight;
        double pane = SideBySide ? area / 2 : area;
        double scale = zoom == 0 ? FitScale : zoom / Dpi;
        double w = width * scale, imageHeight = height * scale;
        double xMax = Math.Max(0, (w - pane) / 2), yMax = Math.Max(0, (imageHeight - h) / 2);
        dx = Math.Clamp(dx, -xMax, xMax);
        dy = Math.Clamp(dy, -yMax, yMax);
        double x = (pane - w) / 2 + dx;
        double cut = SideBySide ? pane : area * Split.Value / 100;
        FrameworkElement first = (FrameworkElement?)originalVideo ?? Original;
        FrameworkElement second = (FrameworkElement?)enhancedVideo ?? Enhanced;
        first.Width = second.Width = w;
        first.Height = second.Height = imageHeight;
        Canvas.SetLeft(first, x);
        Canvas.SetLeft(second, x + (SideBySide ? pane : 0));
        Canvas.SetTop(first, (h - imageHeight) / 2 + dy);
        Canvas.SetTop(second, (h - imageHeight) / 2 + dy);
        Left.Clip = new RectangleGeometry { Rect = new Rect(0, 0, cut, h) };
        Right.Clip = new RectangleGeometry { Rect = new Rect(cut, 0, area - cut, h) };
        Divider.Margin = new Thickness(Math.Max(0, cut - 1), 0, 0, 0);
        Factor.Text = $"{scale * Dpi:P0}";
    }

    private void ChangeMode(object sender, SelectionChangedEventArgs e)
    {
        if (Split == null) return;
        Split.Visibility = SideBySide ? Visibility.Collapsed : Visibility.Visible;
        Draw();
    }
    private void ResizeStage(object sender, SizeChangedEventArgs e) => Draw();
    private void Slide(object sender, RangeBaseValueChangedEventArgs e) => Draw();
    private void SetZoom(double value)
    {
        zoom = value;
        Detail.IsChecked = zoom == 2;
        if (zoom == 0) dx = dy = 0;
        Draw();
    }
    private void Inspect(object sender, RoutedEventArgs e) => SetZoom(Detail.IsChecked == true ? 2 : 0);
    private void Fit(object sender, RoutedEventArgs e) => SetZoom(0);
    private void Actual(object sender, RoutedEventArgs e) => SetZoom(1);
    private void Zoom(double ratio) => SetZoom(Math.Clamp((zoom == 0 ? FitScale * Dpi : zoom) * ratio, .1, 32));
    private void ZoomIn(object sender, RoutedEventArgs e) => Zoom(1.25);
    private void ZoomOut(object sender, RoutedEventArgs e) => Zoom(.8);
    private void Wheel(object sender, PointerRoutedEventArgs e) => Zoom(e.GetCurrentPoint(Stage).Properties.MouseWheelDelta > 0 ? 1.25 : .8);
    private void Full(object sender, RoutedEventArgs e) => AppWindow.SetPresenter(
        AppWindow.Presenter.Kind == AppWindowPresenterKind.FullScreen ? AppWindowPresenterKind.Default : AppWindowPresenterKind.FullScreen);

    private void Down(object sender, PointerRoutedEventArgs e)
    {
        start = e.GetCurrentPoint(Stage).Position;
        splitting = !SideBySide && Math.Abs(start.X - Stage.ActualWidth * Split.Value / 100) <= 16;
        dragging = Stage.CapturePointer(e.Pointer);
    }
    private void Up(object sender, PointerRoutedEventArgs e)
    {
        if (!dragging) return;
        dragging = false;
        Stage.ReleasePointerCapture(e.Pointer);
    }
    private void MovePointer(object sender, PointerRoutedEventArgs e)
    {
        if (!dragging) return;
        var pt = e.GetCurrentPoint(Stage).Position;
        if (splitting) Split.Value = Math.Clamp(pt.X / Stage.ActualWidth * 100, 0, 100);
        else { dx += pt.X - start.X; dy += pt.Y - start.Y; Draw(); }
        start = pt;
    }

    private void PanKey(object sender, KeyRoutedEventArgs e)
    {
        switch (e.Key)
        {
            case VirtualKey.Left: dx += 32; break;
            case VirtualKey.Right: dx -= 32; break;
            case VirtualKey.Up: dy += 32; break;
            case VirtualKey.Down: dy -= 32; break;
            default: return;
        }
        e.Handled = true;
        Draw();
    }
}
