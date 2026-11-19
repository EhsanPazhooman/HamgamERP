using System.Data.Common;
using Hamgam.Application.Sales;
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
