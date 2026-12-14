using SchoolPrint;
internal static class StatusChecks
{
    const string queue = @"\\school\Library Colour";
    sealed class Port : IPrinterPort {
        public HashSet<string> Queues = [@"\\school\Personal"];
        public bool FailList, FailAdd;
        public IReadOnlyCollection<string> List() => FailList ? throw new IOException("No spooler") : Queues.ToArray();
        public void Add(string q) { if (FailAdd) throw new IOException("Denied"); Queues.Add(q); }
        public void Remove(string q) => Queues.Remove(q);
    }
    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    internal static void Run(string dir) {
        string[] assigned = [queue,@"\\office\Admin"];
        foreach (var (term, expected) in new[] { ("COLOUR",1), (@"\\OFFICE",1), ("absent",0), ("  ",2) })
            Check(StatusRows.Build(assigned,null,term).Count() == expected,"Search: " + term);
        var store = new DiskStore(dir); var port = new Port();
        var policy = new Dictionary<string,string> { ["Printers-Staff"] = queue };
        SyncReport Read() => SyncReport.Capture(f => f(policy), () => store, port);
        port.FailAdd = true; var failed = Read();
        Check(failed.Assigned!.Single() == queue && !failed.Observed!.Contains(queue) && failed.Attention, "Failed add is assigned but not observed");
        port.FailAdd = false; var ok = Read();
        Check(ok.Observed!.Contains(queue) && ok.Assigned!.Count == 1 && !ok.Attention, "Manual connection is not an assignment");
        policy["Printers-Staff"] = "malformed"; var rejected = Read();
        Check(rejected.Assigned == null && rejected.Observed!.Contains(queue) && rejected.Attention, "Rejected policy is not empty or current");
        policy.Clear(); port.FailList = true; var noList = Read();
        Check(noList.Assigned!.Count == 0 && noList.Observed == null && noList.Attention, "Unavailable observation is not zero connections");
        port.FailList = false; var empty = Read();
        Check(empty.Assigned!.Count == 0 && empty.Observed!.Count == 1 && !empty.Attention, "Withdrawal preserves unrelated connection");
        Console.WriteLine("PASS report: assignment, observation, failed add, rejection, unavailable spooler and withdrawal");
    }
}
