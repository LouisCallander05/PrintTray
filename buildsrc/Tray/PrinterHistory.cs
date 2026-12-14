using System.Globalization;
using System.Text;
using Windows.Storage;
namespace SchoolPrint;

internal static class PrinterHistory
{
    private const int Entries = 200, MessageChars = 640, MaxBytes = 512 * 1024;
    private static readonly object Gate = new();
    private static string FileName => Path.Combine(ApplicationData.Current.LocalFolder.Path, "SchoolPrint", "printer-history.log");

    internal static void Append(string message)
    {
        // One timestamped physical line per event, even for multiline Windows exceptions.
        var text = new string(message.Take(MessageChars).Select(c => char.IsControl(c) || c is '\u2028' or '\u2029' ? ' ' : c).ToArray());
        var entry = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture) + " " + text;
        lock (Gate) {
            string file = FileName; Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            var lines = ReadLines(file).TakeLast(Entries - 1).Append(entry);
            // Same directory, atomic replace; a crash cannot truncate the previous history.
            string temp = file + ".tmp";
            try { File.WriteAllLines(temp, lines, new UTF8Encoding(false)); File.Move(temp, file, true); }
            finally { File.Delete(temp); }
        }
    }

    internal static string Read()
    {
        lock (Gate) return string.Join(Environment.NewLine, ReadLines(FileName));
    }

    private static string[] ReadLines(string file)
    {
        try {
            using var stream = File.OpenRead(file);
            if (stream.Length > MaxBytes) throw new InvalidDataException("Printer history exceeds its safety limit.");
            using var reader = new StreamReader(stream);
            var lines = new Queue<string>();
            while (reader.ReadLine() is string line) {
                if (lines.Count == Entries) lines.Dequeue();
                lines.Enqueue(line.Length <= MessageChars + 40 ? line : line[..(MessageChars + 40)]);
            }
            return lines.ToArray();
        } catch (FileNotFoundException) { return []; }
          catch (DirectoryNotFoundException) { return []; }
    }
}
