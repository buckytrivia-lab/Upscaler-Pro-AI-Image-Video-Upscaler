using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;

namespace Upscaler_Pro___AI_Image___Video_Upscaler.Imaging;

public enum Enhancement { General, Fast }
internal sealed record AiOptions(string ModelPath, bool PreferDirectML = true, Enhancement Kind = Enhancement.Fast);

internal static class QuickModel
{
    internal const int Input = 128, Scale = 4, Output = Input * Scale;
    private const string GraphHash = "5A1399C3AA685F3F904B7CA3BC1FDCE110AFF3D905915A732AB4B11D4AB3BC75";
    private const string DataHash = "E377C1BFC040561B28B4931E7C4B27E6DF39D8848ADDB25EBDEEE3071B45DD64";

    // Keep both files read-locked until the native session has finished.
    private static FileStream Verified(string path, long size, string hash)
    {
        var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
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
        if (width is < 1 or > Input || height is < 1 or > Input || bgra.Length != width * height * 4)
            throw new InvalidDataException();
        var rgb = new DenseTensor<float>([1, 3, Input, Input]);
        var span = rgb.Buffer.Span;
        for (int y = 0; y < Input; y++)
        for (int x = 0; x < Input; x++)
        {
            int src = 4 * (Math.Min(y, height - 1) * width + Math.Min(x, width - 1));
            for (int c = 0; c < 3; c++)
                span[c * Input * Input + y * Input + x] = bgra[src + 2 - c] / 255f;
        }
        return rgb;
    }

    internal static (byte[] Pixels, string Engine) Run(AiOptions config, byte[] original, int width,
        int height, CancellationToken token, IProgress<string>? progress)
    {
        token.ThrowIfCancellationRequested();
        var spec = Get(config.Kind);
        progress?.Report("Checking local AI");
        using var graph = Verified(config.ModelPath, spec.GraphBytes, spec.Graph);
        using var data = Verified(Path.Combine(Path.GetDirectoryName(graph.Name)!, spec.Stem + ".data"), spec.DataBytes, spec.Data);
        var input = Prepare(original, width, height);
        if (config.PreferDirectML)
        {
            try { return (Infer(true), spec.Name + " · DirectML"); }
            catch (Exception ex) when (ex is OnnxRuntimeException or EntryPointNotFoundException or OutOfMemoryException)
            {
                token.ThrowIfCancellationRequested();
                progress?.Report("DirectML failed. Retrying on CPU");
            }
        }
        return (Infer(false), spec.Name + (config.PreferDirectML ? " · CPU fallback" : " · CPU"));

        byte[] Infer(bool gpu)
        {
            token.ThrowIfCancellationRequested();
            using var options = new SessionOptions
            {
                EnableMemoryPattern = false,
                ExecutionMode = ExecutionMode.ORT_SEQUENTIAL
            };
            if (gpu)
            {
                options.AppendExecutionProvider_DML(0);
                options.AddSessionConfigEntry("session.disable_cpu_ep_fallback", "1");
            }
            using var session = new InferenceSession(graph.Name, options);
            Validate(session.InputMetadata.Single(), "image", Input);
            Validate(session.OutputMetadata.Single(), "upscaled_image", Output);
            progress?.Report(gpu ? "Running 4× inference on DirectML" : "Running 4× inference on CPU");
            token.ThrowIfCancellationRequested();
            using var run = new RunOptions();
            using var registration = token.Register(() => run.Terminate = true);
            try
            {
                using var outputs = session.Run(new[] { NamedOnnxValue.CreateFromTensor("image", input) },
                    new[] { "upscaled_image" }, run);
                token.ThrowIfCancellationRequested();
                var values = outputs.Single().AsTensor<float>();
                if (values is not DenseTensor<float> dense || dense.Length != 3 * Output * Output)
                    throw new InvalidDataException();
                var result = new byte[width * height * Scale * Scale * 4];
                var rgb = dense.Buffer.Span;
                for (int y = 0; y < height * Scale; y++)
                {
                    token.ThrowIfCancellationRequested();
                    for (int x = 0; x < width * Scale; x++)
                    {
                        int dest = 4 * (y * width * Scale + x);
                        for (int c = 0; c < 3; c++)
                        {
                            float sample = rgb[c * Output * Output + y * Output + x];
                            if (!float.IsFinite(sample)) throw new InvalidDataException();
                            result[dest + 2 - c] = (byte)MathF.Round(Math.Clamp(sample, 0, 1) * 255);
                        }
                        // Alpha is coverage, never a model input. Replicate it exactly.
                        result[dest + 3] = original[4 * (y / Scale * width + x / Scale) + 3];
                    }
                }
                return result;
            }
            catch (OnnxRuntimeException) when (token.IsCancellationRequested)
            {
                throw new OperationCanceledException(token);
            }
        }
    }

    private static void Validate(System.Collections.Generic.KeyValuePair<string, NodeMetadata> node, string name, int size)
    {
        if (node.Key != name || node.Value.ElementType != typeof(float) ||
            !node.Value.Dimensions.SequenceEqual(new[] { 1, 3, size, size }))
            throw new InvalidDataException("Unexpected model tensor.");
    }
}
