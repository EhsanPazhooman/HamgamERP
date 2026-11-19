using System.Data.Common;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;

// Uses the existing Party, Product and UoM owner validation in the Sales transaction.
// This adapter is not registered until a real UoM owner and trusted boundary exist.
public sealed class SqlSalesDraftReferenceValidator(SqlCustomerOrderMaintenanceReferenceValidator validator) : ISalesDraftReferenceValidator
{
    public Task<bool> ValidateAsync(DbTransaction transaction, SalesOrderDraft order, CancellationToken ct)
    {
        var lines = order.Lines.Select(line => new CustomerOrderLine(new(line.Id.Value), line.Product, line.Quantity)).ToArray();
        return validator.ValidateReferencesAsync(transaction, order.Company, order.Relationship, lines, ct);
    }
}
