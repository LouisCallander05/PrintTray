using Windows.Storage;
namespace SchoolPrint {
    internal static class ReadChecks {
        internal static void Run() {
            var root = ApplicationData.Current.LocalSettings;
            int delivered = 0;
            IReadOnlyDictionary<string,string> Deliver(IReadOnlyDictionary<string,string> snapshot) {
                delivered++; return snapshot;
            }
            void Suspends(string reason) {
                var before = delivered;
                try { Settings.AfterRead(Deliver); }
                catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException) {
                    if (delivered == before) return;
                }
                throw new Exception($"{reason} did not suspend before reconciliation");
            }
            Suspends("Missing container");
            var data = new TestContainer();
            root.Containers.Add("Managed.App.Settings", data);
            if (Settings.AfterRead(Deliver).Count != 0 || delivered != 1) throw new Exception("Existing empty container not authoritative");
            data.Values = [new("Printer-Typo", "bad")];
            Suspends("Unexpected key");
            const string key = "Printers-A";
            data.Values = [new(key, "{}"), new("Printers-B", 123)]; Suspends("Mixed value types");
            data.Values = [new(key, "{}"), new("printers-a", "{}")]; Suspends("Case collision");
            data.Values = [new(key, new string('x', 65537))]; Suspends("Oversized value");
            data.Values = [new(key, null!)]; Suspends("Null value");
            data.Values = FailMidRead(); Suspends("Interrupted enumeration");
            data.DenyRead = true; Suspends("Access denied"); data.DenyRead = false;
            // Core owns JSON validation: malformed text must reach it intact, never as absence.
            data.Values = [new(key, "not-json"), new("Printers-B", "")];
            var read = Settings.AfterRead(Deliver);
            if (read.Count != 2 || read[key] != "not-json" || read["Printers-B"] != "")
                throw new Exception("Malformed text was filtered or rewritten");
            Console.WriteLine("PASS managed policy read boundary (empty, missing, inaccessible, partial and malformed)");
        }
        private static IEnumerable<KeyValuePair<string,object>> FailMidRead() {
            yield return new("Printers-A", "{}");
            throw new IOException("Read interrupted");
        }
    }
}
// Test-only projection fixture. No Windows storage or spooler access.
namespace Windows.Storage {
    internal sealed class ApplicationData {
        internal static ApplicationData Current { get; } = new();
        internal TestFolder LocalFolder { get; } = new();
        internal TestContainer LocalSettings { get; } = new();
    }
    internal sealed class TestFolder { internal string Path { get; set; } = ""; }
    internal sealed class TestContainer {
        internal Dictionary<string,TestContainer> Containers { get; } = new();
        internal bool DenyRead { get; set; }
        internal IEnumerable<KeyValuePair<string,object>> Values {
            get => DenyRead ? throw new UnauthorizedAccessException() : field; set;
        } = [];
    }
}
