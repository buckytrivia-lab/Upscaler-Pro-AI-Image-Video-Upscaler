using Windows.Graphics.Imaging;

internal static class InspectFrames
{
    // Read both timelines in lockstep, without storing the clip or a frame index.
    internal static void Timeline(string source,string result)
    {
        using var input=new Media();
        using var output=new Media();
        input.Open(source,960,540,false,fps:0);
        output.Open(result,1920,1080,false,fps:input.FrameRate);
        input.Describe();
        var a=new TimelineCursor(input,960,540);
        var b=new TimelineCursor(output,1920,1080);
        int count=0;
        long delta=0;
        while(true)
        {
            bool sourceFrame=a.Advance(), outputFrame=b.Advance();
            if(sourceFrame!=outputFrame) throw new InvalidDataException("Frame count changed");
            if(!sourceFrame) break;
            delta=Math.Max(delta,Math.Abs(a.Time-b.Time));
            count++;
        }
        Console.WriteLine($"rate={input.FrameRate>>32}/{(uint)input.FrameRate} frames={count} maxPTS={delta} ticks video ends={a.End}/{b.End} audio ends={a.Audio}/{b.Audio}");
        if(count==0 || delta>10000 || Math.Abs(a.End-b.End)>10000 || a.Audio<=0 || Math.Abs(a.Audio-b.Audio)>300000)
            throw new InvalidDataException("Native timing mismatch");
    }
    sealed class TimelineCursor(Media reader,int width,int height)
    {
        readonly byte[] frame=new byte[width*height*4], pcm=new byte[65536];
        public long Time=-1, End, Audio;
        public bool Advance()
        {
            while(true)
            {
                var (stream,_,t,d)=reader.Read(frame,pcm);
                if(stream<0) return false;
                if(stream==1) { Audio=t+d; continue; }
                if(t<=Time || d<=0) throw new InvalidDataException("Out-of-order video");
                Time=t;
                End=t+d;
                return true;
            }
        }
    }

    // Compare decoded 2x results with the actual decoded input, outside timed runs.
    internal static async Task Run(string directory,int w,int h)
    {
        using var source=new Media();
        using var large=new Media();
        using var small=new Media();
        source.Open(Path.Combine(directory,$"{w}.mp4"),w,h,false);
        large.Open(Path.Combine(directory,$"{w}-General.mp4"),2*w,2*h,false);
        small.Open(Path.Combine(directory,$"{w}-Fast.mp4"),2*w,2*h,false);
        var rgb=new byte[w*h*4];
        var results=new[]{new byte[rgb.Length*4],new byte[rgb.Length*4]};
        var audio=new byte[65536];
        int count=0;
        long[,] errors=new long[2,3];
        long samples=0;
        var sheet=new byte[640*360*4];
        bool Next(Media reader,byte[] buffer)
        {
            while(true)
            {
                int stream=reader.Read(buffer,audio).Stream;
                if(stream<=0) return stream==0;
            }
        }
        while(Next(source,rgb))
        {
            if(!Next(large,results[0]) || !Next(small,results[1])) throw new InvalidDataException();
            for(int y=48;y<h;y+=4)
            for(int x=0;x<w;x+=4)
            {
                samples++;
                for(int j=0;j<2;j++)
                for(int c=0;c<3;c++)
                {
                    int i=(y*w+x)*4+c, k=(y*2*w+x)*8+c;
                    var b=results[j];
                    int value=(b[k]+b[k+4]+b[k+w*8]+b[k+w*8+4]+2)/4;
                    errors[j,c]+=Math.Abs(value-rgb[i]);
                }
            }
            if(count==0 || count==4)
            {
                int x=w==640?405:800;
                int y=w==640?(count==0?96:664):420;
                for(int j=0;j<2;j++)
                for(int row=0;row<180;row++)
                    Buffer.BlockCopy(results[j],((row+y)*2*w+x)*4,sheet,
                        ((row+(count==0?0:180))*640+j*320)*4,320*4);
            }
            count++;
        }
        if(count<5) throw new InvalidDataException();
        for(int j=0;j<2;j++)
            Console.WriteLine($"BGR MAE {errors[j,0]/(double)samples:F2} {errors[j,1]/(double)samples:F2} {errors[j,2]/(double)samples:F2}");
        using var file=File.Open(Path.Combine(directory,"detail.png"),FileMode.CreateNew,FileAccess.ReadWrite);
        using var target=file.AsRandomAccessStream();
        var encoder=await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId,target);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Ignore,640,360,96,96,sheet);
        await encoder.FlushAsync();
    }
}
