using System;
using System.ComponentModel;
using System.IO;
using Upscaler_Pro___AI_Image___Video_Upscaler.Video;
using Microsoft.UI.Xaml;
using Upscaler_Pro___AI_Image___Video_Upscaler.Imaging;

namespace Upscaler_Pro___AI_Image___Video_Upscaler;

internal enum JobState { Waiting, Processing, Completed, Failed, Cancelled, Unsupported, Removed }
internal sealed record JobSettings(int Scale, Enhancement Model, OutputFormat Format, string Folder, bool DefaultFolder, int Quality=1);

public sealed partial class MediaJob : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    public string Source { get; }
    // Keep diagnostic engine identifiers unchanged in ImageResult.
    internal string DisplayEngine => (Result?.Engine ?? "")
        .Replace("QuickSRNetLarge", "Enhanced Quality", StringComparison.Ordinal)
        .Replace("QuickSRNetSmall", "Fast Upscale", StringComparison.Ordinal);

    public string Name => Path.GetFileName(Source);
    internal uint Width { get; }
    internal uint Height { get; }
    internal long Revision { get; }
    internal long Bytes { get; }
    private readonly string? duration;
    internal VideoInfo? Clip { get; private set; }
    internal void RejectVideo(string reason)
    {
        if (Clip != null) Clip=Clip with { Problem=reason };
        Update(JobState.Unsupported, reason);
    }
    internal string CompareHint => "Compare original and exported result";
    internal JobState State { get; private set; }
    internal JobSettings? Snapshot { get; set; }
    internal ImageResult? Result { get; set; }
    internal long OutputRevision { get; set; }
    private int scale;
    internal int Scale
    {
        get => scale;
        set
        {
            scale = value;
            if (State is not (JobState.Waiting or JobState.Unsupported)) return;
            if (Clip?.ScaleIssue(value) is string issue)
                Update(JobState.Unsupported, issue);
            else if (!ImageProcessor.FitsBuffers(Width, Height, value))
                Update(JobState.Unsupported, "Output exceeds buffer capacity. Choose a smaller scale.");
            else if (State == JobState.Unsupported) Update(JobState.Waiting, "Queued");
        }
    }
    public double TilePercent { get; internal set; }
    public string Elapsed { get; internal set; } = "";
    public string Label { get; private set; }
    public bool Ready => State == JobState.Completed;
    public bool CanCompare { get; private set; }
    internal async System.Threading.Tasks.Task CheckOutputAsync()
    {
        if (!Ready) return;
        string path = Saved;
        bool available = await System.Threading.Tasks.Task.Run(() =>
        {
            try
            {
                VerifySource();
                return File.Exists(path) && File.GetLastWriteTimeUtc(path).Ticks == OutputRevision;
            }
            catch (NotSupportedException) { return false; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        });
        if (!Ready) return;
        if (available == CanCompare) return;
        CanCompare = available;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CanCompare)));
    }
    public string Badge => State switch
    {
        JobState.Completed => "✓ Completed",
        JobState.Waiting => "Queued",
        JobState.Unsupported => duration == null ? "Too large" : "Unavailable",
        _ => State.ToString()
    };
    public string Saved => Result?.Path ?? "";
    public Visibility Finished => Ready ? Visibility.Visible : Visibility.Collapsed;
    public Visibility Failed => State is JobState.Failed or JobState.Cancelled ? Visibility.Visible : Visibility.Collapsed;
    public Visibility Running => State == JobState.Processing ? Visibility.Visible : Visibility.Collapsed;
    public string ActionName => State == JobState.Processing ? "Cancel job" : "Remove from queue";
    public string FileType => Path.GetExtension(Source).TrimStart('.').ToUpperInvariant();
    public string FileSize => Bytes >= 1048576 ? $"{Bytes / 1048576d:N2} MB" : $"{Bytes / 1024d:N1} KB";
    public string Resolution => $"{Width} × {Height}";
    public string UpscaleResolution => Result is { } result ? $"{result.Width} × {result.Height}"
        : Width==0 || Height==0 ? "—" : $"{(long)Width * Scale} × {(long)Height * Scale}";
    public string Duration => duration ?? "";
    public Visibility ShowDuration => duration == null ? Visibility.Collapsed : Visibility.Visible;
    public Visibility ShowDetails => State is JobState.Failed or JobState.Cancelled or JobState.Processing or JobState.Completed or JobState.Unsupported
        ? Visibility.Visible : Visibility.Collapsed;

    internal MediaJob(FileInfo file, uint width, uint height, VideoInfo? clip)
    {
        Source = file.FullName;
        Revision = file.LastWriteTimeUtc.Ticks;
        Bytes = file.Length;
        Width = width;
        Height = height;
        Clip = clip;
        duration = clip == null ? null : clip.Duration <= 0 ? "Duration unavailable" :
            TimeSpan.FromTicks(clip.Duration).ToString(@"hh\:mm\:ss");
        Label = "Queued";
    }

    internal void Update(JobState state, string label)
    {
        State = state;
        Label = label;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }

    internal void VerifySource()
    {
        var file = new FileInfo(Source);
        if (file.Length != Bytes || file.LastWriteTimeUtc.Ticks != Revision)
            throw new NotSupportedException("Source changed. Remove and add it again.");
    }
}
