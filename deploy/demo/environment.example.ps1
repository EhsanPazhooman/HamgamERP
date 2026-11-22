# Copy this file outside the repository or use your process environment.
# Replace only with settings belonging to the verified local Development/Demo setup.
# Never store credentials or tokens in this repository.
# $env:ConnectionStrings__HamgamDb = '<secret-manager connection string>'
# $env:HAMGAM_DEMO_OIDC_AUTHORITY = 'https://<keycloak-host>/realms/<realm>'
# $env:HAMGAM_DEMO_OIDC_CLIENT_ID = 'hamgam-web'
# Development security and UoM configuration are loaded by the Host through
# appsettings.Development.json, .NET user secrets, or environment variables.
# Supply explicitly authorized subject/Company/Actor mappings and grants there.
# If the separately enabled Development-only local issuer is used instead of Keycloak:
# $env:HAMGAM_DEMO_AUTH_MODE = 'local'
# Inject HAMGAM_DEMO_USERNAME and HAMGAM_DEMO_PASSWORD from an approved secret store.
# Configure the same authorized subject/Company/Actor mapping in the Host.
