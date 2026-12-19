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

    internal static async Task Mp3Avi(string input,string folder)
    {
        var root=await StorageFolder.GetFolderFromPathAsync(Directory.CreateDirectory(folder).FullName);
        var source=await StorageFile.GetFileFromPathAsync(Path.GetFullPath(input));
        var target=await root.CreateFileAsync("tone.mp3");
        var profile=MediaEncodingProfile.CreateMp3(AudioEncodingQuality.Medium);
        profile.Audio.SampleRate=48000;
        profile.Audio.Bitrate=128000;
        profile.Audio.ChannelCount=2;
        var transcode=await new MediaTranscoder().PrepareFileTranscodeAsync(source,target,profile);
        if(!transcode.CanTranscode) throw new InvalidDataException(transcode.FailureReason.ToString());
        await transcode.TranscodeAsync();
        var data=File.ReadAllBytes(target.Path);
        int offset=Array.FindIndex(data,b=>b==255);
        while(offset>=0 && offset<data.Length-4 && (data[offset+1]&254)!=250)
            offset=Array.FindIndex(data,offset+1,b=>b==255);
        if(offset<0 || data.Length-offset<25*384 || (data[offset+2]&252)!=148)
            throw new InvalidDataException("Expected 128 kbps 48 kHz MPEG-1 Layer III");
        RawAvi(Path.Combine(root.Path,"mp3.avi"),true,data[offset..(offset+25*384)]);
    }

    // Uncompressed BGR24, 64x48, 10 fps. A real RIFF container, not a renamed MP4.
    internal static void RawAvi(string name, bool pcm=false,byte[]? mp3=null)
    {
        using var file=File.Open(name,FileMode.CreateNew);
        using var b=new BinaryWriter(file);
        var offsets=new List<int>();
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
                Chunk("avih",()=>Values(100000,length*10,0,16,6,0,pcm?2:1,length,64,48,0,0,0,0));
                Chunk("LIST",()=>
                {
                    Tag("strl");
                    Chunk("strh",()=>{
                        Tag("vids"); Tag("DIB ");
                        Values(0,0,0,1,10,0,6,length,-1,0,0,(48<<16)+64);
                    });
                    Chunk("strf",()=>Values(40,64,48,(24<<16)+1,0,length,0,0,0,0));
                });
                if(pcm) Chunk("LIST",()=>
                {
                    Tag("strl");
                    Chunk("strh",()=>{
                        Tag("auds"); if(mp3!=null) Values(0,0,0,0,384,16000,0,25,1920,-1,0,0,0);
                        else Values(0,0,0,0,2,88200,0,26460,8820,-1,2,0,0);
                    });
                    if(mp3!=null) Chunk("strf",()=>{Values(0x20055,48000,16000,384); b.Write((short)12); b.Write((short)1); b.Write(2); b.Write((short)384); b.Write((short)1); b.Write((short)0);});
                    else Chunk("strf",()=>Values(65537,44100,88200,(16<<16)+2));
                });
            });
            Chunk("LIST",()=>{
                Tag("movi");
                for(int i=0;i<6;i++)
                {
                    offsets.Add((int)file.Position);
                    // Bottom-up BGR. Red upper half, blue lower half and a changing green level.
                    Chunk("00db",()=>{
                        for(int pixel=0;pixel<64*48;pixel++)
                        {
                            b.Write((byte)(pixel<64*24?210:20));
                            b.Write((byte)(32*i));
                            b.Write((byte)(pixel<64*24?20:210));
                        }
                    });
                    if(mp3!=null) Chunk("01wb",()=>b.Write(mp3,i*1536,i==5?1920:1536));
                    else if(pcm) Chunk("01wb",()=>{
                        for(int j=0;j<4410;j++) b.Write((short)(9000*Math.Sin(2*Math.PI*440*j/44100)));
                    });
                }
            });
            Chunk("idx1",()=>{
                for(int i=0;i<6;i++) {
                    int pos=4+offsets[i]-offsets[0];
                    Tag("00db"); Values(16,pos,length);
                    if(pcm){Tag("01wb"); Values(16,pos+length+8,mp3==null?8820:i==5?1920:1536);}
                }
            });
        });
    }
}
