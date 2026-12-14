using System.Text;
namespace SchoolPrint;

internal sealed class SetupRequired(string message):IOException(message);

internal static class Settings
{
    internal static readonly string PrinterFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SchoolPrint-LocalLab","config","lab-printers.txt");
    internal static void EnsurePrinterFile() {
        Directory.CreateDirectory(Path.GetDirectoryName(PrinterFile)!);
        try { using var f=new FileStream(PrinterFile,FileMode.CreateNew,FileAccess.Write,FileShare.None); }
        catch(IOException) when(File.Exists(PrinterFile)) { /* Never replace an existing user's list. */ }
    }
    internal static T AfterRead<T>(Func<IReadOnlyDictionary<string,string>, T> reconcile) => ReadFile(PrinterFile,reconcile);

    internal static T ReadFile<T>(string path,Func<IReadOnlyDictionary<string,string>, T> reconcile)
    {
        using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(file.Length==0) throw new SetupRequired("The printer list is empty.");
        if(file.Length>65536) throw new InvalidDataException("Missing printer list or list too large; nothing applied.");
        var bytes=new byte[(int)file.Length]; file.ReadExactly(bytes);
        if(file.ReadByte()!=-1) throw new IOException("Printer list changed during read; nothing applied.");
        int offset=bytes.AsSpan().StartsWith(Encoding.UTF8.GetPreamble()) ? 3 : 0;
        string text=new UTF8Encoding(false,true).GetString(bytes,offset,bytes.Length-offset);
        if(string.IsNullOrWhiteSpace(text)) throw new SetupRequired("Blank printer list; nothing applied. Use the withdrawal menu to remove lab claims.");
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var lines=new StringReader(text);
        while(lines.ReadLine() is string line) {
            if(string.IsNullOrWhiteSpace(line)) continue;
            if(line.StartsWith(@"\\replace-me.invalid\",StringComparison.OrdinalIgnoreCase)) throw new SetupRequired("Replace every sample server and queue with an authorised lab UNC first.");
            if(!seen.Add(line)) throw new InvalidDataException("Duplicate printer path; nothing applied.");
            Guard.Unc(line); // reject JSON or other non-UNC input before the core or spooler is reached
        }
        return reconcile(new Dictionary<string,string>{{"Printers-LocalLab",text}});
    }
}