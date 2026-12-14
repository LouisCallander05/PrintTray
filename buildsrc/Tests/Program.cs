using System.Text.Json;
using SchoolPrint;

static class Program
{
    const string A = @"\\print01\Room 1", B = @"\\print02\Room 2";
    static string P(long rev, params string[] queues) => JsonSerializer.Serialize(new {schema=1, revision=rev, queues});
    static Dictionary<string,string> D(string a) => new() { ["Printers-A"] = a };
    static void Expect(bool condition, string reason) { if (!condition) throw new Exception(reason); }
    static void AddOnce()
    {
        var port = new Port(); var store = new Store();
        Engine.Sync(D(P(1,A)),port,store); Engine.Sync(D(P(1,A)),port,store);
        Expect(port.Adds.SequenceEqual(new[]{A}), "expected exactly one add");
    }
    static void RetireOnlyOwnedAfterLastClaim()
    {
        var p = new Port(); var s = new Store(); p.Installed.Add(B);
        Engine.Sync(new Dictionary<string,string>{{"Printers-A",P(1,A)},{"Printers-B",P(3,A.ToUpperInvariant())}},p,s);
        Engine.Sync(new Dictionary<string,string>{{"printers-b",P(3,A)}},p,s);
        Expect(p.Removes.Count==0,"remaining B policy still claims A");
        Engine.Sync(new Dictionary<string,string>(),p,s);
        Expect(p.Removes.Count==1 && p.Installed.SetEquals([B]),"retire last claim, keep manual queue");
    }
    static void UntrustedPolicyNeverRetires()
    {
        var legacyPort=new Port();legacyPort.Installed.Add(A);var legacyStore=new Store();
        legacyStore.Save(new State{Policies=new(){["Printers-Remove-Staff"]=new(1,[A])},Owned=new(){[A]=["Printers-Remove-Staff"]}});
        Engine.Sync(new Dictionary<string,string>(),legacyPort,legacyStore);
        Expect(legacyPort.Installed.Contains(A) && !legacyStore.Load().Owned.ContainsKey(A),"deprecated Remove key cannot authorise disconnect on upgrade");
        var inputs = new List<Dictionary<string,string>> {
            D(P(1)), D(P(2)), D("{"), D("{}"), D("null"), D(P(3,A,A.ToUpperInvariant())),
            D("{\"schema\":2,\"revision\":3,\"queues\":[]}"), D("{\"schema\":1,\"revision\":3,\"queues\":[],\"Queues\":[]}"),
            D("{\"schema\":1,\"revision\":3,\"queues\":[],\"queues\":[]}"),
            new() { ["Printers-A"] = P(3), ["printers-a"] = P(4) },
            D("{\"schema\":1,\"revision\":3,\"queues\":null}"),D(null!)
        };
        foreach (var path in new[]{@"\\.\pipe",@"\\?\share",@"\\server\..",@"\\server\bad/share",@"\\server\a\b",@"\\server\a:",@"\\server\name.",@"\\server\name ",@"\\server\com1",@"\\server@80\webdav","C:\\local",""}) inputs.Add(D(P(3,path)));
        foreach (var input in inputs) {
            var p = new Port(); var s = new Store(); Engine.Sync(D(P(2,A)),p,s);
            var log = Engine.Sync(input,p,s); Expect(log.Count>0 && p.Removes.Count==0 && p.Adds.Count==1,"unsafe or silent rejection: "+string.Join(";",input.Values));
            Engine.Sync(D(P(3,B)),p,s); Expect(p.Installed.SetEquals([B]),"invalid revision poisoned next valid update");
        }
    }
    static void RetryAddThenAdoptObservedAssignment()
    {
        var p = new Port{AddFails=true}; var s = new Store();
        Expect(Engine.Sync(D(P(1,A,B)),p,s).Count>0,"report add failure");
        p.AddFails=false; p.Installed.Add(A); Engine.Sync(D(P(1,A,B)),p,s);
        Expect(p.Installed.SetEquals([A,B]),"retry missing connection");
        Engine.Sync(D(P(2)),p,s); Expect(p.Installed.Count==0,"later observation adopts the assigned queue");
    }
    static void RetryRemoveOnlyOnFreshConfirmation()
    {
        var p = new Port(); var s = new Store(); Engine.Sync(D(P(1,A)),p,s);
        p.RemoveFails=true; Engine.Sync(D(P(2)),p,s); p.RemoveFails=false;
        Engine.Sync(null!,p,s); Engine.Sync(D("{}"),p,s); Engine.Sync(D(P(1)),p,s);
        Expect(p.Removes.Count==1 && p.Installed.Contains(A),"no unsafe retry");
        Engine.Sync(new Dictionary<string,string>(),p,s); Expect(p.Removes.Count==2 && !p.Installed.Contains(A),"retry confirmed retirement");
    }
    static void OfflineAndUnreadableState()
    {
        var p = new Port(); var s = new Store(); Engine.Sync(D(P(1,A)),p,s);
        p.Offline=true; Engine.Sync(D(P(2)),p,s); p.Offline=false;
        s.BadRead=true; Engine.Sync(D(P(2)),p,s); s.BadRead=false;
        s.BadWrite=true; Engine.Sync(D(P(2)),p,s); s.BadWrite=false;
        Expect(p.Removes.Count==0 && p.Installed.Contains(A),"offline or unreadable cannot remove");
        Engine.Sync(D(P(2)),p,s); Expect(!p.Installed.Contains(A),"recover on next healthy run");
    }
    static void SeparateUsers()
    {
        var p1 = new Port(); var p2 = new Port(); var s1 = new Store(); var s2 = new Store();
        p2.Installed.Add(A); Engine.Sync(D(P(1,A)),p1,s1); Engine.Sync(D(P(1,A)),p2,s2);
        Engine.Sync(D(P(2)),p2,s2); Expect(p2.Adds.Count==0 && !p2.Installed.Contains(A) && p1.Installed.Contains(A),"adopt only in the assigned account");
        Engine.Sync(D(P(2)),p1,s1); Expect(!p1.Installed.Contains(A) && p2.Removes.Count==1,"owner retirement isolated");
    }
    static void CorruptLedgerFailsClosed()
    {
        foreach (var bad in new[]{new State { Owned = new() { [A] = [] } },
            new State { Owned = new() { [A] = ["Printers-A"] } },
            new State { Policies = new() { ["Printers-A"] = new(1,["bad"]) } },
            new State { Policies = new() { ["Printers-A"] = new(1,[]), ["printers-a"] = new(2,[]) } }}) {
            var p = new Port(); p.Installed.Add(A); var s = new Store(); s.Save(bad);
            var logs=Engine.Sync(D(P(2,B)),p,s);
            Expect(logs.Count>0 && p.Removes.Count==0 && p.Adds.Count==0,"corrupt state permitted mutation");
        }
    }
    static void UnreadableSettingsAbortSnapshot()
    {
        var p=new Port(); var s=new Store(); Engine.Sync(D(P(1,A)),p,s);
        Engine.Sync(null!,p,s);
        Expect(p.Removes.Count==0 && p.Installed.Contains(A),"unreadable settings were treated as retirement");
    }
    static void PartialReplacementKeepsWorkingQueue()
    {
        var p=new Port(); var s=new Store(); Engine.Sync(D(P(1,A)),p,s);
        p.AddFails=true; Engine.Sync(D(P(2,B)),p,s); Expect(p.Installed.SetEquals([A]),"working queue removed before replacement ready");
        p.AddFails=false; Engine.Sync(D(P(2,B)),p,s); Expect(p.Installed.SetEquals([B]),"replacement did not converge");
    }
    static void PersistenceFailurePreventsNewMapping()
    {
        var p=new Port(); var s=new Store{BadWrite=true};
        var messages=Engine.Sync(D(P(1,A)),p,s);
        Expect(messages.Count>0 && p.Adds.Count==0,"port mutated without durable policy snapshot");
    }
    static void WithdrawnCanRejoinAtSameRevision()
    {
        var p=new Port(); var s=new Store(); Engine.Sync(D(P(5,A)),p,s);
        Engine.Sync(new Dictionary<string,string>{{"Unrelated","{}"}},p,s);
        Expect(!p.Installed.Contains(A),"missing policy must withdraw");
        Engine.Sync(D(P(4,B)),p,s); Engine.Sync(D(P(5,B)),p,s);
        Expect(p.Installed.Count==0,"stale or conflicting rejoin");
        Engine.Sync(new Dictionary<string,string>{{"printers-a",P(5,A.ToUpperInvariant())}},p,s);
        Expect(p.Installed.SetEquals([A]),"identical revision may rejoin");
    }
    static void InvalidSnapshotCannotPartiallyCommit()
    {
        foreach (var invalid in new[]{"{",P(1,A),P(2)}) {
            var p=new Port(); var s=new Store(); Engine.Sync(D(P(2,A)),p,s);
            string before=JsonSerializer.Serialize(s.Load());
            var snapshot=new Dictionary<string,string>{{"Printers-B",P(9,B)},{"Printers-A",invalid}};
            var log=Engine.Sync(snapshot,p,s);
            Expect(log.Count>0 && p.Installed.SetEquals([A]) && JsonSerializer.Serialize(s.Load())==before,
                "invalid snapshot partially applied");
        }
    }
    static void ReassignmentCancelsPendingRemoval()
    {
        var p=new Port(); var s=new Store(); p.Installed.UnionWith([A,B]);
        Engine.Sync(D(P(1,A)),p,s); p.RemoveFails=true;
        Engine.Sync(new Dictionary<string,string>(),p,s); p.RemoveFails=false;
        Expect(p.Removes.Count==1 && p.Installed.SetEquals([A,B]),"withdrawal should attempt exact managed queue");
        Engine.Sync(new Dictionary<string,string>{{"Printers-B",P(1,A.ToUpperInvariant())}},p,s);
        Expect(p.Adds.Count==0 && p.Removes.Count==1,"retry ignored reassignment");
        Engine.Sync(new Dictionary<string,string>(),p,s);
        Expect(p.Removes.Count==2 && p.Installed.SetEquals([B]),"retry after new last claim withdraws");
    }
    static void RawLinesManageExactAssignments()
    {
        var p=new Port(); var s=new Store(); p.Installed.Add(B);
        Engine.Sync(D(A+"\r\n\r\n"+B+"\n"),p,s);
        Expect(p.Adds.SequenceEqual([A]) && s.Load().Owned.ContainsKey(B),"expected both raw assignments, including adoption");
    }
    static void PlainEditsWithdrawalAndRejoin()
    {
        var p=new Port(); var s=new Store();
        Engine.Sync(D(A),p,s); Engine.Sync(D(B),p,s);
        Expect(p.Installed.SetEquals([B]),"edit of unversioned assignment was ignored");
        Engine.Sync(new Dictionary<string,string>(),p,s); Expect(p.Installed.Count==0,"raw withdrawal ignored");
        Engine.Sync(D(A),p,s); Expect(p.Installed.SetEquals([A]),"changed raw rejoin ignored");
    }
    static void PlainUpgradePreservesExplicitRevisionHistory()
    {
        // Exactly the pre-1.2 payload shape: no IsPlainText member in persisted history.
        var p=new Port(); p.Installed.Add(A);
        var s=new Store(JsonSerializer.Serialize(new { Policies=new Dictionary<string,object>{{"Printers-A", new { Revision=37L, Queues=new[]{A} }}}, Owned=new Dictionary<string,string[]>{{A,["Printers-A"]}} }));
        Engine.Sync(D(B),p,s); Expect(p.Installed.SetEquals([B]),"raw value did not replace legacy JSON");
        Engine.Sync(D(P(36,A)),p,s); Engine.Sync(D(P(37,B,A)),p,s);
        Expect(p.Installed.SetEquals([B]),"raw edit erased JSON revision guard");
        Engine.Sync(D(P(38,A)),p,s); Expect(p.Installed.SetEquals([A]),"new JSON revision ignored");
    }
    static void MalformedLineRejectsWholeSnapshot()
    {
        string host = new string('h',63);
        foreach (string bad in new[]{"", " \r\n\t", B+"\nnot a UNC", B+"\\n"+A, B+"\n"+B.ToUpperInvariant(),
            B+"\n "+A, B+"\n"+A+" ", B+"\n"+A+"!", B+"\n"+@"\\server\"+new string('s',129),
            B+"\n"+@"\\"+host+"."+host+@"\"+new string('s',128), P(9,A+"!"),new string('\n',65536)+B})
        {
            var p=new Port(); var s=new Store(); Engine.Sync(D(A),p,s);
            int saves=s.Saves; var snapshot=new Dictionary<string,string>{{"Printers-B",B},{"Printers-A",bad}};
            var logs=Engine.Sync(snapshot,p,s);
            Expect(logs.Count>0 && s.Saves==saves && p.Adds.SequenceEqual([A]) && p.Removes.Count==0,
                "malformed value permitted mutation: "+bad[..Math.Min(100,bad.Length)]);
        }
    }
    static void BoundsApplyBeforeMutations()
    {
        var p=new Port(); var s=new Store(); Engine.Sync(D(A),p,s); int saves=s.Saves;
        var oversized=new Dictionary<string,string>{{"Printers-"+new string('k',249),B}};
        Engine.Sync(oversized,p,s);
        Expect(saves==s.Saves,"oversized key accepted");
        var many=Enumerable.Range(0,4097).ToDictionary(i=>"Printers-"+i,i=>B);
        Engine.Sync(many,p,s); Expect(saves==s.Saves,"too many settings accepted");
        var big=Enumerable.Range(0,17).ToDictionary(i=>"Printers-"+i,i=>B.PadLeft(65536,'\n'));
        Engine.Sync(big,p,s); Expect(saves==s.Saves,"oversized snapshot accepted");
    }
    static void AmbiguousRemovalCannotOwnALaterManualMapping()
    {
        foreach (bool verificationOffline in new[]{false,true}) {
            var port=new Port(); var store=new Store(); Engine.Sync(D(A+"\n"+B),port,store);
            port.ThrowAfterRemoval=true; port.OfflineAfterRemoval=verificationOffline;
            var log=Engine.Sync(new Dictionary<string,string>(),port,store);
            Expect(log.Count>0,"must report ambiguous removal");
            if (verificationOffline) Expect(port.Removes.Count==1,"continued deleting without inventory");
            var removed=port.Removes.ToArray();
            port.ThrowAfterRemoval=false; port.Offline=false; port.OfflineAfterRemoval=false;
            port.Installed.UnionWith(removed); // New mappings made manually, after withdrawal.
            Engine.Sync(new Dictionary<string,string>(),port,store);
            Expect(removed.All(port.Installed.Contains),"deleted a later manual mapping after an ambiguous removal");
        }
    }
    static void PartialBatchFailureResumesWithoutRepeatingSuccessfulAdds()
    {
        const string C=@"\\print03\replacement"; var port=new Port(); var store=new Store();
        Engine.Sync(D(A),port,store); port.FailOnly=C;
        var diagnostics=Engine.Sync(D(B+"\n"+C),port,store);
        Expect(diagnostics.Any(l=>l.Contains("Add failed")) && port.Installed.SetEquals([A,B]) &&
            store.Load().Owned.Keys.ToHashSet().SetEquals([A,B]),"partial add committed failed target or retired fallback");
        port.FailOnly=null; Engine.Sync(D(B+"\n"+C),port,store);
        Expect(port.Installed.SetEquals([B,C]) && port.Adds.SequenceEqual([A,B,C,C]) && port.Removes.SequenceEqual([A]),"partial retry repeated unrelated operation");
    }
    static void RestartAfterOwnershipWriteFailure()
    {
        var port=new Port(); var store=new Store{FailSaveNumber=2}; // after add
        var log=Engine.Sync(D(A),port,store);
        Expect(log.Any(l=>l.Contains("disk full")) && port.Installed.Contains(A) && !store.Load().Owned.ContainsKey(A),"post-add save failure misreported");
        store=new Store(JsonSerializer.Serialize(store.Load())); Engine.Sync(D(A),port,store);
        Expect(port.Adds.SequenceEqual([A]) && store.Load().Owned.ContainsKey(A),"restart didn't adopt confirmed add");
        store.FailSaveNumber=store.Saves+3; // pre-remove checkpoint
        Engine.Sync(new Dictionary<string,string>(),port,store);
        Expect(port.Removes.Count==0 && store.Load().Owned.ContainsKey(A),"removed without a committed checkpoint");
        store=new Store(JsonSerializer.Serialize(store.Load())); Engine.Sync(new Dictionary<string,string>(),port,store);
        Expect(port.Removes.SequenceEqual([A]) && store.Load().Owned.Count==0,"withdrawal failed to converge after restart");
    }
    static int Main()
    {
        Action[] tests = [PartialBatchFailureResumesWithoutRepeatingSuccessfulAdds, RestartAfterOwnershipWriteFailure, AmbiguousRemovalCannotOwnALaterManualMapping, BoundsApplyBeforeMutations, MalformedLineRejectsWholeSnapshot, PlainUpgradePreservesExplicitRevisionHistory, PlainEditsWithdrawalAndRejoin, RawLinesManageExactAssignments, InvalidSnapshotCannotPartiallyCommit, ReassignmentCancelsPendingRemoval, WithdrawnCanRejoinAtSameRevision, AddOnce, RetireOnlyOwnedAfterLastClaim, UntrustedPolicyNeverRetires, RetryAddThenAdoptObservedAssignment, RetryRemoveOnlyOnFreshConfirmation, OfflineAndUnreadableState, SeparateUsers, CorruptLedgerFailsClosed, UnreadableSettingsAbortSnapshot, PartialReplacementKeepsWorkingQueue, PersistenceFailurePreventsNewMapping]; int failures = 0;
        foreach (var test in tests) try { test(); Console.WriteLine($"PASS {test.Method.Name}"); }
        catch (Exception ex) { failures++; Console.Error.WriteLine($"FAIL {test.Method.Name}: {ex.Message}"); }
        Console.WriteLine($"{tests.Length-failures}/{tests.Length} passed"); return failures == 0 ? 0 : 1;
    }
    sealed class Store(string? initialData = null) : IStateStore
    {
        string data = initialData ?? JsonSerializer.Serialize(new State());
        public int Saves {get;private set;}
        public int FailSaveNumber; public bool BadRead {get;set;} public bool BadWrite {get;set;}
        public State Load() => BadRead ? throw new IOException("state unavailable") : JsonSerializer.Deserialize<State>(data)!;
        public void Save(State state) { Saves++; if(BadWrite || Saves==FailSaveNumber) throw new IOException("disk full"); data = JsonSerializer.Serialize(state); }
    }
    sealed class Port : IPrinterPort
    {
        public HashSet<string> Installed = new(StringComparer.OrdinalIgnoreCase);
        public List<string> Adds = [], Removes = [];
        public string? FailOnly; public bool ThrowAfterRemoval, OfflineAfterRemoval; public bool Offline {get;set;} public bool AddFails {get;set;} public bool RemoveFails {get;set;}
        public IReadOnlyCollection<string> List() => Offline ? throw new IOException("offline") : Installed.ToArray();
        public void Add(string unc) { Adds.Add(unc); if(AddFails || unc==FailOnly) throw new IOException("add failed"); Installed.Add(unc); }
        public void Remove(string unc) { Removes.Add(unc); if(RemoveFails) throw new IOException("remove failed"); Installed.Remove(unc); if(ThrowAfterRemoval) { Offline=OfflineAfterRemoval; throw new IOException("verification interrupted"); } }
    }
}
