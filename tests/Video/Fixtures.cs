using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;
using System.Text;

internal static class Fixtures
{
    internal static async Task Prepare(string source,string root)
    {
        root=Directory.CreateDirectory(root).FullName;
        string sub=Directory.CreateDirectory(Path.Combine(root,"nested")).FullName;
        File.Copy(source,Path.Combine(root,"pair.mp4"));
        File.Copy(source,Path.Combine(sub,"pair.mp4"));
        RawAvi(Path.Combine(root,"test.avi"));
        var input=await StorageFile.GetFileFromPathAsync(Path.GetFullPath(source));
        var output=await (await StorageFolder.GetFolderFromPathAsync(root)).CreateFileAsync("pair.wmv");
        var transform=await new MediaTranscoder().PrepareFileTranscodeAsync(input,output,
            MediaEncodingProfile.CreateWmv(VideoEncodingQuality.Wvga));
        if(!transform.CanTranscode) throw new InvalidOperationException(transform.FailureReason.ToString());
        await transform.TranscodeAsync();
    }

    // Uncompressed BGR24, 64x48, 10 fps. A real RIFF container, not a renamed MP4.
    private static void RawAvi(string name)
    {
        using var file=File.Open(name,FileMode.CreateNew);
        using var b=new BinaryWriter(file);
        const int length=64*48*3;
        void Tag(string id)=>b.Write(Encoding.ASCII.GetBytes(id));
        void Chunk(string id,Action body)
        {
            Tag(id);
            long pos=file.Position;
            b.Write(0);
            body();
            long end=file.Position;
            file.Position=pos;
            b.Write((int)(end-pos-4));
            file.Position=end;
        }
        void Values(params int[] numbers) { foreach(int item in numbers) b.Write(item); }
        Chunk("RIFF",()=>
        {
            Tag("AVI ");
            Chunk("LIST",()=>
            {
                Tag("hdrl");
                Chunk("avih",()=>Values(100000,length*10,0,16,6,0,1,length,64,48,0,0,0,0));
                Chunk("LIST",()=>
                {
                    Tag("strl");
                    Chunk("strh",()=>{
                        Tag("vids"); Tag("DIB ");
                        Values(0,0,0,1,10,0,6,length,-1,0,0,(48<<16)+64);
                    });
                    Chunk("strf",()=>Values(40,64,48,(24<<16)+1,0,length,0,0,0,0));
                });
            });
            Chunk("LIST",()=>{
                Tag("movi");
                for(int i=0;i<6;i++) Chunk("00db",()=>b.Write(Enumerable.Repeat((byte)(32*i),length).ToArray()));
            });
            Chunk("idx1",()=>{
                for(int i=0;i<6;i++) { Tag("00db"); Values(16,4+i*(length+8),length); }
            });
        });
    }
}
