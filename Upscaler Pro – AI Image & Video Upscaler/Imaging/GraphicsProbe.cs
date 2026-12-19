using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace Upscaler_Pro___AI_Image___Video_Upscaler.Imaging;

internal sealed class GraphicsFailure(Exception? cause = null) : Exception(
    "Graphics acceleration unavailable. Video processing could not continue because graphics acceleration became unavailable. Please check your graphics drivers and try again.", cause);

internal sealed record GraphicsDevice(int Index, string Name);

internal static class GraphicsProbe
{
    // DML device IDs follow IDXGIFactory::EnumAdapters order. Do not renumber
    // hardware after excluding software adapters.
    [DllImport("dxgi.dll", ExactSpelling = true)]
    private static extern int CreateDXGIFactory1(in Guid iid, out nint factory);
    private delegate int Enumerate(nint factory, int ordinal, out nint adapter);
    private delegate int Describe(nint adapter, nint desc);

    private static T Method<T>(nint instance, int slot) where T : Delegate =>
        Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance), slot * IntPtr.Size));

    private static IEnumerable<GraphicsDevice> Devices()
    {
        // IDXGIFactory1::EnumAdapters1 and IDXGIAdapter1::GetDesc1, x64 DXGI_ADAPTER_DESC1.
        Marshal.ThrowExceptionForHR(CreateDXGIFactory1(new Guid("770aae78-f26f-4dba-a829-253c83d1b387"), out var factory));
        try
        {
            var enumerate = Method<Enumerate>(factory, 12);
            for (int index = 0; ; index++)
            {
                int hr = enumerate(factory, index, out var adapter);
                if (hr == unchecked((int)0x887A0002)) yield break;
                Marshal.ThrowExceptionForHR(hr);
                try
                {
                    nint desc = Marshal.AllocHGlobal(312);
                    try
                    {
                        if (Method<Describe>(adapter, 10)(adapter, desc) < 0 ||
                            (Marshal.ReadInt32(desc, 304) & 2) != 0) continue;
                        string name = Marshal.PtrToStringUni(desc, 128).TrimEnd('\0').Trim();
                        if (name.Length > 0) yield return new(index, name);
                    }
                    finally { Marshal.FreeHGlobal(desc); }
                }
                finally { Marshal.Release(adapter); }
            }
        }
        finally { Marshal.Release(factory); }
    }

    // Called under the image engine gate or by the sequential test harness.
    internal static GraphicsDevice? Find(AiOptions model, CancellationToken token,
        IEnumerable<GraphicsDevice>? candidates = null)
    {
        foreach (var device in candidates ?? Devices())
        {
            token.ThrowIfCancellationRequested();
            try
            {
                var strict = model with { Adapter = device.Index, PreferDirectML = true, RequireGpu = true };
                var result = QuickModel.Run(strict, new byte[128 * 128 * 4], 128, 128, 2, token, null, null);
                if (result.Stats.Provider == "DirectML") return device;
            }
            catch (GraphicsFailure) { /* Try the next adapter. */ }
            finally { QuickModel.Release(); }
        }
        return null;
    }
}
