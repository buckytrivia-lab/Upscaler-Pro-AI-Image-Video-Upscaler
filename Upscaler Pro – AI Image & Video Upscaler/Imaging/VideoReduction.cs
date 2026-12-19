using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

namespace Upscaler_Pro___AI_Image___Video_Upscaler.Imaging;

// Opaque video only. Quantize before averaging, exactly like the scalar area filter.
internal static class VideoReduction
{
    private const int Pitch = QuickModel.Output, Plane = Pitch * Pitch;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector256<float> Quantize(Vector256<float> value)
    {
        if (!Vector256.LessThanOrEqualAll(Vector256.Abs(value), Vector256.Create(float.MaxValue)))
            throw new InvalidDataException("Invalid AI output.");
        return Avx.RoundToNearestInteger(Vector256.Clamp(value, Vector256<float>.Zero, Vector256.Create(1f)) * 255f);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector256<int> Reduce(ReadOnlySpan<float> channel)
    {
        var left = Quantize(Vector256.Create(channel)) + Quantize(Vector256.Create(channel[Pitch..]));
        var right = Quantize(Vector256.Create(channel[8..])) + Quantize(Vector256.Create(channel[(Pitch+8)..]));
        // HorizontalAdd interleaves the two 128-bit halves. Restore pixel order.
        var sums = Avx2.Permute4x64(Avx.HorizontalAdd(left, right).AsDouble(), 0xD8).AsSingle();
        return (Vector256.ConvertToInt32(sums) + Vector256.Create(2)) >> 2;
    }

    internal static bool TryCopy(float[] rgb, byte[] output, int width, QuickModel.Segment col, QuickModel.Segment row)
    {
        if (!Avx2.IsSupported || col.End - col.Start < 4) return false;
        var pixels = MemoryMarshal.Cast<byte, int>(output.AsSpan());
        for (int y = row.Start * 2; y < row.End * 2; y++)
        {
            int start = (y * 2 - row.Origin * 4) * Pitch - col.Origin * 4;
            for (int x = col.Start * 2; x < col.End * 2; x += 8)
            {
                // Recompute a few pixels in the last vector rather than cross the tile boundary.
                x = Math.Min(x, col.End * 2 - 8);
                int i = start + x * 2;
                var packed = Reduce(rgb.AsSpan(i + Plane * 2)) |
                    (Reduce(rgb.AsSpan(i + Plane)) << 8) | (Reduce(rgb.AsSpan(i)) << 16) |
                    Vector256.Create(unchecked((int)0xff000000));
                packed.CopyTo(pixels[(y * width * 2 + x)..]);
            }
        }
        return true;
    }
}
