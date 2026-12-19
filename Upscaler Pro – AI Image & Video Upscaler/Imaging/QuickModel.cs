using System.Diagnostics;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;

namespace Upscaler_Pro___AI_Image___Video_Upscaler.Imaging;

public enum Enhancement { General, Fast }
internal sealed record AiOptions(string ModelPath, bool PreferDirectML = true, Enhancement Kind = Enhancement.Fast,
    int Adapter = 0, bool RequireGpu = false, bool OpaqueVideo = false);

internal static class QuickModel
{
    internal const int Input = 128, Scale = 4, Output = Input * Scale;
    private const string GraphHash = "5A1399C3AA685F3F904B7CA3BC1FDCE110AFF3D905915A732AB4B11D4AB3BC75";
    private const string DataHash = "E377C1BFC040561B28B4931E7C4B27E6DF39D8848ADDB25EBDEEE3071B45DD64";

    // Keep both files read-locked until the native session has finished.
    private static FileStream Verified(string path, long size, string hash)
    {
        FileStream stream;
        try { stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw new NotSupportedException("The built-in AI files are missing or inaccessible. Repair or reinstall Upscaler Pro.", error);
        }
        try
        {
            if (stream.Length != size || Convert.ToHexString(SHA256.HashData(stream)) != hash)
                throw new NotSupportedException("The built-in AI files failed verification. Repair or reinstall Upscaler Pro.");
            return stream;
        }
        catch { stream.Dispose(); throw; }
    }

    internal sealed record Artifact(string Name, int GraphBytes, string Graph, int DataBytes, string Data)
    {
        internal string Folder => Name + "-0.69.0";
        internal string Stem => Name.ToLowerInvariant();
    }
    internal static Artifact Get(Enhancement kind) => kind switch
    {
        Enhancement.Fast => new("QuickSRNetSmall", 21632, GraphHash, 132480, DataHash),
        Enhancement.General => new("QuickSRNetLarge", 73194,
            "596DC76793299F0FFBFDA2C249C3617CE36B83B58A3AF9D89A6E5B82D5D40876", 1739520,
            "1022618A3C90F686155E9F8591967EC557583E530849FD56C7000C5A15355DBA"),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    internal static AiOptions Resolve(string assets, string cache, CancellationToken token, Enhancement kind)
    {
        var spec = Get(kind);
        string target = Path.Combine(cache, spec.Folder);
        Directory.CreateDirectory(target);
        string Install(string name, long length, string sha)
        {
            token.ThrowIfCancellationRequested();
            string path = Path.Combine(target, name);
            if (File.Exists(path))
            {
                using var current = File.OpenRead(path);
                if (current.Length == length && Convert.ToHexString(SHA256.HashData(current)) == sha)
                    return path;
            }
            using var source = Verified(Path.Combine(assets, spec.Folder, name), length, sha);
            source.Position = 0;
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            bool ownsTemp = false;
            try
            {
                using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    ownsTemp = true;
                    source.CopyTo(output);
                }
                token.ThrowIfCancellationRequested();
                File.Move(temp, path, true);
                ownsTemp = false;
                return path;
            }
            finally
            {
                if (ownsTemp) File.Delete(temp);
            }
        }
        Install(spec.Stem + ".data", spec.DataBytes, spec.Data);
        return new(Install(spec.Stem + ".onnx", spec.GraphBytes, spec.Graph), Kind: kind);
    }

    internal static DenseTensor<float> Prepare(byte[] bgra, int width, int height)
    {
        var input = new DenseTensor<float>([1, 3, Input, Input]);
        Fill(bgra, width, height, 0, 0, input.Buffer.Span);
        return input;
    }

    private static void Fill(byte[] bgra, int width, int height, int left, int top, Span<float> rgb)
    {
        const int plane = Input * Input;
        for (int y = 0; y < Input; y++)
        {
            int row = Math.Min(top + y, height - 1) * width;
            for (int x = 0; x < Input; x++)
            {
                int src = 4 * (row + Math.Min(left + x, width - 1));
                int i = y * Input + x;
                rgb[i] = bgra[src + 2] / 255f;
                rgb[i + plane] = bgra[src + 1] / 255f;
                rgb[i + plane * 2] = bgra[src] / 255f;
            }
        }
    }

