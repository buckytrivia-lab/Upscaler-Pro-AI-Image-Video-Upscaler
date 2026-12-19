using System.Diagnostics;
using System.Runtime.InteropServices;
using Upscaler_Pro___AI_Image___Video_Upscaler.Imaging;

// Reproducible 30 s motion workload with synchronized white flashes and tone markers.
internal sealed class Endurance : IProgress<VideoProgress>
{
    private double last;
    private int step;
    public void Report(VideoProgress p)
    {
        if(p.Percent<last || p.Percent>100 || !double.IsFinite(p.Percent)) throw new InvalidDataException("Invalid progress");
        last=p.Percent;
        if(last>=step)
        {
            Console.WriteLine($"{last:F1}% WS={Environment.WorkingSet/1048576} MiB {p.Stage}");
            step+=25;
        }
    }

    internal static void Run(string assets,string input,string root)
    {
        using var life=new MediaLifetime();
        string dir=Directory.CreateDirectory(root).FullName;
        string source=Path.Combine(dir,"Møtion-東京.mp4");
        var raw=new byte[640*360*4];
        using(var sink=new Media())
        {
            sink.Open(source,640,360,true,exclusive:true);
            short[] sound=new short[9600];
            for(int cycle=0;cycle<6;cycle++)
            {
                using var reader=new Media();
                reader.Open(Path.GetFullPath(input),640,360,false,true);
                for(int i=0;i<50;i++)
                {
                    for(int skip=0;skip<3;skip++)
                        if(reader.Read(raw,[]).Stream!=0) throw new EndOfStreamException();
                    int frame=cycle*50+i;
                    bool marker=frame%50==10;
                    for(int y=0;y<48;y++) Array.Fill(raw,marker?(byte)255:(byte)0,y*640*4,48*4);
                    for(int j=0;j<sound.Length;j++) sound[j]=marker?(short)(15000*Math.Sin(2*Math.PI*440*(j/2)/48000)): (short)0;
                    sink.Write(0,raw,frame*1000000L,1000000);
                    sink.Write(1,MemoryMarshal.AsBytes(sound.AsSpan()),frame*1000000L,1000000);
                }
            }
            sink.Finish();
        }
        Inspect(source,640,360);
        foreach(var kind in new[]{Enhancement.Fast,Enhancement.General})
        {
            var model=QuickModel.Resolve(Path.GetFullPath(assets),Path.Combine(dir,"cache"),default,kind);
            try
            {
                Console.WriteLine(kind);
                var clock=Stopwatch.StartNew();
                var result=VideoProcessor.Export(source,dir,new(2,kind,1),model,default,new Endurance());
                Console.WriteLine($"{result.Engine} total={clock.Elapsed.TotalSeconds:F2}s bytes={new FileInfo(result.Path).Length}");
                Inspect(result.Path,1280,720);
            }
            finally {QuickModel.Release();}
        }
    }

    private static void Inspect(string path,int w,int h)
    {
        using var reader=new Media();
        reader.Open(path,w,h,false);
        var pixels=new byte[w*h*4];
        var pcm=new byte[65536];
        int frames=0;
        long maxError=0,previous=-10000000;
        List<long> tones=[];
        while(true)
        {
            var (stream,len,pts,d)=reader.Read(pixels,pcm);
            if(stream<0) break;
            if(stream==0)
            {
                if((pixels[(20*w+20)*4]>128)!=(frames%50==10)) throw new InvalidDataException($"Flash mismatch at {frames}");
                maxError=Math.Max(maxError,Math.Abs(pts-frames++*1000000L));
            }
            else for(int i=0;i<len;i+=4)
            {
                if(Math.Abs((int)BitConverter.ToInt16(pcm,i))<4000) continue;
                long time=pts+(i/4)*10000000L/48000;
                if(time-previous>1000000) tones.Add(time);
                previous=time;
            }
        }
        double[] offsets=tones.Select((t,i)=>t/10000d-(1000+5000*i)).ToArray();
        Console.WriteLine($"frames={frames} maxPtsTicks={maxError} audioOffsetsMs={string.Join(",",offsets.Select(t=>t.ToString("F2")))}");
        if(frames!=300 || maxError>10000 || tones.Count!=6 || offsets.Any(t=>Math.Abs(t)>60)) throw new InvalidDataException("Timing mismatch");
    }
}
