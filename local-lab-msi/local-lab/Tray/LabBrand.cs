namespace SchoolPrint;

internal static class LabBrand
{
    private static readonly Color Paper = ColorTranslator.FromHtml("#FAF8F4");
    private static readonly Color Ink = ColorTranslator.FromHtml("#20233A");
    private static readonly Color Iris = ColorTranslator.FromHtml("#6658D9");
    private static readonly Color Apricot = ColorTranslator.FromHtml("#FFAB78");

    internal static Icon LoadIcon()
    {
        using var stream = typeof(LabBrand).Assembly.GetManifestResourceStream("PrintTray.ico")
            ?? throw new InvalidOperationException("The PrintTray icon is missing from this build.");
        using var source = new Icon(stream);
        return (Icon)source.Clone();
    }

    internal static void Frame(Form form, Icon icon)
    {
        form.Icon = icon;
        form.BackColor = SystemInformation.HighContrast ? SystemColors.Window : Paper;
        form.ForeColor = SystemInformation.HighContrast ? SystemColors.WindowText : Ink;
        form.Padding = new Padding(16);
    }

    internal static void Status(TextBox text)
    {
        text.BackColor = SystemInformation.HighContrast ? SystemColors.Window : Paper;
        text.ForeColor = SystemInformation.HighContrast ? SystemColors.WindowText : Ink;
        text.BorderStyle = BorderStyle.FixedSingle;
    }

    internal static void Action(Button button, bool caution)
    {
        button.AutoSize = true;
        button.Padding = new Padding(8, 4, 8, 4);
        if (SystemInformation.HighContrast) return;
        button.FlatStyle = FlatStyle.Flat;
        button.BackColor = caution ? Apricot : Iris;
        button.ForeColor = caution ? Ink : Color.White;
        button.FlatAppearance.BorderColor = caution ? Ink : Iris;
    }
}
