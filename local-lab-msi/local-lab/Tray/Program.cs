using System.Security.Principal;
[assembly: System.Runtime.InteropServices.DefaultDllImportSearchPaths(System.Runtime.InteropServices.DllImportSearchPath.System32)]
namespace SchoolPrint;

internal static class Program
{
    [STAThread]
    static void Main(string[] args) {
        ApplicationConfiguration.Initialize();
        if(args.Length>0 && args[0]=="--ui-smoke"){Environment.ExitCode=UiSmoke.Run(args);return;}
        try {
            using var identity=WindowsIdentity.GetCurrent();
            if (identity.User is null || !Environment.UserInteractive || identity.IsSystem || new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
                throw new InvalidOperationException("Launch PrintTray normally from Start as the signed-in, non-elevated user.");
            // Global namespace prevents two sessions of the same SID from racing ownership.
            using var single=new Mutex(false,@"Global\SchoolPrint.Tray.Pilot."+identity.User.Value);
            bool owned; try { owned=single.WaitOne(0); } catch(AbandonedMutexException) { owned=true; }
            if(!owned) return;
            try { if(MessageBox.Show("LOCAL TEST ONLY. Apply can add or adopt real printer connections. Confirmed Reinstall or withdrawal can disconnect them. Use a disposable test account, not a staff account. Continue?", "PrintTray Local Lab", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return; Settings.EnsurePrinterFile(); using var tray=new TrayHost(); Application.Run(tray); } finally { single.ReleaseMutex(); }
        } catch(Exception ex) { MessageBox.Show(ex.Message,"PrintTray cannot start",MessageBoxButtons.OK,MessageBoxIcon.Warning); }
    }
}

internal sealed class TrayHost : ApplicationContext
{
    private static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SchoolPrint-LocalLab","1.3");
    private readonly DiskStore store=new(Path.Combine(Root,"state"));
    private readonly LabLog log=new(Root);
    private readonly LabRows rows;
    private readonly Icon brandIcon=LabBrand.LoadIcon();
    private readonly ContextMenuStrip menu=new(){ShowImageMargin=false},more=new();
    private readonly NotifyIcon icon;
    internal readonly LabWindow window;
    private DataGridView grid=>window.Grid;
    private RichTextBox history=>window.History;
    internal ContextMenuStrip TrayMenu=>menu;
    private string? logFailure;
    internal bool busy { get; private set; }
    internal int refreshes { get; private set; }
    private bool exiting;
    private readonly string? smokeInput;
    internal TrayHost(string? smokeInput=null){
        this.smokeInput=smokeInput;
        rows=new(new NativePort(),store);window=new LabWindow(brandIcon);
        menu.Items.Add("Refresh printers",null,async (_,_)=>await Refresh());
        menu.Items.Add("View printers",null,(_,_)=>OpenPrinters());
        var controls=window.Tools;
        controls.Items.Add("Apply lab-printers.txt (add/adopt)…",null,async (_,_)=>await Batch(false));
        controls.Items.Add("Simulate withdrawal…",null,async (_,_)=>await Batch(true));
        controls.Items.Add(new ToolStripSeparator());
        controls.Items.Add("Exit",null,(_,_)=>{if(!busy){exiting=true;ExitThread();}});
        icon=new NotifyIcon{Icon=brandIcon,Text="PrintTray Local Lab 1.4.1",ContextMenuStrip=menu,Visible=smokeInput is null};
        icon.DoubleClick+=(_,_)=>OpenPrinters();
        window.Printers.Click+=(_,_)=>View(false);window.Logs.Click+=(_,_)=>View(true);
        window.Reload.Click+=async (_,_)=>await Refresh();
        grid.CellContentClick+=async (_,e)=>{
            if(busy||e.RowIndex<0||grid.Rows[e.RowIndex].Tag is not PrinterRow r)return;
            if(e.ColumnIndex==1 && !r.Installed)await Change(r,false);
            if(e.ColumnIndex==2){more.Items.Clear();var item=more.Items.Add("Reinstall",null,async (_,_)=>await Change(r,true));item.Enabled=r.CanReinstall;
                var rect=grid.GetCellDisplayRectangle(2,e.RowIndex,true);more.Show(grid,new Point(rect.Left,rect.Bottom));}
        };
        window.FormClosing+=(_,e)=>{if(!exiting && e.CloseReason==CloseReason.UserClosing){e.Cancel=true;window.Hide();}};
        window.Shown+=async (_,_)=>await Refresh();window.Show();
    }
    private void View(bool logs){
        window.SelectPage(logs);if(logs)ShowLog();
    }
    private void OpenPrinters(){View(false);window.Show();if(window.WindowState==FormWindowState.Minimized)window.WindowState=FormWindowState.Normal;window.Activate();}
    private void ShowLog(){try{var entries=smokeInput is null?log.Read():[];if(logFailure!=null)entries=[..entries,logFailure];history.Lines=entries.Length==0?["No local activity recorded."]:entries.Reverse().ToArray();}catch(Exception ex){history.Text="Cannot read log: "+ex.Message;}}
    private void Note(string message){try{if(smokeInput is null)log.Add(message);}catch(Exception ex){logFailure=message+" — Log unavailable: "+ex.Message;}if(history.Visible)ShowLog();}
    private async Task Observe(){
        window.SetState("Reading printers…", "");
        PrinterRow[] list;
        try{list=await Task.Run(()=>smokeInput is null?rows.Read():Settings.ReadFile(smokeInput, values=>values["Printers-LocalLab"].Split(['\r','\n'],StringSplitOptions.RemoveEmptyEntries).Select(path=>new PrinterRow(path,false,false)).ToArray()));}
        catch(Exception ex){bool setup=ex is SetupRequired or FileNotFoundException or DirectoryNotFoundException;
            window.SetState(setup?"Set up your printer list":"Could not read printers",setup?"Edit %LOCALAPPDATA%\\SchoolPrint-LocalLab\\config\\lab-printers.txt, then refresh.":"See Logs for details, then try Refresh.");throw;}
        window.SetRows(list);
    }
    private async Task Execute(Func<Task> action){if(busy||exiting)return;busy=true;grid.Enabled=false;window.Reload.Enabled=false;more.Close();
        try{await action();}catch(Exception ex){Note("Error: "+ex.Message);}finally{grid.Enabled=true;window.Reload.Enabled=true;busy=false;}}
    private Task Refresh()=>Execute(async ()=>{try{await Observe();}finally{refreshes++;}Note($"Refreshed {window.AssignedCount} assigned printer(s); no connections changed.");});
    private bool Confirm(string text)=>MessageBox.Show(window,text,"Confirm local printer change",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
    private Task Change(PrinterRow r,bool reinstall)=>Execute(async ()=>{
        if(smokeInput is not null)return;
        string op=reinstall?"Reinstall":"Install";
        if(!Confirm($"{op} this one connection for the current user?\n\n{r.Unc}"+(reinstall?"\n\nIt will be disconnected first. If reconnect fails, it may remain disconnected.":""))){Note($"Cancelled {op}: {r.Unc}");return;}
        Note($"Requested {op}: {r.Unc}");
        try{await Task.Run(()=>rows.Change(r.Unc,reinstall,true));Note($"Completed {op}: {r.Unc}");}
        catch(Exception ex){Note($"{op} failed {r.Unc}: {ex.Message}");}await Observe();
    });
    private Task Batch(bool withdrawal)=>Execute(async ()=>{
        if(smokeInput is not null)return;
        OpenPrinters();var approved=withdrawal?store.Load().Owned.Keys.Order(StringComparer.OrdinalIgnoreCase).ToArray():Array.Empty<string>();
        if(withdrawal && approved.Length==0){Note("No lab-owned connections to withdraw.");return;}
        var snapshot=withdrawal?new Dictionary<string,string>():Settings.AfterRead(s=>new Dictionary<string,string>(s));
        string op=withdrawal?"Withdraw":"Apply";
        using var preview=new Form{AutoScaleDimensions=new SizeF(96,96),AutoScaleMode=AutoScaleMode.Dpi,Text="Review: "+op,ClientSize=new Size(620,340),MinimumSize=new Size(360,220),StartPosition=FormStartPosition.CenterParent};LabBrand.Frame(preview,brandIcon);
        var details=new TextBox{Multiline=true,ReadOnly=true,Dock=DockStyle.Fill,ScrollBars=ScrollBars.Both,WordWrap=false,Text=withdrawal?string.Join("\r\n",approved):snapshot["Printers-LocalLab"]};LabBrand.Status(details);preview.Controls.Add(details);
        var review=new Button{Text="Continue to confirmation",Dock=DockStyle.Bottom,DialogResult=DialogResult.OK};LabBrand.Action(review,withdrawal);preview.Controls.Add(review);
        if(preview.ShowDialog(window)!=DialogResult.OK || !Confirm(withdrawal?"Disconnect only the reviewed lab-owned connections, including any adopted manual connections?":"Apply the reviewed assignments? Existing exact connections may be adopted. No disconnects permitted.")){Note("Cancelled: "+op);return;}
        Note("Requested: "+op);var messages=await Task.Run(()=>Engine.Sync(snapshot,new SafeLabPort(new NativePort(),approved),store));
        foreach(var m in messages)Note(op+": "+m);Note(op+" finished. Check Logs for results.");await Observe();
    });
    protected override void Dispose(bool disposing){if(disposing){exiting=true;icon.Visible=false;icon.Dispose();more.Dispose();menu.Dispose();window.Dispose();brandIcon.Dispose();}base.Dispose(disposing);}
}