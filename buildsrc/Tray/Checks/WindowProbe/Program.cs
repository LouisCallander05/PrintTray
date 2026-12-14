using System.Reflection;

// Instantiate the production form, NOT its host: never read policy or touch printers.
internal static class Probe {
    [STAThread]
    static void Main() {
        ApplicationConfiguration.Initialize();
        var asm = Assembly.Load("SchoolPrint.Tray");
        var type = asm.GetType("SchoolPrint.StatusWindow",true)!;
        var model = asm.GetType("SchoolPrint.SyncReport",true)!;
        int refreshes = 0;
        Func<Task> refresh = () => { refreshes++; return Task.CompletedTask; };
        Func<string,bool,Task> command = (_,_) => throw new Exception("Unexpected printer command");
        using var stream = asm.GetManifestResourceStream("PrintTray.ico")!; using var artwork = new Icon(stream);
        int exits = 0; Action requestExit = () => exits++;
        using var form = (Form)type.GetConstructors(BindingFlags.Instance|BindingFlags.NonPublic).Single().Invoke([artwork,refresh,command,requestExit]);
        var update = type.GetMethod("UpdateStatus",BindingFlags.Instance|BindingFlags.NonPublic)!;
        var unc = @"\\print01\" + new string('Q',120);
        void Report(string[]? assignments) {
            var report = Activator.CreateInstance(model,[assignments,new[]{unc},new[]{"Fixture read failed"},assignments is null]);
            update.Invoke(form,["Probe",null,report,true]); Application.DoEvents();
        }
        IEnumerable<Control> Walk(Control parent) => parent.Controls.Cast<Control>().SelectMany(c=>Walk(c).Prepend(c));
        form.Show(); Application.DoEvents();
        var controls = Walk(form).ToArray(); var grid = controls.OfType<DataGridView>().Single();
        var buttons = controls.OfType<Button>().ToDictionary(b=>b.Text.Replace("&",""));
        var links = controls.OfType<LinkLabel>().ToDictionary(b=>b.Text.Replace("&",""));
        var search = controls.OfType<TextBox>().Single(t=>t.AccessibleName == "Search by printer name or UNC");
        var title = controls.OfType<Label>().Single(t=>t.Text == "My printers");
        var empty = controls.OfType<Label>().Single(t=>t.AccessibleName == "Assignment status");
        var path = controls.OfType<TextBox>().Single(t=>t.AccessibleName == "Selected full printer path");
        void Check(bool value,string message) { if (!value) throw new InvalidOperationException(message); }
        Report(null); Check(empty.Visible && empty.Text.Contains("unavailable") && empty.Text.Contains("Logs"),"Error detail missing");
        Report([]); Check(empty.Visible && empty.Text.Contains("No printers assigned"),"Empty state missing");
        Report([unc]); Check(grid.Visible && path.Text == unc,"Full selected UNC missing");
        search.Text = "absent"; Check(empty.Visible && empty.Text.Contains("match") && !grid.Visible,"Filtered empty state missing");
        search.Text = @"\\PRINT01"; Check(grid.Visible && path.Text == unc,"UNC search lost full path");
        search.Text = "qqq"; Check(grid.Rows.Count == 1,"Name search failed"); search.Clear();
        foreach (var state in new[]{FormWindowState.Normal,FormWindowState.Maximized}) {
            form.WindowState = state; Application.DoEvents();
            Rectangle Box(Control c) => c.RectangleToScreen(c.ClientRectangle);
            var linkBox = Box(links["Refresh"]); var titleBox = Box(title); var searchBounds = Box(search);
            Check(titleBox.Right <= linkBox.Left && linkBox.Left-titleBox.Right <= 24*form.DeviceDpi/96 && linkBox.Right < searchBounds.Left,"Header overlap or detached Refresh");
            var baseline = buttons.Values.Select(Box).Append(Box(grid)).Append(form.Bounds).ToArray();
            Check(!Box(grid).IntersectsWith(Box(buttons["My printers"])),"Rail overlaps grid");
            foreach (var b in buttons.Values) Check(b.Width >= TextRenderer.MeasureText(b.Text.Replace("&",""),b.Font).Width,"Button clipped: " + b.Text);
            for (int i=0;i<20;i++) {
                buttons["Logs"].Focus(); buttons["Logs"].PerformClick(); Check(!grid.Visible && !search.Visible && links["Exit PrintTray"].Visible,"Logs not shown");
                buttons["My printers"].PerformClick(); links["Refresh"].Focus(); ((IButtonControl)links["Refresh"]).PerformClick();
                Application.DoEvents(); Check(grid.Visible && baseline.SequenceEqual(buttons.Values.Select(Box).Append(Box(grid)).Append(form.Bounds)),"Interaction changed geometry");
            }
        }
        buttons["Logs"].PerformClick(); ((IButtonControl)links["Exit PrintTray"]).PerformClick(); Check(exits==1,"Exit callback count");
        Check(refreshes==40,"Refresh callback count"); Console.WriteLine($"PASS geometry, focus, navigation, refresh, state and path at {form.DeviceDpi} DPI");
    }
}
