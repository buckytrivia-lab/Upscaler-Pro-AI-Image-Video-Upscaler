using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using System;
using System.IO;
using System.Threading.Tasks;
using Windows.Media;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage;

namespace Upscaler_Pro___AI_Image___Video_Upscaler;

public sealed partial class ComparisonWindow
{
    private MediaPlayerElement? originalVideo, enhancedVideo;
    private MediaPlayer? primary, secondary;
    private MediaSource? inputSource, outputSource;
    private MediaTimelineController? timeline;
    private DispatcherTimer? monitor;
    private bool disposed, updating, resume, ended;
    private double? pending;
    private long lastSeek, openedAt, stalledAt, correction;
    private int errors;
    private bool bufferPause;
    private double lastPicture, frameRate;

    private void CloseComparison(object sender, WindowEventArgs args)
    {
        Closed -= CloseComparison;
        Surface.KeyDown -= EscapeFullscreen;
        ReleasePlayback();
    }

    // Only the UI dispatcher updates this barrier. Retain no XAML references in
    // native shutdown work. Prevent rapid reopen from piling up decoder sessions.
    internal static Task PendingRelease { get; private set; } = Task.CompletedTask;

    private async Task OpenVideo(MediaJob job)
    {
        Transport.Visibility = Visibility.Visible;
        Mute.IsEnabled = Volume.IsEnabled = job.Clip!.Audio;
        frameRate = job.Clip.Fps;
        PlaybackStatus.Text = "Opening videos…";
        var input = await StorageFile.GetFileFromPathAsync(job.Source);
        if (disposed) return;
        var output = await StorageFile.GetFileFromPathAsync(job.Saved);
        if (disposed) return;
        while (!PendingRelease.IsCompleted)
        {
            PlaybackStatus.Text = "Closing previous comparison…";
            await PendingRelease.WaitAsync(TimeSpan.FromSeconds(5));
            if (disposed) return;
        }
        timeline = new MediaTimelineController();
        primary = new MediaPlayer();
        secondary = new MediaPlayer();
        inputSource = MediaSource.CreateFromStorageFile(input);
        outputSource = MediaSource.CreateFromStorageFile(output);
        originalVideo = Attach(primary, Left, inputSource, false);
        enhancedVideo = Attach(secondary, Right, outputSource, true);
        openedAt = Environment.TickCount64;
        monitor = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };
        monitor.Tick += MonitorPlayback;
        monitor.Start();
        Draw();
    }

    private MediaPlayerElement Attach(MediaPlayer player, Canvas parent, MediaSource source, bool silent)
    {
        player.AutoPlay = false;
        player.CommandManager.IsEnabled = false;
        player.IsMuted = silent;
        player.Volume = silent ? 0 : Volume.Value / 100;
        player.TimelineController = timeline;
        player.MediaFailed += PlaybackFailed;
        var view = new MediaPlayerElement { AreTransportControlsEnabled = false, Stretch = Stretch.Uniform, IsHitTestVisible = false };
        parent.Children.Add(view);
        view.SetMediaPlayer(player);
        try { player.Source = source; }
        catch
        {
            view.SetMediaPlayer(null);
            throw;
        }
        return view;
    }

    private void PlaybackFailed(MediaPlayer sender, MediaPlayerFailedEventArgs args)
    {
        string reason = $"{args.Error} HRESULT 0x{args.ExtendedErrorCode?.HResult:X8}";
        DispatcherQueue.TryEnqueue(() => StopWithError(reason));
    }

    private void StopWithError(string reason)
    {
        if (disposed) return;
        ReleasePlayback();
        Transport.Visibility = Visibility.Collapsed;
        PlaybackStatus.Text = "Could not play both videos together. Check file access, codec support and graphics drivers, then reopen comparison.";
        try { File.WriteAllText(Path.Combine(ApplicationData.Current.LocalCacheFolder.Path, "comparison-error.log"), $"{DateTimeOffset.Now:O} {reason}"); }
        catch (Exception) { System.Diagnostics.Debug.WriteLine(reason); }
    }

    partial void TraceStage(string stage);

    private void ReleasePlayback()
    {
        if (disposed) return;
        disposed = true;
        if (primary == null && secondary == null)
        {
            Original.Source = Enhanced.Source = null;
            return;
        }
        if (monitor != null)
        {
            monitor.Stop();
            monitor.Tick -= MonitorPlayback;
        }
        static void Safe(Action action)
        {
            try { action(); } catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
        }
        TraceStage("pause");
        Safe(() => timeline?.Pause());
        // Detach both visual surfaces before shutting down either synchronized player.
        void Detach(MediaPlayer? player, MediaPlayerElement? view)
        {
            if (player == null) return;
            Safe(() => player.MediaFailed -= PlaybackFailed);
            TraceStage("detach view");
            Safe(() => view?.SetMediaPlayer(null));
        }
        Detach(primary, originalVideo);
        Detach(secondary, enhancedVideo);
        Safe(() => Left.Children.Clear());
        Safe(() => Right.Children.Clear());
        originalVideo = enhancedVideo = null;
        // Source reset and Close can both wait for native playback callbacks.
        // Leave the dispatcher free to process those callbacks during disposal.
        static Task Shutdown(MediaPlayer? first, MediaPlayer? second, MediaSource? input,
            MediaSource? output, MediaTimelineController? clock) => Task.Run(() =>
        {
            Safe(() => first?.Dispose());
            Safe(() => second?.Dispose());
            Safe(() => input?.Dispose());
            Safe(() => output?.Dispose());
            GC.KeepAlive(clock);
        });
        var release = Shutdown(primary, secondary, inputSource, outputSource, timeline);
        PendingRelease = PendingRelease.IsCompleted ? release : Task.WhenAll(PendingRelease, release);
        primary = secondary = null;
        timeline = null;
        monitor = null;
        inputSource = outputSource = null;
    }

    private void TogglePlayback(object sender, RoutedEventArgs e)
    {
        if (timeline == null) return;
        try
        {
            resume = !resume;
            if (!resume) timeline.Pause();
            else if (pending == null && !bufferPause)
            {
                if (ended) timeline.Position = TimeSpan.Zero;
                ended = false;
                timeline.Resume();
            }
            PlayButton.Content = resume ? "Pause" : "Play";
        }
        catch (Exception ex) { StopWithError($"{ex.GetType().Name} HRESULT 0x{ex.HResult:X8}"); }
    }

    private void SeekChanged(object sender, RangeBaseValueChangedEventArgs args)
    {
        if (updating || timeline == null || !Seek.IsEnabled) return;
        try
        {
            if (pending == null) timeline.Pause();
            pending = args.NewValue;
            lastSeek = Environment.TickCount64;
        }
        catch (Exception ex) { StopWithError($"{ex.GetType().Name} HRESULT 0x{ex.HResult:X8}"); }
    }

    private void AudioChanged(object sender, RoutedEventArgs e) => SetSound();
    private void VolumeChanged(object sender, RangeBaseValueChangedEventArgs args) => SetSound();
    private void SetSound()
    {
        if (primary == null) return;
        try
        {
            primary.IsMuted = Mute.IsChecked == true;
            primary.Volume = Volume.Value / 100;
        }
        catch (Exception ex) { StopWithError($"{ex.GetType().Name} HRESULT 0x{ex.HResult:X8}"); }
    }

    private void MonitorPlayback(object? sender, object args)
    {
        if (disposed || timeline == null || primary == null || secondary == null) return;
        try
        {
            long now = Environment.TickCount64;
            var a = primary.PlaybackSession;
            var b = secondary.PlaybackSession;
            if (timeline.State == MediaTimelineControllerState.Error) throw new InvalidOperationException("Timeline failure");
            if (!PlayButton.IsEnabled)
            {
                if (now - openedAt > 15000) throw new TimeoutException("Opening timed out");
                if (!a.CanSeek || !b.CanSeek || a.NaturalDuration <= TimeSpan.Zero || b.NaturalDuration <= TimeSpan.Zero) return;
                Seek.Maximum = Math.Min(a.NaturalDuration.TotalSeconds, b.NaturalDuration.TotalSeconds);
                // Avoid seeking into trailing AAC padding at the end of a clip.
                lastPicture = Math.Max(0, Seek.Maximum - 1 / frameRate);
                timeline.Position = TimeSpan.Zero;
                PlayButton.IsEnabled = Seek.IsEnabled = true;
            }
            if (ended && pending == null && !resume) return;
            if (pending is double target)
            {
                if (now - lastSeek < 140) return;
                pending = null;
                ended = target >= Seek.Maximum;
                timeline.Position = TimeSpan.FromSeconds(ended ? lastPicture : target);
                if (resume && !ended && !bufferPause) timeline.Resume();
                PlayButton.Content = resume ? "Pause" : "Play";
                correction = now;
            }
            // The native timeline stalls all attached players while either is buffering.
            if (timeline.State == MediaTimelineControllerState.Stalled ||
                a.PlaybackState == MediaPlaybackState.Buffering || b.PlaybackState == MediaPlaybackState.Buffering)
            {
                if (timeline.State == MediaTimelineControllerState.Running)
                {
                    timeline.Pause();
                    bufferPause = true;
                }
                if (stalledAt == 0) stalledAt = now;
                if (now - stalledAt > 12000) throw new TimeoutException("Buffer timeout");
                PlaybackStatus.Text = "Buffering…";
                return;
            }
            if (bufferPause)
            {
                bufferPause = false;
                if (resume && !ended) timeline.Resume();
            }
            stalledAt = 0;
            PlaybackStatus.Text = "";
            double seconds = timeline.Position.TotalSeconds;
            if (seconds >= Seek.Maximum || ended)
            {
                if (resume) timeline.Pause();
                if (!ended) timeline.Position = TimeSpan.FromSeconds(lastPicture);
                ended = true;
                resume = false;
                PlayButton.Content = "Replay";
                seconds = Seek.Maximum;
            }
            double drift = Math.Abs((a.Position - b.Position).TotalMilliseconds);
            if (!ended && now - correction > 1000 && drift > 80)
            {
                if (++errors >= 4)
                {
                    if (errors >= 6) throw new InvalidOperationException($"Persistent drift {drift} ms");
                    timeline.Position = TimeSpan.FromSeconds(seconds);
                    correction = now;
                }
            }
            else if (drift <= 80) errors = 0;
            updating = true;
            Seek.Value = seconds;
            updating = false;
            static string Stamp(double t) => TimeSpan.FromSeconds(t).ToString(@"hh\:mm\:ss\.ff");
            TimeLabel.Text = Stamp(seconds) + " / " + Stamp(Seek.Maximum);
        }
        catch (Exception ex) { StopWithError($"{ex.GetType().Name} HRESULT 0x{ex.HResult:X8}"); }
    }
}
