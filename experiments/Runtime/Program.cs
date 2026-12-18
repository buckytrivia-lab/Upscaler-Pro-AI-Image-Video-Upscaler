using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Runtime.InteropServices;
using System.IO.Compression;
using System.Security.Cryptography;

// Minimal ONNX protobuf for one 3x3 convolution. Avoid a converter dependency.
static byte[] Join(params byte[][] parts) => parts.SelectMany(p => p).ToArray();
static byte[] Var(int n) => n < 128 ? [(byte)n] : [(byte)(128 | (n & 127)), .. Var(n >> 7)];
static byte[] Int(int key, int n) => Join(Var(key*8), Var(n));
static byte[] Field(int key, params byte[][] data)
{
    var body = Join(data);
    return Join(Var(key*8+2), Var(body.Length), body);
}
static byte[] Str(int key, string s) => Field(key, Encoding.UTF8.GetBytes(s));
static byte[] Info(string name, int n) => Join(Str(1,name), Field(2,Field(1,Int(1,1),
    Field(2, new[]{1,1,n,n}.Select(d=>Field(1,Int(1,d))).ToArray()))));
if(args.Length>0)
{
    try
    {
        if(args[0]=="sheets") Quality.Sheets(args[1]);
        else if(args[0]=="restore")
        {
            if(!HardwareAdapters().Contains(0)) throw new InvalidOperationException("No DirectML adapter 0");
            Quality.Restore(args,args[1] is "Anime" or "General" ? ConvertGeneral(args[2],128) : null);
        }
        else if(args[0]=="quality") Quality.Compare(args, ConvertGeneral(args[1],128));
        else if(args[0].EndsWith(".onnx")) Measure(null,args[0],128);
        else Evaluate(args[0]);
    }
    catch(Exception ex)
    {
        Console.Error.WriteLine(ex);
        Environment.ExitCode=1;
    }
    return;
}
Directory.SetCurrentDirectory(AppContext.BaseDirectory);
var weights = Join(Int(1,1), Int(1,1), Int(1,3), Int(1,3), Int(2,1), Str(8,"w"),
    Field(9, Enumerable.Range(1,9).Select(i=>BitConverter.GetBytes((float)i)).ToArray()));
var graph = Join(Field(1,Str(1,"x"),Str(1,"w"),Str(2,"y"),Str(4,"Conv")),
    Str(2,"probe"), Field(5,weights), Field(11,Info("x",512)), Field(12,Info("y",510)));
var model = Join(Int(1,8),Field(7,graph),Field(8,Int(2,13)));

Console.WriteLine(string.Join(",", OrtEnv.Instance().GetAvailableProviders()));
var data = Enumerable.Range(0,512*512).Select(i=>(float)(i%17)).ToArray();
var inputs = new[]{NamedOnnxValue.CreateFromTensor("x", new DenseTensor<float>(data,[1,1,512,512]))};
foreach (var device in HardwareAdapters().Prepend(-1))
{
    try
    {
        using var options = new SessionOptions { EnableMemoryPattern=false,
            ExecutionMode=ExecutionMode.ORT_SEQUENTIAL, EnableProfiling=true,
            ProfileOutputPathPrefix=Path.Combine(AppContext.BaseDirectory,"profile") };
        if(device>=0)
        {
            options.AppendExecutionProvider_DML(device);
            options.AddSessionConfigEntry("session.disable_cpu_ep_fallback","1");
        }
        var watch = Stopwatch.StartNew();
        using var session = new InferenceSession(model,options);
        var setup = watch.Elapsed.TotalMilliseconds;
        using var first = session.Run(inputs);
        var output = first.First().AsTensor<float>().ToArray();
        if(output.Length!=510*510) throw new Exception("shape");
        for(int i=0;i<output.Length;i++)
        {
            float expected=0;
            for(int j=0;j<9;j++) expected+=(j+1)*data[(i/510+j/3)*512+i%510+j%3];
            if(output[i]!=expected) throw new Exception($"Mismatch at {i}");
        }
        watch.Restart();
        for(int i=0;i<30;i++) using(session.Run(inputs)) {}
        watch.Stop();
        using var profile = JsonDocument.Parse(File.ReadAllText(session.EndProfiling()));
        var providers = profile.RootElement.EnumerateArray()
            .Where(e=>e.TryGetProperty("args",out var a)&&a.TryGetProperty("provider",out _))
            .Select(e=>e.GetProperty("args").GetProperty("provider").GetString()).Distinct();
        Console.WriteLine($"{device} setup {setup:F2} ms mean {watch.Elapsed.TotalMilliseconds/30:F3} ms {string.Join(",",providers)}");
    }
    catch(Exception e) {Console.WriteLine($"{device} {e.GetBaseException().Message}"); Environment.ExitCode=1;}
}

