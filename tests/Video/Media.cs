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
    static nint Format(bool video, bool compressed, int w, int h, long rate)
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
                Pair(p,Rate,(int)(rate>>32),(int)rate);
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
    internal long FrameRate {get;private set;}
    internal const long FixtureRate=(10L<<32)|1;
    internal void Open(string path, int width, int height, bool write, bool videoOnly=false, long fps=FixtureRate,bool dxva=false)
    {
        widthPixels=width; heightPixels=height;
        Check(MFCreateAttributes(out var attr,2));
        try
        {
            if(write) Set(attr,"a634a91c-822b-41b9-a494-4de4643612b0",1);
            if (write) Check(MFCreateSinkWriterFromURL(path,0,attr,out writer));
            else
            {
                if(dxva) EnableDxva(attr);
                else Set(attr,"fb394f3d-ccf1-42ee-bbb3-f9b845d5681d",1);
                Check(MFCreateSourceReaderFromURL(path,attr,out reader));
            }
        }
        finally { Free(attr); }
        if(!write) CheckSource();
        // Two-stream test cases only. Reader indices can differ from writer indices.
        if(videoOnly) Check(((delegate* unmanaged<nint,int,int,int>)Slot(reader,4))(reader,-2,0));
        if(videoOnly) Check(((delegate* unmanaged<nint,int,int,int>)Slot(reader,4))(reader,-4,1));
        for (int i=0;i<(videoOnly?1:2);i++)
        {
            var raw = Format(i==0,false,write?width:0,height,fps);
            nint encoded = 0;
            try
            {
                if (write)
                {
                    encoded = Format(i==0,true,width,height,fps);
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
                        long rate=FrameRate=ReadPair(encoded,Rate);
                        Layout(encoded);
                        if (!videoOnly && fps!=0 && (rate>>32)*(uint)fps != (fps>>32)*(uint)rate)
                            throw new InvalidDataException("Unexpected frame size or rate.");
                    }
                }
            }
            finally { Free(raw); Free(encoded); }
        }
        if(write) Check(((delegate* unmanaged<nint,int>)Slot(writer,5))(writer));
        else
        {
            if(videoOnly) { single=true; return; }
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

    // Opt-in decoder experiment, never used for production exports.
    [DllImport("d3d11.dll")]
    static extern int D3D11CreateDevice(nint adapter,int type,nint software,int flags,nint levels,int count,
        int sdk,out nint device,nint level,nint context);
    [DllImport(Platform)]
    static extern int MFCreateDXGIDeviceManager(out int token,out nint manager);
    static void EnableDxva(nint attributes)
    {
        nint manager=0,device=0,guard=0;
        try
        {
            Check(D3D11CreateDevice(0,1,0,0x820,0,0,7,out device,0,0));
            Guid iid=new("9b7e4e00-342c-4106-a19f-4f2704f689f0");
            Check(Marshal.QueryInterface(device,in iid,out guard));
            _=((delegate* unmanaged<nint,int,int>)Slot(guard,5))(guard,1);
            Check(MFCreateDXGIDeviceManager(out int token,out manager));
            Check(((delegate* unmanaged<nint,nint,int,int>)Slot(manager,7))(manager,device,token));
            Guid key=new("ec822da2-e1e9-4b29-a0d8-563c719f5269");
            Check(((delegate* unmanaged<nint,Guid*,nint,int>)Slot(attributes,27))(attributes,&key,manager));
            Set(attributes,"0f81da2c-b537-4672-a8b2-a681b17307a3",1);
        }
        finally {Free(guard);Free(manager);Free(device);}
    }

    private void CheckSource()
    {
        nint type;
        Check(((delegate* unmanaged<nint,int,int,nint*,int>)Slot(reader,5))(reader,-4,0,&type));
        try
        {
            Guid key=new("f7e34c9a-42e8-4714-b74b-cb29d72c35e5"), codec;
            Check(((delegate* unmanaged<nint,Guid*,Guid*,int>)Slot(type,10))(type,&key,&codec));
            int rotation=Number(type,new("c380465d-2271-428c-9b83-ecea3b4a85c1"),0);
            int transfer=Number(type,new("5fb0fce9-be5c-4935-a811-ec838f8eed93"),0);
            CheckFormat(codec==Sub("34363248"),rotation,transfer);
        }
        finally { Free(type); }
    }

    internal static void CheckFormat(bool h264,int rotation,int transfer)
    {
        if(!h264) throw new NotSupportedException("Only H.264 fixtures are validated.");
        if(rotation!=0) throw new NotSupportedException("Rotated video requires orientation processing.");
        if(transfer is 15 or 16) throw new NotSupportedException("PQ and HLG video require an HDR pipeline.");
    }

    long? firstPts;
    long frameIndex;
    internal static void CheckTime(long pts,long duration,long frame,long rate)
    {
        long numerator=rate>>32;
        long denominator=(uint)rate;
        if(numerator<=0 || denominator<=0) throw new NotSupportedException("Invalid frame rate.");
        double ticks=10000000d*denominator/numerator;
        if(Math.Abs(pts-frame*ticks)>10000 || Math.Abs(duration-ticks)>10000)
            throw new NotSupportedException("Variable or discontinuous frame timing is not validated.");
    }

    bool single;
    int stride, codedHeight, left, top;
    static int Number(nint p, Guid key, int fallback)
    {
        int n;
        return ((delegate* unmanaged<nint,Guid*,int*,int>)Slot(p,7))(p,&key,&n)<0 ? fallback : n;
    }
    void Layout(nint type)
    {
        long size=ReadPair(type,Size);
        int width=checked((int)(size>>32));
        codedHeight=checked((int)(size & uint.MaxValue));
        stride=Number(type,new("644b4e48-1e02-4516-b0eb-c01ca9d49ac6"),checked(width*4));
        if(Number(type,new("c380465d-2271-428c-9b83-ecea3b4a85c1"),0)!=0 ||
           Number(type,new("5fb0fce9-be5c-4935-a811-ec838f8eed93"),0) is 15 or 16)
            throw new NotSupportedException("Rotation or HDR transfer");
        left=top=0;
        int* area=stackalloc int[4];
        foreach(Guid key in new Guid[]{new("d7388766-18fe-48c6-a177-ee894867c8c4"),new("66758743-7e5f-400d-980a-aa8596c85696")})
        {
            Guid id=key;
            int bytes;
            if(((delegate* unmanaged<nint,Guid*,int*,int,int*,int>)Slot(type,15))(type,&id,area,16,&bytes)<0) continue;
            if(bytes!=16 || (area[0]&65535)!=0 || (area[1]&65535)!=0 || area[2]!=widthPixels || area[3]!=heightPixels)
                throw new NotSupportedException("Unexpected aperture");
            left=area[0]>>16;
            top=area[1]>>16;
            break;
        }
        if(left<0 || top<0 || width-left<widthPixels || codedHeight-top<heightPixels || Math.Abs(stride)<checked(width*4))
            throw new InvalidDataException("Invalid visible rectangle");
    }

    internal static void Rows(ReadOnlySpan<byte> input,Span<byte> output,int pitch,int height,int x,int y,int rowBytes)
    {
        int step=Math.Abs(pitch);
        if(rowBytes<=0 || output.Length%rowBytes!=0 || x<0 || y<0 || step-x<rowBytes ||
            height-y<output.Length/rowBytes || checked(height*step)>input.Length)
            throw new InvalidDataException("Invalid sample layout");
        int offset=checked((pitch<0?height-1-y:y)*step+x);
        for(int dst=0;dst<output.Length;dst+=rowBytes,offset+=pitch)
            input.Slice(offset,rowBytes).CopyTo(output[dst..]);
    }

    internal void Describe()
    {
        bool encode=writer!=0;
        Guid iid=encode?new("588d72ab-5bc1-496a-8714-b70617141b25"):new("7b981cf0-560e-4116-9875-b099895f23d7");
        if(Marshal.QueryInterface(encode?writer:reader,in iid,out var ex)<0) return;
        try
        {
            for(int i=0;i<8;i++)
            {
                Guid category, clsid=default;
                nint transform=0,attrs=0;
                try
                {
                    int hr=((delegate* unmanaged<nint,int,int,Guid*,nint*,int>)Slot(ex,encode?14:16))
                        (ex,encode?0:videoIndex,i,&category,&transform);
                    if(hr<0 || transform==0) break;
                    bool hardware=false;
                    if(((delegate* unmanaged<nint,nint*,int>)Slot(transform,8))(transform,&attrs)>=0 && attrs!=0)
                    {
                        Guid id=new("6821c42b-65a4-4e82-99bc-9a88205ecd0c");
                        _=((delegate* unmanaged<nint,Guid*,Guid*,int>)Slot(attrs,10))(attrs,&id,&clsid);
                        Guid url=new("2fb866ac-b078-4942-ab6c-003d05cda674");
                        int length;
                        hardware=((delegate* unmanaged<nint,Guid*,int*,int>)Slot(attrs,11))(attrs,&url,&length)>=0 && length>0;
                        if(hardware && length<4096)
                        {
                            var chars=new char[length+1];
                            fixed(char* p=chars)
                                if(((delegate* unmanaged<nint,Guid*,char*,int,int*,int>)Slot(attrs,12))(attrs,&url,p,chars.Length,&length)>=0)
                                    Console.WriteLine("Hardware MFT "+new string(chars,0,length));
                        }
                    }
                    using var proc=System.Diagnostics.Process.GetCurrentProcess();
                    long address=Slot(transform,8);
                    string? module=proc.Modules.Cast<System.Diagnostics.ProcessModule>()
                        .FirstOrDefault(m=>address>=m.BaseAddress && address-m.BaseAddress<m.ModuleMemorySize)?.ModuleName;
                    Console.WriteLine($"MFT module={module} writer={encode} category={category} class={clsid} hardwareURL={hardware}");
                }
                finally {Free(attrs);Free(transform);}
            }
        }
        finally {Free(ex);}
    }

    int Copy(nint buffer, Span<byte> data, bool write, bool video=false)
    {
        byte* bytes;
        int max, len;
        Check(((delegate* unmanaged<nint,byte**,int*,int*,int>)Slot(buffer,3))(buffer,&bytes,&max,&len));
        try
        {
            if(write) data.CopyTo(new Span<byte>(bytes,max));
            else
            {
                if(video)
                {
                    Rows(new ReadOnlySpan<byte>(bytes,len),data,stride,codedHeight,left*4,top,widthPixels*4);
                    len=data.Length;
                }
                else new ReadOnlySpan<byte>(bytes,len).CopyTo(data);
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
    int ended, videoIndex, widthPixels, heightPixels;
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
                if(single) videoIndex=index;
                if(index is <0 or >1 || (flags & 0x111)!=0) throw new InvalidDataException($"Reader flags {flags:X}");
                if((flags&32)!=0)
                {
                    nint changed;
                    Check(((delegate* unmanaged<nint,int,nint*,int>)Slot(reader,6))(reader,index,&changed));
                    try
                    {
                        if(index!=videoIndex) throw new InvalidDataException("Audio format changed");
                        Layout(changed);
                    }
                    finally {Free(changed);}
                }
                if((flags&2)!=0)
                {
                    if(single) return (-1,0,0,0);
                    ended |= 1<<index;
                    if(ended!=3) Check(((delegate* unmanaged<nint,int,int,int>)Slot(reader,4))(reader,index,0));
                    continue;
                }
                if(sample==0) continue;
                Check(((delegate* unmanaged<nint,long*,int>)Slot(sample,37))(sample,&duration));
                Check(((delegate* unmanaged<nint,nint*,int>)Slot(sample,41))(sample,&buffer));
                index=index==videoIndex?0:1;
                if(index==0)
                {
                    firstPts??=pts;
                    CheckTime(checked(pts-firstPts.Value),duration,frameIndex++,FrameRate);
                }
                int len=Copy(buffer,index==0?video:audio,false,index==0);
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
