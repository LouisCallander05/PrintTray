using System.Runtime.InteropServices;
using SchoolPrint;
internal static class PortChecks {
    [DllImport("winspool.drv")] static extern void FixtureMode(int mode);
    [DllImport("winspool.drv")] static extern int FixtureAdds();
    internal static void Run() {
        var port = new NativePort(); const string queue=@"\\print\Library";
        void MustFail(Action f) { try { f(); throw new Exception("Unexpected success"); } catch(IOException) {} }
        foreach(int mode in new[]{1,2,3,4}) {
            FixtureMode(mode); MustFail(()=>port.Add(queue));
            if(FixtureAdds()!=0) throw new Exception("Add called despite failed preflight");
        }
        FixtureMode(0); port.Add(queue);
        if(!port.List().Contains(queue) || FixtureAdds()!=1) throw new Exception("Connection missing");
        MustFail(()=>port.Add(queue)); if(FixtureAdds()!=1) throw new Exception("Re-added existing");
        port.Remove(queue); if(port.List().Count!=0) throw new Exception("Disconnect failed");
        var managed = Windows.Storage.ApplicationData.Current.LocalSettings.Containers["Managed.App.Settings"];
        managed.Values = [new("Printers-Native", queue)];
        FixtureMode(0); PrinterCommands.Run(queue, false); PrinterCommands.Run(queue, true);
        if (FixtureAdds()!=2 || !port.List().Contains(queue)) throw new Exception("individual command did not reach native adapter");
        Console.WriteLine("PASS public install/reinstall through native ABI double");
        Console.WriteLine("PASS native adapter with Linux ABI test double: missing/mismatched driver, RPC failure, unknown share, add/list/duplicate/remove");
    }
}
