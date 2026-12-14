namespace SchoolPrint;

internal static class PrinterSearch
{
    internal static IEnumerable<PrinterRow> Filter(IEnumerable<PrinterRow> rows,string query){
        var text=query.Trim();
        return rows.Where(row=>row.Unc.Contains(text,StringComparison.OrdinalIgnoreCase));
    }
}
