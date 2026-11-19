The adjacent JSON file is a disabled template and is not loaded automatically.
For an authorized Development instance, supply the same `CheckpointA:DevelopmentSecurity`
keys through protected local configuration, .NET user secrets, or environment variables
(replace `:` with `__`, for example `CheckpointA__DevelopmentSecurity__Mappings__0__Subject`).
Set `Enabled` explicitly, provide the exact HTTPS Keycloak `Authority`, approved `Audience`,
one `Subject`, `ActorId` and `CompanyId`, and explicit `AllowCreate` / `AllowAccept` booleans.
Do not commit real identity values or credentials. Each route also requires its owner
transaction and validation bindings; this configuration alone does not enable SQL writes.

`CheckpointA:DevelopmentUom` is a separate, disabled, single-Company/Product/UoM
binding. Set `Enabled` and `OwnerApproved` only after the owner explicitly approves
both its use and the exact `CompanyId`, `ProductId` and `UomId` values. It provides
no conversion or general Product/UoM catalog. The corresponding Party and Product
records are still validated by their owners in the Sales transaction.
