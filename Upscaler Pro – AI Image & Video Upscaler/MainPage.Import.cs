using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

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
                message = $"This {kind} is already in your queue. Choose a different file to add another entry.";
            }
            else if (unsupported.Count != 0)
            {
                title = $"Unsupported {kind}";
                message = unsupported[0] + "\n\nThis file has not been added to the queue.";
            }
            else
            {
                title = "Unable to open file";
                message = unreadable[0] + "\n\nThis file could not be opened. Please check that it is accessible and not damaged.";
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
        if (video && unsupported.Count + unreadable.Count > 0)
            message += "\n\nSupported video input\n" + Media.Requirements;
        if (!video && unsupported.Count + unreadable.Count > 0)
            message += "\n\nChoose a complete JPEG or a still PNG with up to 8 bits per channel.";
        await ShowNotice(title, message);
    }

    private async void ShowFormats(object sender, RoutedEventArgs args) =>
        await ShowNotice("Supported video input", Media.Requirements +
            "\n\nWindows must decode the entire file with consistent timestamps. Output size and graphics availability are checked separately.");

    private async Task ShowNotice(string title, string message)
    {
        await dialogs.WaitAsync();
        try
        {
            if (closing || XamlRoot == null) return;
            // Keep the scroll viewer's keyboard focus rectangle clear of the first and last glyphs.
            var body = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap,
                IsTextSelectionEnabled = true, Margin = new Thickness(6) };
            var dialog = new ContentDialog
            {
                Title = title,
                CloseButtonText = "Close",
                CloseButtonStyle = (Style)Application.Current.Resources["DialogAccent"],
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

    private static VideoInfo ReadVideo(FileInfo file, CancellationToken token)
    {
        VideoInfo? info = null;
        using var guard = file.OpenRead();
        string container = Media.ContainerName(guard);
        try
        {
            info = Media.Inspect(file.FullName);
            if (info.Problem != null) throw new NotSupportedException(info.Problem);
            VideoProcessor.ValidateImport(file.FullName, info, token);
            return info;
        }
        catch (Exception ex) when (ex is not (OperationCanceledException or OutOfMemoryException or UnauthorizedAccessException))
        {
            string detected = info?.Description ?? $"Detected format: {container}\nVideo codec: Unidentified\nAudio: Unidentified";
            string reason = ex switch
            {
                NotSupportedException or InvalidDataException => ex.Message,
                _ => $"Windows could not decode the file. Check the codec or file integrity (0x{ex.HResult:X8})."
            };
            if (info?.Channels == 6) detected += " (stereo output)";
            throw new NotSupportedException($"\n{detected}\n{reason}", ex);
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
                                if (seen.Contains(file.FullName)) { duplicates.Add(file.Name); continue; }
                                MediaJob job;
                                if (target.Video)
                                {
                                    var clip = ReadVideo(file, token);
                                    job = new(file, (uint)clip.Width, (uint)clip.Height, clip);
                                }
                                else
                                {
                                    var info = await ImageProcessor.InspectAsync(file.FullName, token);
                                    job = new(file, info.Width, info.Height, null);
                                }
                                added.Add(file.Name);
                                seen.Add(file.FullName);
                                await channel.Writer.WriteAsync(job, token);
                            }
                            catch (Exception e) when (!target.Video && e is InvalidDataException or EndOfStreamException)
                            {
                                unreadable.Add($"{Path.GetFileName(path)} · Incomplete or damaged image. Check that the download finished.");
                            }
                            catch (NotSupportedException e) { unsupported.Add($"{Path.GetFileName(path)} · {e.Message}"); }
                            catch (Exception e) when (!token.IsCancellationRequested)
                            {
                                if (e.HResult == unchecked((int)0x88982F50) && !target.Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
                                    unsupported.Add($"{Path.GetFileName(path)} · Unrecognized image format");
                                else unreadable.Add(Path.GetFileName(path) + (target.Video ? "\nFormat, video codec and audio could not be identified." : " · Check file access or damage"));
                            }
                        }
                    }
                    catch (Exception) when (!token.IsCancellationRequested) { unreadable.Add($"{Path.GetFileName(root)} · Cannot read folder"); }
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
