namespace SchoolPrint;

internal sealed class StatusWindow : Form
{
    private static readonly Color Ink = Color.FromArgb(32,50,69), Accent = Color.FromArgb(19,124,131),
        Workspace = Color.FromArgb(238,242,243), Selected = Color.FromArgb(17,34,50);
    private readonly Func<string,bool,Task> command;
    private readonly LinkLabel refresh = Link("&Refresh"), exit = Link("E&xit PrintTray");
    private readonly Label title = new() { AutoSize = true, Anchor = AnchorStyles.Left }, status = new() { AutoSize = true, Anchor = AnchorStyles.Left };
    private readonly TextBox search = new() { PlaceholderText = "Search printers", AccessibleName = "Search by printer name or UNC", BorderStyle = BorderStyle.None, Dock = DockStyle.Fill, Margin = Padding.Empty };
    private readonly Panel searchBox = new() { Anchor = AnchorStyles.Right, Width = 190, Height = 29, Padding = new Padding(4,4,4,2) };
    private readonly Button printers = new() { Text = "&My printers" }, logs = new() { Text = "&Logs" };
    private readonly RichTextBox history = new() { ReadOnly = true, BorderStyle = BorderStyle.None, BackColor = Color.White, DetectUrls = false, ScrollBars = RichTextBoxScrollBars.Vertical, Dock = DockStyle.Fill, AccessibleName = "Printer activity history" };
    private readonly Label empty = new() { AutoSize = true, Anchor = AnchorStyles.Top, TextAlign = ContentAlignment.MiddleCenter, AccessibleName = "Assignment status" };
    private readonly TableLayoutPanel blank = Table(1,4), logPane = Table(1,2);
    private static LinkLabel Link(string text) => new() { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, LinkColor = Accent, ActiveLinkColor = Ink, VisitedLinkColor = Accent };
    private static TableLayoutPanel Table(int cols,int rows) => new() { ColumnCount = cols, RowCount = rows, Dock = DockStyle.Fill, Margin = Padding.Empty };
    private readonly TextBox path = new() { ReadOnly = true, Dock = DockStyle.Fill, AccessibleName = "Selected full printer path", BackColor = Color.White };
    private readonly DataGridView grid = new() {
        Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
        AllowUserToResizeRows = false, RowHeadersVisible = false, BackgroundColor = Color.White, BorderStyle = BorderStyle.None,
        MultiSelect = false, AccessibleName = "Assigned printers", AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.DisplayedCells,
        ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
        ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableWithoutHeaderText
    };
    private readonly TableLayoutPanel list = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
    private readonly ContextMenuStrip more = new();
    private readonly Font heading, messageFace;
    private readonly Bitmap mark, lockup;
    private bool showLogs, initialized, viewSelected;
    private int logVersion;
    private SyncReport? displayed;
    private PrinterRow? menuRow;

