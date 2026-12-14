using SchoolPrint;
using System.Runtime.InteropServices;
static void Check(bool ok) { if (!ok) throw new Exception("Probe contract failed"); }
var port = new Spy();
foreach (var mode in new[] { "ok", "failed", "timeout" }) {
    var output = new StringWriter(); port.Mode = mode;
    int code = ReadProbe.Run(port.List, output, mode == "timeout" ? 50 : 5000);
    Check((code, output.ToString().Trim()) == (mode switch {
        "ok" => (0, "spooler=ok connections=1"), "failed" => (1, "spooler=failed"), _ => (2, "spooler=timeout") }));
}
Check(port.Reads == 3 && port.Writes == 0);
if (args.Length >= 1 && OperatingSystem.IsLinux()) {
    var lib = NativeLibrary.Load(Path.GetFullPath(args[0]));
    NativeLibrary.SetDllImportResolver(typeof(NativePort).Assembly, (n, _, _) => n == "winspool.drv" ? lib : 0);
    var output = new StringWriter(); Check(ReadProbe.Run(new NativePort().List, output, 5000) == 0);
    Check(output.ToString().Trim() == "spooler=ok connections=0");
    Console.WriteLine("PASS production List with ABI fixture (not Windows)");
}
if (args.Length >= 2) {
    var binary = System.Reflection.Assembly.LoadFrom(args[1]);
    var imports = NativeReachability.Imports(binary.EntryPoint!);
    Check(imports.SetEquals(["winspool.drv!EnumPrintersW"]));
    // Negative control: production Remove really does reach DeletePrinterConnectionW.
    var remove = binary.GetType("SchoolPrint.NativePort")!.GetMethod("Remove")!;
    Check(NativeReachability.Imports(remove).Contains("winspool.drv!DeletePrinterConnectionW"));
    Console.WriteLine("PASS compiled probe call graph: only winspool.drv!EnumPrintersW reachable");
}
Console.WriteLine("PASS count-only success, redacted error, deadline, zero mutator calls");
sealed class Spy : IPrinterPort {
    public string Mode = ""; public int Reads, Writes;
    public IReadOnlyCollection<string> List() {
        Interlocked.Increment(ref Reads);
        if (Mode == "timeout") Thread.Sleep(Timeout.Infinite);
        if (Mode == "failed") throw new IOException("Private user/printer information");
        return [@"\\private-server\private-user-queue"];
    }
    public void Add(string unc) => Interlocked.Increment(ref Writes);
    public void Remove(string unc) => Interlocked.Increment(ref Writes);
}
