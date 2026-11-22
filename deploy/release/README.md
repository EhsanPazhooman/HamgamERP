# Hamgam MVP release candidate ? preparation only

This package is not evidence of a production-ready or accepted release. The current Host wires its command and Keycloak security path only under explicitly configured Development bindings. A production identity/company mapping, production UoM authority, browser token provider, deployment origin and approved grants still require implementation and validation. Do not enable Development security in Production. The UI expects a trusted `window.hamgamAccessToken` provider and same-origin API routing; the prototype server is not a production gateway.

## Prepare

Install the repository-pinned .NET SDK and EF tooling and the Node dependencies using the approved environment. From a reviewed checkout, run `./deploy/release/Prepare-Package.ps1 -OutputDirectory <new-directory>`. It builds and publishes the Host and UI and generates separate idempotent EF SQL scripts for Party, Product, Inventory, Sales and Fulfillment. It does not connect to or modify SQL Server. A failed run can leave an incomplete output directory: inspect it and use a new destination when retrying.

## Database and recovery

The database operator must compare all five generated scripts, their schema-specific migration history tables and actual target state against the approved migration plan. Back up and verify restore before any approved application; rehearse against a representative restored copy. Review cross-module foreign keys and the intended order before execution. These scripts are not automatic rollback instructions. Some owner migrations deliberately disallow destructive Down operations; recover via the tested backup/restore process and an approved forward repair. Never reset or drop a database to resolve a mismatch.

## Configuration and health

Provide `ConnectionStrings__HamgamDb` using the deployment secret manager; do not check in connection strings or credentials. Configure HTTPS, log collection and an independently approved Keycloak authority, audience and Company/Actor mappings when a production binding exists. Do not infer role grants from a template. `/health/live` confirms the process responds; `/health/ready` checks configured owner bindings, connectivity and pending EF migrations, but does not certify Keycloak connectivity, business actions or acceptance. Restrict probe access at the deployment boundary. Expose the UI and API through an authenticated same-origin gateway once a real token provider exists.

No SQL migrations, deployment, end-to-end tests, restore rehearsal, security review or Checkpoint B acceptance are performed by this package. Source compilation, runtime verification and product acceptance are distinct decisions.