    internal StatusWindow(Icon artwork, Func<Task> refreshPrinters, Func<string,bool,Task> run, Action requestExit) {
        SuspendLayout(); // Assemble the complete 96-DPI tree before WinForms scales it.
        command = run; Text = "PrintTray"; Icon = artwork; StartPosition = FormStartPosition.CenterScreen;
        AutoScaleDimensions = new SizeF(96,96); AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Color.White; ForeColor = Ink; ClientSize = new Size(920,540); MinimumSize = new Size(680,360);
        heading = new Font(Font.FontFamily, 16, FontStyle.Bold);
        messageFace = new Font(Font.FontFamily, 13); empty.Font = messageFace;
        using var large = new Icon(artwork, 128, 128); mark = large.ToBitmap();
        var root = Table(2,1); root.ColumnStyles.Add(new(SizeType.AutoSize)); root.ColumnStyles.Add(new(SizeType.Percent,100)); root.RowStyles.Add(new(SizeType.Percent,100));
        var rail = Table(1,4); rail.BackColor = Ink; rail.MinimumSize = new Size(162,0); rail.AutoSize = true;
        rail.ColumnStyles.Add(new(SizeType.Percent,100));
        using var brandStream = typeof(StatusWindow).Assembly.GetManifestResourceStream("PrintTray.Reverse.png")
            ?? throw new InvalidDataException("PrintTray signature is missing.");
        using var signature = new Bitmap(brandStream); lockup = new Bitmap(signature);
        var brand = new PictureBox { Image = lockup, Size = new Size(136,32), SizeMode = PictureBoxSizeMode.Zoom,
            Anchor = AnchorStyles.Left, Margin = new Padding(13,0,13,0), AccessibleName = "PrintTray" };
        rail.Controls.Add(brand,0,0); rail.RowStyles.Add(new(SizeType.Absolute,84));
        foreach (var nav in new[] { printers, logs }) {
            nav.Dock = DockStyle.Fill; nav.Margin = Padding.Empty; nav.Padding = new Padding(37,0,8,0);
            nav.TextAlign = ContentAlignment.MiddleLeft; nav.FlatStyle = FlatStyle.Flat; nav.FlatAppearance.BorderSize = 0;
            nav.ForeColor = Color.White; nav.UseVisualStyleBackColor = false; nav.FlatAppearance.MouseOverBackColor = Color.FromArgb(44,66,87);
            nav.Paint += (_,e) => PaintNav(nav,e.Graphics,nav == printers,nav == (showLogs ? logs : printers));
            rail.RowStyles.Add(new(SizeType.Absolute,39)); rail.Controls.Add(nav,0,nav == printers ? 1 : 2);
        }
        rail.RowStyles.Add(new(SizeType.Percent,100));
        printers.Click += (_,_) => ShowPrinters(); logs.Click += (_,_) => SelectView(true);
        var pane = Table(1,2); pane.RowStyles.Add(new(SizeType.Absolute,84)); pane.RowStyles.Add(new(SizeType.Percent,100));
        var header = Table(3,1); header.BackColor = Color.White; header.Padding = new Padding(20,0,20,0);
        header.ColumnStyles.Add(new(SizeType.AutoSize)); header.ColumnStyles.Add(new(SizeType.AutoSize)); header.ColumnStyles.Add(new(SizeType.Percent,100));
        title.Font = heading; title.Margin = new Padding(0,0,12,0); header.Controls.Add(title,0,0); header.Controls.Add(refresh,1,0);
        refresh.LinkClicked += async (_,_) => await refreshPrinters();
        searchBox.Controls.Add(search); searchBox.Paint += (_,e) => e.Graphics.DrawLine(SystemPens.ControlDark,0,searchBox.Height-1,searchBox.Width,searchBox.Height-1);
        search.TextChanged += (_,_) => PopulateRows(); header.Controls.Add(searchBox,2,0); pane.Controls.Add(header,0,0);
        var body = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Workspace };
        blank.RowStyles.Add(new(SizeType.Percent,20)); blank.RowStyles.Add(new(SizeType.AutoSize)); blank.RowStyles.Add(new(SizeType.AutoSize)); blank.RowStyles.Add(new(SizeType.Percent,80));
        blank.Controls.Add(new PictureBox { Image = mark, Size = new Size(42,42), SizeMode = PictureBoxSizeMode.Zoom, Anchor = AnchorStyles.Top, Margin = new Padding(0,0,0,16) },0,1);
        blank.Controls.Add(empty,0,2);
        list.Padding = new Padding(16); list.ColumnStyles.Add(new(SizeType.Percent,100)); list.RowStyles.Add(new(SizeType.Percent,100)); list.RowStyles.Add(new(SizeType.AutoSize));
        list.Controls.Add(grid,0,0); list.Controls.Add(path,0,1);
        logPane.Padding = new Padding(16); logPane.RowStyles.Add(new(SizeType.Percent,100)); logPane.RowStyles.Add(new(SizeType.AutoSize));
        var footer = Table(2,1); footer.AutoSize = true; footer.ColumnStyles.Add(new(SizeType.Percent,100)); footer.ColumnStyles.Add(new(SizeType.AutoSize));
        footer.Controls.Add(status,0,0); footer.Controls.Add(exit,1,0); exit.LinkClicked += (_,_) => requestExit();
        logPane.Controls.Add(history,0,0); logPane.Controls.Add(footer,0,1);
        body.Controls.AddRange([list,blank,logPane]); pane.Controls.Add(body,0,1);
        root.Controls.Add(rail,0,0); root.Controls.Add(pane,1,0); Controls.Add(root);
        grid.DefaultCellStyle.Padding = new Padding(4,3,4,3);
        grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(218,236,236); grid.DefaultCellStyle.SelectionForeColor = Ink;
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Printer path", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
            DefaultCellStyle = new DataGridViewCellStyle { WrapMode = DataGridViewTriState.True }, SortMode = DataGridViewColumnSortMode.NotSortable });
        foreach (var caption in new[] { "Status", "Actions" })
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = caption, AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells, SortMode = DataGridViewColumnSortMode.NotSortable });
        grid.CurrentCellChanged += (_,_) => path.Text = (grid.CurrentRow?.Tag as PrinterRow)?.Path ?? "";
        grid.CellContentClick += async (_,e) => {
            if (!refresh.Enabled || e.RowIndex < 0 || grid.Rows[e.RowIndex].Tag is not PrinterRow row) return;
            if (e.ColumnIndex == 1 && row.State == ConnectionState.Missing) await command(row.Path,false);
            else if (e.ColumnIndex == 2 && row.State == ConnectionState.Installed) {
                menuRow = row; var cell = grid.GetCellDisplayRectangle(2,e.RowIndex,true); more.Show(grid,new Point(cell.Left,cell.Bottom));
            }
        };
        more.Items.Add("&Reinstall…", null, async (_,_) => {
            if (!refresh.Enabled || menuRow is not { State: ConnectionState.Installed } row) return;
            var snapshot = displayed;
            if (MessageBox.Show(this, $"Remove and reconnect this printer?\n\n{row.Path}", "Reinstall printer — PrintTray", MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes && refresh.Enabled && ReferenceEquals(displayed,snapshot))
                await command(row.Path,true);
        });
        ShowPrinters();
        ResumeLayout(true);
    }
    internal void ShowPrinters() => SelectView(false);
    private void SelectView(bool toLogs) {
        if (viewSelected && showLogs == toLogs) {
            if (toLogs) _ = LoadHistoryAsync();
            return;
        }
        viewSelected = true; showLogs = toLogs; title.Text = toLogs ? "Logs" : "My printers";
        printers.BackColor = toLogs ? Ink : Selected; logs.BackColor = toLogs ? Selected : Ink;
        printers.Invalidate(); logs.Invalidate(); searchBox.Visible = refresh.Visible = !toLogs;
        PresentBody();
        if (toLogs) _ = LoadHistoryAsync(); else logVersion++;
    }
    private void PresentBody() {
        list.Visible = !showLogs && grid.Rows.Count != 0;
        blank.Visible = !showLogs && grid.Rows.Count == 0; logPane.Visible = showLogs;
    }
    private async Task LoadHistoryAsync() {
        int version = ++logVersion; string text;
        try { text = await Task.Run(PrinterHistory.Read); if (string.IsNullOrWhiteSpace(text)) text = "No activity recorded yet."; }
        catch (Exception ex) { text = "Printer history is unavailable: " + ex.Message; }
        if (IsDisposed || version != logVersion) return;
        history.Text = text; history.SelectionStart = text.Length; history.ScrollToCaret();
    }
    internal void UpdateStatus(string label, DateTimeOffset? completed, SyncReport? report, bool available) {
        refresh.Enabled = grid.Enabled = available; status.Text = label + (completed is null ? "" : $"   ·   Last refresh: {completed.Value.LocalDateTime:g}");
        if (!available) { more.Close(); menuRow = null; }
        if (initialized && ReferenceEquals(report,displayed)) return;
        initialized = true; displayed = report; PopulateRows();
        if (showLogs) _ = LoadHistoryAsync();
    }
    private void PopulateRows() {
        more.Close(); menuRow = null; grid.Rows.Clear(); var report = displayed;
        foreach (var row in StatusRows.Build(report?.Assigned,report?.Observed,search.Text)) {
            var data = new DataGridViewRow(); data.CreateCells(grid); data.Tag = row; data.Cells[0].Value = row.Path; data.Cells[0].ToolTipText = row.Path;
            if (row.State == ConnectionState.Missing) data.Cells[1] = new DataGridViewButtonCell { Value = "Install", ToolTipText = "Install " + row.Path };
            else data.Cells[1].Value = row.State.ToString();
            if (row.State == ConnectionState.Installed) data.Cells[2] = new DataGridViewButtonCell { Value = "…", ToolTipText = "More actions for " + row.Path };
            grid.Rows.Add(data);
        }
        path.Text = (grid.CurrentRow?.Tag as PrinterRow)?.Path ?? "";
        empty.Text = report is null ? "Waiting for the first refresh." : report.Assigned is null ? "Printer assignments are unavailable; see Logs for details." :
            report.Assigned.Count == 0 ? "No printers assigned." : "No printers match your search.";
        PresentBody();
    }
    // Draw simple outline glyphs in logical units; button text, focus and hit target remain native.
    private static void PaintNav(Button b,Graphics g,bool printer,bool active) {
        var saved = g.Save();
        try {
            float scale = b.DeviceDpi / 96f; g.ScaleTransform(scale,scale);
            if (active) { using var stripe = new SolidBrush(Accent); g.FillRectangle(stripe,0,0,3,b.Height/scale); }
            g.TranslateTransform(13,(b.Height/scale-16)/2); g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var pen = new Pen(Color.FromArgb(207,220,229),1.5f);
            if (printer) { g.DrawRectangle(pen,3,1,10,5); g.DrawRectangle(pen,1,6,14,7); g.DrawRectangle(pen,4,10,8,5); }
            else { g.DrawRectangle(pen,2,1,12,14); foreach (var y in new[]{5,8,11}) g.DrawLine(pen,5,y,11,y); }
        } finally { g.Restore(saved); }
    }
    protected override void Dispose(bool disposing) {
        base.Dispose(disposing);
        if (disposing) { more.Dispose(); mark.Dispose(); heading.Dispose(); lockup.Dispose(); messageFace.Dispose(); }
    }
}
