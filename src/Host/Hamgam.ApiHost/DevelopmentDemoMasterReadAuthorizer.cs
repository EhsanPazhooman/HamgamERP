using Hamgam.Application.Foundation;
using Hamgam.Application.Security;

namespace Hamgam.ApiHost.G12;

// Registered only for the explicitly enabled local Development demo issuer.
// The reference read fallback is scoped to the demo identity. Product pricing
// operations require a separate trusted security-owner decision.
public sealed class DevelopmentDemoMasterReadAuthorizer(KeycloakCustomerOrderSecurity? security = null) : IMasterDataAuthorizer
{
    public ValueTask<bool> IsAllowedAsync(IEffectiveContext context, MasterOperation operation, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (context.Actor?.Value == "DEMO-ACTOR" && context.Company?.Value == "HAMGAM-DEMO" && operation is MasterOperation.ReadProduct or MasterOperation.ReadWarehouse)
            return ValueTask.FromResult(true);
        return security?.IsAllowedAsync(context, operation, ct) ?? ValueTask.FromResult(false);
    }
}