// DirectML device indices match IDXGIFactory::EnumAdapters.
[DllImport("dxgi.dll")]
static extern int CreateDXGIFactory(in Guid iid, out nint factory);
static unsafe List<int> HardwareAdapters()
{
    var devices = new List<int>();
    Marshal.ThrowExceptionForHR(CreateDXGIFactory(new Guid("7b7166ec-21c7-44ae-b21a-c9ae321ae369"), out var factory));
    try
    {
        var enumerate=(delegate* unmanaged[Stdcall]<nint,uint,nint*,int>)(*(nint**)factory)[7];
        byte* desc=stackalloc byte[320];
        for(uint i=0;;i++)
        {
            nint adapter;
            int hr=enumerate(factory,i,&adapter);
            if(hr==unchecked((int)0x887A0002)) return devices;
            Marshal.ThrowExceptionForHR(hr);
            try
            {
                var getDesc=(delegate* unmanaged[Stdcall]<nint,byte*,int>)(*(nint**)adapter)[8];
                Marshal.ThrowExceptionForHR(getDesc(adapter,desc));
                Console.WriteLine($"{i}: {new string((char*)desc)}");
                if (*(uint*)(desc+256)!=0x1414 || *(uint*)(desc+260)!=0x8c)
                    devices.Add((int)i);
            }
            finally { Marshal.Release(adapter); }
        }
    }
    finally { Marshal.Release(factory); }
}

