using System;
using System.Buffers.Binary;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Windows.Graphics.Imaging;

namespace Upscaler_Pro___AI_Image___Video_Upscaler.Imaging;

public record ImageInfo(uint Width, uint Height, string Format, long Bytes, double DpiX, double DpiY);
public record ImageResult(string Path, uint Width, uint Height, string Engine = "Conventional", InferenceStats? Stats = null);
public enum OutputFormat { Png, Jpeg }

public static class ImageProcessor
{
    internal static readonly SemaphoreSlim Gate = new(1, 1);

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<Enhancement, GraphicsDevice> Devices = new();

    internal static async Task<GraphicsDevice?> ProbeAsync(Enhancement kind, CancellationToken token)
    {
        await Gate.WaitAsync(token);
        try
        {
            var device = await Task.Run(() =>
            {
                var config = QuickModel.Resolve(Path.Combine(AppContext.BaseDirectory, "Assets"),
                    Path.Combine(Windows.Storage.ApplicationData.Current.LocalCacheFolder.Path, "Models"), token, kind);
                return GraphicsProbe.Find(config, token);
            }, token);
            if (device != null) Devices[kind] = device;
            else Devices.TryRemove(kind, out _);
            return device;
        }
        finally { Gate.Release(); }
    }

    public static async Task<ImageInfo> InspectAsync(string path, CancellationToken token)
    {
        using var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        CheckContainer(file, token);
        using var stream = file.AsRandomAccessStream();
        var decoder = await BitmapDecoder.CreateAsync(stream).AsTask(token);
        var info = Describe(decoder, file.Length);
        long bytes = checked(4L * info.Width * info.Height);
        if (bytes > Math.Min(Array.MaxLength, MemoryBudget.Available() / 4))
            throw new NotSupportedException("Not enough memory to validate this image. Close other applications and retry.");
        // Metadata alone can succeed for truncated scan data. Validate the same decode used for AI.
        await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Straight, new BitmapTransform(),
            ExifOrientationMode.RespectExifOrientation, ColorManagementMode.ColorManageToSRgb).AsTask(token);
        return info;
    }

    private static readonly uint[] CrcTable = CreateTable();
    private static uint[] CreateTable()
    {
        var table = new uint[256];
        for (uint i = 0; i < table.Length; i++)
        {
            uint crc = i;
            for (int bit = 0; bit < 8; bit++)
                crc = (crc >> 1) ^ ((crc & 1) != 0 ? 0xedb88320u : 0);
            table[i] = crc;
        }
        return table;
    }

    private static void CheckContainer(FileStream file, CancellationToken token)
    {
        Span<byte> header = stackalloc byte[8];
        file.ReadExactly(header);
        Span<byte> block = stackalloc byte[8192];
        if (header[0] == 255 && header[1] == 216)
        {
            // Skip length-delimited metadata, including thumbnails with their own EOI.
            file.Position = 2;
            while (true)
            {
                token.ThrowIfCancellationRequested();
                if (file.ReadByte() != 255) throw new InvalidDataException("Invalid JPEG marker.");
                int code;
                do { code = file.ReadByte(); } while (code == 255);
                file.ReadExactly(header[..2]);
                int length = BinaryPrimitives.ReadUInt16BigEndian(header);
                if (length < 2) throw new InvalidDataException("Invalid JPEG segment.");
                file.Position += length - 2;
                if (code == 218) break;
            }
            bool prefix = false;
            while (true)
            {
                token.ThrowIfCancellationRequested();
                int n = file.Read(block);
                if (n == 0) throw new InvalidDataException("Incomplete JPEG scan.");
                if ((prefix && block[0] == 217) || block[..n].IndexOf((ReadOnlySpan<byte>)[255, 217]) >= 0) break;
                prefix = block[n - 1] == 255;
            }
        }
        else if (BinaryPrimitives.ReadUInt64BigEndian(header) == 0x89504e470d0a1a0aUL)
        {
            bool image = false;
            while (true)
            {
                token.ThrowIfCancellationRequested();
                file.ReadExactly(header);
                long remaining = BinaryPrimitives.ReadUInt32BigEndian(header);
                if (remaining + 4 > file.Length - file.Position) throw new InvalidDataException("Incomplete PNG chunk.");
                var type = header[4..];
                if (type.SequenceEqual("acTL"u8))
                    throw new NotSupportedException("Animated PNG is unsupported. Choose a still image.");
                bool end = type.SequenceEqual("IEND"u8);
                bool dimensions = type.SequenceEqual("IHDR"u8);
                if (dimensions && remaining != 13 || end && remaining != 0) throw new InvalidDataException("Invalid PNG header.");
                image |= type.SequenceEqual("IDAT"u8);
                uint crc = uint.MaxValue;
                foreach (byte b in type) crc = CrcTable[(crc ^ b) & 255] ^ (crc >> 8);
                while (remaining > 0)
                {
                    token.ThrowIfCancellationRequested();
                    int n = (int)Math.Min(remaining, block.Length);
                    file.ReadExactly(block[..n]);
                    if (dimensions && block[8] > 8)
                        throw new NotSupportedException("Choose an 8-bit PNG to avoid reducing bit depth.");
                    foreach (byte b in block[..n]) crc = CrcTable[(crc ^ b) & 255] ^ (crc >> 8);
                    remaining -= n;
                }
                file.ReadExactly(header[..4]);
                if (~crc != BinaryPrimitives.ReadUInt32BigEndian(header)) throw new InvalidDataException("Damaged PNG chunk.");
                if (end && image) break;
                if (end) throw new InvalidDataException("Missing PNG pixels.");
            }
        }
        else throw new NotSupportedException("Choose a single PNG or JPEG image.");
        file.Position = 0;
    }

    private static ImageInfo Describe(BitmapDecoder decoder, long length)
    {
        var id = decoder.DecoderInformation.CodecId;
        if (decoder.FrameCount != 1 || (id != BitmapDecoder.PngDecoderId && id != BitmapDecoder.JpegDecoderId))
            throw new NotSupportedException("Choose a single PNG or JPEG image.");
        if (decoder.BitmapPixelFormat is BitmapPixelFormat.Rgba16 or BitmapPixelFormat.Gray16)
            throw new NotSupportedException("16-bit images require a higher precision export path.");
        return new(decoder.OrientedPixelWidth, decoder.OrientedPixelHeight,
            id == BitmapDecoder.PngDecoderId ? "PNG" : "JPEG", length, decoder.DpiX, decoder.DpiY);
    }

    public static Task<ImageResult> UpscaleAsync(string source, string folder, int scale, OutputFormat format,
        CancellationToken token, Enhancement kind, IProgress<string>? progress = null, IProgress<TileProgress>? tiles = null)
    {
        var ai = QuickModel.Resolve(Path.Combine(AppContext.BaseDirectory, "Assets"),
            Path.Combine(Windows.Storage.ApplicationData.Current.LocalCacheFolder.Path, "Models"), token, kind);
        if (Devices.TryGetValue(kind, out var device)) ai = ai with { Adapter = device.Index };
        return ResizeAsync(source, folder, scale, format, token, progress, ai, tiles);
    }

    internal static async Task EndBatchAsync()
    {
        await Gate.WaitAsync();
        try { await Task.Run(QuickModel.Release); }
        finally { Gate.Release(); }
    }

    internal static async Task<ImageResult> ResizeAsync(string source, string folder, int scale,
        OutputFormat format, CancellationToken token, IProgress<string>? progress = null, AiOptions? ai = null,
        IProgress<TileProgress>? tiles = null)
    {
        if (scale is < 2 or > 4 || !Enum.IsDefined(format)) throw new ArgumentOutOfRangeException();
        await Gate.WaitAsync(token);
        try
        {
            return await ProcessAsync(Path.GetFullPath(source), Path.GetFullPath(folder), scale, format, token, progress, ai, tiles);
        }
        finally { Gate.Release(); }
    }

    private static async Task<ImageResult> ProcessAsync(string source, string folder, int scale,
        OutputFormat format, CancellationToken token, IProgress<string>? progress, AiOptions? ai, IProgress<TileProgress>? tiles)
    {
        if (!Directory.Exists(folder)) throw new DirectoryNotFoundException();
        using var file = File.Open(source, FileMode.Open, FileAccess.Read, FileShare.Read);
        CheckContainer(file, token);
        using var input = file.AsRandomAccessStream();
        var decoder = await BitmapDecoder.CreateAsync(input).AsTask(token);
        var info = Describe(decoder, file.Length);
        if (!FitsBuffers(info.Width, info.Height, scale))
            throw new NotSupportedException("Output exceeds the image buffer capacity. Choose a smaller scale.");
        uint w = checked(info.Width * (uint)scale), h = checked(info.Height * (uint)scale);
        long size = checked((long)w * h * 4);
        // Reserve space for native encoder and validation copies, source, JPEG filter and runtime.
        long needed = 4 * size + 8L * info.Width * info.Height + (256L << 20);
        if (needed > Math.Min(GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 2, MemoryBudget.Available()))
            throw new NotSupportedException("This output needs more working memory. Choose a smaller scale.");
        var root = Path.GetPathRoot(folder)!;
        if (!root.StartsWith(@"\\") && new DriveInfo(root).AvailableFreeSpace < size + (16L << 20))
            throw new NotSupportedException("Insufficient disk space. Choose another output folder or a smaller scale.");

        progress?.Report(ai == null ? "Scaling" : "Decoding to sRGB");
        var transform = new BitmapTransform
        {
            ScaledWidth = checked(decoder.PixelWidth * (uint)scale),
            ScaledHeight = checked(decoder.PixelHeight * (uint)scale),
            InterpolationMode = BitmapInterpolationMode.Fant
        };
        var data = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Straight,
            ai == null ? transform : new BitmapTransform(), ExifOrientationMode.RespectExifOrientation, ColorManagementMode.ColorManageToSRgb).AsTask(token);
        var pixels = data.DetachPixelData();
        string engine = "Conventional";
        InferenceStats? stats = null;
        if (ai != null)
        {
            bool cleanup = info.Format == "JPEG" && JpegCleanup.IsCoarse(file);
            if (cleanup)
                pixels = JpegCleanup.Filter(pixels, (int)info.Width, (int)info.Height, token);
            (pixels, engine, stats) = QuickModel.Run(ai, pixels, (int)info.Width, (int)info.Height, scale, token, progress, tiles);
            if (cleanup) engine += " · JPEG cleanup";
            if (scale != QuickModel.Scale)
            {
                engine += $" · 4× AI fitted to {scale}×";
            }
        }
        if (pixels.LongLength != size) throw new InvalidDataException();
        bool png = format == OutputFormat.Png;
        if (!png && info.Format == "PNG")
        {
            for (int i = 3; i < pixels.Length; i += 4)
            {
                if ((i & 0xfffff) == 3) token.ThrowIfCancellationRequested();
                if (pixels[i] != 255) throw new NotSupportedException("Choose PNG to preserve transparency.");
            }
        }

        var temp = Path.Combine(folder, $".upscale-{Guid.NewGuid():N}.tmp");
        bool owned = false;
        try
        {
            token.ThrowIfCancellationRequested();
            using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                owned = true;
                progress?.Report("Encoding");
                token.ThrowIfCancellationRequested();
                using var stream = output.AsRandomAccessStream();
                var encoder = await BitmapEncoder.CreateAsync(png ? BitmapEncoder.PngEncoderId :
                    BitmapEncoder.JpegEncoderId, stream).AsTask(token);
                encoder.SetPixelData(BitmapPixelFormat.Bgra8, png ? BitmapAlphaMode.Straight : BitmapAlphaMode.Ignore,
                    w, h, 96, 96, pixels);
                await encoder.FlushAsync().AsTask(token);
                pixels = Array.Empty<byte>();
                progress?.Report("Checking output");
                stream.Seek(0);
                var check = await BitmapDecoder.CreateAsync(stream).AsTask(token);
                if (check.PixelWidth != w || check.PixelHeight != h ||
                    check.DecoderInformation.CodecId != (png ? BitmapDecoder.PngDecoderId : BitmapDecoder.JpegDecoderId))
                    throw new InvalidDataException();
                await check.GetPixelDataAsync().AsTask(token);
            }

            var stem = Path.GetFileNameWithoutExtension(source) + (ai == null ? $"-upscaled-{scale}x" : $"-quick-sr-{scale}x");
            var extension = png ? ".png" : ".jpg";
            for (int i = 0; ; i++)
            {
                token.ThrowIfCancellationRequested();
                var target = Path.Combine(folder, stem + (i == 0 ? "" : $" ({i})") + extension);
                try { File.Move(temp, target, false); }
                catch (IOException) when (File.Exists(target) || Directory.Exists(target)) { continue; }
                owned = false;
                return new(target, w, h, engine, stats);
            }
        }
        finally { if (owned) File.Delete(temp); }
    }

    internal static bool FitsBuffers(uint width, uint height, int scale) =>
        width > 0 && height > 0 && (ulong)width * height <= (ulong)Array.MaxLength / (uint)(4 * scale * scale);
}

internal static class MemoryBudget
{
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct Status
    {
        public uint Length, Load;
        public ulong Physical, FreePhysical, Commit, FreeCommit, Virtual, FreeVirtual, Extended;
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern bool GlobalMemoryStatusEx(ref Status status);

    internal static long Available()
    {
        var status = new Status { Length = (uint)System.Runtime.InteropServices.Marshal.SizeOf<Status>() };
        return GlobalMemoryStatusEx(ref status)
            ? (long)(Math.Min(status.FreePhysical, status.FreeCommit) * .75)
            : GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 4;
    }
}
