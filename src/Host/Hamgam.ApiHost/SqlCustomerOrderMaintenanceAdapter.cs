using System.Data.Common;
using Hamgam.Application.Sales;
using Hamgam.Application.Party;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;

// A deployment must provide an authoritative implementation that reads each
// relevant owner within this exact transaction and holds validity through commit.
// No implementation or production registration is supplied here.
public interface ICustomerOrderMaintenanceReferenceValidator
{
    Task<bool> ValidateAsync(DbTransaction transaction, CustomerOrder order, CancellationToken ct);
}

// Replay and applicable CP-02 facts must remain valid in the same transaction.
// No physical replay policy is selected here.
public interface ICustomerOrderAcceptanceCoordinator
{
    Task<CustomerOrderActionResult?> BeginAsync(DbTransaction transaction,CompanyId company,ActorId actor,CustomerOrderId id,CustomerOrderVersion version,string key,CancellationToken ct);
    Task<bool> ValidateAsync(DbTransaction transaction,CompanyId company,CustomerOrder accepted,CancellationToken ct);
    Task CompleteAsync(DbTransaction transaction,CompanyId company,ActorId actor,CustomerOrderId id,CustomerOrderVersion version,string key,CustomerOrder accepted,CustomerOrderVersion resultVersion,CancellationToken ct);
}

public sealed class SqlCustomerOrderAcceptanceAdapter(SqlCustomerOrderMaintenance writer,IEffectiveContextAccessor contexts,ICustomerOrderAcceptanceCoordinator coordinator,SqlCustomerOrderMaintenanceReferenceValidator references,bool checkpointGoodOnly=false) : ICustomerOrderAcceptanceTransaction
{
    public async ValueTask<CustomerOrderActionResult> ExecuteAsync(CompanyId company,CustomerOrderId id,CustomerOrderVersion version,string key,
        Func<CustomerOrder,CancellationToken,ValueTask<CustomerOrderActionResult>> decide,CancellationToken ct)
    {
        var context=await contexts.GetAsync(ct);
        if(context?.Actor is null || context.Company!=company) return new(CustomerOrderActionCode.ContextUnavailable);
        var actor=context.Actor; CustomerOrderActionResult? rejected=null;
        var result=await writer.AcceptAsync(company,id,version,
            async (tx,token)=> { rejected=await coordinator.BeginAsync(tx,company,actor,id,version,key,token); return rejected is null; },
            async (order,token)=> { var outcome=await decide(order,token); if(outcome.Code!=CustomerOrderActionCode.Success || outcome.Order?.Acceptance?.Actor!=actor) { rejected=outcome.Code==CustomerOrderActionCode.Success?new(CustomerOrderActionCode.UnknownOutcome):new(outcome.Code); return null; } return outcome.Order; },
            async (tx,order,token)=>await references.ValidateAcceptanceAsync(tx,order,token,requireGood:checkpointGoodOnly) && await coordinator.ValidateAsync(tx,company,order,token),
            (tx,order,resultVersion,token)=>coordinator.CompleteAsync(tx,company,actor,id,version,key,order,resultVersion,token),ct);
        return result.Status switch {
            SqlMaintenanceStatus.Committed when result.Order is not null && result.Version is not null=>new(CustomerOrderActionCode.Success,result.Order,Version:result.Version),
            SqlMaintenanceStatus.NotFound=>new(CustomerOrderActionCode.NotFound),SqlMaintenanceStatus.Stale=>new(CustomerOrderActionCode.StaleConflict),
            SqlMaintenanceStatus.Rejected when rejected?.Code==CustomerOrderActionCode.Success && (rejected.Version is null || string.IsNullOrWhiteSpace(rejected.Version.OpaqueValue))=>new(CustomerOrderActionCode.UnknownOutcome),
            SqlMaintenanceStatus.Rejected=>rejected??new(CustomerOrderActionCode.BusinessPrecondition),SqlMaintenanceStatus.InvalidReference=>new(CustomerOrderActionCode.BusinessPrecondition),
            SqlMaintenanceStatus.TechnicalFailure=>new(CustomerOrderActionCode.TechnicalFailure),_=>new(CustomerOrderActionCode.UnknownOutcome) };
    }
}

public sealed class SqlCustomerOrderMaintenanceAdapter(SqlCustomerOrderMaintenance writer,
    ICustomerOrderMaintenanceReferenceValidator validator) : ICustomerOrderMaintenanceTransaction
{
    public async ValueTask<CustomerOrderActionResult> ExecuteAsync(CompanyId company, CustomerOrderId id, CustomerOrderVersion version,
        Func<CustomerOrder, CancellationToken, ValueTask<CustomerOrderActionResult>> change, CancellationToken ct)
    {
        CustomerOrderActionResult? rejected = null;
        var result = await writer.ExecuteAsync(company, id, version, async (current, token) =>
        {
            var outcome = await change(current, token);
            if (outcome.Code == CustomerOrderActionCode.Success && outcome.Order is not null) return outcome.Order;
            rejected = outcome.Code == CustomerOrderActionCode.Success ? new(CustomerOrderActionCode.UnknownOutcome) : new(outcome.Code);
            return null;
        }, validator.ValidateAsync, ct);
        return result.Status switch
        {
            SqlMaintenanceStatus.Committed when result.Order is not null => new(CustomerOrderActionCode.Success, result.Order),
            SqlMaintenanceStatus.NotFound => new(CustomerOrderActionCode.NotFound),
            SqlMaintenanceStatus.Stale => new(CustomerOrderActionCode.StaleConflict),
            SqlMaintenanceStatus.Rejected => rejected ?? new(CustomerOrderActionCode.BusinessPrecondition),
            SqlMaintenanceStatus.InvalidReference => new(CustomerOrderActionCode.InvalidInput),
            SqlMaintenanceStatus.TechnicalFailure => new(CustomerOrderActionCode.TechnicalFailure),
            _ => new(CustomerOrderActionCode.UnknownOutcome)
        };
    }
}
