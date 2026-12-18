using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Windows.Storage;
using Upscaler_Pro___AI_Image___Video_Upscaler.Video;
using Upscaler_Pro___AI_Image___Video_Upscaler.Imaging;

namespace Upscaler_Pro___AI_Image___Video_Upscaler;

public sealed partial class MainPage
{
    private readonly SemaphoreSlim dialogs = new(1, 1);

    private async Task NotifyImport(bool video, List<string> added, List<string> duplicates,
        List<string> unsupported, List<string> unreadable)
    {
        if (closing || duplicates.Count + unsupported.Count + unreadable.Count == 0) return;
        string kind = video ? "video" : "image";
        string title, message;
        if (added.Count + duplicates.Count + unsupported.Count + unreadable.Count == 1)
        {
            if (duplicates.Count != 0)
            {
                title = video ? "Video already added" : "Image already added";
                message = $"This {kind} is already in your queue. Duplicate entries are not added.";
            }
            else if (unsupported.Count != 0)
            {
                title = $"Unsupported {kind}";
                message = (video ? "The selected video format or codec is not supported. Please select a compatible video file."
                    : "The selected image format is not supported. Please select a compatible image file.") + "\n\n" + unsupported[0];
            }
            else
            {
                title = "Unable to open file";
                message = "This file could not be opened. Please check that it is accessible and not damaged.";
            }
        }
        else
        {
            title = video ? "Video import summary" : "Image import summary";
            static string Group(string label, List<string> entries) =>
                $"{label} ({entries.Count})" + (entries.Count == 0 ? "" : "\n" + string.Join("\n", entries));
            message = string.Join("\n\n", Group("Added", added), Group("Already in queue", duplicates),
                Group("Unsupported", unsupported), Group("Unable to open", unreadable));
        }
        await dialogs.WaitAsync();
        try
        {
            if (closing || XamlRoot == null) return;
            var body = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
            var dialog = new ContentDialog
            {
                Title = title,
                CloseButtonText = "Close",
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = XamlRoot,
                RequestedTheme = ((FrameworkElement)host.Content).RequestedTheme,
                Content = new ScrollViewer { MaxHeight = 320, Content = body, IsTabStop = true }
            };
            ObserveDialog(dialog);
            await dialog.ShowAsync();
        }
        catch (Exception) { if (!closing) { page.Message = title; Refresh(); } }
        finally { dialogs.Release(); }
    }

    private static async Task<VideoInfo> ReadVideo(FileInfo file, CancellationToken token)
    {
        try { return Media.Inspect(file.FullName); }
        catch (Exception ex) when (ex is not (OperationCanceledException or IOException or UnauthorizedAccessException) && file.Exists)
        {
            // A Shell property handler may recognize an older container even when
            // Media Foundation cannot open it. Keep the row, never approve export.
            var source = await StorageFile.GetFileFromPathAsync(file.FullName).AsTask(token);
            var properties = await source.Properties.GetVideoPropertiesAsync().AsTask(token);
            if (properties.Width > 0 && properties.Height > 0)
                return new((int)properties.Width, (int)properties.Height, 0, properties.Duration.Ticks, false, "", 0, 0,
                    "Windows could not validate this container or codec for export.");
            if (ex is NotSupportedException || ex.HResult == unchecked((int)0xC00D36C4))
                throw new NotSupportedException("Windows could not identify a supported video stream.", ex);
            throw;
        }
    }

    private async Task Import(Workspace target, string[] roots)
    {
        if (target.Import != null || closing) return;
        using var stop = new CancellationTokenSource();
        target.Import = stop;
        bool nested = target == page ? Recursive.IsChecked == true : target.Recursive;
        target.Message = "Reading files…";
        Refresh();
        var channel = Channel.CreateBounded<MediaJob>(16);
        List<string> added = [], duplicates = [], unsupported = [], unreadable = [];
        var seen = new HashSet<string>(target.Paths, StringComparer.OrdinalIgnoreCase);
        var token = stop.Token;
        var producer = Task.Run(async () =>
        {
            try
            {
                foreach (var root in roots)
                {
                    try
                    {
                        foreach (var path in MediaImport.Scan([root], nested, token))
                        {
                            try
                            {
                                var file = new FileInfo(MediaImport.Normalize(path));
                                if (seen.Contains(file.FullName)) { duplicates.Add(file.FullName); continue; }
                                MediaJob job;
                                if (target.Video)
                                {
                                    var clip = await ReadVideo(file, token);
                                    job = new(file, (uint)clip.Width, (uint)clip.Height, clip);
                                }
                                else
                                {
                                    var info = await ImageProcessor.InspectAsync(file.FullName, token);
                                    job = new(file, info.Width, info.Height, null);
                                }
                                if (job.Clip?.Problem is string problem)
                                    unsupported.Add($"{job.Source} · Listed only · {problem}");
                                else added.Add(job.Source);
                                seen.Add(file.FullName);
                                await channel.Writer.WriteAsync(job, token);
                            }
                            catch (NotSupportedException e) { unsupported.Add($"{path} · {e.Message}"); }
                            catch (Exception e) when (!token.IsCancellationRequested)
                            {
                                if (e.HResult == unchecked((int)0x88982F50) && !target.Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
                                    unsupported.Add($"{path} · Unrecognized image format");
                                else unreadable.Add($"{path} · Check file access or damage");
                            }
                        }
                    }
                    catch (Exception) when (!token.IsCancellationRequested) { unreadable.Add($"{root} · Cannot read folder"); }
                }
            }
            finally { channel.Writer.TryComplete(); }
        });
        try
        {
            await foreach (var job in channel.Reader.ReadAllAsync())
            {
                if (stop.IsCancellationRequested || !target.Paths.Add(job.Source)) continue;
                job.Scale = target.Scale;
                target.Items.Add(job);
                if (page == target) Files.Items.Add(job);
                if (target.Items.Count % 24 == 0) { Refresh(); await Task.Yield(); }
            }
            await producer;
            target.Message = "";
        }
        catch (OperationCanceledException) { target.Message = "Import stopped."; }
        catch (Exception) { target.Message = "Some files could not be read."; }
        finally { target.Import = null; Refresh(); }
        if (!stop.IsCancellationRequested) await NotifyImport(target.Video, added, duplicates, unsupported, unreadable);
    }
}
