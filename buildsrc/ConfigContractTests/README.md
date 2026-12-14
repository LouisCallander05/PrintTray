# PrintTray configuration contract

From `buildsrc` (Node.js and .NET 10; replace `dotnet` with `../sdk/dotnet` for the local SDK):

```sh
set -o pipefail
node ConfigTool/test.cjs --emit-contract | dotnet run -c Release --project ConfigContractTests
```

The Node side exercises the Generate handler in the shipped offline HTML, including stale-field resets. The .NET side asserts each full URI before projecting the final key and untouched String into a test `Managed.App.Settings` container. It compiles the actual Tray adapter and references production Core. The two routes are combined only to exercise overlapping audience lists; this does not simulate Windows Store acquisition or tenant delivery. The printer port and state store are in memory. On success the only remaining printer is the unassigned manual connection.

The writer emits bounded plain text (up to 64 paths / 3,500 characters); the reader retains compatibility with existing long and versioned JSON values. Both accept ASCII audience identifiers of 1–56 characters beginning with a letter or digit; following characters may also include `.` and `-`. `Printers-Remove` and all its continuations are reserved, case-insensitively. `Printers-Add-Staff` is a normal positive assignment, not an imperative command. A Remove key rejects the entire snapshot; it is never silently ignored. Missing or unreadable settings are not equivalent to a successfully read, empty container.
