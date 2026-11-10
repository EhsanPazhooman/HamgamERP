# G07-OD-BN-05 — Candidate conformance evidence

**CANDIDATE ONLY.** P0.2-RC2 remains owner-endorsed for review, not a binding business rule. P-08 Option A is a design direction, not an implemented deployment control. Production authorization is NOT GRANTED; historical collision status is UNKNOWN. SQL and production are not authorized.

## Policy, evaluator and environment

- Source: [P0.2-RC2](policy-appendix-p02-rc2.md), SHA-256 `E6B13E23D611FC1CE57D30267D92FB1A5D4734CE7EDCFADE23919EDACE878965`. The test data is manually transcribed, not an approved Golden Test Vector artifact; it does not have a separately approved vector version.
- Test-only reference: `tests/Hamgam.G07Foundation.Tests/CandidateBusinessNumberConformanceTests.cs`. No production registration or validation changes. It uses .NET NFC, the candidate raw and post-normalization restrictions, explicit mappings and ordinal key comparison; it preserves the original display string. It is not an independent proof that the draft or runtime is universally correct.
- Observed local environment: Windows 10.0.19045, x64; SDK 10.0.403; `dotnet --info` reports host 10.0.14, while the test runtime configuration targets `Microsoft.NETCore.App` 10.0.0 with normal framework resolution. No globalization/ICU environment variables were present in the invoking environment and the test runtime configuration contains no globalization override. The actual provider and exact Unicode normalization data version were not independently determined. The PowerShell host reported current culture `en-US`; the test process culture/provider were not instrumented.
- Windows-only sample; Linux, other Windows versions, OS/globalization configurations and runtime versions were not evaluated. Neither a Unicode version nor a runtime conformance matrix is pinned by this run.

## Vector coverage and limits

| Evidence | Result and limitation |
| --- | --- |
| TV-01–28, TV-33–46, TV-50 | 43 candidate validation/equality cases passed. Each vector is named in the theory inputs. Equality compares resulting keys ordinally and valid inputs retain exact original displays. |
| TV-29/30/47 | Three key comparisons passed. Different Company/object-type scopes are described conceptually by the draft; no store, scope enforcement or isolation was exercised. |
| TV-31/32/48 | Three key comparisons passed. No historical owner, finality, durable ownership or non-reuse was verified. |
| TV-49 | One key comparison passed. No simultaneous execution, transactional uniqueness or SQL concurrency was tested. |
| Exact keys | Five manually specified outputs check ASCII lower-case, two NFC compositions, Kaf/digit mapping, and Yeh/ZWNJ preservation. An additional test checks null, empty, an uncomposed permitted mark, supplementary input and repeated separators. |

The focused suite ran 56 cases: 43 pure vector cases, seven key-only cases for scoped/history/concurrency vectors, five exact-key cases and one additional-boundaries case. No candidate-vector discrepancy was observed in these sampled cases. TV-25 and TV-27 reject raw-disallowed characters; TV-50 uses both Yeh mapping and the actual ZWNJ code point. The tests do not instrument which validation stage rejects input, nor are they exhaustive over every allowed Unicode sequence.

## Verification performed

All commands below exited 0. The 11 G05 SQL tests remained guarded and skipped; no database was contacted and no migration was applied.

| Command | Result |
| --- | --- |
| `dotnet restore tests/Hamgam.G07Foundation.Tests/Hamgam.G07Foundation.Tests.csproj --locked-mode` | Success; NU1900. |
| `dotnet test tests/Hamgam.G07Foundation.Tests/Hamgam.G07Foundation.Tests.csproj --no-restore --filter FullyQualifiedName~CandidateBusinessNumberConformanceTests` | 56 passed, 0 failed, 0 skipped. |
| `dotnet test tests/Hamgam.G07Foundation.Tests/Hamgam.G07Foundation.Tests.csproj --no-restore` | 117 passed, 0 failed, 0 skipped. |
| `dotnet build src/Application/Hamgam.Application/Hamgam.Application.csproj --no-restore` | Success; 6 NU1900 warnings, 0 errors. |
| `dotnet build src/Modules/Sales/Hamgam.Sales/Hamgam.Sales.csproj --no-restore` | Success; 1 NU1900 warning, 0 errors. |
| `dotnet test tests/Hamgam.ArchitectureTests/Hamgam.ArchitectureTests.csproj --no-restore` | 6 passed, 0 failed, 0 skipped. |
| `dotnet test tests/Hamgam.G05Preparation.Tests/Hamgam.G05Preparation.Tests.csproj --no-restore` | 74 passed, 0 failed, 11 skipped. |
| `dotnet test tests/Hamgam.G06Foundation.Tests/Hamgam.G06Foundation.Tests.csproj --no-restore` | 45 passed, 0 failed, 0 skipped. |

NU1900 reports unavailable NuGet vulnerability information; dependency vulnerability verification is incomplete. These results do not establish SQL behavior, owner-scope enforcement, production performance, cross-platform equivalence, historical retention or recovery.

## Remaining sign-off prerequisites

Owner review of candidate policy and exact expected outputs; an approved immutable policy/vector version and normalization data/algorithm dependency; a defined runtime and globalization matrix with verified conformance; separately authorized historical inventory and collision handling; decisions OD-BN-02 through OD-BN-07; and explicit governance approval. The required nonconforming-environment guard is a proposed control, not implemented here. No production design or SQL experiment is approved by this evidence.
