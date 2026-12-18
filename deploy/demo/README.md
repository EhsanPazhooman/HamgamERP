# Local Hamgam Development/Demo

This package starts the real ASP.NET Core Host and the existing React application on loopback. The demo gateway serves the compiled UI and forwards `/candidate/` and `/health/` to the local Host, so the browser uses one origin. Starting without `-InitializeData` does not modify the database. `-InitializeData` invokes the explicit Development-only fixture initializer before starting services. Credentials are created separately and remain outside tracked files.

## Prerequisites

- A verified Development/Demo SQL Server target and a tested backup before any schema or data changes. Never use Production or a database whose identity is unknown.
- The repository's .NET SDK, EF tooling, Node and existing restored .NET and npm dependencies. Use the repository's approved dependency restoration process first.
- For Keycloak mode, a reachable HTTPS Keycloak issuer and the `hamgam-web` public browser client whose exact redirect URI includes `http://127.0.0.1:4173/`, and an authorized demo user. Configure the Host's existing Development-only identity mapping, per-action grants, Company and UoM bindings through .NET user secrets, environment variables or a private local `appsettings.Development.json`. Do not commit secrets.
- For Keycloak mode, set `HAMGAM_DEMO_OIDC_AUTHORITY` to the configured realm issuer and `HAMGAM_DEMO_OIDC_CLIENT_ID` to `hamgam-web` in the PowerShell process before startup. These are public configuration values; do not put a password, client secret or token in either. The gateway serves them at `/demo-auth.json`. If they are missing it responds unavailable.

A local issuer, when implemented and enabled by the Host, is a separate Development-only option: set `HAMGAM_DEMO_AUTH_MODE=local`, inject `HAMGAM_DEMO_USERNAME` and a `HAMGAM_DEMO_PASSWORD` of at least 20 characters from an approved secret source, and configure the matching trusted subject, action grants and a stable HTTPS-form issuer in the Host. The local issuer does not contact that issuer URL. The gateway advertises this mode and forwards `/demo/session`; it does not create an identity or assign permissions. Do not use this mode outside an isolated local Development environment.

## Start and stop

For BUG-002-B, preserve the current demo database and browser profile. Stop existing planning writers, take and verify a local backup, and apply the additive Fulfillment migration before starting with `Start-Demo.ps1 -LocalDemo`. Apply only the reviewed Fulfillment migration when other work is pending in the workspace. An existing pending plan can be looked up and explicitly closed from the planning screen. [Recovery and rollout](../../docs/decisions/BUG-002-B-Fulfillment-Command-Recovery.md)

