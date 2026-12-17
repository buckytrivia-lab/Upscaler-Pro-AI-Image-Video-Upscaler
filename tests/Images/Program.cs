using Windows.Graphics.Imaging;
using Upscaler_Pro___AI_Image___Video_Upscaler.Imaging;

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
}
finally { Directory.Delete(dir,true); }

sealed class CancelAtEncode(CancellationTokenSource source) : IProgress<string>
{
    public void Report(string value) { if (value=="Encoding") source.Cancel(); }
}
