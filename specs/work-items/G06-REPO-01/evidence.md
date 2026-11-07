# Execution evidence

Initial checkpoint: clean master, HEAD 6882f1e, parent 66685f6. Git needed a command-local safe.directory because Windows ownership differed; no configuration was changed.

SDK 10.0.403. Solution locked restore and build succeeded; restore/build reported NU1900 for inaccessible vulnerability data. G05 locked restore succeeded with NU1900. G06 initial restore created the lock; subsequent network-enabled locked restore succeeded without warnings. This does not retrospectively establish complete vulnerability audit for all projects; audit remains incomplete. No warning was suppressed.

Executed G06: 5 passed, 0 failed, 0 skipped. G05: 74 passed, 0 failed, 11 skipped (SQL tests). Architecture: 6 passed, 0 failed, 0 skipped. G06 tests emit xUnit1051 cancellation-token advisory warnings. See test-matrix for actual coverage and limits. These are new execution results, not inherited counts.

No Product/Inventory EF mappings, SQL generation, migrations, database connection, SQL execution or relational behavior were performed. Existing empty owner contexts and Party migrations remain untouched. Host 503 guard and controlled baseline are unchanged. Formal acceptance and external verification are deferred.

## 01B continuation

Initial tree contained exactly the previous G06 untracked work, on 6882f1e. Source review is in review-01b.md. Candidate migrations `20261107201031_InitialProductCandidate` and `20261107201031_InitialWarehouseCandidate` discovered with `--no-connect`; both pending-model checks returned no changes. Offline forward scripts are product-migration-candidate.sql and inventory-migration-candidate.sql. They were inspected but never executed. Each creates its owner history and master table; Product adds kind check. Both generated Down methods drop the master table and are destructive. History creation precedes the transaction; recovery and separate runtime history configuration need review. Factories use invalid placeholder targets; provider-free test contexts install connection-opening interceptors. No database connection was made.

Locked solution/G05/G06 restores and solution build succeeded in this continuation without NU1900; the earlier NU1900 remains historical evidence, and no independent security review is claimed. EF Design 10.0.14, already centrally managed and used by Party, was added privately to Product and Inventory to support offline tooling; their lock files changed. No dependency versions were upgraded. Actual final test counts and untracked validation are recorded below after final verification.

Final 01B execution: G06 20 passed, 0 failed, 0 skipped; G05 74 passed, 0 failed, 11 skipped; architecture 6 passed, 0 failed, 0 skipped. G06's inherited FoundationTests still report xUnit1051 cancellation-token advisory warnings. SQL test execution remained prohibited; no SQL integration tests were run.

Tracked `git diff --check` exited 0 (Git noted line-ending conversion warnings). A separate direct scan read all 32 untracked text files and found zero trailing-whitespace lines. The generated snapshots are in EF's nested namespace-derived paths, matching the existing Party convention; their placement and future scaffolding reproducibility remain review items. Host, baseline and Party sources have no tracked modifications.

## G06-REPO-02 execution

Initial state: master at 6882f1e, with six tracked changes and 32 untracked files from REPO-01/01B. The batch added `tests/Hamgam.G06Foundation.Tests/Fixtures/ControlledFixture.cs` and `ControlledFixtureTests.cs`, and updated this work item's plan, tasks, decision register, matrix and evidence. No production source, project, migration or dependency was changed in this batch.

Locked solution/G05/G06 restores and solution build succeeded. G06: 40 passed, 0 failed, 0 skipped (20 more cases than 01B); G05: 74 passed, 0 failed, 11 skipped; architecture: 6 passed, 0 failed, 0 skipped. Existing xUnit1051 advisories remain in prior FoundationTests. No NU1900 appeared in these restores; prior occurrences remain in the historical record and no security review is claimed. No SQL connection or migration application occurred. Fixture-run constructors accept only in-memory records, not connections or production stores; the standalone test assembly is not referenced by production projects. The provider-free suite is not SQL or end-to-end evidence.

## G06-REPO-03 execution

Initial state: master at 6882f1e; six tracked and 34 untracked G06 changes, no unexpected files. Source changes and classified findings are in convergence-03.md; full G03 coverage is in g03-coverage.md. Final G06 run: 45 passed, 0 failed, 0 skipped; G05: 74 passed, 0 failed, 11 skipped; architecture: 6 passed, 0 failed, 0 skipped. Prior xUnit1051 warnings were fixed in the G06 test file; the final G06 run emitted none. No SQL integration test was executed.

Commands executed (all exited 0):

