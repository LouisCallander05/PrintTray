using System.Globalization;
using Windows.Storage;
using SchoolPrint;
internal static class HistoryChecks
{
    internal static void Run(string dir) {
        ApplicationData.Current.LocalFolder.Path = dir;
        if (PrinterHistory.Read() != "") throw new Exception("leaked history from another storage root");
        for (int i=0;i<205;i++) PrinterHistory.Append($"event{i:D3}:"+new string('界',800));
        PrinterHistory.Append("last\nsecond\r\nline\0\u2028");
        var lines = PrinterHistory.Read().Split(Environment.NewLine);
        if (lines.Length != 200 || !lines[0].Contains("event006") || !lines[^1].Contains("last second  line")) throw new Exception("history retention or line injection");
        foreach (var line in lines) {
            if (!DateTimeOffset.TryParseExact(line.Split(' ')[0],"O",CultureInfo.InvariantCulture,DateTimeStyles.None,out var ts) || ts.Offset!=TimeSpan.Zero || line.Length>680) throw new Exception("unbounded or untimestamped history entry");
        }
        var files = Directory.GetFiles(dir,"*", SearchOption.AllDirectories);
        if (files.Length!=1 || File.ReadAllLines(files[0]).Length!=200 || new FileInfo(files[0]).Length>512*1024) throw new Exception("on-disk retention");
        Console.WriteLine("PASS persisted per-user history: UTC timestamps, bounded entries and size, newline sanitization, scope isolation");
    }
}
