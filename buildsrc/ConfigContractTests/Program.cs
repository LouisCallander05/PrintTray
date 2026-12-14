using System.Text.Json;
using Windows.Storage;
using SchoolPrint;

// Input: node ConfigTool/test.cjs --emit-contract. Only the platform storage projection,
// printer port and persistence are fixtures. Reconcile the UI's actual exported strings.
var fields = JsonSerializer.Deserialize<Field[]>(Console.In.ReadToEnd())!;
Check(fields.Length == 2, "expected two exported settings");
const string prefix = "./User/Vendor/MSFT/EnterpriseModernAppManagement/AppManagement/";
const string pfn = "Pilot.Tray_0123456789abc";
string[] keys = ["Printers-Pilot", "Printers-Add-Staff"], channels = ["nonStore", "AppStore"];
const string a = @"\\print.example\Queue A", b = @"\\other.example\Queue B", manual = @"\\print.example\Unassigned";
var entries = fields.Select((f,i) => {
    Check(f.uri == $"{prefix}{channels[i]}/{pfn}/AppSettingPolicy/{keys[i]}", "wrong exported route: " + f.uri);
    return new KeyValuePair<string,object>(f.uri.Split('/')[^1], f.value);
}).ToArray();
var data = new TestContainer();
ApplicationData.Current.LocalSettings.Containers.Add("Managed.App.Settings", data);
var port = new Port(); port.Installed.UnionWith([manual,a]); var store = new Store();
int reconciliations = 0;
IReadOnlyList<string> Sync(IEnumerable<KeyValuePair<string,object>> rows) {
    data.Values = rows; return Settings.AfterRead(snapshot => { reconciliations++; return Engine.Sync(snapshot,port,store); });
}
Sync(entries);
Check(port.Adds.SequenceEqual([b]) && store.Current.Owned[a].SequenceEqual([keys[0]]) &&
    store.Current.Owned[b].ToHashSet().SetEquals(keys), "exported lists were not added/adopted as expected");
Sync([entries[1]]);
Check(port.Removes.SequenceEqual([a]) && port.Installed.SetEquals([manual,b]), "overlap lost or unrelated queue removed");
void Reject(string name, IEnumerable<KeyValuePair<string,object>> rows, bool beforeCore = false) {
    int previous = reconciliations;
    int saves = store.Saves, adds = port.Adds.Count, removes = port.Removes.Count;
    bool rejected;
    try { rejected = Sync(rows).Any(m => m.StartsWith("Snapshot rejected:",StringComparison.Ordinal)); }
    catch (IOException) { rejected = true; }
    catch (InvalidDataException) { rejected = true; }
    Check(rejected && (!beforeCore || previous == reconciliations) && saves == store.Saves && adds == port.Adds.Count && removes == port.Removes.Count &&
        port.Installed.SetEquals([manual,b]), "snapshot was not rejected without effects: " + name);
}
Reject("Remove list", [new("Printers-Remove-Staff", manual), entries[0]], beforeCore:true);
foreach (string key in new[]{"printers-rEmOvE", "Printers-REMOVE.Pilot", "Printers-RemoveAll", "Remove-Printers-A", "Printers-X/Y", "Printers-%2f", "Printers-..", "Printers-X Y", "Printers-"+new string('a',57)})
    Reject(key, [entries[0], new(key, @"\\other.example\Never connect")]);
foreach (object value in new object[]{"", "  ", "{}", "[1]", @"\\print.example\NUL", a+"\n"+a.ToLowerInvariant(), a+"\\nested", 12, new string('x',65537)})
    Reject("malformed value", [entries[0], new("Printers-X",value)]);
Reject("case collision", [entries[0], new(keys[0].ToLowerInvariant(), b)]);
IEnumerable<KeyValuePair<string,object>> Partial() { yield return entries[0]; throw new IOException("interrupted"); }
Reject("incomplete enumeration", Partial());
Reject("too many settings", Enumerable.Range(0,4097).Select(i=>new KeyValuePair<string,object>("Printers-A"+i,a)), beforeCore:true);
Reject("oversized snapshot", Enumerable.Range(0,17).Select(i=>new KeyValuePair<string,object>("Printers-A"+i,new string('x',65536))), beforeCore:true);
data.Containers.Add("Printers-Staff", new TestContainer());
Reject("unexpected nested container is not authoritative absence", []);
data.Containers.Clear();
Sync([]);
Check(port.Removes.SequenceEqual([a,b]) && port.Installed.SetEquals([manual]), "withdrawal removed wrong connections");
Console.WriteLine("PASS ConfigTool Generate → managed setting adapter → Core: both routes, add, adoption, overlap, rejection and final withdrawal.");
static void Check(bool ok,string reason) { if (!ok) throw new Exception(reason); }
record Field(string uri,string value);
sealed class Port : IPrinterPort {
    public HashSet<string> Installed { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> Adds { get; } = [];
    public List<string> Removes { get; } = [];
    public IReadOnlyCollection<string> List() => Installed.ToArray();
    public void Add(string path) { Adds.Add(path); if (!Installed.Add(path)) throw new Exception("duplicate add"); }
    public void Remove(string path) { Removes.Add(path); if (!Installed.Remove(path)) throw new Exception("unexpected remove"); }
}
sealed class Store : IStateStore {
    public State Current { get; private set; } = new(); public int Saves { get; private set; }
    public State Load() => Current;
    public void Save(State state) { Current = state; Saves++; }
}
