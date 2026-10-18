# Development Environment Assessment v0.1

**Assessment date:** 2026-10-18
**Scope:** Read-only inspection of this Windows development machine. No packages were installed, no machine configuration was changed, no database was contacted, and no secret values were displayed. This is an observation, not a technology approval.

## Summary

The machine has a .NET 10 SDK/runtime, Node.js/npm, Git, SQL Server tooling, and IDE launchers. A local SQL Server 2025 (17.x) Enterprise instance is registered and its service is running; the database was not queried. Docker Desktop's CLI is available but no engine answered, so containerized development is not verified as usable. The host is Windows 10 Enterprise 22H2 (build 19045); ordinary Windows 10 support ended 2025-10-14. ESU/LTSC coverage was not verified, so the host OS has a security-support blocker until its support state is confirmed or the host is moved to a supported Windows release.

## Findings

| Area | Read-only observation | Assessment |
|---|---|---|
| Windows | Registry reports Windows 10 Enterprise, 22H2, build 19045, client installation. .NET host reports Windows 10.0.19045, x64 / win-x64. | Identified. Windows 10 22H2 reached end of ordinary support on 2025-10-14; ESU enrollment or applicable LTSC lifecycle was not checked. Treat support as NOT VERIFIED / risk. [Microsoft lifecycle notice](https://learn.microsoft.com/en-us/lifecycle/announcements/windows-10-22h2-end-of-support-update), [Windows release information](https://learn.microsoft.com/en-au/windows/release-health/release-information). |
| .NET SDK | dotnet --list-sdks: 6.0.428, 7.0.403, 8.0.203, 9.0.200, 10.0.100. dotnet --info reports MSBuild 18.0.2; no workloads installed. | .NET 10 SDK is installed, but it is 10.0.100, not the current 10.0.402 SDK listed by Microsoft on 2026-10-18. No build was run. [Official .NET downloads](https://dotnet.microsoft.com/en-us/download). |
| .NET runtimes | ASP.NET Core and .NET runtimes 6.0.36, 7.0.13, 8.0.3/8.0.13, 9.0.2, and 10.0.0 are listed; WindowsDesktop runtimes 6–10 are also present. | .NET 10 runtime is present. Runtime patch currency is not established by presence alone; 10.0.0 is older than the current servicing line. |
| SQL Server engine | Registry has default instance MSSQLSERVER at MSSQL17.MSSQLSERVER; Setup reports version 17.0.1000.7, Enterprise Edition. Service MSSQLSERVER reports Running / Automatic. | Registry metadata identifies a local SQL Server 2025 (17.x) Enterprise installation. Not verified by connecting; no databases or data inspected. Edition is not evidence of a production edition or license decision. SQL Server 2025 extended support ends 2036-01-07. [Lifecycle](https://learn.microsoft.com/en-us/lifecycle/products/sql-server-2025). |
| SQL tools | sqlcmd resolves from the Microsoft SQL Server ODBC 18 tools path; sqlcmd -? reports 17.0.1000.7. SqlPackage and SSMS commands were not found on PATH. | sqlcmd available. SSMS and SqlPackage are NOT VERIFIED as installed elsewhere; no connection attempted. |
| Containers | Docker CLI resolves to Docker Desktop's user install; client version reports 29.8.0, but cannot connect to docker_engine because the named pipe is absent. Docker config access was denied; its contents were not read. podman did not resolve. | Docker client available; engine/daemon NOT VERIFIED / unavailable in this check. Podman not found on PATH. No container operations attempted. |
| Node/frontend tooling | node --version = v24.16.0; npm --version = 11.13.0. | Available. Node 24 is listed as LTS by the official schedule on the assessment date. [Node.js releases](https://nodejs.org/en/about/previous-releases). |
| Git | git --version = 2.39.2.windows.1. | Available. CI provider and remote build environment not assessed. |
| IDE/build tools | JetBrains Rider launcher resolves from Rider 2024.2.7; VS Code launcher resolves. Visual Studio, MSBuild, VSWhere and Rider support for .NET 10 were not verified by PATH/registry checks. | Rider and VS Code launchers available. Verify .NET 10 support; .NET SDK CLI is present. |
| Secrets/configuration | Environment variables, connection-string files, user secrets and credential stores were not enumerated. | Deliberately NOT INSPECTED to avoid displaying secrets. Apply project secret-handling policy before using credentials or data. |

## Commands and boundaries

Read-only checks included dotnet --list-sdks, dotnet --list-runtimes, dotnet --info, Get-ItemProperty on SQL Server and Windows version registry keys, Get-Service for SQL services, Get-Command for tool discovery, node --version, npm --version, git --version, sqlcmd -?, and Docker client version detection. No SQL query, connection test, installer, upgrade, configuration edit or generated project/build was run. Some WMI/CIM OS inspection returned Access denied; Windows identity/version was read from the registry and .NET host output instead.

## Implications

- .NET 10 + EF Core 10 is locally plausible, but update to a current .NET 10 servicing SDK and verify Rider before making it the team standard.
- SQL Server 2025 is locally installed as Enterprise, but this does not establish its license/use policy or match a future production target. Keep development/prod edition policy explicit.
- SQL integration tests can use the running local engine only after the owner authorizes an isolated non-sensitive test database. This assessment did not create or connect to one.
- Docker-dependent testing is not ready until an engine is available and verified. An approved host SQL service or CI SQL service is an alternative.
- Confirm Windows 10 ESU/LTSC status or use a supported host before project secrets or production data are used.

