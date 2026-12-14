using System.Runtime.InteropServices;
using SchoolPrint;
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
if (args.Length != 0) { Console.WriteLine("probe=no-arguments-accepted"); return 3; }
if (!OperatingSystem.IsWindows() || RuntimeInformation.ProcessArchitecture != Architecture.X64) {
    Console.WriteLine("probe=requires-windows-x64"); return 3;
}
return ReadProbe.Run(new NativePort().List, Console.Out, 10000);
