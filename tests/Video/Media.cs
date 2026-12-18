using System.Runtime.InteropServices;

// Windows SDK 26100. x64 test harness only. Slots include IUnknown and
// IMFAttributes (0..32) on IMFMediaType and IMFSample.
internal sealed unsafe class Media : IDisposable
{
    const string Platform = "mfplat.dll", RW = "mfreadwrite.dll";
    [DllImport(Platform)] internal static extern int MFStartup(int version = 0x20070, int flags = 0);
    [DllImport(Platform)] internal static extern int MFShutdown();
    [DllImport(Platform)] static extern int MFCreateAttributes(out nint p, int count);
    [DllImport(Platform)] static extern int MFCreateMediaType(out nint p);
    [DllImport(Platform)] static extern int MFCreateMemoryBuffer(int size, out nint p);
    [DllImport(Platform)] static extern int MFCreateSample(out nint p);
    [DllImport(Platform)] static extern int MFTEnumEx(Guid category, int flags, nint input, Guid* output, out nint list, out int count);
    [DllImport(RW, CharSet=CharSet.Unicode, ExactSpelling=true)]
    static extern int MFCreateSourceReaderFromURL(string url, nint attributes, out nint reader);
    [DllImport(RW, CharSet=CharSet.Unicode, ExactSpelling=true)]
    static extern int MFCreateSinkWriterFromURL(string url, nint stream, nint attributes, out nint writer);

    internal static void Check(int hr) => Marshal.ThrowExceptionForHR(hr, -1);
    static nint Slot(nint p, int index) => (*(nint**)p)[index];
    static void Free(nint p) { if (p != 0) Marshal.Release(p); }
    static Guid Sub(string code) => new(code + "-0000-0010-8000-00aa00389b71");
    static readonly Guid Size = new("1652c33d-d6b2-4012-b834-72030849a37d"),
        Rate = new("c459a2e8-3d2c-4e44-b132-fee5156c7bb0");
    internal static int HardwareEncoders()
    {
        Guid* types = stackalloc Guid[] { Sub("73646976"), Sub("34363248") };
        Check(MFTEnumEx(new("f79eac7d-e545-4387-bdee-d647d7bde42a"), 4, 0, types, out var list, out int count));
        for (int i=0; i<count; i++) Free(((nint*)list)[i]);
        Marshal.FreeCoTaskMem(list);
        return count;
    }
    static void Set(nint p, string name, int value)
    {
        Guid key = new(name);
        Check(((delegate* unmanaged<nint,Guid*,int,int>)Slot(p,21))(p,&key,value));
    }
    static void Pair(nint p, Guid key, int x, int y) =>
        Check(((delegate* unmanaged<nint,Guid*,long,int>)Slot(p,22))(p,&key,((long)x<<32) | (uint)y));
    static long ReadPair(nint p, Guid key)
    {
        long value;
        Check(((delegate* unmanaged<nint,Guid*,long*,int>)Slot(p,8))(p,&key,&value));
        return value;
    }
    static void Id(nint p, Guid key, Guid value) =>
        Check(((delegate* unmanaged<nint,Guid*,Guid*,int>)Slot(p,24))(p,&key,&value));
    static nint Format(bool video, bool compressed, int w, int h)
    {
        Check(MFCreateMediaType(out var p));
        try
        {
            Id(p,new("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"), Sub(video?"73646976":"73647561"));
            Id(p,new("f7e34c9a-42e8-4714-b74b-cb29d72c35e5"),
                Sub(video ? compressed?"34363248":"00000016" : compressed?"00001610":"00000001"));
            if (video && w>0)
            {
                Pair(p,Size,w,h);
                Pair(p,Rate,10,1);
                Pair(p,new("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6"),1,1);
                Set(p,"e2724bb8-e676-4806-b4b2-a8d6efb44ccd",2);
                Set(p,compressed?"20332624-fb0d-4d9e-bd0d-cbf6786c102e":"644b4e48-1e02-4516-b0eb-c01ca9d49ac6",compressed?w*h*4:w*4);
            }
            if (!video)
            {
                Set(p,"37e48bf5-645e-4c5b-89de-ada9e29b696a",2);
                Set(p,"5faeeae7-0290-4c31-9e8a-c534f68d9dba",48000);
                Set(p,"f2deb57f-40fa-4764-aa33-ed4f2d1ff669",16);
                Set(p,"1aab75c8-cfef-451c-ab95-ac034b8e1731",compressed?16000:192000);
                if (!compressed) Set(p,"322de230-9eeb-43bd-ab7a-ff412251541d",4);
            }
            return p;
        }
        catch { Free(p); throw; }
    }

