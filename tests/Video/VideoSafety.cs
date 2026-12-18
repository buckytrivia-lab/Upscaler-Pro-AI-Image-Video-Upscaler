using Upscaler_Pro___AI_Image___Video_Upscaler.Imaging;
using System.Security.Cryptography;

internal static class VideoSafety
{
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
            using var mf=new MediaLifetime();
            var silent=Path.Combine(dir,"silent.mp4");
            using(var writer=new Media())
            {
                writer.Open(silent,320,240,true,true,exclusive:true);
                for(int i=0;i<6;i++)
                    writer.Write(0,Enumerable.Repeat((byte)(40*i),320*240*4).ToArray(),i*1000000,1000000);
                writer.Finish();
            }
            var result=VideoProcessor.Export(silent,dir,new(2,model.Kind,0),model,default);
            if(Media.Inspect(result.Path).Audio) throw new Exception("Unexpected audio");
            Console.WriteLine("PASS silent source and smaller file setting");
        }
        finally {QuickModel.Release();}
    }
}
