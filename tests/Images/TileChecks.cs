using System.Diagnostics;
using Windows.Graphics.Imaging;
using Upscaler_Pro___AI_Image___Video_Upscaler.Imaging;

internal static class TileChecks
{
    private sealed class Watch(Action<TileProgress> action) : IProgress<TileProgress>
    {
        public void Report(TileProgress item) => action(item);
    }

    internal static async Task VerifyAsync(string photo, string dir, AiOptions ai, Action<bool,string> check)
    {
        var info = await ImageProcessor.InspectAsync(photo,default);
        int halo = QuickModel.Halo(ai.Kind);
        foreach (var length in new[] {1, 67, 128, 129, 193, 223, 225, 383, 1080, 1920, 3840})
        {
            int cursor = 0;
            foreach (var part in QuickModel.Plan(length,halo))
            {
                if (part.Start != cursor || part.End <= cursor ||
                    (part.Start > 0 && part.Start - part.Origin < halo) ||
                    (part.End < length && part.Origin + 128 - part.End < halo))
                    throw new Exception("Invalid core geometry");
                cursor = part.End;
            }
            if (cursor != length) throw new Exception("Incomplete coverage");
        }
        check(!ImageProcessor.FitsBuffers(16384,16384,4) && ImageProcessor.FitsBuffers(3840,2160,4),"buffer limits");

        using var stop = new CancellationTokenSource();
        var latency = new Stopwatch();
        var before = Directory.GetFiles(dir).Length;
        try
        {
            await ImageProcessor.ResizeAsync(photo,dir,4,OutputFormat.Png,stop.Token,ai:ai,tiles:new Watch(p =>
            {
                if (p.Completed == 2) { latency.Start(); stop.Cancel(); }
            }));
            throw new Exception("Cancellation missed");
        }
        catch (OperationCanceledException) { latency.Stop(); }
        check(latency.ElapsedTicks > 0 && Directory.GetFiles(dir).Length == before,"mid-tile batch cancellation cleanup");
        Console.WriteLine($"Cancellation after tile 2: {latency.Elapsed.TotalMilliseconds:F2} ms");
        int done = 0;
        var exported = await ImageProcessor.ResizeAsync(photo, dir,4,OutputFormat.Png,default,ai:ai,
            tiles:new Watch(p => { if (++done != p.Completed) throw new Exception("Tile progress"); }));
        check(exported.Width == 4*info.Width && exported.Height == 4*info.Height &&
            exported.Stats is { Reused:true } stats && stats.Tiles == done,"verified tiled export and reuse");

        const int w = 197, h = 311;
        var pixels = new byte[w*h*4];
        new Random(42).NextBytes(pixels);
        var native = QuickModel.Run(ai,pixels,w,h,4,default,null,null).Pixels;
        var shifted = QuickModel.Run(ai,pixels,w,h,4,default,null,null,29).Pixels;
        int max = 0;
        long squared = 0;
        for (int i=0;i<native.Length;i++)
        {
            int delta = native[i]-shifted[i];
            max = Math.Max(max,Math.Abs(delta));
            squared += delta*delta;
        }
        Console.WriteLine($"Different grid: max {max}, squared error {squared}");
        check(max <= 1,"shifted tile seam parity");
        foreach (int scale in new[]{2,3,4})
        {
            var reduced = scale == 4 ? native : QuickModel.Run(ai,pixels,w,h,scale,default,null,null).Pixels;
            for (int y=0;y<h*scale;y++)
            for (int x=0;x<w*scale;x++)
            {
                int index=4*(y*w*scale+x);
                if (reduced[index+3]!=pixels[4*(y/scale*w+x/scale)+3]) throw new Exception("alpha seam");
                if (scale == 4) continue;
                for (int c=0;c<3;c++)
                {
                    int sum=0;
                    for (int dy=0;dy<4;dy++)
                    for (int dx=0;dx<4;dx++)
                        sum+=native[4*((4*y+dy)/scale*w*4+(4*x+dx)/scale)+c];
                    if (reduced[index+c]!=(sum+8)/16) throw new Exception("scale mismatch");
                }
            }
            check(true,$"irregular portrait {scale}× area and alpha parity");
        }

        // Cross a real tile junction with the interior of a single native prediction.
        var crop = new byte[128*128*4];
        int left = QuickModel.Plan(w,halo)[0].End-64, top = QuickModel.Plan(h,halo)[0].End-64;
        for(int y=0;y<128;y++) Array.Copy(pixels,4*((y+top)*w+left),crop,512*y,512);
        var single = QuickModel.Run(ai,crop,128,128,4,default,null,null).Pixels;
        for(int y=128;y<384;y++)
        for(int x=128;x<384;x++)
        for(int c=0;c<4;c++)
            if(Math.Abs(single[4*(512*y+x)+c]-native[4*((4*top+y)*w*4+4*left+x)+c])>1)
                throw new Exception("Native patch mismatch");
        check(true,"single-tile reference across junction");

        // Inject an allocation failure after real GPU work. No provider or model is mocked.
        bool injected = false;
        var recovered = QuickModel.Run(ai,pixels,w,h,4,default,null,new Watch(p =>
        {
            if (p.Provider == "DirectML" && p.Completed == 2)
            {
                injected = true;
                throw new OutOfMemoryException("Test GPU failure");
            }
        }));
        var cpu = QuickModel.Run(ai with { PreferDirectML=false },pixels,w,h,4,default,null,null);
        check((!injected || recovered.Stats.Provider == "CPU fallback") && recovered.Pixels.SequenceEqual(cpu.Pixels),
            $"CPU recovery matches full CPU image (injected={injected})");
    }
}
