namespace SchoolPrint;

public static class Engine
{
    private static readonly StringComparer Id = StringComparer.OrdinalIgnoreCase;

    public static IReadOnlyList<string> Sync(IReadOnlyDictionary<string,string> settings, IPrinterPort port, IStateStore store)
    {
        var log = new List<string>();
        try { Reconcile(settings,port,store,log); }
        catch (Exception ex) { log.Add($"Sync stopped: {ex.GetType().Name}: {ex.Message}"); }
        return log;
    }

    private static void Reconcile(IReadOnlyDictionary<string,string> settings,IPrinterPort port,IStateStore store,List<string> log)
    {
        var loaded = store.Load();
        var state = new State { Policies = new(loaded.Policies,Id), Owned = new(loaded.Owned,Id) };
        foreach (var (key,policy) in state.Policies)
        {
            if (!PolicyInput.ValidKey(key) || policy is not {Queues: not null} ||
                (policy.IsPlainText ? policy.Revision != 0 || policy.Queues.Length == 0 : policy.Revision <= 0) ||
                !policy.Queues.All(PolicyInput.ValidQueue) || policy.Queues.Distinct(Id).Count()!=policy.Queues.Length)
                throw new InvalidDataException("Invalid confirmed policy in state.");
        }
        foreach (var (queue,keys) in state.Owned)
        {
            if (!PolicyInput.ValidQueue(queue) || keys is not {Length: >0} ||
                keys.Any(k=>k is null || !state.Policies.ContainsKey(k)) || keys.Distinct(Id).Count()!=keys.Length)
                throw new InvalidDataException("Invalid ownership record in state.");
        }
        if (settings.Count > 4096) throw new InvalidDataException("Too many settings.");
        long chars = 0;
        var accepted = new Dictionary<string,Policy>(Id);
        bool deletionSafe = true;
        foreach (var (key,value) in settings)
        {
            if (!key.StartsWith("Printers-",StringComparison.OrdinalIgnoreCase)) continue;
            if (key.StartsWith("Printers-Remove",StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Remove policies are not supported; no changes made.");
            chars += value?.Length ?? 0;
            if (chars > 1048576 || accepted.ContainsKey(key) || !PolicyInput.ValidKey(key) || !PolicyInput.TryRead(value, out var next))
            {
                log.Add($"Snapshot rejected: invalid or ambiguous policy: {key}"); return;
            }
            state.Policies.TryGetValue(key,out var prior);
            if (!next.IsPlainText && prior is { IsPlainText: false } && (next.Revision < prior.Revision ||
                (next.Revision == prior.Revision && !prior.Queues.ToHashSet(Id).SetEquals(next.Queues))))
            {
                log.Add($"Snapshot rejected: stale or conflicting revision: {key}"); return;
            }
            // Raw edits do not advance or erase the last explicit JSON revision.
            if (!next.IsPlainText || prior is null || prior.IsPlainText) state.Policies[key] = next;
            accepted.Add(key,next);
        }
        // Historical entries guard revisions; only this snapshot grants claims.
        // Legacy versions accepted Remove-labelled keys as positive assignments. Never
        // disconnect on their authority; a fresh valid assignment can still adopt.
        foreach (var (queue,keys) in state.Owned.ToArray())
            if (keys.Any(k=>k.StartsWith("Printers-Remove",StringComparison.OrdinalIgnoreCase))) state.Owned.Remove(queue);
        var claims = accepted.SelectMany(pair => pair.Value.Queues.Select(q => (Queue:q,Key:pair.Key)))
            .ToLookup(x => x.Queue, x => x.Key, Id);
        var installed = port.List().ToHashSet(Id);
        foreach (var q in state.Owned.Keys.Where(q => !installed.Contains(q)).ToArray()) state.Owned.Remove(q);
        store.Save(state); // Persist policy and observed loss of ownership before modifying connections.
        foreach (var claim in claims)
        {
            if (installed.Contains(claim.Key)) state.Owned[claim.Key] = claim.ToArray();
            else
            {
                try { port.Add(claim.Key); }
                catch (Exception ex) { log.Add($"Add failed {claim.Key}: {ex.Message}"); deletionSafe=false; continue; }
                state.Owned[claim.Key] = claim.ToArray();
                store.Save(state); // Never claim a failed or ambiguous add.
                log.Add($"Added {claim.Key}");
            }
        }
        store.Save(state);
        foreach (var (q,lastClaims) in state.Owned.ToArray())
        {
            if (!deletionSafe || claims.Contains(q)) continue;
            state.Owned.Remove(q);
            store.Save(state); // A crash must not leave authority over a later manual mapping.
            try { port.Remove(q); }
            catch (Exception ex)
            {
                log.Add($"Remove failed {q}: {ex.Message}");
                // The disconnect may have succeeded before verification failed. Only
                // restore retry authority if a fresh inventory still sees the mapping.
                if (port.List().Contains(q, Id)) {
                    state.Owned[q] = lastClaims;
                    store.Save(state);
                }
                continue;
            }
            log.Add($"Removed {q}");
        }
    }
}
