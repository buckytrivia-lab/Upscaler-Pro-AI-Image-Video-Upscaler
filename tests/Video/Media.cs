global using Upscaler_Pro___AI_Image___Video_Upscaler.Video;
using System.Runtime.InteropServices;
namespace Upscaler_Pro___AI_Image___Video_Upscaler.Video;
internal sealed unsafe partial class Media
{
    [DllImport(Platform)] static extern int MFTEnumEx(Guid category, int flags, nint input, Guid* output, out nint list, out int count);
    internal static void DecoderInventory()
    {
        using var lifetime=new MediaLifetime();
        Guid* types=stackalloc Guid[] { Sub("73646976"), Guid.Empty };
        foreach(string code in new[]{"H264","HEVC","WMV2","WVC1","MP4V","VP80","VP90"})
        {
            types[1]=Sub(BitConverter.ToUInt32(System.Text.Encoding.ASCII.GetBytes(code)).ToString("X8"));
            Check(MFTEnumEx(new("d6c02d4b-6833-45b4-971a-05a4b04bab91"),0x3F,(nint)types,null,out var list,out int count));
            for(int i=0;i<count;i++) Free(((nint*)list)[i]);
            Marshal.FreeCoTaskMem(list);
            Console.WriteLine($"{code} decoder registrations: {count}");
        }
    }

    internal static int HardwareEncoders()
    {
        Guid* types = stackalloc Guid[] { Sub("73646976"), Sub("34363248") };
        Check(MFTEnumEx(new("f79eac7d-e545-4387-bdee-d647d7bde42a"), 4, 0, types, out var list, out int count));
        for (int i=0; i<count; i++) Free(((nint*)list)[i]);
        Marshal.FreeCoTaskMem(list);
        return count;
    }
    // Opt-in decoder experiment, never used for production exports.
    [DllImport("d3d11.dll")]
    static extern int D3D11CreateDevice(nint adapter,int type,nint software,int flags,nint levels,int count,
        int sdk,out nint device,nint level,nint context);
    [DllImport(Platform)]
    static extern int MFCreateDXGIDeviceManager(out int token,out nint manager);
    static partial void EnableDxva(nint attributes)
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

}
