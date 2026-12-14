using System.Text.Json;
using System.Text.RegularExpressions;
namespace SchoolPrint;

internal static partial class PolicyInput
{
    internal static bool ValidKey(string key) => key.Length <= 256 && key.StartsWith("Printers-",StringComparison.OrdinalIgnoreCase)
        && !string.IsNullOrWhiteSpace(key[9..]) && key.Trim()==key && !key.Any(char.IsControl);

    [GeneratedRegex(@"\A[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])?\z",RegexOptions.CultureInvariant)]
    private static partial Regex HostLabel();
    [GeneratedRegex(@"\A(?:CON|PRN|AUX|NUL|COM[1-9¹²³]|LPT[1-9¹²³])(?:\.|\z)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)]
    private static partial Regex DeviceName();

    internal static bool ValidQueue(string? path)
    {
        if (path is null || path.Length is <5 or >255 || !path.StartsWith(@"\\",StringComparison.Ordinal)) return false;
        var parts = path[2..].Split('\\');
        if (parts.Length!=2 || parts[0].Length>253 || !parts[0].Split('.').All(p=>HostLabel().IsMatch(p))) return false;
        var share = parts[1];
        return share.Length is >0 and <=128 && share.Trim()==share && !share.EndsWith('.') && !DeviceName().IsMatch(share)
            && share.All(c => char.IsAsciiLetterOrDigit(c) || " _-().".Contains(c));
    }

    internal static bool TryRead(string? text, out Policy policy)
    {
        policy = null!;
        if (text is null || text.Length > 65536 || string.IsNullOrWhiteSpace(text)) return false;
        if (!text.AsSpan().TrimStart().StartsWith("{"))
        {
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using var reader = new StringReader(text);
            while (reader.ReadLine() is string line)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                if (!ValidQueue(line) || !paths.Add(line)) return false;
            }
            if (paths.Count == 0) return false;
            policy = new(0,paths.ToArray()) { IsPlainText = true }; return true;
        }
        try
        {
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || root.EnumerateObject().Count()!=3 ||
                !root.TryGetProperty("schema",out var schema) || schema.ValueKind!=JsonValueKind.Number || !schema.TryGetInt32(out int v) || v!=1 ||
                !root.TryGetProperty("revision",out var rev) || rev.ValueKind!=JsonValueKind.Number || !rev.TryGetInt64(out long n) || n<1 ||
                !root.TryGetProperty("queues",out var queues) || queues.ValueKind!=JsonValueKind.Array) return false;
            HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
            foreach (var q in queues.EnumerateArray()) {
                if (q.ValueKind!=JsonValueKind.String || q.GetString() is not string path || !ValidQueue(path) || !names.Add(path)) return false;
            }
            policy = new(n,names.ToArray()); return true;
        }
        catch (JsonException) { return false; }
        catch (InvalidOperationException) { return false; } // Invalid UTF-16 escape during GetString.
    }
}
