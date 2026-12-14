using SchoolPrint;
const string key="Printers-LocalLab";
var testProfile=Environment.GetEnvironmentVariable("PRINTTRAY_TEST_PROFILE") ?? throw new Exception("Test requires isolated XDG_DATA_HOME.");
if(OperatingSystem.IsWindows() || Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)!=testProfile)throw new Exception("Refusing to write outside isolated Linux test profile.");
var file=Path.Combine(testProfile,"SchoolPrint-LocalLab","config","lab-printers.txt");
Settings.EnsurePrinterFile();
if(!File.Exists(file) || new FileInfo(file).Length!=0)throw new Exception("Expected new blank per-user list");
var valid=@"\\lab.invalid\Test A"+"\r\n"+@"\\lab.invalid\Test B";
File.WriteAllText(file,valid); Settings.EnsurePrinterFile();
if(Settings.AfterRead(s=>s.Count!=1 || s[key]!=valid)) throw new Exception("Expected unchanged plain-text value under exactly one policy key.");
Console.WriteLine("PASS: raw UNC lines reach core without JSON wrapping");
void Assert(bool yes,string note) { if(!yes) throw new Exception(note); Console.WriteLine("PASS: "+note); }
foreach(var bytes in new byte[][] { [], "  \r\n"u8.ToArray(),[0xc0,0xff],new byte[65537], "{\"schema\":1,\"revision\":1,\"queues\":[]}"u8.ToArray(), @"\\replace-me.invalid\Lab-Queue"u8.ToArray() }) {
    File.WriteAllBytes(file,bytes); bool called=false;
    try { Settings.AfterRead(s=>called=true); } catch(Exception) { }
    Assert(!called,"bad input does not reach reconciliation");
}
File.Delete(file); bool readMissing=false;
try { Settings.AfterRead(s=>readMissing=true); } catch(FileNotFoundException) { }
Assert(!readMissing,"missing is not withdrawal");
var a=@"\\lab.invalid\Test A"; var b=@"\\lab.invalid\Test B"; var other=@"\\lab.invalid\Manual";
var searchRows=new[]{new PrinterRow(a,true,true),new PrinterRow(b,false,false)};
Assert(PrinterSearch.Filter(searchRows," TEST b ").Single()==searchRows[1],"search finds a share ignoring case and surrounding spaces");
Assert(PrinterSearch.Filter(searchRows,@"LAB.INVALID\test a").Single()==searchRows[0],"search matches across server and share");
Assert(!PrinterSearch.Filter(searchRows,"missing").Any() && PrinterSearch.Filter(searchRows,"").SequenceEqual(searchRows),"no match leaves assignments intact and clearing restores them");
var port=new MockPort(a,other); var store=new Store();
var map=new Dictionary<string,string>{{key,valid}};
Engine.Sync(map,new SafeLabPort(port,[]),store);
Assert(store.Load().Owned.ContainsKey(a) && port.Present.Contains(b),"production core adopts A and adds B from plain text");
Engine.Sync(new Dictionary<string,string>{{key,"invalid"}},new SafeLabPort(port,[]),store);
Assert(port.Present.SetEquals([a,b,other]) && store.Load().Owned.Count==2,"invalid input preserves queues and ownership");
Engine.Sync(new Dictionary<string,string>{{key,a}},new SafeLabPort(port,[]),store);
Assert(port.Present.SetEquals([a,b,other]) && store.Load().Owned.ContainsKey(b),"ordinary edit cannot disconnect B");
Engine.Sync(new Dictionary<string,string>(),new SafeLabPort(port,[a]),store);
Assert(port.Present.SetEquals([b,other]) && store.Load().Owned.ContainsKey(b),"withdrawal cannot exceed exact confirmation");
Engine.Sync(new Dictionary<string,string>(),new SafeLabPort(port,[b]),store);
Assert(port.Present.SetEquals([other]) && store.Load().Owned.Count==0,"confirmed withdrawal keeps unrelated connection");
File.WriteAllText(file,valid);
var rows=new LabRows(port,store);
Assert(rows.Read().All(r=>!r.Installed) && port.Present.SetEquals([other]),"read-only inventory does not apply assignments");
rows.Change(a,false,false);
Assert(!port.Present.Contains(a),"cancelled Install has no effect");
rows.Change(a,false,true);
Assert(port.Present.SetEquals([a,other]) && rows.Read().Single(r=>r.Unc==a).CanReinstall,"exact Install claims only its selected share");
port.Present.Add(b);
Assert(rows.Read().Single(r=>r.Unc==b) is {Installed:true,CanReinstall:false},"observed unmanaged connection is installed but not repairable");
void Block(Action action){try{action();}catch(InvalidOperationException){return;}throw new Exception("Expected refusal");}
Block(()=>rows.Change(b,true,true));
File.WriteAllText(file,b); Block(()=>rows.Change(a,true,true)); File.WriteAllText(file,valid);
port.Calls.Clear(); rows.Change(a,true,false); Assert(port.Calls.Count==0,"cancelled reinstall does nothing");
rows.Change(a,true,true);
Assert(port.Calls.SequenceEqual(["-"+a,"+"+a]) && port.Present.SetEquals([a,b,other]),"reinstall touches only the confirmed owned assigned UNC");
port.FailAdd=true; try{rows.Change(a,true,true);}catch(IOException){}
Assert(!store.Load().Owned.ContainsKey(a) && !port.Present.Contains(a),"failed reinstall does not retain stale removal authority");
var logDir=Path.Combine(AppContext.BaseDirectory,Guid.NewGuid().ToString());
try{var log=new LabLog(logDir);for(int i=0;i<215;i++)log.Add("entry "+i+"!\n"+new string('x',1100));
var lines=new LabLog(logDir).Read();Assert(lines.Length==200 && lines[0].Contains("entry 15!") && lines[^1].Contains("entry 214!") && lines.All(l=>l.Length<=1024),"log persists, escapes line breaks and bounds entries and length");}finally{Directory.Delete(logDir,true);}
var first=new object();var second=new object();var replacement=new object();
var before=new Dictionary<object,string>{{first,"x=5,9pt"},{second,"x=5,9pt"}};
var after=new Dictionary<object,string>{{second,"x=5,9pt"},{first,"x=5,9pt"}};
int Differences()=>LayoutDiff.Compare(before,after,_=>"label").Count;
Assert(Differences()==0,"reordering same controls is not layout drift");
after[first]="x=6,9pt";Assert(Differences()==1,"one-pixel control drift is detected");
after[first]="x=5,10pt";Assert(Differences()==1,"font drift is detected");
after.Remove(first);after[replacement]="x=5,9pt";Assert(Differences()==2,"replacement of identical-looking control is detected");
sealed class MockPort(params string[] items):IPrinterPort {
    public bool FailAdd; public List<string> Calls=new();
    public HashSet<string> Present=new(items,StringComparer.OrdinalIgnoreCase);
    public IReadOnlyCollection<string> List()=>Present.ToArray();
    public void Add(string q) { Calls.Add("+"+q); if(FailAdd)throw new IOException("offline"); if(!Present.Add(q)) throw new Exception("exists"); }
    public void Remove(string q) { Calls.Add("-"+q); if(!Present.Remove(q)) throw new Exception("not present"); }
}
sealed class Store:IStateStore {State state=new(); public State Load()=>state; public void Save(State s)=>state=s;}