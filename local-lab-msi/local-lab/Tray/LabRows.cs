namespace SchoolPrint;

internal sealed record PrinterRow(string Unc,bool Installed,bool CanReinstall);
internal sealed class LabRows(IPrinterPort port,IStateStore store)
{
    private const string Key="Printers-LocalLab";
    private static readonly StringComparer Id=StringComparer.OrdinalIgnoreCase;
    private static string[] Paths(IReadOnlyDictionary<string,string> file) => file[Key]
        .Split(['\r','\n'],StringSplitOptions.RemoveEmptyEntries).Where(s=>!string.IsNullOrWhiteSpace(s)).ToArray();
    private State Load(){
        var raw=store.Load();
        var state=new State{Policies=new(raw.Policies,Id),Owned=new(raw.Owned,Id)};
        foreach(var (key,policy) in state.Policies){
            if(!Id.Equals(key,Key) || policy is not {IsPlainText:true,Revision:0,Queues.Length:>0} || policy.Queues.Distinct(Id).Count()!=policy.Queues.Length)
                throw new InvalidDataException("Invalid local lab assignment ledger.");
            foreach(var q in policy.Queues) Guard.Unc(q);
        }
        foreach(var (q,keys) in state.Owned){
            Guard.Unc(q);
            if(keys is not {Length:1} || !Id.Equals(keys[0],Key) || !state.Policies.ContainsKey(Key)) throw new InvalidDataException("Invalid local lab ownership.");
        }
        return state;
    }
    internal PrinterRow[] Read()=>Settings.AfterRead(file=>{
        var installed=port.List().ToHashSet(Id);var state=Load();
        return Paths(file).Select(q=>new PrinterRow(q,installed.Contains(q),installed.Contains(q)&&state.Owned.ContainsKey(q))).ToArray();
    });
    internal void Change(string target,bool reinstall,bool confirmed){
        if(!confirmed)return;
        // Keep the validated file open without write/delete sharing through this operation.
        Settings.AfterRead(file=>{
            var paths=Paths(file);var state=Load();
            if(!paths.Contains(target,Id))throw new InvalidOperationException("Printer is no longer assigned.");
            bool present=port.List().Contains(target,Id);
            if(reinstall ? !present || !state.Owned.ContainsKey(target) : present)
                throw new InvalidOperationException("Printer status or ownership does not permit this operation. Refresh printers.");
            state.Policies[Key]=new Policy(0,paths){IsPlainText=true};
            state.Owned.Remove(target); store.Save(state); // no stale claim after crash or failed reconnect
            if(reinstall)new SafeLabPort(port,[target]).Remove(target);
            port.Add(target); // returns only after the native adapter observes the exact connection
            state.Owned[target]=[Key]; store.Save(state);return true;
        });
    }
}
