using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using System.Diagnostics;
using System.Drawing.Imaging;
using Upscaler_Pro___AI_Image___Video_Upscaler.Video;

internal static partial class Quality
{
    public static void Sheets(string folder)
    {
        string[] labels=["Reference","Small","Large","XLSR","General","Anime","Plus"];
        string[] rows=["Portrait","JPEG 15","Blur","Rocket","Brick","Grass","Text","Drawing"];
        if(File.Exists(Path.Combine(folder,"Plus-extra.png")))
        {
            using var extra=new Bitmap(7*160,42+4*128);
            using var surface=Graphics.FromImage(extra);
            using var heading=new Font("Segoe UI",11);
            surface.Clear(Color.FromArgb(25,25,27));
            for(int i=0;i<labels.Length;i++)
            {
                surface.DrawString(i==0?"Lanczos":labels[i],heading,Brushes.Orange,160*i+6,10);
                using var patch=new Bitmap(Path.Combine(folder,labels[i]+"-extra.png"));
                surface.DrawImageUnscaled(patch,160*i,42);
            }
            extra.Save(Path.Combine(folder,"Compare-extra.png"),ImageFormat.Png);
        }
        foreach(bool motion in new[]{false,true})
        {
            int w=motion?200:140,h=motion?120:140;
            string suffix=motion?"-motion":"";
            var names=motion?labels.Skip(1).ToArray():labels;
            using var sheet=new Bitmap(100+names.Length*w,42+h*(motion?6:8));
            using var g=Graphics.FromImage(sheet);
            g.Clear(Color.FromArgb(25,25,27));
            using var font=new Font("Segoe UI",11);
            for(int i=0;i<names.Length;i++)
            {
                using var crop=new Bitmap(Path.Combine(folder,names[i]+suffix+".png"));
                g.DrawString(names[i],font,Brushes.Orange,108+i*w,10);
                g.DrawImageUnscaled(crop,100+i*w,42);
            }
            for(int i=0;i<(motion?6:8);i++)
                g.DrawString(motion?(i<3?"Flower ":"Bunny ")+(i%3+1):rows[i],font,Brushes.White,6,42+h*i+h/2);
            sheet.Save(Path.Combine(folder,"Compare"+suffix+".png"),ImageFormat.Png);
        }
    }

