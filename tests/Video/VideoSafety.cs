using Upscaler_Pro___AI_Image___Video_Upscaler.Imaging;
using System.Security.Cryptography;

internal static class VideoSafety
{
    private sealed class CancelAt(string stage,CancellationTokenSource stop) : IProgress<VideoProgress>
    {
        public void Report(VideoProgress update)
        {
            if(update.Stage.StartsWith(stage,StringComparison.Ordinal)) stop.Cancel();
        }
    }

    private sealed class FailGpu : IProgress<TileProgress>
    {
        public void Report(TileProgress p)
        {
            if(p.Completed==2 && p.Provider=="DirectML") throw new OutOfMemoryException("Simulated adapter loss");
        }
    }

    internal static void Check(string assets,string source,string root)
    {
        var dir=Directory.CreateDirectory(Path.Combine(root,Guid.NewGuid().ToString("N"))).FullName;
        var model=QuickModel.Resolve(Path.GetFullPath(assets),Path.Combine(dir,"cache"),default,Enhancement.Fast);
        var digest=SHA256.HashData(File.ReadAllBytes(source));
        var saved=Path.Combine(dir,Path.GetFileNameWithoutExtension(source)+"-upscaled-2x.mp4");
        File.WriteAllText(saved,"original");
        void CheckClean()
        {
            if(File.ReadAllText(saved)!="original" || Directory.EnumerateFiles(dir).Count()!=1 ||
                !digest.SequenceEqual(SHA256.HashData(File.ReadAllBytes(source))))
                throw new IOException("Unexpected output modification");
        }
        try
        {
            try
            {
                VideoProcessor.Export(source,dir,new(2,model.Kind,1),model,default,adapters:[]);
                throw new InvalidOperationException("Missing GPU approved");
            }
            catch(NoVideoGpuException) {CheckClean();Console.WriteLine("PASS no GPU");}
            try
            {
                VideoProcessor.Export(source,dir,new(2,model.Kind,1),model,default,tiles:new FailGpu());
                throw new InvalidOperationException("GPU failure ignored");
            }
            catch(GraphicsFailure e) when(e.InnerException is OutOfMemoryException)
            {
                CheckClean();
                Console.WriteLine("PASS GPU fault, source, collision and cleanup");
            }
            foreach(var stage in new[]{"Finalizing","Validating video"})
            {
                using var stop=new CancellationTokenSource();
                try
                {
                    VideoProcessor.Export(source,dir,new(2,model.Kind,1),model,stop.Token,new CancelAt(stage,stop));
                    throw new InvalidOperationException("Published after cancellation");
                }
                catch(OperationCanceledException) when(stop.IsCancellationRequested)
                {
                    CheckClean();
                    Console.WriteLine("PASS cancel at "+stage);
                }
            }
            try {VideoProcessor.RequireSpace(99,100);throw new InvalidOperationException("Low space accepted");}
            catch(NotSupportedException){Console.WriteLine("PASS simulated low space");}
            VideoProcessor.RequireSpace(100,100);
            using var mf=new MediaLifetime();
            string irregular=Path.Combine(dir,"variable.mp4");
            using(var writer=new Media())
            {
                writer.Open(irregular,320,240,true,true,exclusive:true);
                long time=0;
                for(int i=0;i<8;i++)
                {
                    long duration=i%2==0?500000:1500000;
                    writer.Write(0,new byte[320*240*4],time,duration);
                    time+=duration;
                }
                writer.Finish();
            }
            // Sink Writer normalizes this fixture to CFR. Split its single timing run
            // into two equal groups with different durations and unchanged total time.
            var bytes=File.ReadAllBytes(irregular);
            int offset=bytes.AsSpan().IndexOf("stts"u8);
            int Read(int i)=>System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(i));
            void Put(int i,int value)=>System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(i),value);
            if(offset<0 || Read(offset+8)!=1 || Read(offset+12)!=8 ||
                bytes.AsSpan().IndexOf("mdat"u8)>bytes.AsSpan().IndexOf("moov"u8)) throw new InvalidDataException("Unexpected fixture");
            foreach(string tag in new[]{"moov","trak","mdia","minf","stbl","stts"})
            {
                int i=bytes.AsSpan().IndexOf(System.Text.Encoding.ASCII.GetBytes(tag))-4;
                Put(i,Read(i)+8);
            }
            int delta=Read(offset+16);
            bytes=[..bytes[..(offset+20)],..new byte[8],..bytes[(offset+20)..]];
            Put(offset+8,2);
            Put(offset+12,4);
            Put(offset+16,delta/2);
            Put(offset+20,4);
            Put(offset+24,2*delta-delta/2);
            File.WriteAllBytes(irregular,bytes);
            try
            {
                VideoProcessor.ValidateImport(irregular,Media.Inspect(irregular),default);
                throw new InvalidOperationException("Variable timing accepted");
            }
            catch(VideoTimingException){Console.WriteLine("PASS variable frame timing rejected");}
            var info=Media.Inspect(source);
            if((info with {Width=1919,Height=1079}).ScaleIssue(3)==null ||
               (info with {Width=1920,Height=1080}).ScaleIssue(2)!=null ||
               (info with {Width=1920,Height=1080}).ScaleIssue(4)==null) throw new InvalidOperationException("Scale guard");
            Console.WriteLine("PASS scale-specific output guards");
            var rotated=File.ReadAllBytes(irregular);
            int track=rotated.AsSpan().IndexOf("tkhd"u8);
            if(track<0 || rotated[track+4]!=0) throw new InvalidDataException("Expected version zero track");
            int matrix=track+44;
            if(rotated[matrix+1]!=1 || rotated[matrix+17]!=1) throw new InvalidDataException("Expected identity matrix");
            Array.Clear(rotated,matrix,20);
            rotated[matrix+5]=1;
            rotated[matrix+12]=rotated[matrix+13]=255;
            var rotation=Path.Combine(dir,"rotate.mp4");
            File.WriteAllBytes(rotation,rotated);
            if(Media.Inspect(rotation).Problem?.Contains("Rotated")!=true) throw new InvalidDataException("Rotation not detected");
            Console.WriteLine("PASS rotated MP4 rejected");
            var silent=Path.Combine(dir,"silent.mp4");
            using(var writer=new Media())
            {
                writer.Open(silent,320,240,true,true,exclusive:true);
                for(int i=0;i<6;i++)
                    writer.Write(0,Enumerable.Repeat((byte)(40*i),320*240*4).ToArray(),i*1000000,1000000);
                writer.Finish();
            }
            string occupied=Directory.CreateDirectory(Path.Combine(dir,"silent-upscaled-2x.mp4")).FullName;
            try
            {
                VideoProcessor.Export(silent,Path.Combine(dir,"missing"),new(2,model.Kind,0),model,default);
                throw new Exception("Missing destination accepted");
            }
            catch(IOException) { Console.WriteLine("PASS unavailable destination"); }
            var result=VideoProcessor.Export(silent,dir,new(2,model.Kind,0),model,default);
            if(!Directory.Exists(occupied) || Path.GetFileName(result.Path)!="silent-upscaled-2x (1).mp4")
                throw new IOException("Directory collision");
            Console.WriteLine("PASS retry to valid folder and directory collision");
            if(Media.Inspect(result.Path).Audio) throw new Exception("Unexpected audio");
            Console.WriteLine("PASS silent source and smaller file setting");
        }
        finally {QuickModel.Release();}
    }
}
