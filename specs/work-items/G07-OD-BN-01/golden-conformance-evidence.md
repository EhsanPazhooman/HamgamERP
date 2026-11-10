# G07-OD-BN-06 — Candidate golden conformance evidence

**CANDIDATE / NOT APPROVED.** Fixture: `tests/Hamgam.G07Foundation.Tests/Fixtures/candidate-golden-p02-rc2.json`. The original SHA-256 `7145B9B9649DD720AC7326E3E807D9BE311BB009B80468FA352F5EEE4FBFA5CD` identifies the historical tested artifact and its then-identical copied fixture. The corrected current fixture has SHA-256 `F7FA3D16C6583A254D22F2AF8C22BDD5B3BF4CAA8C9645C30FEE5ADFA266279B`: its only byte change is removal of one extra terminal LF; parsed data and all 50 vectors are unchanged. Current test results are recorded separately from the historical results below. Schema `candidate-golden-1` contains exactly one record each for TV-01–TV-50, with inputs and expected keys represented as uppercase four-digit UTF-16 code units. Invalid input keys are null. Historical, scope and concurrency outcomes are labeled NOT TESTED.

The input and expected key literals were manually transcribed from the draft rules and vector examples, then serialized into code-unit arrays without calling the evaluator. They are not owner-approved Golden Test Vectors or a final policy identifier. The added test reconstructs UTF-16 directly, checks the complete ID set, validation, exact keys, display preservation and ordinal key comparisons against the existing test-only evaluator. Missing or invalid fixture data fails the test. The project copies this fixture to test output.

The 43 pure string cases and key portions of seven scope/history/concurrency examples passed in one Windows fixture-driven test. TV-29/30/47 do not test owner-store Company or type isolation; TV-31/32/48 do not test historical ownership or non-reuse; TV-49 does not test SQL concurrency. No failed or ambiguous vector was observed in this run. The appendix's escaped code-unit notation is interpreted as actual UTF-16 units, including isolated surrogates. This test is not evidence of SQL transactions, rollback, recovery or durable ownership.

| Command | Exit | Result |
| --- | --- | --- |
| `dotnet restore tests/Hamgam.G07Foundation.Tests/Hamgam.G07Foundation.Tests.csproj --locked-mode` | 0 | Success; NU1900. |
| `dotnet test tests/Hamgam.G07Foundation.Tests/Hamgam.G07Foundation.Tests.csproj --no-restore --filter FullyQualifiedName~Candidate_golden_fixture_has_50_unique_vectors_and_exact_expected_utf16_keys` | 0 | 1 passed, 0 failed, 0 skipped; 50 records. |
| `dotnet test tests/Hamgam.G07Foundation.Tests/Hamgam.G07Foundation.Tests.csproj --no-restore` | 0 | 118 passed, 0 failed, 0 skipped. |
| `dotnet test tests/Hamgam.ArchitectureTests/Hamgam.ArchitectureTests.csproj --no-restore` | 0 | 6 passed, 0 failed, 0 skipped. |
| `dotnet test tests/Hamgam.G05Preparation.Tests/Hamgam.G05Preparation.Tests.csproj --no-restore` | 0 | 74 passed, 0 failed, 11 guarded SQL tests skipped. |
| `dotnet test tests/Hamgam.G06Foundation.Tests/Hamgam.G06Foundation.Tests.csproj --no-restore` | 0 | 45 passed, 0 failed, 0 skipped. |
| `dotnet build src/Application/Hamgam.Application/Hamgam.Application.csproj --no-restore` | 0 | Success; 6 NU1900 warnings, 0 errors. |
| `dotnet build src/Modules/Sales/Hamgam.Sales/Hamgam.Sales.csproj --no-restore` | 0 | Success; 1 NU1900 warning, 0 errors. |

NU1900 means NuGet vulnerability data was unavailable; vulnerability verification is incomplete. Windows sample details and exact test command are recorded in [runtime-conformance-matrix.md](runtime-conformance-matrix.md). Linux is UNTESTED. The provider, exact Unicode data version and actual test-host patch were not verified, and no cross-platform equivalence is claimed.

## Current corrected-fixture verification — G07-OD-BN-16-CORR-01

The copied fixture used by this run had the corrected current SHA-256 `F7FA3D16C6583A254D22F2AF8C22BDD5B3BF4CAA8C9645C30FEE5ADFA266279B`. Using previously restored packages, `dotnet test tests/Hamgam.G07Foundation.Tests/Hamgam.G07Foundation.Tests.csproj --no-restore` exited 0: 118 passed, 0 failed, 0 skipped. The separate command `dotnet test tests/Hamgam.G07Foundation.Tests/Hamgam.G07Foundation.Tests.csproj --no-restore --filter FullyQualifiedName~Candidate_golden_fixture_has_50_unique_vectors_and_exact_expected_utf16_keys` exited 0: 1 passed, 0 failed, 0 skipped, checking 50 records. NU1900 warned that NuGet vulnerability data was unavailable; vulnerability verification remains incomplete. These current results do not replace the historical results above or establish SQL or Linux behavior.

Owner-approved policy/vector version, Unicode and runtime dependencies, conformance matrix and nonconforming-environment handling remain unresolved. Historical collision status: UNKNOWN. Binding OD-BN-01 approval: PENDING. SQL and production authorization: NONE. No SQL connection or migration was performed.
