using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// Isolated photographic comparison. No experiment weights enter the application.
internal static partial class Quality
{
    const int N = 128, M = 512;
    static readonly string[] Cases = ["astronaut.png","jpeg","blur","rocket.jpg","brick.png","grass.png","text","illustration"];
    static Bitmap Reference(string dir,string name)
    {
        var b=new Bitmap(M,M,PixelFormat.Format32bppArgb);
        using var g=Graphics.FromImage(b);
        g.Clear(Color.White);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        if(name=="text")
        {
            using var font=new Font("Segoe UI",22,FontStyle.Regular,GraphicsUnit.Pixel);
            for(int y=0;y<M;y+=32) g.DrawString("Settings    128 × 128   Upscale image 42",font,Brushes.Black,8,y);
        }
        else if(name=="illustration")
        {
            g.Clear(Color.LightSkyBlue);
            using var pen=new Pen(Color.MidnightBlue,5);
            g.FillEllipse(Brushes.PeachPuff,70,48,370,420);
            g.DrawEllipse(pen,70,48,370,420);
            foreach(int x in new[]{145,297})
            {
                g.FillEllipse(Brushes.White,x,210,70,105);
                g.DrawEllipse(pen,x,210,70,105);
                g.FillEllipse(Brushes.DarkSlateBlue,x+10,217,50,85);
                g.FillEllipse(Brushes.White,x+18,224,18,25);
            }
            g.DrawArc(pen,214,348,84,40,10,160);
            for(int x=110;x<410;x+=56)
                g.FillPolygon(Brushes.MidnightBlue,new Point[]{new(x-90,25),new(x+51,15),new(x,192)});
        }
        else
        {
            using var photo=new Bitmap(Path.Combine(dir,name is "jpeg" or "blur" ? "astronaut.png":name));
            int side=Math.Min(photo.Width,photo.Height);
            g.DrawImage(photo,new Rectangle(0,0,M,M),(photo.Width-side)/2,(photo.Height-side)/2,side,side,GraphicsUnit.Pixel);
        }
        return b;
    }

