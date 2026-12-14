namespace SchoolPrint;

internal static class Guard
{
    internal static void Unc(string value)
    {
        if (value is null || value.Length is < 5 or > 255 || !value.StartsWith(@"\\", StringComparison.Ordinal)) throw Invalid();
        var parts = value[2..].Split('\\');
        if (parts.Length != 2) throw Invalid();
        var host = parts[0]; var share = parts[1];
        if (host.Length is < 1 or > 253 || host.Split('.').Any(label => label.Length is < 1 or > 63 ||
            !char.IsAsciiLetterOrDigit(label[0]) || !char.IsAsciiLetterOrDigit(label[^1]) ||
            label.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-'))) throw Invalid();
        var stem = share.Split('.')[0].ToUpperInvariant();
        if (stem is "CON" or "PRN" or "AUX" or "NUL" ||
            (stem.Length == 4 && (stem.StartsWith("COM") || stem.StartsWith("LPT")) && stem[3] is >= '1' and <= '9')) throw Invalid();
        if (share.Length is < 1 or > 128 || share != share.Trim() || share.EndsWith('.') ||
            share.Any(c => !(char.IsAsciiLetterOrDigit(c) || " _-().".Contains(c)))) throw Invalid();
    }
    private static InvalidDataException Invalid() => new("Unsafe queue path. Expected a bounded \\\\host\\share, not a device or path.");
}
