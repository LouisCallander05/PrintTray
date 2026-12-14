using SchoolPrint;
using Windows.Storage;
internal static class CommandChecks
{
    const string Q = @"\\print\Library", Other = @"\\print\Office", Manual = @"\\other\Library";
    sealed class Port : IPrinterPort {
        public HashSet<string> Connected = new(StringComparer.OrdinalIgnoreCase) { Other, Manual };
        public List<string> Actions = []; public bool ListFails, AddFails, RemoveFails, RemoveThenThrows;
        public IReadOnlyCollection<string> List() => ListFails ? throw new IOException("inventory offline") : Connected.ToArray();
        public void Add(string q) { Actions.Add("+" + q); if (AddFails) throw new IOException("driver missing"); if (!Connected.Add(q)) throw new Exception("duplicate add"); }
        public void Remove(string q) { Actions.Add("-" + q); if (RemoveFails) throw new IOException("disconnect denied"); if (!Connected.Remove(q)) throw new Exception("not connected"); if (RemoveThenThrows) throw new IOException("verification interrupted"); }
    }
    static void Expect(bool ok,string error) { if (!ok) throw new Exception(error); }
    internal static void Run(string dir) {
        ApplicationData.Current.LocalFolder.Path = dir;
        var managed = ApplicationData.Current.LocalSettings.Containers["Managed.App.Settings"];
        const string key = "Printers-Lib"; var store = new DiskStore(Path.Combine(dir,"SchoolPrint")); var port = new Port();
        State state = new(); state.Policies["Printers-Old"] = new(3,[Other]); state.Owned[Other] = ["Printers-Old"]; store.Save(state);
        void Policy() => managed.Values = [new(key,Q),new("Printers-Shared",Q),new("Printers-Second",@"\\print\Missing")];
        string Run(bool reinstall=false,string path=Q) => PrinterCommands.Run(path,reinstall,port);
        void Denied(string text, bool reinstall=true,string path=Q) {
            try { Run(reinstall,path); } catch(Exception ex) when(ex.Message.Contains(text,StringComparison.OrdinalIgnoreCase)) {return;}
            throw new Exception("Expected failure containing: "+text);
        }
        Policy(); Run(path:Q.ToUpperInvariant()); Run();
        Expect(port.Actions.SequenceEqual(["+"+Q]) && store.Load().Owned[Q].Length==2,"single target install/adoption");
        Policy(); Run(true); Expect(port.Actions.SequenceEqual(["+"+Q,"-"+Q,"+"+Q]),"exact reinstall");
        port.Actions.Clear(); port.ListFails=true; Denied("inventory offline"); port.ListFails=false;
        Denied("assigned",path:Manual); Denied("unsafe",path:@"\\?\device");
        managed.Values=[new(key,Q), new("Printers-Bad","broken")]; Denied("invalid");
        managed.Values=[new(key,Q), new("Printers-Old","""{"schema":1,"revision":2,"queues":[]}""")]; Denied("stale");
        managed.Values=[new(key,Q),new("bad",Q)]; Denied("unexpected");
        Expect(port.Actions.Count==0,"unauthorized operation mutated a mapping");
        Policy(); port.RemoveFails=true; Denied("disconnect denied"); port.RemoveFails=false;
        Expect(port.Actions.SequenceEqual(["-"+Q]),"add after failed disconnect"); port.Actions.Clear();
        port.AddFails=true; Denied("disconnected"); port.AddFails=false;
        Expect(!port.Connected.Contains(Q) && store.Load().Policies.ContainsKey(key),"lost assignment history on partial reinstall");
        Run(true); Expect(port.Actions.SequenceEqual(["-"+Q,"+"+Q,"+"+Q]),"retry disconnected mapping");
        Expect(store.Load().Owned[Other].Single()=="Printers-Old" && port.Connected.SetEquals([Q,Other,Manual]),"unrelated mappings or ownership changed");
        port.RemoveThenThrows = true; Denied("disconnected"); port.RemoveThenThrows = false; Run();
        var history = PrinterHistory.Read(); Expect(history.Contains("driver missing") && history.Contains("disconnected",StringComparison.OrdinalIgnoreCase) && history.Contains(Q),"missing partial failure history");
        foreach (string failure in new[]{"reconnect", "missing target", "ambiguous disconnect"}) {
            Policy(); Run();
            if (failure == "missing target") port.Connected.Remove(Q);
            port.AddFails = failure != "ambiguous disconnect"; port.RemoveThenThrows = !port.AddFails;
            Denied(failure == "missing target" ? "driver missing" : "disconnected");
            port.AddFails = port.RemoveThenThrows = false;
            Expect(!port.Connected.Contains(Q),"failure fixture did not disconnect target");
            port.Connected.Add(Q); // Later manual mapping, never observed under an assignment.
            Engine.Sync(new Dictionary<string,string>{{"Printers-Old",Other}},port,new DiskStore(Path.Combine(dir,"SchoolPrint")));
            Expect(port.Connected.Contains(Q),failure+": withdrawal deleted later manual mapping");
            Expect(store.Load().Owned[Other].Single()=="Printers-Old", "lost unrelated claim");
        }
        // Two disposable account stores, independent ports, overlapping UNC and policy names.
        var alice=new Port(); var bob=new Port(); alice.Connected.Add(Q); bob.Connected.Add(Q);
        string aliceDir=Path.Combine(dir,"alice"), bobDir=Path.Combine(dir,"bob");
        DiskStore Account(string d)=>new(Path.Combine(d,"SchoolPrint"));
        string AccountInstall(string d, Port p, bool reinstall=false) {
            ApplicationData.Current.LocalFolder.Path=d; return PrinterCommands.Run(Q,reinstall,p);
        }
        managed.Values=[new(key,Q),new("Printers-School",Q)]; AccountInstall(aliceDir,alice);
        managed.Values=[new(key,Q)]; AccountInstall(bobDir,bob,true);
        Expect(alice.Actions.Count==0 && bob.Actions.SequenceEqual(["-"+Q,"+"+Q]),"command crossed accounts");
        Engine.Sync(new Dictionary<string,string>{{"Printers-School",Q}},alice,Account(aliceDir));
        Engine.Sync(new Dictionary<string,string>(),bob,Account(bobDir));
        Expect(alice.Connected.Contains(Q) && Account(aliceDir).Load().Owned[Q].Single()=="Printers-School" &&
            !bob.Connected.Contains(Q) && Account(bobDir).Load().Owned.Count==0,"cross-user last-claim withdrawal");
        Engine.Sync(new Dictionary<string,string>(),alice,Account(aliceDir));
        Expect(alice.Connected.SetEquals([Other,Manual]) && bob.Connected.SetEquals([Other,Manual]),"last withdrawal affected unrelated queues");
        Console.WriteLine("PASS cross-account manual adoption/reinstall, overlapping profiles, durable isolated withdrawal");
        Console.WriteLine("PASS individual install, adoption, targeted reinstall, full fresh policy, inventory failure, partial failure and retry");
    }
}
