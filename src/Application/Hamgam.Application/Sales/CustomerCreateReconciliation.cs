using System;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Persistence;

namespace Hamgam.Application.Sales;

// A separate explicitly supplied permission is required; no production role or
// default grant is implied.
public interface ICustomerCreateReconciliationAuthorizer
{
    ValueTask<bool> CanReconcileAsync(IEffectiveContext context,CancellationToken ct);
}

public sealed class CustomerCreateReconciliation(IEffectiveContextAccessor? contexts,ICustomerCreateReconciliationAuthorizer? authorization,SqlCustomerOrderCreator writer)
{
    public async Task<AtomicOrderCreateResult?> CloseLegacyAsync(string key,CancellationToken ct=default)
    {
        if(contexts is null || authorization is null || string.IsNullOrWhiteSpace(key) || key.Length>200)
            return null;
        var context=await contexts.GetAsync(ct);
        if(context?.Actor is null || context.Company is null || !await authorization.CanReconcileAsync(context,ct))
            return null;
        return await writer.CloseLegacyByActorAndKeyAsync(context.Company,context.Actor,key,ct);
    }

    public async Task<AtomicOrderCreateStatus> FencePreparedAsync(string key,Guid environment,CancellationToken ct=default)
    {
        if(contexts is null || authorization is null || string.IsNullOrWhiteSpace(key) || environment==Guid.Empty)return AtomicOrderCreateStatus.RecoveryUnavailable;
        var context=await contexts.GetAsync(ct);
        if(context?.Actor is null || context.Company is null || !await authorization.CanReconcileAsync(context,ct))return AtomicOrderCreateStatus.RecoveryUnavailable;
        return await writer.FencePreparedGuardedAsync(context.Company,context.Actor,key,environment,ct);
    }
}
