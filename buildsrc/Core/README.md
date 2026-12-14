# Reconciliation contract

`Engine.Sync(settings, port, store)` receives a **complete, successfully read** settings snapshot and returns diagnostics. An empty dictionary is authoritative: it withdraws every previous assignment. If the settings read fails or is incomplete, skip Sync and report the failure; **never substitute an empty or partial dictionary**. The engine cannot distinguish a partial dictionary from deliberate withdrawal.

For PrintTray 1.2, enter one literal UNC per line in each `Printers-<id>` string:

```text
\\print01\Library Colour
\\print02.school.example\Staff (Mono)
```

Use actual line breaks (CRLF, LF or CR), not `\n`, JSON escapes, quotes or separators. Blank lines are ignored, but a blank-only value is invalid. Nonblank lines must be exact paths; surrounding whitespace, duplicate queues and malformed lines reject the **whole snapshot**. To withdraw a plain-text profile, remove its setting rather than clearing its text. Edit or reassign a plain list without supplying a revision.

Legacy JSON (`schema: 1`, positive `revision`, `queues` array) still works, including an explicit empty queue array. The last confirmed JSON revision and queue set remain the comparison point for future JSON, even after plain-text edits or withdrawal. A profile that has only used plain text may start JSON at any positive revision. Neither history nor a blank setting authorizes removal on its own.

Core uses the runtime UNC limits (255 characters total, 128 for the share). Share names accept ASCII letters, digits, spaces, `_`, `-`, `(`, `)` and `.`, but not reserved device names, a trailing dot, or surrounding whitespace. Snapshot limits: 4,096 settings; 256 characters per printer key, 65,536 per value and 1,048,576 across printer values.

Each `Printers-<id>` contributes its listed queues. A missing key withdraws that profile's claims. Keys and exact UNC queue names compare ordinally ignoring case; non-printer settings are ignored. The stored `Policies` collection is revision history, not the active assignment list. A withdrawn profile may return at the same revision with the same queue set, or at a higher revision. A stale or conflicting revision, malformed policy, ambiguous key, unsupported schema, invalid path or duplicate queue rejects the whole snapshot without changing printers or state.

For the current user, adopt an already installed exact assigned connection, including an OPD or manually mapped connection, without adding it again. Create missing assigned connections. A queue remains managed while any current profile claims it; when the last claim disappears, remove it. Never scan for removal by server, prefix or installation source. Unrelated connections that were never claimed are left alone.

The host must serialize runs per machine/user and supply an ACL-protected, atomically saved store for that scope. Only a genuinely missing state file means `new State()`; propagate other read/parse failures. Enumerate all connections for the current account or throw. Do not treat an unavailable spooler as an empty list. Ambiguous or already-existing Add outcomes must throw: no management record is granted for a failed add, though a later complete enumeration can confirm an assigned connection for adoption.

A failed add defers removals so a working connection is not retired before its replacement is ready. After a remove throws, a fresh inventory must still show that exact connection before its management record is restored for retry. If inventory is unavailable, the run stops with the record cleared. This may leave an unmanaged connection rather than delete a later manual mapping. A new claim cancels the retry. The record is cleared durably **before** calling Remove: a crash in that window can leave an unmanaged connection rather than authority to delete a future mapping. A persist failure stops the run. The port exposes UNC names, not connection-instance IDs; an external delete and recreation of the same UNC between enumerations cannot be distinguished.

From the source root, run the package-free, in-memory console suite with `../sdk/dotnet run -c Release --project Tests/Tests.csproj`. No OS printer changes are made by the suite.
