# G04 SDK servicing selection: 10.0.403

**Date:** 2026-11-06. **Authority:** Project Owner, explicit selection in conversation. **Scope:** bounded non-production servicing revision.

The Owner selects SDK 10.0.403 to replace 10.0.402 for controlled local verification. Microsoft's [.NET 10 download page](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) lists SDK 10.0.403; [global.json documentation](https://learn.microsoft.com/en-us/dotnet/core/tools/global-json) describes SDK resolution. This supersedes only the SDK patch selection in the 2026-10-20 G03-R5-D2 amendment; the historical decision is retained.

net10.0, C# 14, disabled roll-forward, no prerelease, central package management, locked restore, architecture boundaries, and Windows 11 Enterprise 25H2 x64 reference host remain unchanged. Validation and independent dependency/security review remain pending. This decision does not accept the dependency baseline, G04, formal G05 entry, or production operation. G04 remains UNACCEPTED.
