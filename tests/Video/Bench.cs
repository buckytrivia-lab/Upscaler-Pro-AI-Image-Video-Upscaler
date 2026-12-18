using System.Diagnostics;
using Upscaler_Pro___AI_Image___Video_Upscaler.Imaging;

internal static class Bench
{
    internal static void Run(string source,string destination,int w,int h,AiOptions model,
        Action<string> inspect,CancellationToken token,Action? afterFrame=null,int scale=2,bool recycle=true,bool fault=false,bool native=false,bool vector=true)
    {
        var device=GraphicsProbe.Find(model,token) ?? throw new NotSupportedException(
            "Compatible GPU required. Video AI upscaling requires compatible graphics hardware. No supported GPU is currently available on this device.");
        Console.WriteLine($"GPU {device.Name}, ordinal {device.Index}, SIMD={vector && System.Runtime.Intrinsics.X86.Avx2.IsSupported}");
        model=model with {RequireGpu=true,Adapter=device.Index,OpaqueVideo=vector};
        string temp=destination+"."+Guid.NewGuid().ToString("N")+".mp4";
        var timer=Stopwatch.StartNew();
        double first=0, engine=0, convert=0, ai=0, setup=0, read=0, write=0;
        int count=0, reused=0;
        string provider="";
        using var process=Process.GetCurrentProcess();
        long peak=0;
        try
        {
            using(var reader=new Media())
            using(var writer=new Media())
            {
                reader.Open(source,w,h,false,fps:native?0:Media.FixtureRate);
                writer.Open(temp,scale*w,scale*h,true,fps:reader.FrameRate);
                byte[]? output=recycle?new byte[w*h*scale*scale*4]:null;
                long allocated=GC.GetTotalAllocatedBytes();
                var injection=new Fault();
                byte[] video=new byte[w*h*4], audio=new byte[65536];
                while(true)
                {
                    token.ThrowIfCancellationRequested();
                    var t=timer.Elapsed.TotalMilliseconds;
                    var (index,len,pts,duration)=reader.Read(video,audio);
                    read+=timer.Elapsed.TotalMilliseconds-t;
                    if(index<0) break;
                    byte[] data=audio;
                    if(index==0)
                    {
                        t=timer.Elapsed.TotalMilliseconds;
                        for(int i=3;i<video.Length;i+=4) video[i]=255;
                        convert+=timer.Elapsed.TotalMilliseconds-t;
                        t=timer.Elapsed.TotalMilliseconds;
                        var result=QuickModel.Run(model,video,w,h,scale,token,null,fault?injection:null,destination:output);
                        engine+=timer.Elapsed.TotalMilliseconds-t;
                        if(count==0) first=result.Stats.InferenceMs;
                        if(result.Stats.Provider!="DirectML") throw new InvalidOperationException("Video requires DirectML");
                        data=result.Pixels;
                        len=data.Length;
                        ai+=result.Stats.InferenceMs;
                        setup+=result.Stats.SetupMs;
                        if(result.Stats.Reused) reused++;
                        if(provider.Length==0) provider=result.Stats.Provider;
                        else if(provider!=result.Stats.Provider) provider="mixed";
                        count++;
                    }
                    token.ThrowIfCancellationRequested();
                    t=timer.Elapsed.TotalMilliseconds;
                    writer.Write(index,data.AsSpan(0,len),pts,duration);
                    write+=timer.Elapsed.TotalMilliseconds-t;
                    if(index==0)
                    {
                        if(count==1 && (w==640 || native) && !fault) {reader.Describe(); writer.Describe();}
                        afterFrame?.Invoke();
                    }
                    process.Refresh();
                    if(index==0 && count%50==0) Console.WriteLine($"frame={count} WS={process.WorkingSet64/1048576.0:F1}");
                    peak=Math.Max(peak,process.WorkingSet64);
                }
                token.ThrowIfCancellationRequested();
                double start=timer.Elapsed.TotalMilliseconds;
                writer.Finish();
                write+=timer.Elapsed.TotalMilliseconds-start;
                Console.WriteLine($"managedMiB={(GC.GetTotalAllocatedBytes()-allocated)/1048576.0:F1}");
            }
            double encodeEnd=timer.Elapsed.TotalMilliseconds;
            inspect(temp);
            token.ThrowIfCancellationRequested();
            File.Move(temp,destination);
            timer.Stop();
            Console.WriteLine($"{model.Kind} {provider} scale={scale} recycle={recycle} first={first:F2} warm={(ai-first)/Math.Max(1,count-1):F2} pack={(engine-ai-setup+convert)/count:F2} frames={count} reuse={reused} setup={setup:F1} infer/frame={ai/count:F2} read={read:F1} write={write:F1} finalizeAt={encodeEnd:F1} total={timer.Elapsed.TotalMilliseconds:F1} fps={count/timer.Elapsed.TotalSeconds:F2} WS={peak/1048576.0:F1}");
        }
        finally { if(File.Exists(temp)) File.Delete(temp); }
    }
    sealed class Fault : IProgress<TileProgress>
    {
        public bool Fired {get;private set;}
        public void Report(TileProgress value)
        {
            if(!Fired && value.Completed==2 && value.Provider=="DirectML")
            {
                Fired=true;
                throw new OutOfMemoryException("Injected failure after GPU tile two");
            }
        }
    }
}
