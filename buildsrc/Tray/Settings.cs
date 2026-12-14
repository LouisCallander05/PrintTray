using Windows.Storage;
namespace SchoolPrint;

internal static class Settings
{
    internal static T AfterRead<T>(Func<IReadOnlyDictionary<string,string>, T> reconcile)
    {
        const string prefix = "Printers-";
        var root = ApplicationData.Current.LocalSettings;
        if (!root.Containers.TryGetValue("Managed.App.Settings", out var managed))
            throw new InvalidDataException("Managed.App.Settings not delivered. No changes made.");
        if (managed.Containers.Count != 0)
            throw new InvalidDataException("Unexpected nested managed settings; sync suspended.");
        var snapshot = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        int count = 0, chars = 0;
        foreach (var pair in managed.Values) {
            if (++count > 4096) throw new InvalidDataException("Too many app settings.");
            if (string.IsNullOrEmpty(pair.Key) || !pair.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Unexpected managed setting; sync suspended.");
            if (pair.Key.StartsWith("Printers-Remove", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Remove lists are unsupported; sync suspended. Withdraw the original assignment instead.");
            if (pair.Key.Length <= prefix.Length || pair.Key.Length > prefix.Length + 56 ||
                !char.IsAsciiLetterOrDigit(pair.Key[prefix.Length]) ||
                !pair.Key.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '.'))
                throw new InvalidDataException("Malformed printer audience key; sync suspended.");
            if (pair.Value is not string text || text.Length > 65536 ||
                (chars += text.Length) > 1048576 || !snapshot.TryAdd(pair.Key, text))
                throw new InvalidDataException("Duplicate, non-string or oversized printer setting; sync blocked.");
        }
        return reconcile(snapshot); // Only a completed enumeration can authorize reconciliation.
    }
}
