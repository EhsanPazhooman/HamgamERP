using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;

namespace Hamgam.Application.Sales;

// Explicit composition only. No production identity, issuer or validator is registered here.
public sealed class SqlSalesDraftBinding(SqlSalesDraftStore store) : ISalesDraftMaintenanceTransaction, ISalesOrderReader
{
    public async ValueTask<VersionedSalesOrder?> FindAsync(CompanyId company, SalesOrderId id, CancellationToken ct)
    {
        var result = await store.FindAsync(company, id, ct);
        if (result.Status == SqlSalesDraftStatus.NotFound) return null;
        if (result.Status != SqlSalesDraftStatus.Success || result.Order is null || string.IsNullOrWhiteSpace(result.Version)) throw new InvalidOperationException("Invalid Sales owner read.");
        return new(result.Order, new(result.Version));
    }
    public async ValueTask<SalesOrderAccessResult> ExecuteAsync(CompanyId company, SalesOrderId id, SalesOrderVersion version,
        Func<SalesOrderDraft, SalesOrderAccessResult> change, CancellationToken ct)
    {
        SalesOrderAccessResult? rejected = null;
        var result = await store.MaintainAsync(company, id, version.OpaqueValue, current =>
        {
            var decision = change(current);
            if (decision.Code == SalesOrderAccessCode.Success && decision.Order is not null) return decision.Order;
            rejected = decision.Code == SalesOrderAccessCode.Success ? new(SalesOrderAccessCode.UnknownOutcome) : new(decision.Code);
            return null;
        }, ct);
        return result.Status switch
        {
            SqlSalesDraftStatus.Success when result.Order is not null && result.Version is not null => new(SalesOrderAccessCode.Success, result.Order, new(result.Version)),
            SqlSalesDraftStatus.NotFound => new(SalesOrderAccessCode.NotFound),
            SqlSalesDraftStatus.Stale => new(SalesOrderAccessCode.StaleConflict),
            SqlSalesDraftStatus.Rejected => rejected ?? new(SalesOrderAccessCode.BusinessPrecondition),
            SqlSalesDraftStatus.InvalidReference => new(SalesOrderAccessCode.InvalidInput),
            SqlSalesDraftStatus.TechnicalFailure => new(SalesOrderAccessCode.TechnicalFailure),
            _ => new(SalesOrderAccessCode.UnknownOutcome)
        };
    }
}

public interface IDirectSalesDraftAuthorizer { ValueTask<bool> CanCreateAsync(IEffectiveContext context, CancellationToken ct); }
public sealed class CreateDirectSalesDraft(IEffectiveContextAccessor? contexts, IDirectSalesDraftAuthorizer? authorizer,
    SqlSalesDraftStore? store, ISalesDraftNumberIssuer? issuer)
{
    public async ValueTask<SalesOrderAccessResult> ExecuteAsync(CustomerRelationshipReference? relationship,
        IReadOnlyList<DerivedSalesOrderLine>? lines, CancellationToken ct = default)
    {
        if (contexts is null) return new(SalesOrderAccessCode.ContextUnavailable);
        IEffectiveContext? context;
        try
        {
            context = await contexts.GetAsync(ct);
            if (context?.Actor is null || context.Company is null) return new(SalesOrderAccessCode.ContextUnavailable);
            if (authorizer is null || !await authorizer.CanCreateAsync(context, ct)) return new(SalesOrderAccessCode.Unauthorized);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return new(SalesOrderAccessCode.TechnicalFailure); }
        if (relationship is null) return new(SalesOrderAccessCode.InvalidInput);
        if (store is null || issuer is null) return new(SalesOrderAccessCode.TechnicalFailure);
        try
        {
            var result = await store.CreateDirectAsync(context.Company, new(Guid.NewGuid().ToString("N")), relationship, lines ?? Array.Empty<DerivedSalesOrderLine>(), issuer, ct);
            return result.Status switch
            {
                SqlSalesDraftStatus.Success when result.Order is not null && result.Version is not null => new(SalesOrderAccessCode.Success, result.Order, new(result.Version)),
                SqlSalesDraftStatus.InvalidReference => new(SalesOrderAccessCode.InvalidInput),
                SqlSalesDraftStatus.TechnicalFailure => new(SalesOrderAccessCode.TechnicalFailure),
                _ => new(SalesOrderAccessCode.UnknownOutcome)
            };
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return new(SalesOrderAccessCode.TechnicalFailure); }
    }
}
