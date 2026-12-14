using System.Drawing.Drawing2D;
namespace SchoolPrint;

internal sealed class LabWindow : Form
{
    private static bool HC=>SystemInformation.HighContrast;
    private static Color Navy=>HC?SystemColors.Control:Color.FromArgb(29,47,65);
    private static Color Pane=>HC?SystemColors.Window:Color.FromArgb(236,241,244);
    internal readonly Button Printers=new(){Text="My printers"}, Logs=new(){Text="Logs"}, Reload=new(){Text="Refresh",AccessibleName="Refresh printers"}, Overflow=new(){Text="…",AccessibleName="More: lab tools and Exit"};
    internal readonly Label Heading=new(){AutoSize=true}, StateTitle=new(){AutoSize=true}, Detail=new(){AutoSize=true};
    internal readonly TextBox Search=new(){AccessibleName="Search printers by share or path",PlaceholderText="Search printers",BorderStyle=BorderStyle.None};
    internal readonly ContextMenuStrip Tools=new(){ShowImageMargin=false};
    internal readonly RichTextBox History=new(){AccessibleName="Operation log",ReadOnly=true,WordWrap=false,DetectUrls=false,BorderStyle=BorderStyle.None,BackColor=SystemColors.Window,ScrollBars=RichTextBoxScrollBars.Both};
    private readonly Panel searchField=new();
    private readonly TableLayoutPanel state=Table("Setup",1,5);
    private readonly ToolTip hints=new();
    private readonly Font wordFont,headingFont,linkFont;
    private readonly Bitmap brandArt;
    private bool logs;
    private PrinterRow[] assigned=[];
    internal int AssignedCount=>assigned.Length;
    internal readonly DataGridView Grid = new(){Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.AllCells,SelectionMode=DataGridViewSelectionMode.FullRowSelect,ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.AutoSize,BorderStyle=BorderStyle.None,BackgroundColor=SystemColors.Window,AllowUserToResizeRows=false};
    // Dock layout normally skips invisible children. Lay out every page on each body resize,
    // so the first click after resizing isn't also the first resize of the incoming page.
    private sealed class PageStack : Panel {
        protected override void OnLayout(LayoutEventArgs e){
            base.OnLayout(e);
            foreach(Control page in Controls)if(page.Bounds!=ClientRectangle){page.Bounds=ClientRectangle;page.PerformLayout();}
        }
        internal void Select(Control active){
            SuspendLayout();
            try{foreach(Control page in Controls)page.Visible=ReferenceEquals(page,active);}
            finally{ResumeLayout(true);}
            active.PerformLayout();
        }
    }
    private readonly PageStack body=new(){Name="PageArea",Dock=DockStyle.Fill,Margin=Padding.Empty};


