using Hamgam.Application.Foundation;
using Hamgam.Application.Security;

namespace Hamgam.ApiHost.G12;

// Registered only for the explicitly enabled local Development demo issuer.
// It grants neither master-data mutation nor access to another company or actor.
public sealed class DevelopmentDemoMasterReadAuthorizer : IMasterDataAuthorizer
{
    public ValueTask<bool> IsAllowedAsync(IEffectiveContext context, MasterOperation operation, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return ValueTask.FromResult(context.Actor?.Value == "DEMO-ACTOR" && context.Company?.Value == "HAMGAM-DEMO" &&
            operation is MasterOperation.ReadProduct or MasterOperation.ReadWarehouse);
    }
}
