using Windows.Storage;
namespace SchoolPrint;

internal static class PrinterCommands
{
    private static readonly StringComparer Id = StringComparer.OrdinalIgnoreCase;
    internal static string Run(string path, bool reinstall) => Run(path, reinstall, new NativePort());

    internal static string Run(string path, bool reinstall, IPrinterPort port)
    {
        string operation = reinstall ? "Reinstall" : "Install";
        string result;
        try {
            Guard.Unc(path);
            result = Settings.AfterRead(settings => Apply(settings, new DiskStore(
                Path.Combine(ApplicationData.Current.LocalFolder.Path, "SchoolPrint")), port, path, reinstall));
        } catch (Exception ex) {
            try { PrinterHistory.Append($"{operation} failed: {path}: {ex.Message}"); }
            catch (Exception logError) { throw new IOException($"{ex.Message} (History also unavailable: {logError.Message})", ex); }
            throw;
        }
        try { PrinterHistory.Append(result); }
        catch (Exception ex) { throw new IOException($"{result} History could not be saved: {ex.Message}", ex); }
        return result;
    }

    // Run the production reconciler in memory with no installed printers. The resulting
    // ownership is the exact set of *current* claims, not its historical policy ledger.
    // Neither the real spooler nor disk is exposed to this full-snapshot reconciliation.
    private sealed class Projection(State previous) : IStateStore, IPrinterPort {
        public State? Result { get; private set; }
        public State Load() => previous;
        public void Save(State state) => Result = state;
        public IReadOnlyCollection<string> List() => Array.Empty<string>();
        public void Add(string _) { }
        public void Remove(string _) => throw new InvalidOperationException("Unexpected projected removal.");
    }

    private static string Apply(IReadOnlyDictionary<string,string> settings, IStateStore store, IPrinterPort port, string path, bool reinstall)
    {
        var previous = store.Load(); var projection = new Projection(previous);
        var diagnostics = Engine.Sync(settings, projection, projection);
        var failure = diagnostics.FirstOrDefault(m => !m.StartsWith("Added ", StringComparison.Ordinal));
        if (failure != null || projection.Result is not State approved)
            throw new InvalidDataException(failure ?? "Policy validation did not complete.");
        var target = approved.Owned.Keys.FirstOrDefault(q => Id.Equals(q, path))
            ?? throw new InvalidOperationException("This printer is no longer assigned. Refresh the printer list.");
        bool present = port.List().Contains(target, Id);
        var state = new State { Policies = approved.Policies, Owned = new(previous.Owned, Id) };
        // Policy history remains durable, but an absent or about-to-be-disconnected
        // mapping must not confer authority to remove a later manual connection.
        if (present && !reinstall) state.Owned[target] = approved.Owned[target];
        else state.Owned.Remove(target);
        store.Save(state);
        if (present && !reinstall) return $"Already installed: {target}";
        if (present) {
            try { port.Remove(target); }
            catch (Exception ex) {
                bool remains;
                try { remains = port.List().Contains(target, Id); }
                catch (Exception listError) { throw new IOException($"Disconnect outcome unknown: {ex.Message} Inventory unavailable: {listError.Message}. Refresh and retry.", ex); }
                if (!remains) throw new IOException($"{target} disconnected; reconnect not attempted: {ex.Message}. Retry Install.", ex);
                state.Owned[target] = approved.Owned[target]; // Still installed and assigned.
                store.Save(state);
                throw;
            }
        }
        try { port.Add(target); } // NativePort checks preinstalled driver and observes the exact new connection.
        catch (Exception ex) when (present) {
            throw new IOException($"{target} disconnected; reconnect failed: {ex.Message} Retry Install or Reinstall.", ex);
        }
        state.Owned[target] = approved.Owned[target];
        try { store.Save(state); }
        catch (Exception ex) { throw new IOException($"{target} connected, but ownership could not be saved: {ex.Message}. Retry Install.", ex); }
        return present ? $"Reinstalled {target}" : $"Installed {target}";
    }
}
