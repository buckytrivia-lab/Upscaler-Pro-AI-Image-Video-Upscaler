using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Upscaler_Pro___AI_Image___Video_Upscaler.Imaging;

namespace Upscaler_Pro___AI_Image___Video_Upscaler.Video;

internal sealed record VideoOptions(int Scale, Enhancement Model, int Quality);
internal sealed record VideoProgress(double Percent, string Stage);

internal sealed class NoVideoGpuException() : NotSupportedException(
    NoVideoGpuException.Guidance)
{
    internal const string Guidance = "Video upscaling requires a compatible graphics processor. No supported GPU was detected. Update your graphics drivers or use a device with compatible graphics hardware.";
}

internal static class VideoProcessor
{
    // All native waits and inference run on a worker. Only the owner of the
    // shared inference gate can change or release a session.
    internal static async Task<ImageResult> ExportAsync(string source, string folder, VideoOptions options,
        CancellationToken token, IProgress<VideoProgress>? progress = null)
    {
        await ImageProcessor.Gate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                var model = QuickModel.Resolve(Path.Combine(AppContext.BaseDirectory, "Assets"),
                    Path.Combine(Windows.Storage.ApplicationData.Current.LocalCacheFolder.Path, "Models"), token, options.Model);
                return Export(source, folder, options, model, token, progress);
            }, token).ConfigureAwait(false);
        }
        finally { ImageProcessor.Gate.Release(); }
    }

    private sealed class Timeline(VideoInfo format)
    {
        internal long Count, Start, End, AudioStart, AudioEnd;
        internal int Blocks;
        internal bool Preroll;
        internal long LeadingGap;

        internal void Add(int index, long pts, long duration)
        {
            if (duration <= 0 || pts < 0) throw new NotSupportedException("Unsupported timestamps or sample duration.");
            if (index == 0)
            {
                if (Count++ == 0) Start = pts;
                End = checked(pts + duration);
            }
            else
            {
                if (Blocks++ == 0) AudioStart = pts;
                // MF can clamp the negative timestamp of a priming AAC packet to zero.
                // Recognize just one completely overlapping leading packet.
                else if (format.AudioCodec == "AAC" && Blocks == 2 && pts == 0 && AudioStart == 0 &&
                    AudioEnd == duration && Math.Abs(duration * (double)format.Hz / 1e7 - 1024) < 1)
                    Preroll = true;
                // The Windows MP3 decoder trims 528 samples from the first block.
                // Preserve subsequent timestamps by filling only this measured gap.
                else if (format.AudioCodec == "MP3" && Blocks == 2 &&
                    Math.Abs((pts - AudioEnd) * (double)format.Hz / 1e7 - 528) < 0.1)
                    LeadingGap = pts - AudioEnd;
                else if (Math.Abs(pts - AudioEnd) > 10000) throw new VideoTimingException("Discontinuous audio is unsupported.");
                AudioEnd = checked(pts + duration);
            }
        }

        internal void Validate(VideoInfo info, Timeline? reference)
        {
            if (Count == 0 || (Blocks > 0) != info.Audio ||
               Math.Abs(Math.Max(End, AudioEnd) - info.Duration) > 1000000)
                throw new InvalidDataException("Missing samples or inconsistent media duration.");
            if (reference != null && (Count != reference.Count || Math.Abs(Start - reference.Start) > 10000 ||
                Math.Abs(End - reference.End) > 10000 || Math.Abs(AudioStart - reference.AudioStart) > 250000 ||
                Math.Abs(AudioEnd - reference.AudioEnd) > 250000))
                throw new InvalidDataException("Export changed the frame count, duration or audio timing.");
        }
    }

    internal static void ValidateImport(string path, VideoInfo info, CancellationToken token)
    {
        using var lifetime = new MediaLifetime();
        long bytes = checked((long)info.Width * info.Height * 4);
        if (bytes > Math.Min(Array.MaxLength, MemoryBudget.Available() / 4))
            throw new NotSupportedException("Insufficient memory to decode this frame size.");
        Verify(path, info, new byte[bytes], new byte[65536], token, null, false).Validate(info, null);
    }

    private static Timeline Verify(string path, VideoInfo info, byte[] frame, byte[] pcm, CancellationToken token,
        IProgress<VideoProgress>? progress, bool output)
    {
        using var reader = new Media();
        reader.Open(path, info.Width, info.Height, false, !info.Audio, info.Rate, hz: info.Hz, channels: info.OutputChannels);
        var timeline = new Timeline(info);
        var tick = Stopwatch.StartNew();
        while (true)
        {
            token.ThrowIfCancellationRequested();
            var (stream, _, pts, duration) = reader.Read(frame, pcm);
            if (stream < 0) break;
            timeline.Add(stream, pts, duration);
            if (stream == 0 && tick.ElapsedMilliseconds >= 500)
            {
                progress?.Report(new(output ? 100 : 0, $"{(output ? "Validating" : "Checking")} · {timeline.Count} frames"));
                tick.Restart();
            }
        }
        return timeline;
    }

    internal static void RequireSpace(ulong available, long required)
    {
        if (required < 0 || available < (ulong)required)
            throw new NotSupportedException("Not enough disk space. Free space or choose another destination.");
    }

    internal static ImageResult Export(string source, string folder, VideoOptions options, AiOptions model,
        CancellationToken token, IProgress<VideoProgress>? progress = null,
        IProgress<TileProgress>? tiles = null, System.Collections.Generic.IEnumerable<GraphicsDevice>? adapters = null)
    {
        var elapsed = Stopwatch.StartNew();
        token.ThrowIfCancellationRequested();
        using var guard = File.Open(source, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var lifetime = new MediaLifetime();
        var info = Media.Inspect(source);
        if (info.ScaleIssue(options.Scale) is string reason) throw new NotSupportedException(reason);
        int w = checked(info.Width * options.Scale), h = checked(info.Height * options.Scale);
        long bytes = 4L * w * h;
        long budget = Math.Min(MemoryBudget.Available(), GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 2);
        if (bytes * 8 + 384L * 1024 * 1024 > budget) throw new OutOfMemoryException();
        int bits = options.Quality switch { 0 => 2, 1 => 4, 2 => 6, _ => throw new ArgumentOutOfRangeException(nameof(options)) };
        int bitrate = Math.Clamp(checked(w * h * bits), 1000000, 50000000);
        void Space(long needed)
        {
            if (!GetDiskFreeSpaceEx(folder, out ulong free, out _, out _))
                throw new IOException("Cannot check destination space.");
            RequireSpace(free, needed);
        }
        Space(checked((long)(info.Duration / 1e7 * (bitrate + 160000) / 8 * 1.5) + 16777216));
        var gpu = GraphicsProbe.Find(model, token, adapters) ?? throw new NoVideoGpuException();
        var strict = model with { Adapter = gpu.Index, PreferDirectML = true, RequireGpu = true, OpaqueVideo = true };
        string temp = Path.Combine(folder, $".upscale-{Guid.NewGuid():N}.mp4");
        var sink = new Media();
        bool published = false;
        try
        {
            byte[] input = new byte[info.Width * info.Height * 4], pcm = new byte[65536], output = new byte[checked((int)bytes)];
            progress?.Report(new(0, "Checking frames and audio…"));
            var original = Verify(source, info, input, pcm, token, progress, false);
            original.Validate(info, null);
            var clock = Stopwatch.StartNew();
            using (sink)
            using (var reader = new Media())
            {
                reader.Open(source, info.Width, info.Height, false, !info.Audio, info.Rate, hz: info.Hz, channels: info.OutputChannels);
                // Negotiate encoder input and output before the first source frame goes through AI.
                sink.Open(temp, w, h, true, !info.Audio, info.Rate, hz: info.Hz, channels: info.OutputChannels, bitrate: bitrate, exclusive: true);
                var timeline = new Timeline(info);
                long last = -250;
                // Preflight reached EOF under the same read lock. Do not ask MF
                // for another sample after both verified streams are exhausted.
                while (timeline.Count < original.Count || timeline.Blocks < original.Blocks)
                {
                    token.ThrowIfCancellationRequested();
                    (int stream, int len, long pts, long duration) sample;
                    try { sample = reader.Read(input, pcm); }
                    catch (COMException ex)
                    {
                        throw new InvalidDataException($"Decoder failed after {timeline.Count} frames and {timeline.Blocks} audio packets (0x{ex.HResult:X8}).", ex);
                    }
                    var (stream, len, pts, duration) = sample;
                    if (stream < 0) throw new InvalidDataException("Source ended before the verified sample count.");
                    timeline.Add(stream, pts, duration);
                    if (stream == 1)
                    {
                        if (original.Preroll && timeline.Blocks == 1) continue;
                        if (timeline.Blocks == 2 && timeline.LeadingGap > 0)
                            sink.Write(1, new byte[528 * info.OutputChannels * 2], pts - timeline.LeadingGap, timeline.LeadingGap);
                        sink.Write(1, pcm.AsSpan(0, len), pts, duration);
                        continue;
                    }
                    if (timeline.Count % 30 == 1) Space(16777216);
                    for (int i = 3; i < input.Length; i += 4) input[i] = 255;
                    var result = QuickModel.Run(strict, input, info.Width, info.Height, options.Scale, token, null, tiles, destination: output);
                    if (result.Stats.Provider != "DirectML") throw new GraphicsFailure();
                    token.ThrowIfCancellationRequested();
                    sink.Write(0, output, pts, duration);
                    if (clock.ElapsedMilliseconds - last >= 250 || timeline.Count == original.Count)
                    {
                        last = clock.ElapsedMilliseconds;
                        double fps = timeline.Count / Math.Max(clock.Elapsed.TotalSeconds, 0.001);
                        string eta = timeline.Count >= 10 && last >= 5000 && timeline.Count < original.Count
                            ? $" · about {Math.Ceiling((original.Count - timeline.Count) / fps):N0}s of frames left" : "";
                        progress?.Report(new(100d * timeline.Count / original.Count,
                            $"{timeline.Count}/{original.Count} frames · {fps:F2} FPS{eta}"));
                    }
                }
                timeline.Validate(info, original);
                token.ThrowIfCancellationRequested();
                progress?.Report(new(100, "Finalizing MP4…"));
                token.ThrowIfCancellationRequested();
                sink.Finish();
            }
            token.ThrowIfCancellationRequested();
            progress?.Report(new(100, "Validating video and audio…"));
            token.ThrowIfCancellationRequested();
            var saved = Media.Inspect(temp);
            if (saved.Problem != null || saved.Width != w || saved.Height != h || saved.Audio != info.Audio ||
                saved.Hz != info.Hz || saved.Channels != info.OutputChannels || (info.Audio && saved.AudioCodec != "AAC") ||
               Math.Abs(saved.Fps - info.Fps) > 0.0001)
                throw new InvalidDataException(saved.Problem ?? "Output format or dimensions changed.");
            Verify(temp, saved, output, pcm, token, progress, true).Validate(saved, original);
            string stem = Path.GetFileNameWithoutExtension(source) + $"-upscaled-{options.Scale}x";
            for (int i = 0; ; i++)
            {
                token.ThrowIfCancellationRequested();
                string destination = Path.Combine(folder, stem + (i == 0 ? "" : $" ({i})") + ".mp4");
                try { File.Move(temp, destination, false); }
                catch (IOException) when (File.Exists(destination) || Directory.Exists(destination)) { continue; }
                published = true;
                return new(destination, (uint)w, (uint)h,
                    $"{QuickModel.Get(options.Model).Name} · DirectML · {original.Count / elapsed.Elapsed.TotalSeconds:F2} FPS");
            }
        }
        finally
        {
            if (!published && sink.OwnsFile) File.Delete(temp);
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetDiskFreeSpaceEx(string path, out ulong free, out ulong capacity, out ulong totalFree);
}
