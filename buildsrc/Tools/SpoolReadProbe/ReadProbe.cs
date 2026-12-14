namespace SchoolPrint;

internal static class ReadProbe {
    // Deliberately accept only the inventory function, never the mutating port interface.
    internal static int Run(Func<IReadOnlyCollection<string>> list, TextWriter output, int deadlineMs) {
        var read = Task.Run(() => list().Count); // Background worker cannot hold the standalone EXE open.
        try {
            if (!read.Wait(deadlineMs)) { output.WriteLine("spooler=timeout"); return 2; }
            output.WriteLine($"spooler=ok connections={read.Result}"); return 0;
        } catch (AggregateException) { output.WriteLine("spooler=failed"); return 1; }
    }
}
