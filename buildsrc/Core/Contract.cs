namespace SchoolPrint;

public interface IPrinterPort
{
    // Complete snapshot for this account. Throw if enumeration is incomplete.
    IReadOnlyCollection<string> List();
    // Return only for a newly created connection; throw for already-present or ambiguous outcomes.
    void Add(string unc);
    void Remove(string unc);
}

// Host supplies atomic persistence scoped to the current user and machine,
// and serializes sync runs for that scope. Throw on read/write failure.
public interface IStateStore { State Load(); void Save(State state); }
public sealed record Policy(long Revision, string[] Queues)
{
    // Absent on legacy JSON ledgers. Only unversioned entries may have revision zero.
    public bool IsPlainText { get; init; }
}
public sealed class State
{
    // Revision history survives withdrawal; membership here does not grant a claim.
    public Dictionary<string,Policy> Policies { get; set; } = new();
    // Last profiles claiming each exact connection created or adopted for this account.
    public Dictionary<string,string[]> Owned { get; set; } = new();
}

