# Offline migration fixture

This is test-only preparation, not a SQL integration runner. It generates EF migration scripts offline for Party, Product and Inventory, each with its own migration-history schema. It cannot create, drop, clean up, connect to or migrate a database. Its connection interceptor also rejects EF connection opens. The existing blocked Party SQL fixtures remain blocked.

The caller must supply explicit server, test database, application database, and separately supplied server/database allowlist values. Input is structured instead of accepting an arbitrary connection string; the fixture builds a Windows-integrated, encrypted connection configuration with certificate validation. No production database name is hardcoded. A missing or mismatched value, a protected system database, the supplied application database, or an ambiguous database name fails validation. This local validation relies on the caller supplying the actual application database name: it does not establish server identity, SQL collation behavior, database identity, identity privileges or ownership, and is not sufficient authorization to connect.

The only currently executable commands are offline:

```powershell
dotnet restore HamgamERP.sln --locked-mode
dotnet build HamgamERP.sln --no-restore
dotnet test tests/Hamgam.G09Foundation.Tests/Hamgam.G09Foundation.Tests.csproj --no-build --no-restore --filter FullyQualifiedName~OfflineMigrationFixtureTests
dotnet test HamgamERP.sln --no-build --no-restore
```

`LiveMigrationRunner` is a separate internal, opt-in building block. It is not invoked by test discovery and has no command-line entry point. Its read and migration authorizations are separate explicit inputs, but booleans are not evidence of human approval. Before wiring or invoking it, the Owner must approve the exact disposable target, server identity, Windows test login, permissions, scope, isolation, lifetime and recovery policy; resolve applicable OD-06 decisions. Independently compare the real application configuration and approved target, and record approval provenance outside this code. There is no supported live command in this revision.

The runner rejects system databases and `HamgamERP` independently of the supplied application name. It checks `SERVERPROPERTY('ServerName')`, `DB_NAME()`, `DB_ID()`, `ORIGINAL_LOGIN()`, metadata visibility and rejects sysadmin/db_owner on the same unpooled, TLS-validated connection later used by EF. It requires an empty user-object catalog before migrations. It does not create or delete a database, and has no cleanup operation. Dedicated Windows login, server-certificate trust, least-privilege grants, isolated database and controlled exclusive access must be provisioned and verified separately. A string check, metadata read, or self-asserted boolean is not independent authorization or proof that a target is disposable; permissions and target isolation need independent review. The database must be locked down against concurrent changes outside the runner.

After separate authorization, validate read-only identity first; then a separately approved migration run may apply Party's two migrations in order followed by Product and Inventory. The runner checks selected named tables, constraints, indexes, migration IDs and no pending migrations; these checks do not fully compare column definitions, keys, referential actions, unexpected objects or behavioral correctness. A complete integration plan must add those assertions, execute a deliberate repeat/no-op test, and independently test concurrency and rollback. On failure stop: capture schema/history and errors, preserve evidence, and have a DBA review restore/reconciliation. Do not automatically rerun or apply `Down`. Recovery tests and any destructive cleanup or creation require separately authorized targets and operations. No SQL test has been run by this work.
