using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Upscaler_Pro___AI_Image___Video_Upscaler;

internal static class MediaImport
{
    internal static readonly string[] Images = [".jpg", ".jpeg", ".png"];
    internal static readonly string[] Videos = [".mp4", ".m4v", ".mov", ".wmv", ".avi", ".mkv", ".webm"];

    internal static string Normalize(string path) => Path.GetFullPath(path);
    internal static HashSet<string> NewPaths() => new(StringComparer.OrdinalIgnoreCase);

    // Stream candidates to the UI through a bounded channel. Never follow directory links.
    internal static IEnumerable<string> Scan(string[] paths, bool recursive, CancellationToken token)
    {
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = recursive, IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System
        };
        foreach (string path in paths)
        {
            token.ThrowIfCancellationRequested();
            if (!Directory.Exists(path)) { yield return path; continue; }
            using var entries = Directory.EnumerateFiles(path, "*", options).GetEnumerator();
            while (entries.MoveNext())
            {
                token.ThrowIfCancellationRequested();
                yield return entries.Current;
            }
        }
    }
}

// Shared by both workspaces. Each start admits only the waiting entries present at that moment.
internal sealed class BatchScheduler
{
    private CancellationTokenSource? current;
    internal bool Busy { get; private set; }
    internal bool PauseRequested { get; set; }
    internal int Total { get; private set; }
    internal int Settled { get; private set; }
    internal void CancelCurrent() => current?.Cancel();

    internal async Task RunAsync<T>(IReadOnlyList<T> jobs, Func<T, bool> pending,
        Func<T, CancellationToken, Task> execute, Action changed)
    {
        if (Busy || jobs.Count == 0) return;
        Busy = true;
        PauseRequested = false;
        Total = jobs.Count;
        Settled = 0;
        try
        {
            foreach (var job in jobs)
            {
                if (PauseRequested) break;
                if (!pending(job)) { Total--; continue; }
                using var stop = new CancellationTokenSource();
                current = stop;
                await execute(job, stop.Token);
                current = null;
                Settled++;
                changed();
            }
        }
        finally
        {
            current = null;
            Busy = false;
            changed();
        }
    }
}
