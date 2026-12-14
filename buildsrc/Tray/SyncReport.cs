namespace SchoolPrint;

// Presentation only. This report never grants a claim or drives a printer change.
internal sealed record SyncReport(IReadOnlyList<string>? Assigned, IReadOnlyList<string>? Observed,
    IReadOnlyList<string> Diagnostics, bool Attention)
{
    private static readonly StringComparer Id = StringComparer.OrdinalIgnoreCase;
    internal static SyncReport Capture(Func<Func<IReadOnlyDictionary<string,string>, bool>, bool> read,
        Func<IStateStore> openStore, IPrinterPort port)
    {
        IReadOnlyList<string>? assigned = null, observed = null;
        var details = new List<string>(); bool attention = false;
        try {
            read(settings => {
                var store = openStore(); _ = store.Load(); // preserve the existing integrity check
                var witness = new PolicyWitness(port);
                var log = Engine.Sync(settings, witness, store);
                details.AddRange(log);
                attention = log.Any(m => !m.StartsWith("Added ", StringComparison.Ordinal) && !m.StartsWith("Removed ", StringComparison.Ordinal));
                // Engine requests its first inventory only after accepting the whole policy,
                // including revision checks. Never present historical ledger entries as assignments.
                if (witness.ReachedInventory) {
                    var paths = new HashSet<string>(Id);
                    foreach (var raw in settings.Values) {
                        if (!PolicyInput.TryRead(raw, out var policy)) throw new InvalidDataException("Cannot display policy paths.");
                        paths.UnionWith(policy.Queues);
                    }
                    assigned = paths.Order(Id).ToArray();
                }
                return true;
            });
        } catch (Exception ex) { attention = true; details.Add("Sync stopped: " + ex.Message); }
        // Independent, read-only, post-attempt inventory; failure is unknown, not zero.
        try { observed = port.List().Distinct(Id).Order(Id).ToArray(); }
        catch (Exception ex) { attention = true; details.Add("Windows connections unavailable: " + ex.Message); }
        return new(assigned, observed, details, attention);
    }
    private sealed class PolicyWitness(IPrinterPort inner) : IPrinterPort {
        public bool ReachedInventory { get; private set; }
        public IReadOnlyCollection<string> List() { ReachedInventory = true; return inner.List(); }
        public void Add(string path) => inner.Add(path);
        public void Remove(string path) => inner.Remove(path);
    }
}