// Only the exact official checkpoint is supported. Never execute pickle code.
static void Evaluate(string path) => Measure(ConvertGeneral(path,64),null,64);
static byte[] ConvertGeneral(string path,int n)
{
    using var file=File.OpenRead(path);
    var hash=Convert.ToHexString(SHA256.HashData(file));
    bool anime=hash=="B8A8376811077954D82CA3FCF476F1AC3DA3E8A68A4F4D71363008000A18B75D";
    if(!anime && hash!="8DC7EDB9AC80CCDC30C3A5DCA6616509367F05FBC184AD95B731F05BECE96292")
        throw new InvalidDataException("Unknown checkpoint");
    file.Position=0;
    using var zip=new ZipArchive(file);
    // This pinned AnimeVideo archive uses nonsequential storage names.
    // Read identifiers only. Never deserialize or execute pickle instructions.
    string[]? storage=null;
    if(anime)
    {
        using var metadata=new StreamReader(zip.GetEntry("archive/data.pkl")!.Open(),Encoding.Latin1);
        storage=System.Text.RegularExpressions.Regex.Matches(metadata.ReadToEnd(),@"\d{14}").Select(m=>m.Value).ToArray();
        if(storage.Length!=53 || storage.Distinct().Count()!=53) throw new InvalidDataException();
    }
    var nodes=new List<byte[]>();
    var tensors=new List<byte[]>();
    string Tensor(byte[] bytes, params int[] dims)
    {
        string id="t"+tensors.Count;
        tensors.Add(Field(5,Join(dims.Select(d=>Int(1,d)).ToArray()),Int(2,1),Str(8,id),Field(9,bytes)));
        return id;
    }
    string Parameter(params int[] dims)
    {
        using var stream=zip.GetEntry("archive/data/"+(storage?[tensors.Count]??tensors.Count.ToString()))!.Open();
        byte[] raw=new byte[4*dims.Aggregate(1,(a,b)=>a*b)];
        stream.ReadExactly(raw);
        if(stream.ReadByte()!=-1) throw new InvalidDataException();
        return Tensor(raw,dims);
    }
    string Node(string op,string[] names,params byte[][] attrs)
    {
        var id="n"+nodes.Count;
        nodes.Add(Field(1,Join(names.Select(s=>Str(1,s)).ToArray()),Str(2,id),Str(4,op),Join(attrs)));
        return id;
    }
    static byte[] Attr(string key,int type,byte[] field)=>Field(5,Str(1,key),Int(20,type),field);
    var v="x";
    int last=anime?17:33;
    for(int i=0;i<=last;i++)
    {
        int channels=i==last?48:64;
        v=Node("Conv",[v,Parameter(channels,i==0?3:64,3,3),Parameter(channels)],
            Attr("pads",7,Join(Int(8,1),Int(8,1),Int(8,1),Int(8,1))));
        if(i<last) v=Node("PRelu",[v,Parameter(64,1,1)]);
    }
    v=Node("DepthToSpace",[v],Attr("blocksize",2,Int(3,4)),Attr("mode",3,Str(4,"CRD")));
    var scales=Tensor(new float[]{1,1,4,4}.SelectMany(f=>BitConverter.GetBytes(f)).ToArray(),4);
    var skip=Node("Resize",["x","",scales],Attr("coordinate_transformation_mode",3,Str(4,"asymmetric")),
        Attr("nearest_mode",3,Str(4,"floor")));
    v=Node("Add",[v,skip]);
    int m=4*n;
    static byte[] Shape(string name,int size)=>Join(Str(1,name),Field(2,Field(1,Int(1,1),
        Field(2,new[]{1,3,size,size}.Select(d=>Field(1,Int(1,d))).ToArray()))));
    var bytes=Join(Int(1,8),Field(7,Join(nodes.ToArray()),Str(2,"general"),Join(tensors.ToArray()),
        Field(11,Shape("x",n)),Field(12,Shape(v,m))),Field(8,Int(2,13)));
    Console.WriteLine($"ONNX {bytes.Length} {Convert.ToHexString(SHA256.HashData(bytes))}");
    return bytes;
}
static void Measure(byte[] bytes,string path,int n)
{
    int m=4*n,area=m*m;
    var truth=new float[3*area];
    var low=new float[3*n*n];
    for(int i=0;i<truth.Length;i++)
    {
        int x=i%256,y=i/m%256,c=i/area;
        float value=y<128 ? (x<y*1.6+18 ? .1f:.9f) :
            x<128 ? (float)(.5+.4*Math.Sin(x*.38+y*.12)) : (x%20<4?.9f:.1f);
        truth[i]=value*(1-.15f*c);
        low[c*n*n+i/m%m/4*n+i%m/4]+=truth[i]/16;
    }
    var input=new[]{NamedOnnxValue.CreateFromTensor(path==null?"x":"image",new DenseTensor<float>(low,[1,3,n,n]))};
    float Interpolate(int i)
    {
        float x=Math.Clamp((i%m-1.5f)/4,0,n-1),y=Math.Clamp((i/m%m-1.5f)/4,0,n-1);
        int j=i/area*n*n+(int)y*n+(int)x;
        float Row(int k)=>float.Lerp(low[k],low[k+((int)x<n-1?1:0)],x-(int)x);
        return float.Lerp(Row(j),Row(j+((int)y<n-1?n:0)),y-(int)y);
    }
    double Psnr(float[] pixels)=>-10*Math.Log10(pixels.Select((p,i)=>Math.Pow(Math.Clamp(p,0,1)-truth[i],2)).Average());
    Console.WriteLine($"nearest {Psnr(Enumerable.Range(0,truth.Length).Select(i=>low[i/area*n*n+i/m%m/4*n+i%m/4]).ToArray()):F2} dB");
    Console.WriteLine($"bilinear {Psnr(Enumerable.Range(0,truth.Length).Select(Interpolate).ToArray()):F2} dB");
    float[] reference=null;
    foreach(var device in HardwareAdapters().Prepend(-1))
    {
        using var opts=new SessionOptions{EnableMemoryPattern=false,ExecutionMode=ExecutionMode.ORT_SEQUENTIAL};
        if(device>=0)
        {
            opts.AppendExecutionProvider_DML(device);
            opts.AddSessionConfigEntry("session.disable_cpu_ep_fallback","1");
        }
        var sw=Stopwatch.StartNew();
        using var session=path==null?new InferenceSession(bytes,opts):new InferenceSession(path,opts);
        double setup=sw.Elapsed.TotalMilliseconds;
        using var first=session.Run(input);
        var pixels=first.First().AsTensor<float>().ToArray();
        if(pixels.Length!=truth.Length || !pixels.All(float.IsFinite)) throw new InvalidDataException();
        reference??=pixels;
        sw.Restart();
        for(int j=0;j<5;j++) using(session.Run(input)) {}
        sw.Stop();
        using var proc=Process.GetCurrentProcess();
        Console.WriteLine($"{device} setup {setup:F2} ms mean {sw.Elapsed.TotalMilliseconds/5:F3} ms peak WS {proc.PeakWorkingSet64/1048576.0:F1} MiB PSNR {Psnr(pixels):F2} max delta {pixels.Zip(reference,(a,b)=>Math.Abs(a-b)).Max()}");
        File.WriteAllBytes(Path.Combine(AppContext.BaseDirectory,$"sample{n}-{device}.pgm"),
            Join(Encoding.ASCII.GetBytes($"P5\n{m} {m}\n255\n"),pixels.Take(area).Select(p=>(byte)Math.Clamp(p*255,0,255)).ToArray()));
    }
}
