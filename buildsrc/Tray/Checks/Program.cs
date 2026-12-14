using SchoolPrint;
var dir = Directory.CreateTempSubdirectory();
try {
  StatusChecks.Run(Path.Combine(dir.FullName, "report"));
  ReadChecks.Run();
  CommandChecks.Run(Path.Combine(dir.FullName, "commands"));
  HistoryChecks.Run(Path.Combine(dir.FullName, "history"));
  Guard.Unc(@"\\print01.school.example\Library Colour");
  foreach (var name in new[]{ @"\\?\Device", @"\\.\Printers", @"\\server\..", @"\\server\NUL", @"\\server\LPT1.txt", @"\\server\q\extra", @"\\server\q,driver", @"\\server\q" + '\0', @"\\server\" + new string('a', 300) }) {
    try { Guard.Unc(name); throw new Exception("Accepted unsafe UNC"); } catch (InvalidDataException) { }
  }
  var store = new DiskStore(dir.FullName);
  var first = store.Load(); first.Policies["Printers-Lib"] = new Policy(3, [@"\\print\Library"]); first.Owned[@"\\print\Library"] = ["Printers-Lib"];
  store.Save(first); var copy = store.Load();
  if (copy.Policies["Printers-Lib"].Revision != 3 || copy.Owned[@"\\print\Library"].Single() != "Printers-Lib") throw new Exception("Lost durable state");
  store.Save(copy);
  var file = Directory.GetFiles(dir.FullName).Single(); var original = File.ReadAllBytes(file);
  var emptyPayload = "{}"u8.ToArray();
  var badSchema = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new { Schema=1, Payload=emptyPayload, Sha256=System.Security.Cryptography.SHA256.HashData(emptyPayload) });
  foreach (var bytes in new[]{badSchema, Array.Empty<byte>(),"{}"u8.ToArray(),original.Skip(1).ToArray(),"null"u8.ToArray()}) {
    File.WriteAllBytes(file,bytes);
    try { store.Load(); throw new Exception("Accepted corrupt state"); } catch(InvalidDataException) { }
    if (!File.ReadAllBytes(file).SequenceEqual(bytes)) throw new Exception("Overwrote corruption");
  }
  Console.WriteLine("PASS UNC guard, state round-trip/replacement, corrupt state preservation");
  if (args.Contains("--native-double")) PortChecks.Run();
} finally { dir.Delete(true); }
