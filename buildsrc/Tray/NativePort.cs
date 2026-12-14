using System.ComponentModel;
using System.Runtime.InteropServices;
namespace SchoolPrint;

internal sealed class NativePort : IPrinterPort
{
    private const string Lib = "winspool.drv";
    [DllImport(Lib, CharSet=CharSet.Unicode, ExactSpelling=true, SetLastError=true)]
    private static extern bool EnumPrintersW(uint flags, string? name, uint level, nint data, uint size, out uint needed, out uint count);
    [DllImport(Lib, CharSet=CharSet.Unicode, ExactSpelling=true, SetLastError=true)]
    private static extern bool EnumPrinterDriversW(string? server, string env, uint level, nint data, uint size, out uint needed, out uint count);
    [DllImport(Lib, CharSet=CharSet.Unicode, ExactSpelling=true, SetLastError=true)]
    private static extern bool AddPrinterConnectionW(string queue);
    [DllImport(Lib, CharSet=CharSet.Unicode, ExactSpelling=true, SetLastError=true)]
    private static extern bool DeletePrinterConnectionW(string queue);

    [StructLayout(LayoutKind.Sequential)] private struct Printer4 { public nint Name,Server; public uint Attributes; }
    [StructLayout(LayoutKind.Sequential)] private struct Printer2 {
        public nint Server,Name,Share,Port,Driver,Comment,Location,DevMode,Separator,Processor,DataType,Parameters,Security;
        public uint Attributes,Priority,DefaultPriority,Start,Until,Status,Jobs,Ppm;
    }
    [StructLayout(LayoutKind.Sequential)] private struct Driver6 {
        public uint Model;
        public nint Name,Environment,Path,Data,Config,Help,Dependencies,Monitor,Datatype,Previous;
        public System.Runtime.InteropServices.ComTypes.FILETIME Date;
        public ulong Version;
        public nint Manufacturer,Url,Hardware,Provider;
    }
    private delegate bool Query(nint p, uint size, out uint needed, out uint count);
    private sealed record Buffer(nint Start, uint Size) {
        public string Text(nint p) {
            long offset = (long)p - (long)Start;
            if (p == 0 || offset < 0 || offset >= Size || (offset & 1) != 0) throw new InvalidDataException("Invalid spooler text.");
            int cap = (int)Math.Min(32768, (Size-offset)/2);
            for (int i=0;i<cap;i++) if (Marshal.ReadInt16(p, i*2)==0) return Marshal.PtrToStringUni(p,i)!;
            throw new InvalidDataException("Unterminated spooler text.");
        }
    }
    private static List<R> Read<T,R>(string action, Query query, Func<T,Buffer,R> map) where T:struct {
        uint size=0;
        for (int attempt=0;attempt<4;attempt++) {
            nint p=size==0 ? 0 : Marshal.AllocHGlobal((int)size);
            try {
                if (query(p,size,out uint needed,out uint count)) {
                    int stride=Marshal.SizeOf<T>();
                    if (count>65536 || (ulong)count*(uint)stride>size) throw new InvalidDataException("Invalid spooler result size.");
                    var rows=new List<R>((int)count); var buf=new Buffer(p,size);
                    for (int i=0;i<count;i++) rows.Add(map(Marshal.PtrToStructure<T>(p+i*stride),buf));
                    return rows;
                }
                int error=Marshal.GetLastWin32Error();
                if(error!=122) throw Failure(action,error);
                if(needed<=size || needed>32*1024*1024) throw new InvalidDataException(action+": unsafe spooler buffer size.");
                size=needed;
            } finally { Marshal.FreeHGlobal(p); }
        }
        throw new IOException(action+": inventory changed repeatedly; retry later.");
    }
    private static IOException Failure(string action,int error) => new($"{action}: {new Win32Exception(error).Message} (Windows {error}).");
    public IReadOnlyCollection<string> List() => Read<Printer4,string>("List user connections",
        (nint p,uint s,out uint n,out uint c)=>EnumPrintersW(4,null,4,p,s,out n,out c), (r,b)=>b.Text(r.Name));
    private static bool Eq(string a,string b)=>StringComparer.OrdinalIgnoreCase.Equals(a,b);
    private sealed record Driver(string Name,string Env,uint Model,ulong Version,int DateLow,int DateHigh);
    private static List<Driver> Drivers(string? server,string env) => Read<Driver6,Driver>("Read driver inventory on "+(server??"this PC"),
        (nint p,uint s,out uint n,out uint c)=>EnumPrinterDriversW(server,env,6,p,s,out n,out c),
        (r,b)=>new(b.Text(r.Name), b.Text(r.Environment),r.Model,r.Version,r.Date.dwLowDateTime,r.Date.dwHighDateTime));
    public void Add(string unc) {
        Guard.Unc(unc); int cut=unc.LastIndexOf('\\'); string server=unc[..cut], share=unc[(cut+1)..];
        // Enumeration only: do not use GetPrinterDriver, which may install a missing driver.
        var shares=Read<Printer2,(string Share,string Driver)>("Read shared queues on "+server,
            (nint p,uint s,out uint n,out uint c)=>EnumPrintersW(2|8|32,server,2,p,s,out n,out c),
            (r,b)=>r.Share==0 ? ("","") : (b.Text(r.Share),b.Text(r.Driver)));
        var target=shares.Where(s=>Eq(s.Share,share)).ToArray();
        if(target.Length!=1 || string.IsNullOrWhiteSpace(target[0].Driver)) throw new IOException($"{unc}: cannot identify the shared queue driver; connection skipped.");
        string env=RuntimeInformation.OSArchitecture switch { Architecture.X64=>"Windows x64", Architecture.Arm64=>"Windows ARM64", Architecture.X86=>"Windows NT x86", _=>throw new PlatformNotSupportedException() };
        var remote=Drivers(server,env).Where(d=>Eq(d.Name,target[0].Driver) && Eq(d.Env,env)).ToArray();
        if(remote.Length!=1 || remote[0].Version==0 || !Drivers(null,env).Any(d=>Eq(d.Name,remote[0].Name)&&Eq(d.Env,env)&&d.Model==remote[0].Model&&d.Version==remote[0].Version&&d.DateLow==remote[0].DateLow&&d.DateHigh==remote[0].DateHigh))
            throw new IOException($"{unc}: matching {env} driver '{target[0].Driver}' not verified locally. Ask IT to preinstall it; connection skipped.");
        if(List().Contains(unc,StringComparer.OrdinalIgnoreCase)) throw new IOException($"{unc}: already connected; not claiming ownership.");
        if(!AddPrinterConnectionW(unc)) throw Failure("Connect "+unc,Marshal.GetLastWin32Error());
        if(!List().Contains(unc,StringComparer.OrdinalIgnoreCase)) throw new IOException($"{unc}: connection not confirmed; not claiming ownership.");
    }
    public void Remove(string unc) {
        Guard.Unc(unc);
        if(!DeletePrinterConnectionW(unc)) throw Failure("Disconnect "+unc,Marshal.GetLastWin32Error());
        if(List().Contains(unc,StringComparer.OrdinalIgnoreCase)) throw new IOException($"{unc}: disconnect not confirmed.");
    }
}