    nint reader, writer;
    internal void Open(string path, int width, int height, bool write)
    {
        widthPixels=width; heightPixels=height;
        Check(MFCreateAttributes(out var attr,2));
        try
        {
            if(write) Set(attr,"a634a91c-822b-41b9-a494-4de4643612b0",1);
            if (write) Check(MFCreateSinkWriterFromURL(path,0,attr,out writer));
            else
            {
                Set(attr,"fb394f3d-ccf1-42ee-bbb3-f9b845d5681d",1);
                Check(MFCreateSourceReaderFromURL(path,attr,out reader));
            }
        }
        finally { Free(attr); }
        // Only consume the two streams generated here. Reader indices can differ from writer indices.
        for (int i=0;i<2;i++)
        {
            var raw = Format(i==0,false,write?width:0,height);
            nint encoded = 0;
            try
            {
                if (write)
                {
                    encoded = Format(i==0,true,width,height);
                    int index;
                    Check(((delegate* unmanaged<nint,nint,int*,int>)Slot(writer,3))(writer,encoded,&index));
                    if (index!=i) throw new InvalidDataException();
                    Check(((delegate* unmanaged<nint,int,nint,nint,int>)Slot(writer,4))(writer,i,raw,0));
                }
                else
                {
                    Check(((delegate* unmanaged<nint,int,nint,nint,int>)Slot(reader,7))(reader,i==0?-4:-3,0,raw));
                    if (i==0)
                    {
                        Check(((delegate* unmanaged<nint,int,nint*,int>)Slot(reader,6))(reader,-4,&encoded));
                        long rate=ReadPair(encoded,Rate);
                        if (ReadPair(encoded,Size)!=(((long)width<<32)| (uint)height) || rate>>32 != 10L*(uint)rate)
                            throw new InvalidDataException("Unexpected frame size or rate.");
                    }
                }
            }
            finally { Free(raw); Free(encoded); }
        }
        if(write) Check(((delegate* unmanaged<nint,int>)Slot(writer,5))(writer));
        else
        {
            nint first;
            Check(((delegate* unmanaged<nint,int,nint*,int>)Slot(reader,6))(reader,0,&first));
            try
            {
                Guid major;
                Check(((delegate* unmanaged<nint,Guid*,int>)Slot(first,33))(first,&major));
                videoIndex=major==Sub("73646976")?0:1;
            }
            finally { Free(first); }
        }
    }

    static int Copy(nint buffer, Span<byte> data, bool write, int padding=0)
    {
        byte* bytes;
        int max, len;
        Check(((delegate* unmanaged<nint,byte**,int*,int*,int>)Slot(buffer,3))(buffer,&bytes,&max,&len));
        try
        {
            if(write) data.CopyTo(new Span<byte>(bytes,max));
            else
            {
                if(padding!=0 && len!=data.Length+padding) throw new InvalidDataException("Invalid padded frame");
                len-=padding;
                new ReadOnlySpan<byte>(bytes,len).CopyTo(data);
            }
        }
        finally { Check(((delegate* unmanaged<nint,int>)Slot(buffer,4))(buffer)); }
        return len;
    }
    internal void Write(int stream, Span<byte> data, long pts, long duration)
    {
        Check(MFCreateMemoryBuffer(data.Length,out var b));
        nint sample=0;
        try
        {
            Copy(b,data,true);
            Check(((delegate* unmanaged<nint,int,int>)Slot(b,6))(b,data.Length));
            Check(MFCreateSample(out sample));
            Check(((delegate* unmanaged<nint,nint,int>)Slot(sample,42))(sample,b));
            Check(((delegate* unmanaged<nint,long,int>)Slot(sample,36))(sample,pts));
            Check(((delegate* unmanaged<nint,long,int>)Slot(sample,38))(sample,duration));
            Check(((delegate* unmanaged<nint,int,nint,int>)Slot(writer,6))(writer,stream,sample));
        }
        finally { Free(sample); Free(b); }
    }
    int ended, videoIndex, widthPixels, heightPixels, paddedBytes;
    internal (int Stream, int Bytes, long Pts, long Duration) Read(byte[] video, byte[] audio)
    {
        while(ended!=3)
        {
            int index, flags;
            long pts, duration;
            nint sample=0, buffer=0;
            try
            {
                Check(((delegate* unmanaged<nint,int,int,int*,int*,long*,nint*,int>)Slot(reader,9))
                    (reader,-2,0,&index,&flags,&pts,&sample));
                if(index is <0 or >1 || (flags & 0x111)!=0) throw new InvalidDataException($"Reader flags {flags:X}");
                if((flags&32)!=0)
                {
                    nint changed;
                    Check(((delegate* unmanaged<nint,int,nint*,int>)Slot(reader,6))(reader,index,&changed));
                    try
                    {
                        long size=ReadPair(changed,Size);
                        if(index!=videoIndex || size>>32!=widthPixels || (uint)size!=((heightPixels+15)&~15))
                            throw new InvalidDataException("Unexpected media type change");
                        paddedBytes=((int)(uint)size-heightPixels)*widthPixels*4;
                    }
                    finally {Free(changed);}
                }
                if((flags&2)!=0)
                {
                    ended |= 1<<index;
                    if(ended!=3) Check(((delegate* unmanaged<nint,int,int,int>)Slot(reader,4))(reader,index,0));
                    continue;
                }
                if(sample==0) continue;
                Check(((delegate* unmanaged<nint,long*,int>)Slot(sample,37))(sample,&duration));
                Check(((delegate* unmanaged<nint,nint*,int>)Slot(sample,41))(sample,&buffer));
                index=index==videoIndex?0:1;
                int len=Copy(buffer,index==0?video:audio,false,index==0?paddedBytes:0);
                if(index==0 && len!=video.Length) throw new InvalidDataException("Unexpected RGB stride");
                return (index,len,pts,duration);
            }
            finally { Free(buffer); Free(sample); }
        }
        return (-1,0,0,0);
    }
    internal void Finish() => Check(((delegate* unmanaged<nint,int>)Slot(writer,11))(writer));
    public void Dispose()
    {
        Free(writer); writer=0;
        Free(reader); reader=0;
    }
}