    static float[] Pixels(Bitmap b)
    {
        int n=b.Width;
        var data=b.LockBits(new Rectangle(0,0,n,n),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        var raw=new byte[n*n*4];
        try { Marshal.Copy(data.Scan0,raw,0,raw.Length); }
        finally { b.UnlockBits(data); }
        var rgb=new float[n*n*3];
        for(int i=0;i<n*n;i++) for(int c=0;c<3;c++) rgb[c*n*n+i]=raw[i*4+2-c]/255f;
        return rgb;
    }
    static float[] Input(Bitmap b,string name,long quality=15)
    {
        using var small=new Bitmap(N,N);
        using(var g=Graphics.FromImage(small))
        {
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            g.DrawImage(b,0,0,N,N);
        }
        if(name=="jpeg")
        {
            using var ms=new MemoryStream();
            using var settings=new EncoderParameters(1);
            settings.Param[0]=new EncoderParameter(System.Drawing.Imaging.Encoder.Quality,quality);
            small.Save(ms,ImageCodecInfo.GetImageEncoders().Single(e=>e.MimeType=="image/jpeg"),settings);
            ms.Position=0;
            using var compressed=new Bitmap(ms);
            return Pixels(compressed);
        }
        var p=Pixels(small);
        if(name!="blur") return p;
        var blurred=(float[])p.Clone();
        for(int i=0;i<p.Length;i++)
            if(i%N>0 && i%N<N-1 && i/N%N>0 && i/N%N<N-1)
                blurred[i]=(p[i-N-1]+p[i-N]+p[i-N+1]+p[i-1]+p[i]+p[i+1]+p[i+N-1]+p[i+N]+p[i+N+1])/9;
        return blurred;
    }
    static float[] Lanczos(float[] input)
    {
        static double Sinc(double t)=>t==0?1:Math.Sin(Math.PI*t)/(Math.PI*t);
        float[] Pass(float[] src,int rows)
        {
            var dst=new float[3*rows*M];
            for(int x=0;x<M;x++)
            {
                double u=(x+.5)/4-.5;
                int first=(int)Math.Floor(u)-2;
                double sum=0;
                for(int j=first;j<first+6;j++)
                {
                    double weight=Sinc(u-j)*Sinc((u-j)/3);
                    sum+=weight;
                    for(int c=0;c<3;c++) for(int y=0;y<rows;y++)
                        dst[(c*M+x)*rows+y]+=(float)weight*src[(c*rows+y)*N+Math.Clamp(j,0,N-1)];
                }
                for(int c=0;c<3;c++) for(int y=0;y<rows;y++) dst[(c*M+x)*rows+y]/=(float)sum;
            }
            return dst;
        }
        return Pass(Pass(input,N),M);
    }

    static void Score(string label,float[] a,float[] b,Bitmap sheet,int row,int column)
    {
        double mse=0,ssim=0,edge=0,bias=0;
        for(int c=0;c<3;c++)
        {
            double shift=0;
            for(int y=0;y<M;y+=8) for(int x=0;x<M;x+=8)
            {
                double s=0,t=0,ss=0,tt=0,st=0;
                for(int j=0;j<8;j++) for(int i=0;i<8;i++)
                {
                    int k=c*M*M+(y+j)*M+x+i;
                    double v=a[k],w=b[k];
                    s+=v;t+=w;ss+=v*v;tt+=w*w;st+=v*w;mse+=(v-w)*(v-w);shift+=w-v;
                    if(x+i>0) edge+=Math.Abs((v-a[k-1])-(w-b[k-1]));
                }
                s/=64;t/=64;
                ssim+=(2*s*t+.0001)*(2*(st/64-s*t)+.0009)/((s*s+t*t+.0001)*(ss/64-s*s+tt/64-t*t+.0009));
            }
            bias+=Math.Abs(shift);
        }
        Console.WriteLine($"{label} PSNR {-10*Math.Log10(mse/a.Length):F2} SSIM {ssim*64/a.Length:F4} edge {255*edge/a.Length:F2} bias {255*bias/a.Length:F2}");
        int ox=row<=2?150:185,oy=row<=2?63:180;
        for(int y=0;y<140;y++) for(int x=0;x<140;x++)
        {
            int k=(oy+y)*M+ox+x;
            int Channel(int c)=>(int)Math.Round(b[c*M*M+k]*255);
            sheet.SetPixel(column*140+x,row*140+y,Color.FromArgb(Channel(0),Channel(1),Channel(2)));
        }
    }

    public static void Compare(string[] args,byte[] general)
    {
        using var sheet=new Bitmap(5*140,Cases.Length*140);
        if (args.Length>5 && args[5]=="jpeg")
        {
            using var original=Reference(args[4],"astronaut.png");
            var truth=Pixels(original);
            using var session=new InferenceSession(args[3]);
            foreach (int level in new[]{15,45})
            {
                var low=Input(original,"jpeg",level);
                var bytes=new byte[N*N*4];
                for(int i=0;i<N*N;i++)
                    for(int c=0;c<3;c++) bytes[4*i+2-c]=(byte)Math.Round(low[c*N*N+i]*255);
                foreach(bool filter in new[]{false,true})
                {
                    var src=filter?Upscaler_Pro___AI_Image___Video_Upscaler.Imaging.JpegCleanup.Filter(bytes,N,N,default):bytes;
                    var normalized=new float[3*N*N];
                    for(int i=0;i<N*N;i++)
                        for(int c=0;c<3;c++) normalized[c*N*N+i]=src[4*i+2-c]/255f;
                    var tensor=NamedOnnxValue.CreateFromTensor("image",new DenseTensor<float>(normalized,[1,3,N,N]));
                    using var result=session.Run(new[]{tensor});
                    Score($"JPEG {level} filtered={filter}",truth,result.Single().AsTensor<float>().Select(p=>MathF.Round(Math.Clamp(p,0,1)*255)/255).ToArray(),sheet,0,0);
                }
            }
            return;
        }
        var pairs=Cases.Select(name=>{
            using var reference=Reference(args[4],name);
            return (reference:Pixels(reference),low:Input(reference,name));
        }).ToArray();
        for(int m=0;m<5;m++)
        foreach(bool gpu in m<2?new[]{false}:new[]{false,true})
        {
            using var opt=new SessionOptions { EnableMemoryPattern=false, ExecutionMode=ExecutionMode.ORT_SEQUENTIAL };
            if(gpu){opt.AppendExecutionProvider_DML(0);opt.AddSessionConfigEntry("session.disable_cpu_ep_fallback","1");}
            var sw=Stopwatch.StartNew();
            using var session=m switch {2=>new InferenceSession(args[2],opt),3=>new InferenceSession(args[3],opt),
                4=>new InferenceSession(general,opt),_=>null};
            var setup=sw.Elapsed.TotalMilliseconds;
            sw.Reset();
            for(int i=0;i<Cases.Length;i++)
            {
                var (reference,low)=pairs[i];
                float[] output;
                if(m==0) output=reference;
                else if(m==1) output=Lanczos(low);
                else
                {
                    var input=NamedOnnxValue.CreateFromTensor(session.InputMetadata.Single().Key,new DenseTensor<float>(low,[1,3,N,N]));
                    sw.Start();
                    using var result=session.Run(new[]{input});
                    output=result.Single().AsTensor<float>().ToArray();
                    sw.Stop();
                }
                if(output.Length!=reference.Length||!output.All(float.IsFinite)) throw new InvalidDataException();
                for(int k=0;k<output.Length;k++) output[k]=MathF.Round(Math.Clamp(output[k],0,1)*255)/255;
                if(!gpu) Score($"{m} {Cases[i]}",reference,output,sheet,i,m);
            }
            using var proc=Process.GetCurrentProcess();
            Console.WriteLine($"{m} GPU={gpu} setup={setup:F2} mean={sw.Elapsed.TotalMilliseconds/Cases.Length:F2} peakWS={proc.PeakWorkingSet64/1048576.0:F1}");
        }
        sheet.Save(Path.Combine(AppContext.BaseDirectory,"quality.png"),ImageFormat.Png);
    }
}