For Physical Departure acceptance, use the existing-data restart procedure. It takes and verifies a copy-only backup, applies only the new Inventory closure migration and starts with the existing data and browser profile. [Exact restart commands and manual acceptance](../../docs/decisions/INV-04-Physical-Departure-Workspace.md#restart-the-existing-local-demo)

For UI-017 Persian date/time presentation, restart with `Stop-Demo.ps1` followed by `Start-Demo.ps1 -LocalDemo`. This frontend-only change requires no migration, initialization or reseeding. Preserve the existing browser profile and verify the current records using authenticated GET requests. [UI-017 verification](../../docs/decisions/UI-017-Shared-Persian-Date-Time-Picker.md)

From the repository root, after completing the prerequisites and verifying the local Development target:

```powershell
# Create and verify a backup and apply pending Development migrations:
.\deploy\demo\Update-Database.ps1 -Server DESKTOP-6BCK795 -Database HamgamERP -ConfirmDevelopmentTarget
# Create the isolated local credential once:
.\deploy\demo\Initialize-DemoIdentity.ps1 -EnableLocalDemo
# Initialize the demo fixture and start both services:
.\deploy\demo\Start-Demo.ps1 -LocalDemo -InitializeData
# Display credentials locally; never copy them into the repository:
.\deploy\demo\Show-DemoCredentials.ps1
# To stop the recorded local processes:
.\deploy\demo\Stop-Demo.ps1
```

The local-demo switch creates only an in-process Development security mapping for Company `HAMGAM-DEMO`, Actor `DEMO-ACTOR`, subject `demo-user`, Product/UoM binding `DEMO-PRODUCT` / `EA`, and explicit demo action grants. The security mapping alone does not create business reference or inventory records; the explicit fixture initializer creates or verifies them separately. The generated random password is encrypted with Windows user-scoped DPAPI under ignored `.runtime`; only that Windows user can decrypt it. The Host receives the password as a process environment value; the Node gateway does not. For an existing Keycloak setup, configure the environment described above and omit `-LocalDemo`.

The default application URL is `http://127.0.0.1:4173/`; Host liveness is `http://127.0.0.1:5088/health/live` and readiness is `http://127.0.0.1:5088/health/ready`. `-ApiPort` and `-WebPort` choose different loopback ports; any Keycloak redirect URI must match the chosen browser origin. The scripts build before startup, run both processes hidden, and store local process identity and logs under the ignored `.runtime` directory. Stop only terminates processes whose recorded PID, executable name and start time match. If startup reports a failed process, inspect the local logs and run Stop before retrying.

The public page is `/`, sign-in is `/login`, and the authenticated workspace is `/app`. The gateway serves each path directly for refresh and browser history. Local demo tokens are held in tab-scoped session storage until expiry or logout; they are accessible to scripts running in that origin. OIDC tokens remain in memory and a full page reload requires signing in again. Application logout clears the local token but does not revoke an upstream Keycloak or externally provided identity session.

Liveness means only that the process responds. Readiness checks configured owner bindings and migration state but does not prove Keycloak login, business rules, data coverage or an end-to-end workflow.

## Database and demo records

After independently identifying the correct local Development/Demo target, the explicit update command is:

```powershell
.\deploy\demo\Update-Database.ps1 -Server DESKTOP-6BCK795 -Database HamgamERP -ConfirmDevelopmentTarget
```

This helper is deliberately restricted to the independently verified local `DESKTOP-6BCK795 / HamgamERP` target. It requires Windows authentication, rejects a SQL Server on another machine, verifies the named target, creates and verifies a new SQL backup, generates schema-specific idempotent migration scripts, stops for potentially destructive statements, displays existing migration histories, and applies Party, Product, Inventory, Sales and Fulfillment in order. It never resets a database. If a later module fails, earlier scripts may already be committed: inspect histories and repair or restore from the verified backup. Scripts are retained in the temporary directory for review. This helper is separate from startup and was not exercised by the package's syntax check. Existing historical Actor evidence must never be fabricated.

The release package can also **generate** SQL for review using `deploy/release/Prepare-Package.ps1`; generation is not migration execution. Startup never applies migrations. With `-InitializeData`, it invokes `Initialize-DemoData.ps1` before the API starts; without the switch, initialize separately with `.\deploy\demo\Initialize-DemoData.ps1`. The fixture is Development-only and must refuse a target that does not match the verified local database.

After verified reference data and authorized grants exist, sign in and use the Persian interface to create and accept a Customer Order, derive and price the Sales Draft, commit it, plan Fulfillment, set Destination, reserve where required, record Departure, record Successful Delivery and open its Document. Direct Sales is a separate supported path; Shipment is optional. These steps require the initialized owner records, opening balance, and policies. An opening balance is a clearly identified demo bootstrap, not a receipt or a delivery event.

A focused API journey can be run with `powershell -NoProfile -ExecutionPolicy Bypass -File deploy/demo/Verify-DemoJourney.ps1 -Run`. It creates real demo orders and consumes one EA, records command evidence in the ignored runtime directory, and does not automatically retry uncertain requests. It is optional and does not replace interactive UI verification. Re-running the fixture initializer never replenishes consumed stock.

The demo fixture uses Company `HAMGAM-DEMO`, Customer relationship `DEMO-CUSTOMER`, Good `DEMO-PRODUCT`, UoM `EA`, and Warehouse `DEMO-WAREHOUSE`. Enter a positive quantity within the verified opening balance and a price/currency supported by the form. Use a new request key for each action, and take identifiers and versions from the latest owner read. For Direct Sales, use the same relationship and product without a Customer Order. Read current readiness and policy before executing; stock may have changed after another demo run.


## Scope and limitations

The current Host is composed for its explicitly configured Development security path. Production remains default-deny and requires an approved production identity and UoM integration. A successful local build or HTTP response is not proof that authentication or the full demo scenario works. Do not deploy this loopback gateway to Production. No runtime verification or formal acceptance is implied by this README; consult the actual output of the update and initialization commands.
