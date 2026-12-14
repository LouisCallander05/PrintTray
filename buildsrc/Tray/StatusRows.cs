namespace SchoolPrint;

internal enum ConnectionState { Installed, Missing, Unknown }
internal sealed record PrinterRow(string Path, ConnectionState State);
internal static class StatusRows
{
    // Presentation only: the command boundary independently checks current policy and inventory.
    internal static IEnumerable<PrinterRow> Build(IReadOnlyList<string>? assigned, IReadOnlyList<string>? observed, string filter = "") {
        filter = filter.Trim();
        var connections = observed?.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var path in assigned ?? Array.Empty<string>())
            if (path.Contains(filter,StringComparison.OrdinalIgnoreCase)) yield return new(path, connections is null ? ConnectionState.Unknown :
                connections.Contains(path) ? ConnectionState.Installed : ConnectionState.Missing);
    }
}
