using System.Diagnostics;
using Windows.Graphics.Imaging;
using Upscaler_Pro___AI_Image___Video_Upscaler.Imaging;

internal static class TileBench
{
    internal static async Task Run(string assets, string photo, string directory)
    {
        var root = Directory.CreateDirectory(directory).FullName;
        bool argsCpuOnly = Environment.GetEnvironmentVariable("UPSCALER_CPU_EXTRA") == "1";
        using var process = Process.GetCurrentProcess();
        using var gpu = Process.Start(new ProcessStartInfo("nvidia-smi",
            "--query-gpu=memory.used --format=csv,noheader,nounits -lms 200")
            { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true });
        int current = 0, peak = 0;
        long ram = 0;
        if (gpu != null)
        {
            gpu.OutputDataReceived += (_, e) =>
            {
                if (!int.TryParse(e.Data, out var value)) return;
                current = value;
                peak = Math.Max(value, peak);
            };
            gpu.BeginOutputReadLine();
        }
        using var sampler = new Timer(_ =>
        {
            process.Refresh();
            ram = Math.Max(ram, process.WorkingSet64);
        }, null, 0, 40);
        try
        {
            foreach (var kind in new[]{Enhancement.General, Enhancement.Fast})
            foreach (bool dml in argsCpuOnly ? new[]{false} : new[]{true,false})
            {
                var spec = QuickModel.Get(kind);
                var ai = new AiOptions(Path.GetFullPath(Path.Combine(assets,spec.Folder,spec.Stem+".onnx")),dml,kind);
                foreach (var (w,h) in new[]{(128,128),(640,480),(1280,720),(1920,1080),(2560,1440),(3840,2160)})
                {
                    if (!dml && w > 1920) break;
                    var src = Path.Combine(root,$"photo-{w}.png");
                    if (!File.Exists(src)) await Fixture(photo,src,(uint)w,(uint)h);
                    foreach (int scale in new[]{2,3,4})
                    {
                        if (!dml && (argsCpuOnly ? scale == 2 : scale != 2)) continue;
                        if (w > 1920 && scale != 2) continue;
                        ram = 0;
                        peak = current;
                        var sw = Stopwatch.StartNew();
                        var result = await ImageProcessor.ResizeAsync(src,root,scale,OutputFormat.Png,default,ai:ai);
                        sw.Stop();
                        var s = result.Stats!;
                        Console.WriteLine($"| {kind} | {s.Provider} | {w}×{h} | {scale} | {result.Width}×{result.Height} | {s.Tiles} | {s.SetupMs:F1} | {s.InferenceMs:F1} | {sw.Elapsed.TotalMilliseconds:F1} | {ram/1048576d:F0} | {peak} | {new FileInfo(result.Path).Length} |");
                        if (!dml || w != 640 || scale != 4) File.Delete(result.Path);
                    }
                }
                await ImageProcessor.EndBatchAsync();
            }
        }
        finally { if (gpu is { HasExited:false }) gpu.Kill(); }
    }

    // Prepare repeatable camera-aspect fixtures outside the timed path.
    private static async Task Fixture(string photo, string path, uint w, uint h)
    {
        using var file = File.OpenRead(photo);
        using var stream = file.AsRandomAccessStream();
        var decoder = await BitmapDecoder.CreateAsync(stream);
        double ratio = Math.Max((double)w / decoder.PixelWidth, (double)h / decoder.PixelHeight);
        uint sw = (uint)Math.Ceiling(decoder.PixelWidth * ratio), sh = (uint)Math.Ceiling(decoder.PixelHeight * ratio);
        var frame = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore,
            new BitmapTransform {ScaledWidth=sw,ScaledHeight=sh,
                Bounds=new BitmapBounds{Width=w,Height=h,X=(sw-w)/2,Y=(sh-h)/2}},
            ExifOrientationMode.IgnoreExifOrientation,ColorManagementMode.ColorManageToSRgb);
        using var output = File.Open(path,FileMode.CreateNew,FileAccess.ReadWrite);
        using var target = output.AsRandomAccessStream();
        var enc = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId,target);
        enc.SetPixelData(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Ignore,w,h,96,96,frame.DetachPixelData());
        await enc.FlushAsync();
    }
}
