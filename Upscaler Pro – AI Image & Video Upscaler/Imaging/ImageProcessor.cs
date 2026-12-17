using System;
using System.Buffers.Binary;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Windows.Graphics.Imaging;

namespace Upscaler_Pro___AI_Image___Video_Upscaler.Imaging;

public record ImageInfo(uint Width, uint Height, string Format, long Bytes, double DpiX, double DpiY);
public record ImageResult(string Path, uint Width, uint Height, string Engine = "Conventional");
public enum OutputFormat { Png, Jpeg }

public static class ImageProcessor
{
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public static async Task<ImageInfo> InspectAsync(string path, CancellationToken token)
    {
        using var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        CheckPng(file, token);
        using var stream = file.AsRandomAccessStream();
        var decoder = await BitmapDecoder.CreateAsync(stream).AsTask(token);
        return Describe(decoder, file.Length);
    }

    // The system PNG decoder may expose just the first frame or a converted pixel type.
    private static void CheckPng(FileStream file, CancellationToken token)
    {
        Span<byte> header = stackalloc byte[8];
        file.ReadExactly(header);
        if (BinaryPrimitives.ReadUInt64BigEndian(header) == 0x89504e470d0a1a0aUL)
        {
            while (true)
            {
                token.ThrowIfCancellationRequested();
                file.ReadExactly(header);
                long next = file.Position + BinaryPrimitives.ReadUInt32BigEndian(header) + 4;
                if (next > file.Length) throw new InvalidDataException();
                var type = header[4..];
                if (type.SequenceEqual("IDAT"u8)) break;
                if (type.SequenceEqual("acTL"u8))
                    throw new NotSupportedException("Animated PNG is unsupported. Choose a still image.");
                if (type.SequenceEqual("IHDR"u8))
                {
                    file.Position += 8;
                    if (file.ReadByte() > 8)
                        throw new NotSupportedException("Choose an 8-bit PNG to avoid reducing bit depth.");
                }
                file.Position = next;
            }
        }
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
        CancellationToken token, Enhancement kind, IProgress<string>? progress = null)
    {
        var ai = QuickModel.Resolve(Path.Combine(AppContext.BaseDirectory, "Assets"),
            Path.Combine(Windows.Storage.ApplicationData.Current.LocalCacheFolder.Path, "Models"), token, kind);
        return ResizeAsync(source, folder, scale, format, token, progress, ai);
    }

    internal static async Task<ImageResult> ResizeAsync(string source, string folder, int scale,
        OutputFormat format, CancellationToken token, IProgress<string>? progress = null, AiOptions? ai = null)
    {
        if (scale is < 2 or > 4 || !Enum.IsDefined(format)) throw new ArgumentOutOfRangeException();
        await Gate.WaitAsync(token);
        try
        {
            return await ProcessAsync(Path.GetFullPath(source), Path.GetFullPath(folder), scale, format, token, progress, ai);
        }
        finally { Gate.Release(); }
    }

    private static async Task<ImageResult> ProcessAsync(string source, string folder, int scale,
        OutputFormat format, CancellationToken token, IProgress<string>? progress, AiOptions? ai)
    {
        if (!Directory.Exists(folder)) throw new DirectoryNotFoundException();
        using var file = File.Open(source, FileMode.Open, FileAccess.Read, FileShare.Read);
        CheckPng(file, token);
        using var input = file.AsRandomAccessStream();
        var decoder = await BitmapDecoder.CreateAsync(input).AsTask(token);
        var info = Describe(decoder, file.Length);
        if (ai != null && (info.Width > QuickModel.Input || info.Height > QuickModel.Input))
            throw new NotSupportedException("Choose an image no larger than 128 × 128. Larger images need tiled AI processing.");
        uint w = checked(info.Width * (uint)scale), h = checked(info.Height * (uint)scale);
        long size = checked((long)w * h * 4);
        if (size > Math.Min(512L << 20, GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 8))
            throw new NotSupportedException("This output needs more working memory. Choose a smaller scale.");
        var root = Path.GetPathRoot(folder)!;
        if (!root.StartsWith(@"\\") && new DriveInfo(root).AvailableFreeSpace < size + (16L << 20))
            throw new IOException("Insufficient disk space.");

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
        if (ai != null)
        {
            bool cleanup = info.Format == "JPEG" && JpegCleanup.IsCoarse(file);
            if (cleanup)
                pixels = JpegCleanup.Filter(pixels, (int)info.Width, (int)info.Height, token);
            (pixels, engine) = QuickModel.Run(ai, pixels, (int)info.Width, (int)info.Height, token, progress);
            if (cleanup) engine += " · JPEG cleanup";
            if (scale != QuickModel.Scale)
            {
                pixels = ReduceAiOutput(pixels, (int)info.Width, (int)info.Height, scale, token);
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
                return new(target, w, h, engine);
            }
        }
        finally { if (owned) File.Delete(temp); }
    }

    // Integrate each output pixel over the 4× prediction. Coverage stays inside
    // one original pixel, so all contributing samples have identical alpha.
    private static byte[] ReduceAiOutput(byte[] prediction, int width, int height, int scale, CancellationToken token)
    {
        var output = new byte[checked(width * height * scale * scale * 4)];
        for (int y = 0; y < height * scale; y++)
        {
            token.ThrowIfCancellationRequested();
            for (int x = 0; x < width * scale; x++)
            for (int channel = 0; channel < 4; channel++)
            {
                int total = 0;
                for (int iy = 0; iy < 4; iy++)
                for (int ix = 0; ix < 4; ix++)
                {
                    int sy = (4*y+iy)/scale, sx = (4*x+ix)/scale;
                    total += prediction[4*(sy*width*4+sx)+channel];
                }
                output[4*(y*width*scale+x)+channel] = (byte)((total+8)/16);
            }
        }
        return output;
    }
}