    // Isolated test, 4x only. One process per graph for process peak working set.
    public static void Restore(string[] args,byte[]? graph)
    {
        string label=args[1],images=args[3],clips=Path.GetFullPath(args[4]);
        var folder=Directory.CreateDirectory(args[5]).FullName;
        using var options=new SessionOptions {EnableMemoryPattern=false,ExecutionMode=ExecutionMode.ORT_SEQUENTIAL};
        options.AppendExecutionProvider_DML(0);
        options.AddSessionConfigEntry("session.disable_cpu_ep_fallback","1");
        var timer=Stopwatch.StartNew();
        using var session=graph==null?new InferenceSession(args[2],options):new InferenceSession(graph,options);
        Console.WriteLine($"{label} init {timer.Elapsed.TotalMilliseconds:F2}ms");
        var meta=session.InputMetadata.Single();
        if(!meta.Value.Dimensions.SequenceEqual(new[]{1,3,N,N}) ||
           !session.OutputMetadata.Single().Value.Dimensions.SequenceEqual(new[]{1,3,M,M}))
            throw new InvalidDataException("Unexpected model layout");
        var tile=new float[3*N*N];
        var feeds=new[]{NamedOnnxValue.CreateFromTensor(meta.Key,new DenseTensor<float>(tile,[1,3,N,N]))};
        var times=new List<double>();
        float[] Run(float[] pixels)
        {
            pixels.CopyTo(tile,0);
            timer.Restart();
            using var output=session.Run(feeds);
            var result=output.Single().AsTensor<float>().ToArray();
            times.Add(timer.Elapsed.TotalMilliseconds);
            for(int i=0;i<result.Length;i++)
            {
                if(!float.IsFinite(result[i])) throw new InvalidDataException();
                result[i]=MathF.Round(Math.Clamp(result[i],0,1)*255)/255;
            }
            return result;
        }

        if(args.Length>6 && args[6]=="extra")
        {
            using var startup=new MediaLifetime();
            using var decoder=new Media();
            decoder.Open(Path.GetFullPath(args[7]),960,540,false,true,0);
            var raw=new byte[960*540*4];
            using var extra=new Bitmap(160,512);
            void SavePatch(Bitmap b,int row,bool blur)
            {
                var low=Input(b,blur?"blur":"building");
                var high=label=="Reference"?Lanczos(low):Run(low);
                for(int y=0;y<128;y++)
                for(int x=0;x<160;x++)
                {
                    int i=(y+(blur?270:192))*512+x+176;
                    int C(int c)=>(int)Math.Round(255*Math.Clamp(high[i+c*M*M],0,1));
                    extra.SetPixel(x,y+128*row,Color.FromArgb(C(0),C(1),C(2)));
                }
            }
            using(var building=Reference(Path.GetDirectoryName(args[8])!,Path.GetFileName(args[8])))
                SavePatch(building,0,false);
            for(int i=0;i<3;i++)
            {
                if(decoder.Read(raw,Array.Empty<byte>()).Stream!=0) throw new InvalidDataException();
                using var frame=new Bitmap(512,512,PixelFormat.Format32bppRgb);
                var data=frame.LockBits(new Rectangle(0,0,512,512),ImageLockMode.WriteOnly,frame.PixelFormat);
                try
                {
                    for(int y=0;y<512;y++)
                        System.Runtime.InteropServices.Marshal.Copy(raw,((y+28)*960+224)*4,data.Scan0+y*data.Stride,2048);
                }
                finally { frame.UnlockBits(data); }
                SavePatch(frame,i+1,true);
            }
            extra.Save(Path.Combine(folder,label+"-extra.png"),ImageFormat.Png);
            return;
        }
        if(args.Length>6)
        {
            using var startup=new MediaLifetime();
            string path=Path.Combine(clips,"960.mp4");
            var info=Media.Inspect(path);
            using var decoder=new Media();
            int width=info.Width,height=info.Height;
            decoder.Open(path,width,height,false,true,info.Rate);
            var raw=new byte[width*height*4];
            var assembled=new byte[width*height*16*3];
            if(width!=960 || height!=540) throw new InvalidDataException("Expected 960x540 test clip");
            int halo=int.Parse(args[6]),step=N-2*halo;
            if(step<=0 || halo<0) throw new ArgumentOutOfRangeException(nameof(halo));
            Run(tile);
            times.Clear();
            var watch=Stopwatch.StartNew();
            for(int frame=0;frame<8;frame++)
            {
                if(decoder.Read(raw,Array.Empty<byte>()).Stream!=0) throw new InvalidDataException();
                for(int top=0;top<height;top+=step)
                for(int left=0;left<width;left+=step)
                {
                    int sx=Math.Clamp(left-halo,0,width-N),sy=Math.Clamp(top-halo,0,height-N);
                    for(int y=0;y<N;y++)
                    for(int x=0;x<N;x++)
                    for(int c=0;c<3;c++)
                        tile[c*N*N+y*N+x]=raw[((sy+y)*width+sx+x)*4+2-c]/255f;
                    var rgb=Run(tile);
                    for(int y=top*4;y<Math.Min(height,top+step)*4;y++)
                    for(int x=left*4;x<Math.Min(width,left+step)*4;x++)
                    for(int c=0;c<3;c++)
                        assembled[(y*width*4+x)*3+2-c]=(byte)Math.Round(255*rgb[c*M*M+(y-4*sy)*M+x-4*sx]);
                }
                if(frame==0 || frame==7)
                    Console.WriteLine($"frame {frame+1} WS {Environment.WorkingSet/1048576} MiB");
            }
            watch.Stop();
            Console.WriteLine($"8 frames tiles={times.Count} halo={halo} total={watch.Elapsed.TotalSeconds:F3} fps={8/watch.Elapsed.TotalSeconds:F3} meanTile={times.Average():F2} peak={Process.GetCurrentProcess().PeakWorkingSet64/1048576}");
            using var last=new Bitmap(width*4,height*4,PixelFormat.Format24bppRgb);
            var data=last.LockBits(new Rectangle(0,0,last.Width,last.Height),ImageLockMode.WriteOnly,last.PixelFormat);
            try { System.Runtime.InteropServices.Marshal.Copy(assembled,0,data.Scan0,assembled.Length); }
            finally { last.UnlockBits(data); }
            last.Save(Path.Combine(folder,label+"-3840.png"),ImageFormat.Png);
            return;
        }

        using var sheet=new Bitmap(140,Cases.Length*140);
        using var reference=new Bitmap(140,Cases.Length*140);
        for(int i=0;i<Cases.Length;i++)
        {
            using var photo=Reference(images,Cases[i]);
            var truth=Pixels(photo);
            var low=Input(photo,Cases[i]);
            var result=Run(low);
            Score(Cases[i],truth,result,sheet,i,0);
            if(label=="Small") Score("Reference",truth,truth,reference,i,0);
            if(i==0) Console.WriteLine($"first {times[0]:F2}ms");
        }
        sheet.Save(Path.Combine(folder,label+".png"),ImageFormat.Png);
        if(label=="Small") reference.Save(Path.Combine(folder,"Reference.png"),ImageFormat.Png);
        Console.WriteLine($"warm {times.Skip(1).Average():F2}ms");

        // Two horizontally overlapping views of one 192x128 patch. Compare the
        // same central columns from both predictions, before any compositing.
        using(var grass=new Bitmap(Path.Combine(images,"grass.png")))
        {
            float[] Patch(int x)
            {
                using var b=grass.Clone(new Rectangle(x,0,N,N),PixelFormat.Format32bppArgb);
                return Run(Pixels(b));
            }
            var left=Patch(0);
            var right=Patch(64);
            foreach(int margin in new[]{8,16,32})
            {
                double sum=0,peak=0;
                for(int c=0;c<3;c++)
                for(int y=0;y<M;y++)
                for(int x=0;x<4;x++)
                {
                    int at=c*M*M+y*M+margin*4+x;
                    double diff=255*Math.Abs(left[at+256]-right[at]);
                    sum+=diff;
                    peak=Math.Max(peak,diff);
                }
                Console.WriteLine($"margin {margin} MAE {sum/(12*M):F3} max {peak:F1}");
            }
        }

        using var life=new MediaLifetime();
        using var frames=new Bitmap(200,6*120);
        int row=0;
        foreach(var (name,skip) in new[]{("960",0),("motion",300)})
        {
            string path=Path.Combine(clips,name+".mp4");
            var info=Media.Inspect(path);
            using var reader=new Media();
            reader.Open(path,info.Width,info.Height,false,true,info.Rate);
            var bgra=new byte[info.Width*info.Height*4];
            var low=new float[3*N*N];
            float[]? previous=null,priorInput=null;
            double change=0; long count=0;
            times.Clear();
            for(int n=-skip;n<12;n++)
            {
                if(reader.Read(bgra,Array.Empty<byte>()).Stream!=0) throw new InvalidDataException();
                if(n<0) continue;
                for(int y=0;y<N;y++)
                for(int x=0;x<N;x++)
                for(int c=0;c<3;c++)
                {
                    int pos=((info.Height/2-64+y)*info.Width+info.Width/2-64+x)*4;
                    low[c*N*N+y*N+x]=bgra[pos+2-c]/255f;
                }
                var high=Run(low);
                if(previous!=null)
                {
                    for(int y=32;y<M-32;y+=2)
                    for(int x=32;x<M-32;x+=2)
                    {
                        int k=y/4*N+x/4;
                        if(Math.Abs(low[k]-priorInput![k])>0.5/255) continue;
                        change+=255*Math.Abs(high[y*M+x]-previous[y*M+x]);
                        count++;
                    }
                }
                if(n<3)
                {
                    for(int y=0;y<120;y++)
                    for(int x=0;x<200;x++)
                    {
                        int k=(y+196)*M+x+156;
                        int C(int c)=>(int)Math.Round(high[k+c*M*M]*255);
                        frames.SetPixel(x,row*120+y,Color.FromArgb(C(0),C(1),C(2)));
                    }
                    row++;
                }
                previous=high;
                priorInput=(float[])low.Clone();
            }
            Console.WriteLine($"{name} crop n={times.Count} ms={times.Average():F2} fps={1000/times.Average():F2} unchangedR_delta={change/count:F3}");
        }
        frames.Save(Path.Combine(folder,label+"-motion.png"),ImageFormat.Png);
        using var process=Process.GetCurrentProcess();
        Console.WriteLine($"peak WS {process.PeakWorkingSet64/1048576d:F1} MiB");
    }
}
