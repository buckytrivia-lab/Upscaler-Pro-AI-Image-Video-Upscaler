using System.Runtime.InteropServices;
using Windows.Graphics.Imaging;
using Upscaler_Pro___AI_Image___Video_Upscaler.Imaging;

try
{
    await RunAsync(args);
    return 0;
}
catch (Exception error)
{
    string message = $"{DateTimeOffset.Now:O} HRESULT 0x{error.HResult:X8}{Environment.NewLine}{error}";
    Console.Error.WriteLine(message);
    try
    {
        var folder = Directory.CreateDirectory("tests/Video/obj");
        File.WriteAllText(Path.Combine(folder.FullName, $"failure-{Guid.NewGuid():N}.log"), message);
    }
    catch (Exception loggingError)
    {
        Console.Error.WriteLine($"Log unavailable: {loggingError.Message}");
    }
    return 1;
}

static async Task RunAsync(string[] args)
{
    if (args.Length < 2)
        throw new ArgumentException("Expected model assets and fixture directories. Use --suite only for a full run.");
    bool suite = args.Contains("--suite");
    const long step=1_000_000;
    const int frames=6;
    var root=Directory.CreateDirectory(Path.Combine("tests/Video/obj",Guid.NewGuid().ToString("N"))).FullName;
    Console.WriteLine(root);
    Media.Check(Media.MFStartup());
    try
    {
        Console.WriteLine($"Hardware H264 registrations {Media.HardwareEncoders()}");
        foreach(var (w,h) in new[]{(640,480),(1280,720),(1920,1080)})
        {
            if(!suite && w!=640) break;
            string source=Path.Combine(root,$"{w}.mp4");
            using var file=File.OpenRead(Path.Combine(args[1],$"photo-{w}.png"));
            using var stream=file.AsRandomAccessStream();
            var decoder=await BitmapDecoder.CreateAsync(stream);
            if (decoder.PixelWidth!=w || decoder.PixelHeight!=h) throw new InvalidDataException();
            var pixels=(await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Ignore,
                new BitmapTransform(),ExifOrientationMode.IgnoreExifOrientation,ColorManagementMode.DoNotColorManage)).DetachPixelData();
            using(var sink=new Media())
            {
                sink.Open(source,w,h,true);
                for(int i=0;i<frames;i++)
                {
                    // Black strip, moving white marker and stereo tone on frame two.
                    Array.Clear(pixels,0,w*4*48);
                    for(int y=8;y<40;y++) Array.Fill(pixels,(byte)255,(y*w+16+i*64)*4,128);
                    var samples=new short[9600];
                    if(i==2) for(int j=0;j<4800;j++) samples[2*j]=samples[2*j+1]=(short)(16000*Math.Sin(j*Math.PI/24));
                    sink.Write(0,pixels,i*step,step);
                    sink.Write(1,MemoryMarshal.AsBytes(samples.AsSpan()),i*step,step);
                }
                sink.Finish();
            }
            Inspect(source,w,h,1);

            foreach(var kind in new[]{Enhancement.General,Enhancement.Fast})
            {
                var model=QuickModel.Resolve(Path.GetFullPath(args[0]),Path.Combine(root,"cache"),default,kind);
                string dst=Path.Combine(root,$"{w}-{kind}.mp4");
                void Validate(string path)=>Inspect(path,2*w,2*h,2);
                Bench.Run(source,dst,w,h,model,Validate,default);
                if(!suite) break;
                if(w==640 && kind==Enhancement.Fast)
                {
                    using var cancel=new CancellationTokenSource();
                    try
                    {
                        Bench.Run(source,dst,w,h,model with { PreferDirectML=false },Validate,cancel.Token,cancel.Cancel);
                        throw new InvalidOperationException("Expected cancellation");
                    }
                    catch(OperationCanceledException) when(cancel.IsCancellationRequested)
                    {
                        if(!File.Exists(dst) || Directory.GetFiles(root,Path.GetFileName(dst)+".*.mp4").Length!=0)
                            throw new IOException("Unsafe cleanup");
                        Console.WriteLine("CPU first-frame cancellation and cleanup passed");
                    }
                }
            }
        }
    }
    finally { QuickModel.Release(); Media.Check(Media.MFShutdown()); }

    static void Inspect(string path,int w,int h,int scale)
    {
        using var reader=new Media();
        reader.Open(path,w,h,false);
        byte[] video=new byte[w*h*4], audio=new byte[65536];
        int count=0;
        long tone=-1, end=0;
        while(true)
        {
            var (index,len,t,d)=reader.Read(video,audio);
            if(index<0) break;
            if(index==0)
            {
                if(Math.Abs(t-count*step)>1000 || Math.Abs(d-step)>1000) throw new InvalidDataException($"Frame {count} pts {t} duration {d}");
                int x=(32+count*64)*scale;
                if(video[(24*scale*w+x)*4]<190) throw new InvalidDataException($"Marker {count} missing. Top {video[(24*scale*w+x)*4]}, bottom {video[((h-24*scale)*w+x)*4]}");
                count++;
            }
            else
            {
                var samples=MemoryMarshal.Cast<byte,short>(audio.AsSpan(0,len));
                for(int i=0;tone<0 && i<samples.Length;i+=2)
                    if(Math.Abs((int)samples[i])>8000) tone=t+i*10000000L/96000;
                end=t+d;
            }
        }
        if(count!=frames || Math.Abs(tone-2*step)>200000 || Math.Abs(end-frames*step)>300000) throw new InvalidDataException();
        Console.WriteLine($"{w}x{h} {count} frames tone={tone/10000.0:F2}ms audioEnd={end/10000.0:F2}ms bytes={new FileInfo(path).Length}");
    }
}
