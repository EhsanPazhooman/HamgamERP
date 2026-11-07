# G04 SDK 10.0.403 diagnostic change evidence

2026-11-06. The Owner selected 10.0.403 as a bounded servicing revision to G03-R5-D2; see `docs/decisions/G04-SDK-Servicing-Selection-10.0.403.md`. This is not baseline acceptance. `global.json` changed only the patch selection; roll-forward remains disabled and prereleases disabled. The existing disabled CI draft still hardcodes 10.0.402 and must be reviewed and corrected before CI approval; it was not altered or activated.

Preflight: HEAD 9ae1039373cad69605a389f4f80e0e9798be1f22 on master; no tracked changes, eleven expected untracked G05 files; nine solution projects; Host 503 guard present. Existing package locks and central versions unchanged. SDK info resolved 10.0.403, Windows 10 build 19045 win-x64, non-reference. SDK list and info exited 0.

| Command | Exit and result |
| --- | --- |
| `dotnet restore HamgamERP.sln --locked-mode -p:NuGetAudit=true -p:NuGetAuditMode=all -p:NuGetAuditLevel=low` | 0; no audit warnings reported. Initial sandbox attempt exited 1 due to denied SDK first-run sentinel; rerun with permission succeeded. Audit source coverage/freshness is not independently established. |
| `dotnet build HamgamERP.sln --no-restore` | 0; zero warnings/errors. |
| `dotnet test tests/Hamgam.ArchitectureTests/Hamgam.ArchitectureTests.csproj --no-restore` | 0; 6 passed, 0 failed, 0 skipped. |
| `dotnet restore tests/Hamgam.G05Preparation.Tests/Hamgam.G05Preparation.Tests.csproj` | 0; generated new project lock. Subsequent `--locked-mode` restore exit 0. |
| `dotnet test tests/Hamgam.G05Preparation.Tests/Hamgam.G05Preparation.Tests.csproj --no-restore` | 0; 11 passed, 0 failed, 0 skipped, both before and after T05 assertion strengthening. T08 does not exercise actual commitments. |

New lock direct selections: Microsoft.NET.Test.Sdk 18.11.0, xunit.runner.visualstudio 4.0.1, xunit.v3.mtp-off 4.0.2. The project graph brings EF SQL Server 10.0.14 and Pkcs 9.0.21 transitively; SQL was not accessed. Overlapping resolved dependencies match the existing Application lock; this is not independent security approval.

Changed in this revision: `global.json`; new decision record; this evidence; new standalone test lock; G05 `spec.md`, `tasks.md`, `evidence.md`, and `PreparationTests.cs`. All eleven prior G05 untracked artifacts remain present. SDK first-run initialization reported creating an ASP.NET HTTPS development certificate; no trust command was run.

Independent dependency/security review, Windows 11 reference-host validation, SQL/CI verification and Step 70 remain pending. G04 remains UNACCEPTED; formal G05 entry and production operation remain unauthorized.