    internal readonly record struct Segment(int Origin, int Start, int End);

    // Anchor the outermost tiles at the true image edges. Split each overlap at its
    // midpoint, so every interior output uses real context on both sides.
    internal static Segment[] Plan(int length, int halo)
    {
        int stride = Input - 2 * halo;
        int steps = Math.Max(0, (length - Input + stride - 1) / stride);
        var result = new Segment[steps + 1];
        int start = 0, origin = 0;
        for (int i = 0; i <= steps; i++)
        {
            int next = i == steps ? origin : (int)((long)(length - Input) * (i + 1) / steps);
            int end = i == steps ? length : (origin + Input + next) / 2;
            result[i] = new(origin, start, end);
            origin = next;
            start = end;
        }
        return result;
    }

    internal static int Halo(Enhancement kind) => kind == Enhancement.General ? 16 : 8;

    // Access is serialized by ImageProcessor.Gate. Retain only one graph and one
    // pair of fixed-shape buffers, including when changing providers or models.
    private sealed class Runner : IDisposable
    {
        internal readonly AiOptions Config;
        internal readonly bool Gpu;
        internal readonly float[] InputData = new float[3 * Input * Input];
        internal readonly float[] OutputData = new float[3 * Output * Output];
        private readonly InferenceSession session;
        private readonly OrtValue[] input = new OrtValue[1], output = new OrtValue[1];
        private static readonly string[] InputNames = ["image"], OutputNames = ["upscaled_image"];

        internal Runner(AiOptions config, bool gpu)
        {
            Config = config;
            Gpu = gpu;
            var spec = Get(config.Kind);
            using var graph = Verified(config.ModelPath, spec.GraphBytes, spec.Graph);
            using var data = Verified(Path.Combine(Path.GetDirectoryName(graph.Name)!, spec.Stem + ".data"), spec.DataBytes, spec.Data);
            using var options = new SessionOptions { EnableMemoryPattern = false, ExecutionMode = ExecutionMode.ORT_SEQUENTIAL };
            if (gpu)
            {
                options.AppendExecutionProvider_DML(config.Adapter);
                options.AddSessionConfigEntry("session.disable_cpu_ep_fallback", "1");
            }
            session = new InferenceSession(graph.Name, options);
            try
            {
                Validate(session.InputMetadata.Single(), InputNames[0], Input);
                Validate(session.OutputMetadata.Single(), OutputNames[0], Output);
                input[0] = OrtValue.CreateTensorValueFromMemory(InputData, [1, 3, Input, Input]);
                output[0] = OrtValue.CreateTensorValueFromMemory(OutputData, [1, 3, Output, Output]);
            }
            catch { Dispose(); throw; }
        }

        internal void Infer(RunOptions run) => session.Run(run, InputNames, input, OutputNames, output);

        public void Dispose()
        {
            input[0]?.Dispose();
            output[0]?.Dispose();
            session.Dispose();
        }

        private static void Validate(System.Collections.Generic.KeyValuePair<string, NodeMetadata> node, string name, int size)
        {
            if (node.Key != name || node.Value.ElementType != typeof(float) ||
                !node.Value.Dimensions.SequenceEqual(new[] { 1, 3, size, size }))
                throw new InvalidDataException("Unexpected model tensor.");
        }
    }

    private static Runner? cached;
    internal static void Release()
    {
        cached?.Dispose();
        cached = null;
    }

