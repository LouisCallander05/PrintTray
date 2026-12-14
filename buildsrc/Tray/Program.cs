using System.Security.Principal;
using Windows.Storage;
[assembly: System.Runtime.InteropServices.DefaultDllImportSearchPaths(System.Runtime.InteropServices.DllImportSearchPath.System32)]
namespace SchoolPrint;

internal static class Program
{
    [STAThread]
    static void Main() {
        ApplicationConfiguration.Initialize();
        try {
            using var identity=WindowsIdentity.GetCurrent();
            if (identity.User is null || !Environment.UserInteractive || identity.IsSystem || new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
                throw new InvalidOperationException("Launch PrintTray normally from Start as the signed-in, non-elevated user.");
            // Global namespace prevents two sessions of the same SID from racing ownership.
            using var single=new Mutex(false,@"Global\SchoolPrint.Tray.Pilot."+identity.User.Value);
            bool owned; try { owned=single.WaitOne(0); } catch(AbandonedMutexException) { owned=true; }
            if(!owned) return;
            try { using var tray=new TrayHost(); Application.Run(tray); } finally { single.ReleaseMutex(); }
        } catch(Exception ex) { MessageBox.Show(ex.Message,"PrintTray cannot start",MessageBoxButtons.OK,MessageBoxIcon.Warning); }
    }
}

internal sealed class TrayHost : ApplicationContext
{
    private readonly ContextMenuStrip menu = new();
    private readonly NotifyIcon icon;
    private readonly Icon artwork;
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 1 };
    private readonly ToolStripMenuItem sync = new("&Refresh printers");
    private StatusWindow? form;
    private bool busy, exiting, pendingRefresh;
    private string activity = "", result = "Waiting for first refresh";
    private DateTimeOffset? completed;
    private SyncReport? report;
    internal TrayHost() {
        using var stream = typeof(TrayHost).Assembly.GetManifestResourceStream("PrintTray.ico")
            ?? throw new InvalidDataException("PrintTray artwork is missing.");
        using var loaded = new Icon(stream);
        artwork = (Icon)loaded.Clone();
        menu.Items.Add(sync);
        menu.Items.Add("&View printers", null, (_,_) => ShowStatus());
        icon = new NotifyIcon { Icon = artwork, Text = "PrintTray — waiting", ContextMenuStrip = menu, Visible = true };
        icon.DoubleClick += (_,_) => ShowStatus(); sync.Click += async (_,_) => await RefreshAsync();
        timer.Tick += async (_,_) => { timer.Stop(); if (busy) pendingRefresh = true; else await RefreshAsync(); };
        timer.Start();
    }
    private void ShowStatus() {
        if (exiting) return;
        if (form is null || form.IsDisposed) form = new StatusWindow(artwork, RefreshAsync, CommandAsync, RequestExit);
        Render(); form.ShowPrinters(); form.Show();
        if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal;
        form.Activate();
    }
    private void RequestExit() {
        exiting = true; timer.Stop(); if (!busy) ExitThread(); else Render();
    }
    private void Render() {
        var status = exiting ? "Exiting after current operation" : busy ? activity : result;
        icon.Text = "PrintTray — " + status; sync.Enabled = !busy && !exiting;
        if (form is { IsDisposed: false }) form.UpdateStatus(status, completed, report, sync.Enabled);
    }
    private static string? Record(string message) {
        try { PrinterHistory.Append(message); return null; }
        catch (Exception ex) { return "Could not write printer history: " + ex.Message; }
    }
    private static SyncReport Capture() {
        SyncReport snapshot;
        try { snapshot = SyncReport.Capture(Settings.AfterRead,
                () => new DiskStore(Path.Combine(ApplicationData.Current.LocalFolder.Path, "SchoolPrint")), new NativePort()); }
        catch (Exception ex) { snapshot = new(null, null, [ex.Message], true); }
        var message = snapshot.Attention ? "Refresh needs attention" : "Refresh complete";
        string? error = null;
        // The history store retains 200 events. Do not rewrite it for already expired events.
        foreach (var detail in snapshot.Diagnostics.TakeLast(199)) {
            error = Record(detail); if (error is not null) break;
        }
        error ??= Record($"{message}. Assigned: {snapshot.Assigned?.Count.ToString() ?? "unknown"}; Windows connections: {snapshot.Observed?.Count.ToString() ?? "unknown"}.");
        return error is null ? snapshot : snapshot with { Attention = true, Diagnostics = [..snapshot.Diagnostics, error] };
    }
    private async Task RefreshAsync() {
        if (busy || exiting) return;
        busy = true; activity = "Refreshing printers…"; timer.Stop(); Render();
        try {
            report = await Task.Run(Capture);
            completed = DateTimeOffset.Now;
            result = report.Diagnostics.LastOrDefault()?.StartsWith("Could not write printer history:", StringComparison.Ordinal) == true
                ? "Refresh history unavailable" : report.Attention ? "Refresh needs attention" : "Refresh complete";
        } finally {
            busy = false; Render();
            if (exiting) ExitThread(); else { timer.Interval = 15 * 60 * 1000; timer.Start(); }
        }
    }
    private async Task CommandAsync(string path, bool reinstall) {
        if (busy || exiting || report is null) return;
        busy = true; activity = reinstall ? "Reinstalling printer…" : "Installing printer…"; Render();
        try {
            var outcome = await Task.Run(() => {
                string message; bool failed = false;
                try { message = PrinterCommands.Run(path, reinstall); }
                catch (Exception ex) { failed = true; message = path + ": " + ex.Message; }
                var issues = new List<string>();
                // The command service records its own outcome, including partial failures.
                IReadOnlyList<string>? observed = null;
                try { observed = new NativePort().List().ToArray(); }
                catch (Exception ex) {
                    var issue = "Windows connections unavailable: " + ex.Message; issues.Add(issue);
                    if (Record(issue) is string logError) issues.Add(logError);
                }
                return (message, failed, issues, observed);
            });
            // Reobserve, do not implicitly start another mutating sync after an action or failure.
            report = report with { Observed = outcome.observed, Diagnostics = [outcome.message, ..outcome.issues], Attention = outcome.failed || outcome.issues.Count != 0 };
            result = report.Attention ? "Printer action needs attention" : "Printer action complete";
            if (!exiting && form is { IsDisposed: false } && report.Attention)
                MessageBox.Show(form, string.Join(Environment.NewLine, report.Diagnostics), "PrintTray", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        } finally {
            busy = false; Render();
            if (exiting) ExitThread(); else if (pendingRefresh) { pendingRefresh = false; await RefreshAsync(); }
        }
    }
    protected override void Dispose(bool disposing) {
        if (disposing) { timer.Dispose(); icon.Visible = false; icon.Dispose(); menu.Dispose(); form?.Dispose(); artwork.Dispose(); }
        base.Dispose(disposing);
    }
}
