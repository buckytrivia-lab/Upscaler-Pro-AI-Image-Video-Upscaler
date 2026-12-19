using Windows.Graphics.Imaging;
using Upscaler_Pro___AI_Image___Video_Upscaler;
using Upscaler_Pro___AI_Image___Video_Upscaler.Imaging;

if (args.FirstOrDefault() == "--bench")
{
    await TileBench.Run(args[1], args[2], args[3]);
    return;
}
var dir = Directory.CreateTempSubdirectory("UpscalerTests-").FullName;
var source = Path.Combine(dir, "A & B.png");
var jpeg = Path.Combine(dir, "portrait.jpg");
static void Check(bool ok, string test)
{
    if (!ok) throw new Exception(test);
    Console.WriteLine("PASS " + test);
}
static async Task Expect<T>(Func<Task> test) where T : Exception
{
    try { await test(); }
    catch (T) { Check(true, typeof(T).Name); return; }
    throw new Exception("Expected " + typeof(T).Name);
}
static async Task Make(string path, bool png)
{
    using var f = File.Create(path);
    using var s = f.AsRandomAccessStream();
    var encoder = await BitmapEncoder.CreateAsync(png ? BitmapEncoder.PngEncoderId : BitmapEncoder.JpegEncoderId, s);
    var rgba = new byte[32*16*4];
    for(int i=0;i<rgba.Length;i+=4)
    {
        rgba[i+2]=(byte)(i/4%32<16?255:0);
        rgba[i+3]=(byte)(png?128:255);
    }
    encoder.SetPixelData(BitmapPixelFormat.Bgra8, png?BitmapAlphaMode.Straight:BitmapAlphaMode.Ignore,
        32,16,96,96,rgba);
    if (!png)
        await encoder.BitmapProperties.SetPropertiesAsync(new BitmapPropertySet {
            ["/app1/ifd/{ushort=274}"] = new BitmapTypedValue((ushort)6,Windows.Foundation.PropertyType.UInt16)
        });
    await encoder.FlushAsync();
}
static async Task<byte[]> Read(string path)
{
    using var f = File.OpenRead(path);
    using var stream = f.AsRandomAccessStream();
    var d = await BitmapDecoder.CreateAsync(stream);
    return (await d.GetPixelDataAsync(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Straight,
        new BitmapTransform(),ExifOrientationMode.IgnoreExifOrientation,ColorManagementMode.DoNotColorManage)).DetachPixelData();
}
try
{
    await Make(source,true);
    var nested = Directory.CreateDirectory(Path.Combine(dir, "nested")).FullName;
    File.Copy(source, Path.Combine(nested, "photo.png"));
    Check(MediaImport.Scan([dir], false, default).Single() == source, "Only direct files by default");
    Check(MediaImport.Scan([dir], true, default).Count() == 2, "Include nested files");
    await Expect<OperationCanceledException>(() => Task.Run(() => MediaImport.Scan([dir], true, new(true)).ToList()));
    var scheduler = new BatchScheduler();
    var seen = new List<int>();
    await scheduler.RunAsync(new[]{1,2,3}, i => i != 2, async (i, token) =>
    {
        seen.Add(i);
        await scheduler.RunAsync(new[]{4}, _ => true, (_,_) => throw new Exception("overlap"), () => {});
        if (i == 1) scheduler.CancelCurrent();
        Check(token.IsCancellationRequested == (i == 1), "Individual cancellation isolated");
    }, () => {});
    Check(seen.SequenceEqual(new[]{1,3}) && scheduler.Settled == 2 && !scheduler.Busy, "Serialized batch skips removed jobs");
    await scheduler.RunAsync(new[]{1,2}, _ => true, (_,_) =>
    {
        scheduler.PauseRequested = true;
        return Task.CompletedTask;
    }, () => {});
    Check(scheduler.Settled == 1 && !scheduler.Busy, "Pause after current");
    var config = Path.Combine(Directory.CreateDirectory(Path.Combine(dir, "state")).FullName, "settings.json");
    var store = new SettingsStore(config);
    Check(store.Load() == new OutputSettings() && !store.Unreadable, "First launch");
    Check(OutputFolder.Default().EndsWith(@"\Upscaled"), "Known Downloads path");
    Check(OutputFolder.Validate(dir) == dir && Directory.GetFiles(dir).Length == 1, "Writable folder and probe cleanup");
    await Expect<NotSupportedException>(() => Task.Run(() => OutputFolder.Validate(Path.Combine(dir, "missing"))));
    await Expect<NotSupportedException>(() => Task.Run(() => OutputFolder.Validate("relative")));
    var chosen = new OutputSettings(1, 2, dir);
    store.Save(chosen);
    Check(new SettingsStore(config).Load() == chosen, "Restart with custom settings");
    store.Save(new());
    Check(new SettingsStore(config).Load() == new OutputSettings(), "Reset saved");
    foreach (string bad in new[] { "{", "{\"Version\":2}" })
    {
        File.WriteAllText(config, bad);
        var invalidStore = new SettingsStore(config);
        invalidStore.Load();
        Check(invalidStore.Unreadable, "Reject incompatible settings");
        await Expect<IOException>(() => Task.Run(() => invalidStore.Save(chosen)));
        Check(File.ReadAllText(config) == bad, "Preserve rejected settings");
    }
    await Make(jpeg,false);
    var original=File.ReadAllBytes(source);
    var info=await ImageProcessor.InspectAsync(source,default);
    Check(info is { Width:32,Height:16,Format:"PNG" } && info.Bytes==original.Length,"metadata");
    var output=await ImageProcessor.ResizeAsync(source,dir,2,OutputFormat.Png,default);
    Check(output is { Width:64,Height:32 } && (await Read(output.Path))[3]==128,"scale and alpha");
    var second=await ImageProcessor.ResizeAsync(source,dir,2,OutputFormat.Png,default);
    Check(output.Path!=second.Path && File.Exists(output.Path),"collision");
    await Expect<NotSupportedException>(()=>ImageProcessor.ResizeAsync(source,dir,2,OutputFormat.Jpeg,default));
    var rotated=await ImageProcessor.ResizeAsync(jpeg,dir,3,OutputFormat.Jpeg,default);
    var rgb=await Read(rotated.Path);
    Check(rotated is { Width:48,Height:96 } && rgb[2]>200 && rgb[^2]<50,"JPEG EXIF orientation and content");
    using var cancel=new CancellationTokenSource();
    await Expect<OperationCanceledException>(()=>ImageProcessor.ResizeAsync(source,dir,4,OutputFormat.Png,cancel.Token,new CancelAtEncode(cancel)));
    Check(!Directory.EnumerateFiles(dir,"*.tmp").Any() && Directory.GetFiles(dir).Length==5,"cancel cleanup");
    Check(File.ReadAllBytes(source).SequenceEqual(original),"original preserved");
    await Expect<DirectoryNotFoundException>(()=>ImageProcessor.ResizeAsync(source,Path.Combine(dir,"missing"),2,OutputFormat.Png,default));
    var broken=Path.Combine(dir,"bad.png");
    File.WriteAllText(broken,"invalid");
    await Expect<EndOfStreamException>(()=>ImageProcessor.InspectAsync(broken,default));
    File.WriteAllBytes(broken,original[..^12]);
    await Expect<EndOfStreamException>(()=>ImageProcessor.InspectAsync(broken,default));
    var damaged=original.ToArray();
    damaged[^13]^=1;
    File.WriteAllBytes(broken,damaged);
    await Expect<InvalidDataException>(()=>ImageProcessor.InspectAsync(broken,default));
    File.WriteAllBytes(broken,File.ReadAllBytes(jpeg)[..^2]);
    await Expect<InvalidDataException>(()=>ImageProcessor.InspectAsync(broken,default));
    await Expect<FileNotFoundException>(()=>ImageProcessor.InspectAsync(Path.Combine(dir,"moved.png"),default));
    using(var locked=File.Open(source,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
        await Expect<IOException>(()=>ImageProcessor.InspectAsync(source,default));
    var highDepth=original.ToArray();
    highDepth[24]=16;
    File.WriteAllBytes(broken,highDepth);
    await Expect<NotSupportedException>(()=>ImageProcessor.InspectAsync(broken,default));
    File.WriteAllBytes(broken,[..original[..33],0,0,0,0,.. "acTL"u8,0,0,0,0,..original[33..]]);
    await Expect<NotSupportedException>(()=>ImageProcessor.InspectAsync(broken,default));
    var jobs=await Task.WhenAll(Enumerable.Range(0,3).Select(_=>
        ImageProcessor.ResizeAsync(jpeg,dir,4,OutputFormat.Png,default)));
    Check(jobs.Select(j=>j.Path).Distinct().Count()==3 && jobs.All(j=>j is { Width:64,Height:128 }),
        "concurrent requests and 4x JPEG to PNG");
    var tensor = QuickModel.Prepare([0, 128, 255, 24], 1, 1);
    Check(tensor[0,0,0,0] == 1 && tensor[0,1,127,127] == 128/255f && tensor[0,2,0,0] == 0,
        "BGRA to planar normalized RGB and edge padding");
    await Expect<NotSupportedException>(()=>ImageProcessor.ResizeAsync(source,dir,4,OutputFormat.Png,default,ai:new(broken)));
    await Expect<NotSupportedException>(()=>ImageProcessor.ResizeAsync(source,dir,2,OutputFormat.Png,default,ai:new(broken)));
    if (args.Length >= 2)
    {
        var kind = Path.GetFileName(args[0]) == "quicksrnetlarge.onnx" ? Enhancement.General : Enhancement.Fast;
        var spec = QuickModel.Get(kind);
        var model = new AiOptions(Path.GetFullPath(args[0]), Kind:kind);
        var assets = Directory.CreateDirectory(Path.Combine(dir,"assets")).FullName;
        var version = Directory.CreateDirectory(Path.Combine(assets,spec.Folder)).FullName;
        foreach (var name in new[]{spec.Stem+".onnx",spec.Stem+".data"})
            File.Copy(Path.Combine(Path.GetDirectoryName(model.ModelPath)!,name),Path.Combine(version,name));
        await Expect<NotSupportedException>(()=>Task.Run(()=>QuickModel.Resolve(Path.Combine(dir,"missingAssets"),Path.Combine(dir,"fresh"),default,kind)));
        var cache = Path.Combine(dir,"cache");
        var managed = QuickModel.Resolve(assets,cache,default,kind);
        var imageFolder = Directory.CreateDirectory(Path.Combine(dir, "Image override")).FullName;
        var videoFolder = Directory.CreateDirectory(Path.Combine(dir, "Video override")).FullName;
        var defaults = new SettingsStore(Path.Combine(dir, "state", "defaults.json"));
        defaults.Save(chosen);
        var destination = OutputFolder.Validate(imageFolder);
        Check(OutputFolder.Validate(videoFolder) != destination, "Independent writable destinations");
        var firstExport = await ImageProcessor.ResizeAsync(source,destination,4,OutputFormat.Png,default,ai:managed);
        var firstBytes = File.ReadAllBytes(firstExport.Path);
        var nextExport = await ImageProcessor.ResizeAsync(source,destination,4,OutputFormat.Png,default,ai:managed);
        Check(Path.GetDirectoryName(firstExport.Path) == imageFolder && Path.GetDirectoryName(nextExport.Path) == imageFolder
            && firstExport.Path != nextExport.Path && File.ReadAllBytes(firstExport.Path).SequenceEqual(firstBytes),
            "AI output respects destination and preserves existing file");
        Check(defaults.Load() == chosen && !Directory.EnumerateFileSystemEntries(videoFolder).Any(),
            "Export leaves global settings and video destination intact");
        var deep=Directory.CreateDirectory(Path.Combine(dir,new string('a',120),new string('b',120))).FullName;
        var unicode=Path.Combine(deep,"मुंबई 東京 🏔.png");
        File.Copy(source,unicode);
        var saved=await ImageProcessor.ResizeAsync(unicode,deep,2,OutputFormat.Png,default,ai:managed);
        Check(saved.Path.Length>260 && File.Exists(saved.Path) && File.ReadAllBytes(unicode).SequenceEqual(original),"Unicode and long paths");
        var installed = File.GetLastWriteTimeUtc(managed.ModelPath);
        QuickModel.Resolve(assets,cache,default,kind);
        Check(installed == File.GetLastWriteTimeUtc(managed.ModelPath),"model cache reused");
        File.WriteAllText(managed.ModelPath,"corrupt");
        File.Delete(Path.ChangeExtension(managed.ModelPath,".data"));
        QuickModel.Resolve(assets,cache,default,kind);
        Check(new FileInfo(managed.ModelPath).Length==spec.GraphBytes && new FileInfo(Path.ChangeExtension(managed.ModelPath,".data")).Length==spec.DataBytes,"offline model repair");
        foreach(int scale in new[]{2,3})
        {
            var fitted=await ImageProcessor.ResizeAsync(source,dir,scale,OutputFormat.Png,default,ai:managed with {PreferDirectML=false});
            var fittedPixels=await Read(fitted.Path);
            Check(fitted.Width==32*scale && fitted.Height==16*scale && fitted.Engine.Contains("4× AI")
                && fittedPixels.Where((_,i)=>i%4==3).All(a=>a==128),$"AI {scale}x dimensions and alpha");
        }
        File.WriteAllText(Path.Combine(version,spec.Stem+".data"),"bad");
        await Expect<NotSupportedException>(()=>Task.Run(()=>QuickModel.Resolve(assets,Path.Combine(dir,"empty"),default,kind)));
        await Expect<OperationCanceledException>(()=>Task.Run(()=>QuickModel.Resolve(assets,cache,new CancellationToken(true),kind)));
        var alpha = await ImageProcessor.ResizeAsync(source,dir,4,OutputFormat.Png,default,ai:model);
        var alphaPixels = await Read(alpha.Path);
        Check(alpha is { Width:128, Height:64 } && alphaPixels.Where((_,i)=>i%4==3).All(a=>a==128)
            && alphaPixels[2]>alphaPixels[0],"AI crop, RGB and alpha");
        var aiRotated = await ImageProcessor.ResizeAsync(jpeg,dir,4,OutputFormat.Jpeg,default,ai:model);
        Check(aiRotated is {Width:64, Height:128},"AI orientation and JPEG");
        using var stop = new CancellationTokenSource();
        await Expect<OperationCanceledException>(()=>ImageProcessor.ResizeAsync(source,dir,4,OutputFormat.Png,
            stop.Token,new StopAtInference(stop),model));
        Check(!Directory.EnumerateFiles(dir,"*.tmp").Any(),"AI cancellation cleanup");
        foreach (var photo in args.Skip(1))
        {
            if ((await ImageProcessor.InspectAsync(photo,default)) is { Width:128, Height:128 })
            {
                var real=await ImageProcessor.ResizeAsync(photo,dir,4,OutputFormat.Png,default,ai:managed);
                Check(real.Engine.Contains("JPEG cleanup") && real.Width==512,"compressed JPEG processing");
                if (Environment.GetEnvironmentVariable("UPSCALER_TEST_JPEG") is string samplePath)
                    File.Copy(real.Path,samplePath,false);
                continue;
            }
            await TileChecks.VerifyAsync(photo,dir,model,Check);
            async Task<string> Sample(uint side)
            {
                var path = Path.Combine(dir,$"{Guid.NewGuid():N}.png");
                using var f = File.OpenRead(photo);
                using var input = f.AsRandomAccessStream();
                var d = await BitmapDecoder.CreateAsync(input);
                // Use a common central square field of view for rectangular photos.
                double ratio = (double)side / Math.Min(d.PixelWidth,d.PixelHeight);
                uint sw = (uint)Math.Round(d.PixelWidth*ratio), sh = (uint)Math.Round(d.PixelHeight*ratio);
                var data = await d.GetPixelDataAsync(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Ignore,
                    new BitmapTransform{ScaledHeight=sh,ScaledWidth=sw,InterpolationMode=BitmapInterpolationMode.Fant,
                        Bounds=new BitmapBounds{X=(sw-side)/2,Y=(sh-side)/2,Width=side,Height=side}},
                    ExifOrientationMode.RespectExifOrientation,ColorManagementMode.ColorManageToSRgb);
                using var file = File.Create(path);
                using var stream = file.AsRandomAccessStream();
                var enc = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId,stream);
                enc.SetPixelData(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Ignore,side,side,96,96,data.DetachPixelData());
                await enc.FlushAsync();
                return path;
            }
            var small = await Sample(128);
            var reference = await Read(await Sample(512));
            var results = new List<byte[]>();
            foreach (var option in new AiOptions?[]{null,model with { PreferDirectML=false }, model})
            {
                var timer=System.Diagnostics.Stopwatch.StartNew();
                var outputPhoto=await ImageProcessor.ResizeAsync(small,dir,4,OutputFormat.Png,default,ai:option);
                timer.Stop();
                var decoded=await Read(outputPhoto.Path);
                Check(decoded.Length==reference.Length && outputPhoto is { Width:512,Height:512 },outputPhoto.Engine);
                results.Add(decoded);
                double error=0;
                for(int i=0;i<decoded.Length;i++) if(i%4!=3) error+=Math.Pow(decoded[i]-reference[i],2);
                Console.WriteLine($"{Path.GetFileName(photo)} {outputPhoto.Engine}: {timer.Elapsed.TotalMilliseconds:F2} ms, RGB PSNR {10*Math.Log10(255d*255*512*512*3/error):F2} dB");
            }
            Check(!results[0].SequenceEqual(results[1]),"AI differs from conventional");
            Check(results[1].Zip(results[2],(a,b)=>Math.Abs(a-b)).Max()<=1,"provider parity within one code value");
            var fault=new ImageGpuFault();
            var recovered=await ImageProcessor.ResizeAsync(small,dir,4,OutputFormat.Png,default,ai:model,tiles:fault);
            var recoveredPixels=await Read(recovered.Path);
            Check(recovered.Stats?.Provider=="CPU fallback" && results[1].SequenceEqual(recoveredPixels),
                fault.Injected ? "GPU loss after inference retries on CPU with identical pixels" : "CPU fallback without GPU");
            if (Environment.GetEnvironmentVariable("UPSCALER_TEST_SAMPLE") is string sample)
                File.Copy(small,sample,false);
        }
    }
}
finally { await ImageProcessor.EndBatchAsync(); Directory.Delete(dir,true); }

sealed class ImageGpuFault : IProgress<TileProgress>
{
    public bool Injected { get; private set; }
    public void Report(TileProgress tile)
    {
        if(tile.Provider!="DirectML" || tile.Completed!=1) return;
        Injected=true;
        throw new OutOfMemoryException("Simulated image GPU failure after first tile");
    }
}

sealed class CancelAtEncode(CancellationTokenSource source) : IProgress<string>
{
    public void Report(string value) { if (value=="Encoding") source.Cancel(); }
}

sealed class StopAtInference(CancellationTokenSource source) : IProgress<string>
{
    public void Report(string value) { if(value.StartsWith("Running")) source.Cancel(); }
}