    internal static (byte[] Pixels, string Engine, InferenceStats Stats) Run(AiOptions config, byte[] original,
        int width, int height, int scale, CancellationToken token, IProgress<string>? progress,
        IProgress<TileProgress>? tiles, int? testHalo = null, byte[]? destination = null)
    {
        token.ThrowIfCancellationRequested();
        if (config.RequireGpu && !config.PreferDirectML) throw new GraphicsFailure();
        int halo = testHalo ?? Halo(config.Kind);
        var columns = Plan(width, halo);
        var rows = Plan(height, halo);
        int total = checked(columns.Length * rows.Length);
        int length = checked(width * height * scale * scale * 4);
        if (destination != null && (destination.Length != length || ReferenceEquals(destination, original)))
            throw new ArgumentException("Expected a separate exact-size output buffer.", nameof(destination));
        var result = destination ?? GC.AllocateUninitializedArray<byte>(length);
        bool gpu = cached?.Config == config ? cached.Gpu : config.PreferDirectML;
        while (true)
        {
            try
            {
                var timer = Stopwatch.StartNew();
                bool reused = cached?.Config == config && cached.Gpu == gpu;
                if (!reused)
                {
                    Release();
                    cached = new Runner(config, gpu);
                }
                var runner = cached!;
                double init = reused ? 0 : timer.Elapsed.TotalMilliseconds;
                string provider = gpu ? "DirectML" : config.PreferDirectML ? "CPU fallback" : "CPU";
                progress?.Report("Running 4× inference on " + provider);
                token.ThrowIfCancellationRequested();
                using var run = new RunOptions();
                using var registration = token.Register(() => run.Terminate = true);
                int done = 0;
                long ticks = 0;
                foreach (var row in rows)
                foreach (var col in columns)
                {
                    token.ThrowIfCancellationRequested();
                    Fill(original, width, height, col.Origin, row.Origin, runner.InputData);
                    long start = Stopwatch.GetTimestamp();
                    runner.Infer(run);
                    ticks += Stopwatch.GetTimestamp() - start;
                    token.ThrowIfCancellationRequested();
                    if (!config.OpaqueVideo || scale != 2 || !VideoReduction.TryCopy(runner.OutputData, result, width, col, row))
                        CopyCore(original, width, result, scale, runner.OutputData, col, row);
                    tiles?.Report(new(++done, total, provider));
                }
                token.ThrowIfCancellationRequested();
                return (result, Get(config.Kind).Name + " · " + provider,
                    new(total, halo, reused, init, 1000d * ticks / Stopwatch.Frequency, provider));
            }
            catch (Exception ex) when (ex is OnnxRuntimeException or EntryPointNotFoundException or OutOfMemoryException or DllNotFoundException or BadImageFormatException)
            {
                Release();
                token.ThrowIfCancellationRequested();
                if (config.RequireGpu) throw new GraphicsFailure(ex);
                if (!gpu) throw;
                // Recompute the entire frame to avoid mixing providers across a seam.
                gpu = false;
                tiles?.Report(new(0, total, "CPU fallback"));
                progress?.Report("DirectML failed. Retrying on CPU");
            }
        }
    }

    private static int Sample(float value)
    {
        if (!float.IsFinite(value)) throw new InvalidDataException("Invalid AI output.");
        return (int)MathF.Round(Math.Clamp(value, 0, 1) * 255);
    }

    // Integrate the same quantized native 4× pixels as the original area filter.
    // Each requested output pixel intersects at most two samples per axis.
    private static void CopyCore(byte[] source, int width, byte[] dest, int scale, float[] rgb, Segment col, Segment row)
    {
        for (int y = row.Start * scale; y < row.End * scale; y++)
        {
            int sy = y * 4 / scale - row.Origin * 4;
            int wy = (y * 4 + 3) % scale + 1;
            for (int x = col.Start * scale; x < col.End * scale; x++)
            {
                int index = sy * Output + x * 4 / scale - col.Origin * 4;
                int dst = 4 * (y * width * scale + x);
                int wx = (x * 4 + 3) % scale + 1;
                for (int c = 0; c < 3; c++, index += Output * Output)
                {
                    int value = Sample(rgb[index]);
                    if (scale != 4)
                    {
                        int top = value * (4 - wx) + Sample(rgb[index + 1]) * wx;
                        int bottom = Sample(rgb[index + Output]) * (4 - wx) + Sample(rgb[index + Output + 1]) * wx;
                        value = (top * (4 - wy) + bottom * wy + 8) / 16;
                    }
                    dest[dst + 2 - c] = (byte)value;
                }
                dest[dst + 3] = source[4 * (y / scale * width + x / scale) + 3];
            }
        }
    }
}

public readonly record struct TileProgress(int Completed, int Total, string Provider);
public sealed record InferenceStats(int Tiles, int Halo, bool Reused, double SetupMs, double InferenceMs, string Provider);
