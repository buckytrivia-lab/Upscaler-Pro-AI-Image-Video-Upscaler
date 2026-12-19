using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Upscaler_Pro___AI_Image___Video_Upscaler;

internal sealed record OutputSettings(int Version = 1, int Theme = 0, string Folder = "");

[JsonSerializable(typeof(OutputSettings))]
internal partial class SettingsJson : JsonSerializerContext { }

internal sealed class SettingsStore(string file)
{
    internal bool Unreadable { get; private set; }

    internal OutputSettings Load()
    {
        try
        {
            var data = JsonSerializer.Deserialize(File.ReadAllBytes(file), SettingsJson.Default.OutputSettings);
            if (data is { Version: 1, Theme: >= 0 and <= 2, Folder: not null } &&
                (data.Folder == "" || Path.IsPathFullyQualified(data.Folder))) return data;
        }
        catch (FileNotFoundException) { return new(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
        Unreadable = true;
        return new();
    }

    internal void Save(OutputSettings value)
    {
        if (Unreadable) throw new IOException("Settings are unreadable.");
        var temp = file + "." + Guid.NewGuid().ToString("N");
        using (var stream = File.Open(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            try
            {
                JsonSerializer.Serialize(stream, value, SettingsJson.Default.OutputSettings);
                stream.Flush(true);
            }
            catch { stream.Dispose(); File.Delete(temp); throw; }
        }
        try { File.Move(temp, file, true); }
        finally { File.Delete(temp); }
    }
}

internal static class OutputFolder
{
    [DllImport("shell32.dll")]
    private static extern int SHGetKnownFolderPath(in Guid id, uint flags, IntPtr token, out IntPtr path);

    internal static string Default()
    {
        var id = new Guid("374DE290-123F-4565-9164-39C4925E467B");
        int hr = SHGetKnownFolderPath(in id, 0x4000, IntPtr.Zero, out var path);
        try
        {
            if (hr < 0 || Marshal.PtrToStringUni(path) is not { Length: > 0 } downloads) return "";
            return Path.Combine(downloads, "Upscaled");
        }
        finally { Marshal.FreeCoTaskMem(path); }
    }

    internal static string Validate(string path, bool createDefault = false)
    {
        try
        {
            if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\?\") || path.StartsWith(@"\\.\"))
                throw new IOException();
            path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
            if (createDefault && path.Equals(Default(), StringComparison.OrdinalIgnoreCase) &&
                Directory.Exists(Path.GetDirectoryName(path))) Directory.CreateDirectory(path);
            using var probe = new FileStream(Path.Combine(path, Path.GetRandomFileName()), FileMode.CreateNew,
                FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
            probe.WriteByte(0);
            probe.Flush();
            return path;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new NotSupportedException("Output folder unavailable. Choose an existing writable folder or check permissions and disk space.", ex);
        }
    }
}
