using System.Runtime.InteropServices;
using Windows.Graphics.Imaging;
using Upscaler_Pro___AI_Image___Video_Upscaler.Imaging;

try
{
    await RunAsync(args);
    return Environment.ExitCode;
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
    if(args.FirstOrDefault()=="--endurance")
    {
        Endurance.Run(args[1],args[2],args[3]);
        return;
    }
    if(args.FirstOrDefault()=="--decoders")
    {
        Media.DecoderInventory();
        return;
    }
    if(args.FirstOrDefault()=="--production")
    {
        var source=Path.GetFullPath(args[2]);
        var folder=Directory.CreateDirectory(args[3]).FullName;
        var model=QuickModel.Resolve(Path.GetFullPath(args[1]),Path.Combine(folder,"cache"),default,
            args[4]=="large"?Enhancement.General:Enhancement.Fast);
        try
        {
            var clock=System.Diagnostics.Stopwatch.StartNew();
            var result=VideoProcessor.Export(source,folder,new(int.Parse(args[5]),model.Kind,1),model,default);
            Console.WriteLine($"{result} seconds={clock.Elapsed.TotalSeconds:F3} bytes={new FileInfo(result.Path).Length}");
        }
        finally { QuickModel.Release(); }
        return;
    }
    if(args.FirstOrDefault()=="--safety")
    {
        VideoSafety.Check(args[1],Path.GetFullPath(args[2]),args[3]);
        return;
    }
    if(args.FirstOrDefault()=="--fixtures")
    {
        await Fixtures.Prepare(args[1],args[2]);
        return;
    }
    // Test-only crops. The UI never performs inference for comparison.
    if(args.FirstOrDefault()=="--crops")
    {
        using var lifetime=new MediaLifetime();
        string folder=Directory.CreateDirectory(args[2]).FullName;
        var path=Path.GetFullPath(args[3]);
        var info=Media.Inspect(path);
        int w=info.Width,h=info.Height;
        using var reader=new Media();
        reader.Open(path,w,h,false,true,info.Rate);
        var frame=new byte[w*h*4];
        var output=new byte[frame.Length*4];
        const int width=256,height=152;
        var sheet=new byte[width*4*height*3*4];
        int start=int.Parse(args[4]);
        int cx=args.Length>5?int.Parse(args[5]):w/2,cy=args.Length>6?int.Parse(args[6]):h/2;
        if(cx<width/2 || cy<height/2 || cx>w-width/2 || cy>h-height/2)
            throw new ArgumentOutOfRangeException(nameof(args));
        for(int n=0;n<start+3;n++)
        {
            if(reader.Read(frame,Array.Empty<byte>()).Stream!=0) throw new InvalidDataException();
            if(n<start) continue;
            for(int k=3;k<frame.Length;k+=4) frame[k]=255;
            for(int j=0;j<4;j++)
            {
                if(j>=2)
                {
                    var model=QuickModel.Resolve(Path.GetFullPath(args[1]),Path.Combine(folder,"cache"),default,
                        j==2?Enhancement.Fast:Enhancement.General);
                    var gpu=GraphicsProbe.Find(model,default,null) ?? throw new NoVideoGpuException();
                    var strict=model with {Adapter=gpu.Index,PreferDirectML=true,RequireGpu=true,OpaqueVideo=true};
                    QuickModel.Run(strict,frame,w,h,2,default,null,null,destination:output);
                }
                for(int y=0;y<height;y++)
                for(int x=0;x<width;x++)
                for(int c=0;c<3;c++)
                {
                    int u=2*cx-width/2+x,v=2*cy-height/2+y;
                    int dest=(((n-start)*height+y)*width*4+j*width+x)*4+c;
                    if(j==0) sheet[dest]=frame[((cy-height/2+y)*w+cx-width/2+x)*4+c];
                    else if(j==1)
                    {
                        int i=(v/2*w+u/2)*4+c,dx=u%2==0?-4:4,dy=v%2==0?-4*w:4*w;
                        sheet[dest]=(byte)((9*frame[i]+3*frame[i+dx]+3*frame[i+dy]+frame[i+dx+dy]+8)/16);
                    }
                    else sheet[dest]=output[(v*w*2+u)*4+c];
                }
            }
        }
        QuickModel.Release();
        using var file=File.Open(Path.Combine(folder,Path.GetFileName(path)+".png"),FileMode.CreateNew,FileAccess.ReadWrite);
        using var target=file.AsRandomAccessStream();
        var encoder=await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId,target);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Ignore,width*4,height*3,96,96,sheet);
        await encoder.FlushAsync();
        return;
    }
    if(args.FirstOrDefault()=="--verify-bars")
    {
        using var lifetime=new MediaLifetime();
        var path=Path.GetFullPath(args[1]);
        var info=Media.Inspect(path);
        if(info.Width!=128 || info.Height!=96 || info.AudioCodec!="AAC" || info.Hz!=44100 || info.Channels!=1)
            throw new InvalidDataException("Unexpected AV output");
        using var reader=new Media();
        reader.Open(path,128,96,false,false,info.Rate,hz:info.Hz,channels:1);
        byte[] frame=new byte[128*96*4],pcm=new byte[65536];
        int count=0,crossings=0,previous=0,position=0,first=-1,last=0;
        while(true)
        {
            var (stream,length,_,_)=reader.Read(frame,pcm);
            if(stream<0) break;
            if(stream==0)
            {
                int top=(24*128+64)*4,bottom=(72*128+64)*4;
                if(frame[top+2]<170 || frame[top]>55 || frame[bottom]<170 || frame[bottom+2]>55 ||
                    Math.Abs(frame[top+1]-32*count)>32) throw new InvalidDataException("Color, orientation or frame order changed");
                count++;
            }
            else for(int i=0;i<length;i+=2)
            {
                int sample=BitConverter.ToInt16(pcm,i);
                if(sample>2000 && previous<0)
                {
                    if(first<0) first=position;
                    last=position;
                    crossings++;
                }
                position++;
                if(Math.Abs(sample)>2000) previous=sample;
            }
        }
        // AAC priming and end padding affect the number of audible cycles.
        // Check pitch independently from onset and end alignment.
        double frequency=(crossings-1)*44100d/(last-first);
        Console.WriteLine($"frames={count} crossings={crossings} Hz={frequency:F2} onset={first/44.1:F1}ms end={(position-last)/44.1:F1}ms");
        if(count!=6 || first<0 || first>1103 || position-last>1103 || Math.Abs(frequency-440)>1) throw new InvalidDataException("Missing video or changed tone");
        return;
    }
    if(args.FirstOrDefault()=="--mp3-avi")
    {
        await Fixtures.Mp3Avi(args[1],args[2]);
        return;
    }
    if(args.FirstOrDefault()=="--silent360")
    {
        using var lifetime=new MediaLifetime();
        using var sink=new Media();
        sink.Open(Path.GetFullPath(args[1]),640,360,true,true,exclusive:true);
        byte[] frame=new byte[640*360*4];
        for(int i=0;i<12;i++)
        {
            Array.Clear(frame);
            for(int y=0;y<360;y++) Array.Fill(frame,(byte)255,(y*640+i*48)*4,32*4);
            sink.Write(0,frame,i*1000000,1000000);
        }
        sink.Finish();
        return;
    }
    if(args.FirstOrDefault()=="--audio-fixtures")
    {
        using var lifetime=new MediaLifetime();
        string folder=Directory.CreateDirectory(args[1]).FullName;
        Fixtures.RawAvi(Path.Combine(folder,"tone.avi"),true);
        foreach(int hz in new[]{44100,48000})
        foreach(int channels in new[]{1,2})
        {
            string path=Path.Combine(folder,$"tone-{hz}-{channels}.mp4");
            using(var sink=new Media())
            {
                sink.Open(path,160,96,true,hz:hz,channels:channels,exclusive:true);
                byte[] pixels=new byte[160*96*4];
                short[] tone=new short[hz/10*channels];
                for(int i=0;i<tone.Length;i++) tone[i]=(short)(10000*Math.Sin(2*Math.PI*440*(i/channels)/hz));
                for(int i=0;i<10;i++)
                {
                    Array.Fill(pixels,(byte)(20*i));
                    sink.Write(0,pixels,i*1000000,1000000);
                    sink.Write(1,MemoryMarshal.AsBytes(tone.AsSpan()),i*1000000,1000000);
                }
                sink.Finish();
            }
            var info=Media.Inspect(path);
            Console.WriteLine(info);
            if(info.Problem!=null || info.Hz!=hz || info.Channels!=channels) throw new InvalidDataException();
            VideoProcessor.ValidateImport(path,info,default);
        }
        return;
    }
    if(args.FirstOrDefault()=="--audio-check")
    {
        using var lifetime=new MediaLifetime();
        foreach(var path in args.Skip(1))
        {
            var info=Media.Inspect(path);
            using var reader=new Media();
            reader.Open(path,info.Width,info.Height,false,false,info.Rate,hz:info.Hz,channels:info.OutputChannels);
            byte[] frame=new byte[info.Width*info.Height*4],pcm=new byte[65536];
            long end=0,total=0;
            int n=0;
            while(true)
            {
                var (stream,len,pts,d)=reader.Read(frame,pcm);
                if(stream<0) break;
                if(stream!=1) continue;
                if(n++<5 || Math.Abs(pts-end)>10000) Console.WriteLine($"{n} {len} {pts} {d} gap {pts-end}");
                total+=len;
                end=pts+d;
            }
            Console.WriteLine($"end {end} bytes duration {total*1e7/info.Hz/info.OutputChannels/2}");
        }
        return;
    }
    if(args.FirstOrDefault()=="--validate")
    {
        foreach(var path in args.Skip(1))
        {
            var full=Path.GetFullPath(path);
            try
            {
                var info=Media.Inspect(full);
                if(info.Problem!=null) throw new NotSupportedException(info.Problem);
                VideoProcessor.ValidateImport(full,info,default);
                Console.WriteLine($"PASS {Path.GetFileName(path)} {info}");
            }
            catch(Exception e){Console.WriteLine($"{Path.GetFileName(path)} {e}"); Environment.ExitCode=1;}
        }
        return;
    }
    if(args.FirstOrDefault()=="--streams")
    {
        foreach(var path in args.Skip(1))
            try { Console.WriteLine($"{Path.GetFileName(path)} {Media.Inspect(Path.GetFullPath(path))}"); }
            catch(Exception e) { Console.WriteLine($"{path} {e.HResult:X8} {e.Message}"); }
        return;
    }
    if (args.Length < 2)
        throw new ArgumentException("Expected model assets and fixture directories. Use --suite only for a full run.");
    bool scene=args.Contains("--scene");
    bool suite = args.Contains("--suite");
    const long step=1_000_000;
    bool sustained=args.Contains("--long"), real=args.Contains("--real"), pair=args.Contains("--pair"), fault=args.Contains("--fault");
    int scale=args.Contains("--3x")?3:args.Contains("--4x")?4:2;
    int frames=sustained?300:real?20:pair?12:6;
    static void Reject(Action action)
    {
        try { action(); }
        catch(NotSupportedException) { return; }
        throw new InvalidOperationException("Unsupported input accepted.");
    }
    Reject(()=>Media.CheckFormat(false,0,0));
    Reject(()=>Media.CheckFormat(true,90,0));
    Reject(()=>Media.CheckFormat(true,0,15));
    Reject(()=>Media.CheckFormat(true,0,16));
    Reject(()=>Media.CheckTime(1200000,1000000,1,Media.FixtureRate));
    byte[] rows=new byte[4];
    Media.Rows([0,1,2,0,0,3,4,0],rows,-4,2,1,0,2);
    if(!rows.SequenceEqual(new byte[]{3,4,1,2})) throw new InvalidDataException("Negative stride");
    Media.Rows([0,1,2,0,0,3,4,0,0,5,6,0],rows,4,3,1,1,2);
    if(!rows.SequenceEqual(new byte[]{3,4,5,6})) throw new InvalidDataException("Padded crop");
    var root=Directory.CreateDirectory(Path.Combine("tests/Video/obj",Guid.NewGuid().ToString("N"))).FullName;
    Console.WriteLine(root);
    Media.Check(Media.MFStartup());
    try
    {
        if(args[0]=="--decode")
        {
            foreach(bool dxva in new[]{false,true})
            {
                using var reader=new Media();
                reader.Open(Path.GetFullPath(args[1]),960,540,false,fps:0,dxva:dxva);
                var video=new byte[960*540*4];
                var audio=new byte[65536];
                int n=0;
                double elapsed=0;
                using var hash=System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
                while(true)
                {
                    long start=System.Diagnostics.Stopwatch.GetTimestamp();
                    var result=reader.Read(video,audio);
                    elapsed+=System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                    if(result.Stream<0) break;
                    if(result.Stream!=0) continue;
                    if(n++==0) reader.Describe();
                    for(int offset=3;offset<video.Length;offset+=4) video[offset]=255;
                    hash.AppendData(video);
                }
                Console.WriteLine($"D3D requested={dxva} frames={n} readMs={elapsed:F1} hash={Convert.ToHexString(hash.GetHashAndReset())}");
            }
            return;
        }
        if(args[0]=="--verify-motion")
        {
            InspectFrames.Timeline(Path.GetFullPath("tests/Video/obj/flower.mp4"),Path.GetFullPath(args[1]));
            return;
        }
        if(args[0]=="--verify-native")
        {
            foreach(string name in new[]{"Fast","General"})
                InspectFrames.Timeline(Path.GetFullPath("tests/Video/obj/flower.mp4"),Path.GetFullPath(Path.Combine(args[1],name+".mp4")));
            return;
        }
        if(args[0]=="--inspect" && args.Length==3 && args[2] is "640" or "960")
        {
            await InspectFrames.Run(Path.GetFullPath(args[1]),int.Parse(args[2]),args[2]=="640"?480:540);
            return;
        }
        if(args.Contains("--native"))
        {
            var path=Path.GetFullPath("tests/Video/obj/flower.mp4");
            foreach(var kind in new[]{Enhancement.General,Enhancement.Fast})
            {
                var model=QuickModel.Resolve(Path.GetFullPath(args[0]),Path.Combine(root,"cache"),default,kind);
                Bench.Run(path,Path.Combine(root,kind+".mp4"),960,540,model,
                    result=>InspectFrames.Timeline(path,result),default,native:true);
            }
            return;
        }
        Console.WriteLine($"Hardware H264 registrations {Media.HardwareEncoders()}");
        foreach(var (w,h) in real?new[]{(960,540)}:new[]{(640,480),(1280,720),(1920,1080)})
        {
            if(!suite && !real && w!=640) break;
            if(args.Contains("--only-hd") && w!=1920) continue;
            string source=Path.Combine(root,$"{w}.mp4");
            using var clip=new Media();
            var pixels=new byte[4*w*h];
            if(real) clip.Open(Path.GetFullPath("tests/Video/obj/flower.mp4"),w,h,false,true);
            else
            {
                using var file=File.OpenRead(Path.Combine(args[1],$"photo-{w}.png"));
                using var stream=file.AsRandomAccessStream();
                var decoder=await BitmapDecoder.CreateAsync(stream);
                if (decoder.PixelWidth!=w || decoder.PixelHeight!=h) throw new InvalidDataException();
                pixels=(await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Ignore,
                    new BitmapTransform(),ExifOrientationMode.IgnoreExifOrientation,ColorManagementMode.DoNotColorManage)).DetachPixelData();
            }
            using(var sink=new Media())
            {
                sink.Open(source,w,h,true);
                for(int i=0;i<frames;i++)
                {
                    if(real)
                        for(int skip=0;skip<3;skip++)
                            if(clip.Read(pixels,Array.Empty<byte>()).Stream!=0) throw new EndOfStreamException();
                    if(scene)
                    {
                        var path=i<3?"tests/Video/obj/building.jpg":Path.Combine(args[1],"../PhaseC/text.png");
                        using var input=File.OpenRead(path);
                        using var image=input.AsRandomAccessStream();
                        var dec=await BitmapDecoder.CreateAsync(image);
                        var crop=new BitmapTransform { Bounds=new BitmapBounds
                        {
                            X=(uint)(i*7), Y=0, Width=640, Height=Math.Min(480u,dec.PixelHeight)
                        }};
                        var strip=(await dec.GetPixelDataAsync(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Ignore,
                            crop,ExifOrientationMode.IgnoreExifOrientation,ColorManagementMode.DoNotColorManage)).DetachPixelData();
                        strip.CopyTo(pixels,i<3?0:181*w*4);
                    }
                    // Black strip, moving white marker and stereo tone on frame two.
                    Array.Clear(pixels,0,w*4*48);
                    for(int y=8;y<40;y++) Array.Fill(pixels,(byte)255,(y*w+16+(i%6)*64)*4,128);
                    var samples=new short[9600];
                    if(i%10==2) for(int j=0;j<4800;j++) samples[2*j]=samples[2*j+1]=(short)(16000*Math.Sin(j*Math.PI/24));
                    sink.Write(0,pixels,i*step,step);
                    sink.Write(1,MemoryMarshal.AsBytes(samples.AsSpan()),i*step,step);
                }
                sink.Finish();
            }
            Inspect(source,w,h,1);

            foreach(var kind in sustained && !args.Contains("--both") || pair ? new[]{Enhancement.Fast} : new[]{Enhancement.General,Enhancement.Fast})
            {
                var model=QuickModel.Resolve(Path.GetFullPath(args[0]),Path.Combine(root,"cache"),default,kind);
                string dst=Path.Combine(root,$"{w}-{kind}.mp4");
                void Validate(string path)=>Inspect(path,scale*w,scale*h,scale);
                if(pair)
                {
                    Bench.Run(source,dst+".warm.mp4",w,h,model,Validate,default,scale:scale);
                    Bench.Run(source,dst+".baseline.mp4",w,h,model,Validate,default,scale:scale,vector:false);
                }
                if(fault)
                {
                    var unavailable=GraphicsProbe.Find(model,default,Array.Empty<GraphicsDevice>());
                    if(unavailable!=null) throw new InvalidOperationException("Empty GPU list accepted.");
                    var original=System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(source));
                    File.WriteAllText(dst,"preserve");
                    try
                    {
                        Bench.Run(source,dst,w,h,model,Validate,default,fault:true);
                        throw new InvalidOperationException("GPU failure was ignored.");
                    }
                    catch(GraphicsFailure ex) when(ex.InnerException is OutOfMemoryException)
                    {
                        if(File.ReadAllText(dst)!="preserve" ||
                            !original.SequenceEqual(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(source))) ||
                            Directory.GetFiles(root,Path.GetFileName(dst)+".*.mp4").Length!=0)
                            throw new IOException("GPU failure cleanup failed");
                        Console.WriteLine(ex.Message);
                        Console.WriteLine("No GPU and GPU loss checks passed");
                    }
                    return;
                }
                Bench.Run(source,dst,w,h,model,Validate,default,scale:scale,vector:!args.Contains("--scalar"));
                if(!suite && !scene && !real && scale==2 && !args.Contains("--both")) break;
                if((scene || suite) && w==640 && kind==Enhancement.Fast)
                {
                    using var cancel=new CancellationTokenSource();
                    var latency=new System.Diagnostics.Stopwatch();
                    void Stop() { latency.Start(); cancel.Cancel(); }
                    try
                    {
                        Bench.Run(source,dst,w,h,model,Validate,cancel.Token,Stop);
                        throw new InvalidOperationException("Expected cancellation");
                    }
                    catch(OperationCanceledException) when(cancel.IsCancellationRequested)
                    {
                        if(!File.Exists(dst) || Directory.GetFiles(root,Path.GetFileName(dst)+".*.mp4").Length!=0)
                            throw new IOException("Unsafe cleanup");
                        Console.WriteLine($"First-frame cancellation and cleanup passed {latency.Elapsed.TotalMilliseconds:F2} ms");
                    }
                }
            }
        }
    }
    finally { QuickModel.Release(); Media.Check(Media.MFShutdown()); }

    void Inspect(string path,int w,int h,int scale)
    {
        using var reader=new Media();
        reader.Open(path,w,h,false);
        byte[] video=new byte[w*h*4], audio=new byte[65536];
        int count=0, pulses=0;
        long drift=0;
        double delta=0;
        byte[] previous=new byte[4096];
        long tone=-1, end=0;
        while(true)
        {
            var (index,len,t,d)=reader.Read(video,audio);
            if(index<0) break;
            if(index==0)
            {
                if(Math.Abs(t-count*step)>1000 || Math.Abs(d-step)>1000) throw new InvalidDataException($"Frame {count} pts {t} duration {d}");
                int x=(32+(count%6)*64)*scale;
                if(video[(24*scale*w+x)*4]<190) throw new InvalidDataException($"Marker {count} missing. Top {video[(24*scale*w+x)*4]}, bottom {video[((h-24*scale)*w+x)*4]}");
                for(int i=0;i<previous.Length;i++)
                {
                    int pos=4*((h/4+i/64*(h/2)/64)*w+w/4+i%64*(w/2)/64);
                    if(count>0) delta+=Math.Abs(video[pos]-previous[i]);
                    previous[i]=video[pos];
                }
                count++;
            }
            else
            {
                var samples=MemoryMarshal.Cast<byte,short>(audio.AsSpan(0,len));
                for(int i=0;i<samples.Length;i+=2)
                    if(Math.Abs((int)samples[i])>8000)
                    {
                        long at=t+i*10000000L/96000;
                        if(at<(pulses*10+1)*step) continue;
                        if(tone<0) tone=at;
                        drift=Math.Max(drift,Math.Abs(at-(pulses*10+2)*step));
                        pulses++;
                    }
                end=t+d;
            }
        }
        if(pulses!=(frames+7)/10 || drift>200000 || count!=frames || Math.Abs(tone-2*step)>200000 || Math.Abs(end-frames*step)>300000) throw new InvalidDataException();
        Console.WriteLine($"{w}x{h} {count} frames delta={delta/4096/(count-1):F3} pulses={pulses} maxMs={drift/10000.0:F2} tone={tone/10000.0:F2}ms audioEnd={end/10000.0:F2}ms bytes={new FileInfo(path).Length}");
    }
}
