namespace SchoolPrint;

// Last guard at the spooler boundary. Ordinary runs receive no removal authority.
internal sealed class SafeLabPort(IPrinterPort inner,IEnumerable<string> confirmed) : IPrinterPort
{
    private readonly HashSet<string> allowed=new(confirmed,StringComparer.OrdinalIgnoreCase);
    public IReadOnlyCollection<string> List()=>inner.List();
    public void Add(string unc)=>inner.Add(unc);
    public void Remove(string unc) {
        if(!allowed.Remove(unc)) throw new InvalidOperationException("Lab blocked unconfirmed disconnect. Use Simulate withdrawal to review exact connections.");
        inner.Remove(unc);
    }
}