```text
dotnet --version
dotnet tool run dotnet-ef --version
dotnet restore HamgamERP.sln --locked-mode
dotnet restore tests/Hamgam.G06Foundation.Tests/Hamgam.G06Foundation.Tests.csproj --locked-mode
dotnet restore tests/Hamgam.G05Preparation.Tests/Hamgam.G05Preparation.Tests.csproj --locked-mode
dotnet build HamgamERP.sln --no-restore
dotnet test tests/Hamgam.G06Foundation.Tests/Hamgam.G06Foundation.Tests.csproj --no-restore
dotnet test tests/Hamgam.G05Preparation.Tests/Hamgam.G05Preparation.Tests.csproj --no-restore
dotnet test tests/Hamgam.ArchitectureTests/Hamgam.ArchitectureTests.csproj --no-restore
dotnet tool run dotnet-ef migrations list --no-connect --project src/Modules/Product/Hamgam.Product/Hamgam.Product.csproj --startup-project src/Modules/Product/Hamgam.Product/Hamgam.Product.csproj --context ProductDbContext --no-build
dotnet tool run dotnet-ef migrations list --no-connect --project src/Modules/Inventory/Hamgam.Inventory/Hamgam.Inventory.csproj --startup-project src/Modules/Inventory/Hamgam.Inventory/Hamgam.Inventory.csproj --context InventoryDbContext --no-build
dotnet tool run dotnet-ef migrations has-pending-model-changes --project src/Modules/Product/Hamgam.Product/Hamgam.Product.csproj --startup-project src/Modules/Product/Hamgam.Product/Hamgam.Product.csproj --context ProductDbContext --no-build
dotnet tool run dotnet-ef migrations has-pending-model-changes --project src/Modules/Inventory/Hamgam.Inventory/Hamgam.Inventory.csproj --startup-project src/Modules/Inventory/Hamgam.Inventory/Hamgam.Inventory.csproj --context InventoryDbContext --no-build
dotnet tool run dotnet-ef migrations script --project src/Modules/Product/Hamgam.Product/Hamgam.Product.csproj --startup-project src/Modules/Product/Hamgam.Product/Hamgam.Product.csproj --context ProductDbContext --no-build --output "$env:TEMP/hamgam-g06-product-review.sql"
dotnet tool run dotnet-ef migrations script --project src/Modules/Inventory/Hamgam.Inventory/Hamgam.Inventory.csproj --startup-project src/Modules/Inventory/Hamgam.Inventory/Hamgam.Inventory.csproj --context InventoryDbContext --no-build --output "$env:TEMP/hamgam-g06-inventory-review.sql"
```

SDK 10.0.403 and local EF tool 10.0.14. Both migrations discovered without applied-state inspection; both pending-model checks report no changes. Generated scripts match prior committed-to-workspace candidates by SHA-256 (Product A3888D71AB6629EE4EBD496E43AA35C56D3515F540092613D04B769C81E2E6E2; Inventory 0A2FD24186E9D1EB5761AFFAA98C3695E5B2A44E18BB894086B9EE6E66EAE4B9). Neither was executed.

To test snapshot scaffolding without modifying the existing work, the Product, Inventory and Foundation trees and root MSBuild properties were copied to a newly named isolated temporary directory. `dotnet tool run dotnet-ef migrations add ProbeScaffold --project <copied-owner-csproj> --startup-project <copied-owner-csproj> --context <owner-context> --output-dir Persistence/Probe --namespace <owner-migrations-namespace> --no-build` was run once for each copied owner; both exited 0 and emitted empty Up/Down migrations. This verifies this no-model-change scaffolding case only, not model-changing migration placement or SQL behavior. The probe directory remains in OS temporary storage; no existing migration was moved or changed.

The restores reported no NU1900 on this run; historical NU1900 remains recorded and no independent dependency security review is claimed. `git diff --check` passed with line-ending warnings; a direct scan of all 37 untracked text files found zero trailing-whitespace lines. Baseline, Party and Host source have no tracked changes. No stage, commit, SQL connection or gate acceptance occurred.

## G06-DEC-01 decision preparation

Preflight: master at 6882f1e; six tracked modifications and 37 untracked files from G06 work. Reviewed current G06 candidates, earlier evidence and decision register, GOV-001/constitution/AGENTS, ADR-002/003/005/006/008/009, G03 fixture plan, G06/G07 roadmap and relevant Product, Warehouse, UoM, historical and Customer Order baseline clauses. `owner-decision-brief.md` records nine proposed decisions, classification, readiness and G07 dependency boundaries. Recommendations are not approval; no source, baseline, SQL or acceptance state changed. No test was executed in this decision-only batch; REPO-03 test totals remain historical executed evidence, not new results.

## G06-COMMIT-01-FIX offline SQL comparison

The REPO-03 SHA-256 comparison above describes the candidate files before checkpoint whitespace correction. Each candidate subsequently had one superfluous final CRLF removed. Fresh repository-local EF offline output was compared byte-for-byte with each corrected candidate: every byte matches except the generated output retains that one additional terminal CRLF. SQL statements and all non-EOF bytes are unchanged. No SQL connection or execution occurred.
