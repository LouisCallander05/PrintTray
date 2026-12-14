using System.Diagnostics;
using System.Drawing.Imaging;
namespace SchoolPrint;

internal static class UiSmoke
{
    // No normal startup/mutex, NotifyIcon visibility, user ledger/log or spooler access.
    // The only writes are the test's own disposable input and its screenshots/report.
    internal static int Run(string[] args){
        if(args.Length is <2 or >3)return 2;
        string dir=Path.GetFullPath(args[1]), report=Path.Combine(dir,"result.txt");
        Directory.CreateDirectory(dir);
        string scratch=Directory.CreateTempSubdirectory("PrintTray-UI-").FullName;
        try{
            Check(Environment.UserInteractive && Thread.CurrentThread.GetApartmentState()==ApartmentState.STA,"interactive STA required");
            var file=Path.Combine(scratch,"lab-printers.txt");const string sample=@"\\replace-me.invalid\Lab-Queue-A";File.WriteAllText(file,sample);
            using var host=new TrayHost(file);var w=host.window;Wait(()=>host.refreshes>0&&!host.busy);
            Check(w.StateTitle.Visible && !w.Grid.Visible && w.StateTitle.Text=="Set up your printer list" && w.Detail.Text.Contains("lab-printers.txt"),"sample setup state");
            void Reload(){int was=host.refreshes;Click(w.Reload);Wait(()=>host.refreshes==was+1&&!host.busy);}
            Check(host.TrayMenu.Items.Cast<ToolStripItem>().Select(i=>i.Text).SequenceEqual(["Refresh printers","View printers"]),"unexpected tray actions");
            Check(w.Tools.Items.Cast<ToolStripItem>().Any(i=>i.Text=="Exit"),"no window Exit");
            if(args.Length==3)Check(w.DeviceDpi==int.Parse(args[2]),"unexpected display DPI: "+w.DeviceDpi);
            foreach(var mode in new[]{"normal","minimum","maximized"}){
                if(mode=="minimum")w.Size=w.MinimumSize;
                if(mode=="maximized")w.WindowState=FormWindowState.Maximized;
                Application.DoEvents();var frame=(w.Bounds,w.ClientSize,w.WindowState,w.DeviceDpi);
                var printer=Snapshot(w);CheckLayout(w);Click(w.Logs);Check(w.History.Visible,"Logs navigation");
                CheckLayout(w);var log=Snapshot(w);
                for(int n=0;n<10;n++){
                    Click(w.Printers);Check(w.StateTitle.Visible&&!w.History.Visible,"Printers navigation");CheckLayout(w);
                    AssertSame(printer,w,$"{mode} printers after navigation {n}");Reload();AssertSame(printer,w,$"{mode} printers after refresh {n}");
                    Click(w.Logs);AssertSame(log,w,$"{mode} logs after navigation {n}");Reload();CheckLayout(w);AssertSame(log,w,$"{mode} logs after refresh {n}");
                    Check(frame==(w.Bounds,w.ClientSize,w.WindowState,w.DeviceDpi),"window bounds/state/DPI changed: "+mode);
                }
                Click(w.Printers);Capture(w,Path.Combine(dir,mode+"-setup.png"));
                // Inspect the real grid's header/action column allocation without inventing any printer rows.
                w.InspectGridHeader();Application.DoEvents();
                foreach(DataGridViewColumn col in w.Grid.Columns){var rect=w.Grid.GetCellDisplayRectangle(col.Index,-1,false);
                    Check(w.Grid.ClientRectangle.Contains(rect)&&rect.Width>=TextRenderer.MeasureText(col.HeaderText,w.Grid.Font).Width,"clipped grid header: "+col.HeaderText);}
                w.DisplayBody();Application.DoEvents();AssertSame(printer,w,mode+" after grid header inspection");
            }
            foreach(var (input,title) in new[]{("","Set up your printer list"),("not a UNC","Could not read printers"),((string?)null,"Set up your printer list")}){
                if(input is null)File.Delete(file);else File.WriteAllText(file,input);Reload();Check(w.StateTitle.Visible&&w.StateTitle.Text==title&&!w.Grid.Visible,"wrong state: "+title);
            }
            File.WriteAllLines(file,[@"\\smoke.invalid\North", @"\\smoke.invalid\South"]);Reload();
            foreach(var (query,count) in new[]{("nOrTh",1),(@"smoke.invalid\south",1),("missing",0),("",2)}){
                w.Search.Text=query;Application.DoEvents();Check(w.Grid.Rows.Count==count && w.Grid.Visible==(count>0),"search count: "+query);
                if(count==0)Check(w.StateTitle.Visible && w.StateTitle.Text=="No matching printers" && w.AssignedCount==2,"no match confused with no assignments");
                if(count==1)Check(((PrinterRow)w.Grid.Rows[0].Tag!).Unc.Contains(query,StringComparison.OrdinalIgnoreCase),"wrong search result");
            }
            File.WriteAllText(report,$"PASS | UI 1.4.0 | STA | {w.DeviceDpi} DPI | {host.refreshes} completed refreshes | normal / minimum / maximized | no live operations");return 0;
        }catch(Exception ex){File.WriteAllText(report,"FAIL | "+ex);return 1;}finally{Directory.Delete(scratch,true);}
    }
    private static void Click(Button b){Check(b.Visible && b.Enabled,"button unavailable: "+b.Text);b.Focus();b.PerformClick();Application.DoEvents();}
    private static void Wait(Func<bool> done){var clock=Stopwatch.StartNew();while(!done()){Application.DoEvents();if(clock.ElapsedMilliseconds>10000)throw new TimeoutException("UI refresh");Thread.Sleep(5);}Application.DoEvents();}
    private static void Check(bool value,string reason){if(!value)throw new InvalidOperationException(reason);}
    private static IEnumerable<Control> VisibleTree(Control c){yield return c;foreach(Control child in c.Controls)if(child.Visible)foreach(var nested in VisibleTree(child))yield return nested;}
    private sealed record Metrics(Rectangle Bounds,Size Client,string Font,float Points,FontStyle Style,int Dpi);
    // Control instance is the identity (not index, caption, type, or z-order). Replacement is failure.
    private static Dictionary<Control,Metrics> Snapshot(LabWindow w)=>VisibleTree(w).ToDictionary(c=>c,c=>new Metrics(c.Bounds,c.ClientSize,c.Font.Name,c.Font.SizeInPoints,c.Font.Style,c.DeviceDpi));
    private static void AssertSame(Dictionary<Control,Metrics> before,LabWindow w,string stage){
        var changes=LayoutDiff.Compare(before,Snapshot(w),c=>$"{c.Name} ({c.GetType().Name})");
        Check(changes.Count==0,$"{stage} at {w.DeviceDpi} DPI:\n"+string.Join("\n",changes));
    }
    private static void CheckLayout(LabWindow w){
        var buttons=new[]{w.Printers,w.Logs,w.Reload,w.Overflow};
        var area=w.Grid.Parent!;
        foreach(Control page in area.Controls)Check(page.Bounds==area.ClientRectangle,"stale page bounds: "+page.Name+" "+page.Bounds+" vs "+area.ClientRectangle);
        Rectangle Box(Control c)=>c.RectangleToScreen(c.ClientRectangle);
        var rail=Box(w.Printers.Parent!);var client=Box(w);var content=Box(area);
        Check(rail.Left==client.Left && rail.Top==client.Top && rail.Bottom==client.Bottom,"rail is not full height");
        Check(rail.Width>=client.Width*.16 && rail.Width<=client.Width*.18,"rail width");
        foreach(var button in new[]{w.Printers,w.Logs})Check(Box(button).Left==rail.Left && Box(button).Right<=content.Left,"navigation must be left of content: "+button.Name);
        Check(Box(w.Printers).Bottom<=Box(w.Logs).Top,"navigation order is not vertical");
        Check(Box(w.Reload).Left>=rail.Right && Box(w.Reload).Bottom<=content.Top && Box(w.Heading).Right<=Box(w.Reload).Left,"toolbar is not above content");
        Check(Box(w.Reload).Left-Box(w.Heading).Right<=w.LogicalToDeviceUnits(18),"Refresh not adjacent to heading");
        if(w.Search.Visible)Check(Box(w.Search).Left>Box(w.Reload).Right && Box(w.Search).Right<=Box(w.Overflow).Left && Box(w.Search).Bottom<=content.Top,"search clipped/overlapping");
        foreach(var c in VisibleTree(w).Where(c=>c is Button or Label or PictureBox || c==w.Search)){
            var rect=c.RectangleToScreen(c.ClientRectangle);
            for(var p=c.Parent;p!=null;p=p.Parent)Check(p.RectangleToScreen(p.ClientRectangle).Contains(rect),"outside "+p.GetType().Name+": "+c.Text);
            if(c==w.Printers || c==w.Logs)Check(c.ClientSize.Width-c.Padding.Horizontal>=TextRenderer.MeasureText(c.Text,c.Font,Size.Empty,TextFormatFlags.NoPadding|TextFormatFlags.SingleLine).Width,"clipped navigation text beside icon: "+c.Text);
            if(c is Button || c is Label){var text=TextRenderer.MeasureText(c.Text,c.Font,Size.Empty,TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);Check(c.ClientSize.Width>=text.Width && c.ClientSize.Height>=text.Height,"clipped text: "+c.Text);}
        }
        for(int i=0;i<buttons.Length;i++)for(int j=i+1;j<buttons.Length;j++)Check(!Box(buttons[i]).IntersectsWith(Box(buttons[j])),"overlapping buttons");
    }
    private static void Capture(LabWindow w,string file){var root=w.Controls[0];using var bmp=new Bitmap(root.Width,root.Height);root.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save(file,ImageFormat.Png);}
}