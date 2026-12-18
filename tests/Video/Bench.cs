using System.Diagnostics;
using Upscaler_Pro___AI_Image___Video_Upscaler.Imaging;

internal static class Bench
{
    internal static void Run(string source,string destination,int w,int h,AiOptions model,
        Action<string> inspect,CancellationToken token,Action? afterFrame=null)
    {
        string temp=destination+"."+Guid.NewGuid().ToString("N")+".mp4";
        var timer=Stopwatch.StartNew();
        double ai=0, setup=0, read=0, write=0;
        int count=0, reused=0;
        string provider="";
        using var process=Process.GetCurrentProcess();
        long peak=0;
        try
        {
            using(var reader=new Media())
            using(var writer=new Media())
            {
                reader.Open(source,w,h,false);
                writer.Open(temp,2*w,2*h,true);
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
                        for(int i=3;i<video.Length;i+=4) video[i]=255;
                        var result=QuickModel.Run(model,video,w,h,2,token,null,null);
                        data=result.Pixels;
                        len=data.Length;
                        ai+=result.Stats.InferenceMs;
                        setup+=result.Stats.SetupMs;
                        if(result.Stats.Reused) reused++;
                        if(provider!=result.Stats.Provider) provider+=result.Stats.Provider;
                        count++;
                    }
                    token.ThrowIfCancellationRequested();
                    t=timer.Elapsed.TotalMilliseconds;
                    writer.Write(index,data.AsSpan(0,len),pts,duration);
                    write+=timer.Elapsed.TotalMilliseconds-t;
                    if(index==0) afterFrame?.Invoke();
                    process.Refresh();
                    peak=Math.Max(peak,process.WorkingSet64);
                }
                token.ThrowIfCancellationRequested();
                double start=timer.Elapsed.TotalMilliseconds;
                writer.Finish();
                write+=timer.Elapsed.TotalMilliseconds-start;
            }
            double encodeEnd=timer.Elapsed.TotalMilliseconds;
            inspect(temp);
            token.ThrowIfCancellationRequested();
            File.Move(temp,destination);
            timer.Stop();
            Console.WriteLine($"{model.Kind} {provider} frames={count} reuse={reused} setup={setup:F1} infer/frame={ai/count:F2} read={read:F1} write={write:F1} finalizeAt={encodeEnd:F1} total={timer.Elapsed.TotalMilliseconds:F1} fps={count/timer.Elapsed.TotalSeconds:F2} WS={peak/1048576.0:F1}");
        }
        finally { if(File.Exists(temp)) File.Delete(temp); }
    }
}