    private static TableLayoutPanel Table(string name,int columns,int rows)=>new(){Name=name,ColumnCount=columns,RowCount=rows,Dock=DockStyle.Fill,Margin=Padding.Empty};
    private static void Flat(Button b){b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.Margin=Padding.Empty;b.UseVisualStyleBackColor=false;}
    internal LabWindow(Icon brand){
        SuspendLayout();AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
        Text="PrintTray Local Lab 1.4.0";StartPosition=FormStartPosition.CenterScreen;ClientSize=new(900,530);
        LabBrand.Frame(this,brand);Padding=Padding.Empty;BackColor=SystemColors.Window;ForeColor=SystemColors.WindowText;
        wordFont=new(Font.FontFamily,12,FontStyle.Bold);headingFont=new(Font.FontFamily,13,FontStyle.Bold);linkFont=new(Font,FontStyle.Underline);
        using(var stream=typeof(LabBrand).Assembly.GetManifestResourceStream("PrintTray.ico"))using(var hi=new Icon(stream!,128,128))brandArt=hi.ToBitmap();
        var shell=Table("Shell",2,1);shell.ColumnStyles.Add(new(SizeType.Percent,17));shell.ColumnStyles.Add(new(SizeType.Percent,83));shell.RowStyles.Add(new(SizeType.Percent,100));
        var rail=Table("Navigation",1,4);rail.BackColor=Navy;rail.ColumnStyles.Add(new(SizeType.Percent,100));
        foreach(int h in new[]{76,37,37})rail.RowStyles.Add(new(SizeType.Absolute,h));rail.RowStyles.Add(new(SizeType.Percent,100));
        var badge=Table("Brand",2,1);badge.Padding=new(6,0,0,0);badge.ColumnStyles.Add(new(SizeType.Absolute,25));badge.ColumnStyles.Add(new(SizeType.Percent,100));badge.RowStyles.Add(new(SizeType.Percent,100));
        badge.Controls.Add(new PictureBox{Name="BrandIcon",Image=brandArt,SizeMode=PictureBoxSizeMode.Zoom,Size=new(24,24),Anchor=AnchorStyles.None,Margin=Padding.Empty},0,0);
        badge.Controls.Add(new Label{Text="PrintTray",AutoSize=true,Font=wordFont,Anchor=AnchorStyles.Left,Margin=Padding.Empty,ForeColor=HC?SystemColors.ControlText:Color.White},1,0);rail.Controls.Add(badge,0,0);
        foreach(var b in new[]{Printers,Logs}){Flat(b);b.Dock=DockStyle.Fill;b.Padding=new(30,0,0,0);b.TextAlign=ContentAlignment.MiddleLeft;b.Paint+=PaintNav;rail.Controls.Add(b,0,b==Printers?1:2);}
        shell.Controls.Add(rail,0,0);
        var main=Table("Workspace",1,2);main.ColumnStyles.Add(new(SizeType.Percent,100));main.RowStyles.Add(new(SizeType.Absolute,76));main.RowStyles.Add(new(SizeType.Percent,100));shell.Controls.Add(main,1,0);
        var head=Table("Header",5,1);head.Padding=new(16,0,10,0);head.RowStyles.Add(new(SizeType.Percent,100));
        head.ColumnStyles.Add(new(SizeType.AutoSize));head.ColumnStyles.Add(new(SizeType.AutoSize));head.ColumnStyles.Add(new(SizeType.Percent,100));head.ColumnStyles.Add(new(SizeType.Absolute,160));head.ColumnStyles.Add(new(SizeType.AutoSize));
        Heading.Font=headingFont;Heading.Margin=Padding.Empty;Heading.Anchor=AnchorStyles.Left;head.Controls.Add(Heading,0,0);
        Flat(Reload);Reload.AutoSize=true;Reload.AutoSizeMode=AutoSizeMode.GrowAndShrink;Reload.Font=linkFont;Reload.ForeColor=HC?SystemColors.HotTrack:Color.FromArgb(50,73,159);Reload.Margin=new(8,0,0,0);Reload.Anchor=AnchorStyles.Left;head.Controls.Add(Reload,1,0);
        searchField.Anchor=AnchorStyles.Left|AnchorStyles.Right;searchField.Height=30;searchField.Padding=new(4,4,4,0);Search.Dock=DockStyle.Top;searchField.Controls.Add(Search);
        searchField.Paint+=(_,e)=>{using var pen=new Pen(SystemColors.GrayText);e.Graphics.DrawLine(pen,0,searchField.Height-1,searchField.Width,searchField.Height-1);};head.Controls.Add(searchField,3,0);
        Search.TextChanged+=(_,_)=>Filter();Search.KeyDown+=(_,e)=>{if(e.KeyCode==Keys.Escape){Search.Clear();e.SuppressKeyPress=true;}};
        Flat(Overflow);Overflow.Size=new(34,32);Overflow.Anchor=AnchorStyles.None;hints.SetToolTip(Overflow,"More: lab tools and Exit");Overflow.Click+=(_,_)=>Tools.Show(Overflow,new Point(0,Overflow.Height));head.Controls.Add(Overflow,4,0);
        main.Controls.Add(head,0,0);main.Controls.Add(body,0,1);
        state.BackColor=Pane;state.Padding=new(12,0,12,0);state.ColumnStyles.Add(new(SizeType.Percent,100));state.RowStyles.Add(new(SizeType.Percent,40));
        for(int i=0;i<3;i++)state.RowStyles.Add(new(SizeType.AutoSize));state.RowStyles.Add(new(SizeType.Percent,60));
        var mark=new PictureBox{Name="PrinterMark",Size=new(40,40),Anchor=AnchorStyles.None,Margin=new(0,0,0,14)};mark.Paint+=(_,e)=>DrawPrinter(e.Graphics,mark.ClientRectangle,HC?SystemColors.WindowText:Navy);state.Controls.Add(mark,0,1);
        StateTitle.Font=new Font(Font.FontFamily,13,FontStyle.Regular);StateTitle.Anchor=AnchorStyles.None;StateTitle.Margin=Padding.Empty;state.Controls.Add(StateTitle,0,2);
        Detail.Anchor=AnchorStyles.None;Detail.Margin=new(0,5,0,0);Detail.ForeColor=HC?SystemColors.WindowText:Color.FromArgb(72,90,106);state.Controls.Add(Detail,0,3);
        foreach(var page in new Control[]{Grid,state,History}){page.Dock=DockStyle.None;body.Controls.Add(page);}Grid.AccessibleName="Assigned printers";Grid.BackgroundColor=Pane;
        Grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="Assigned printer (full UNC)",AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill,DefaultCellStyle=new(){WrapMode=DataGridViewTriState.True},SortMode=DataGridViewColumnSortMode.NotSortable});
        foreach(var name in new[]{"Status / action","More"})Grid.Columns.Add(new DataGridViewButtonColumn{HeaderText=name,AutoSizeMode=DataGridViewAutoSizeColumnMode.AllCells});
        Grid.ColumnHeadersDefaultCellStyle.WrapMode=DataGridViewTriState.False;
        Controls.Add(shell);SetState("Reading printers…", "");SelectPage(false);ResumeLayout(true);
    }
    private static void DrawPrinter(Graphics g,Rectangle bounds,Color ink){
        var saved=g.Save();g.TranslateTransform(bounds.X,bounds.Y);g.ScaleTransform(bounds.Width/32f,bounds.Height/32f);g.SmoothingMode=SmoothingMode.AntiAlias;
        using var p=new Pen(ink,2){LineJoin=LineJoin.Round};g.DrawRectangle(p,8,3,16,8);g.DrawRectangle(p,3,11,26,13);g.DrawRectangle(p,8,20,16,9);g.DrawLine(p,21,15,25,15);g.Restore(saved);
    }
    private void PaintNav(object? sender,PaintEventArgs e){
        var b=(Button)sender!;int d=b.LogicalToDeviceUnits(16),x=b.LogicalToDeviceUnits(10),y=(b.Height-d)/2;
        if(b==(logs?Logs:Printers)){using var brush=new SolidBrush(HC?SystemColors.HighlightText:Color.FromArgb(149,187,255));e.Graphics.FillRectangle(brush,0,0,b.LogicalToDeviceUnits(3),b.Height);}
        if(b==Printers)DrawPrinter(e.Graphics,new Rectangle(x,y,d,d),b.ForeColor);
        else{using var pen=new Pen(b.ForeColor,Math.Max(1,d/13));e.Graphics.DrawRectangle(pen,x+2,y+1,d-4,d-2);for(int n=1;n<=3;n++)e.Graphics.DrawLine(pen,x+d/3,y+n*d/4,x+d*2/3,y+n*d/4);}
    }
    protected override void OnLoad(EventArgs e){
        var work=Screen.FromControl(this).WorkingArea;
        var min=SizeFromClientSize(LogicalToDeviceUnits(new Size(630,390)));
        MinimumSize=new Size(Math.Min(min.Width,work.Width),Math.Min(min.Height,work.Height));
        Size=new Size(Math.Min(Width,work.Width),Math.Min(Height,work.Height));
        base.OnLoad(e);
    }
    internal void SetState(string title,string detail){assigned=[];Grid.Rows.Clear();StateTitle.Text=title;Detail.Text=detail;DisplayBody();}
    internal void SetRows(PrinterRow[] list){assigned=list;if(list.Length==0){SetState("No assigned printers","Add authorised shares to lab-printers.txt, then refresh.");return;}Filter();}
    private void Filter(){
        if(assigned.Length==0)return;
        Grid.Rows.Clear();foreach(var r in PrinterSearch.Filter(assigned,Search.Text)){
            var row=Grid.Rows[Grid.Rows.Add(r.Unc,r.Installed?"Installed":"Install","…")];row.Tag=r;
            if(r.Installed)row.Cells[1]=new DataGridViewTextBoxCell{Value="Installed"};row.Cells[0].ToolTipText=r.Unc;row.Cells[2].ToolTipText="More actions for "+r.Unc;
        }
        if(Grid.Rows.Count==0){StateTitle.Text="No matching printers";Detail.Text="Try another share or server name.";}DisplayBody();
    }
    internal void SelectPage(bool showLogs){logs=showLogs;Heading.Text=logs?"Logs":"My printers";searchField.Visible=!logs;
        foreach(var b in new[]{Printers,Logs}){bool active=b==(logs?Logs:Printers);b.BackColor=active?(HC?SystemColors.Highlight:Color.FromArgb(13,29,44)):Navy;b.ForeColor=HC?(active?SystemColors.HighlightText:SystemColors.ControlText):Color.White;b.AccessibleDescription=active?"Current page":null;b.Invalidate();}DisplayBody();}
    internal void DisplayBody()=>body.Select(logs?History:Grid.Rows.Count>0?Grid:state);
    internal void InspectGridHeader()=>body.Select(Grid);
    protected override void Dispose(bool disposing){if(disposing){Tools.Dispose();hints.Dispose();brandArt.Dispose();wordFont.Dispose();headingFont.Dispose();linkFont.Dispose();StateTitle.Font.Dispose();}base.Dispose(disposing);}
}
