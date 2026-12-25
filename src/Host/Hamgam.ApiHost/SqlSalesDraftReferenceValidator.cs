using System.Data.Common;
using Hamgam.Application.Sales;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;

// Uses the existing Party, Product and UoM owner validation in the Sales transaction.
// References and derivation are checked against their owners in the caller's
// transaction. Commitment remains closed until a transaction-bound CP-02 and
// historical snapshot authority is supplied.
public sealed class SqlSalesDraftReferenceValidator(SqlCustomerOrderMaintenanceReferenceValidator validator,SqlCheckpointApprovalPolicy? policy=null) : ISalesDraftReferenceValidator, ISalesMaterialTransactionGuard
{
    public Task<Hamgam.Foundation.Contracts.MonetaryAmount?> ReadSalesPriceAsync(DbTransaction transaction, Hamgam.Foundation.Contracts.CompanyId company, CustomerOrderProductReference product, CancellationToken ct)
        => validator.ReadSalesPriceAsync(transaction, company, product, ct);
    public Task<bool> ValidateAsync(DbTransaction transaction, SalesOrderDraft order, CancellationToken ct)
    {
        var lines = order.Lines.Select(line => new CustomerOrderLine(new(line.Id.Value), line.Product, line.Quantity)).ToArray();
        return validator.ValidateReferencesAsync(transaction, order.Company, order.Relationship, lines, ct);
    }
    public async Task<bool> ValidateAsync(DbTransaction transaction, SalesMaterialAction action, SalesOrderDraft order, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(order);
        if(action==SalesMaterialAction.Commit)
            return policy is not null && await validator.ValidateCommitmentAsync(transaction,order,ct) && await policy.IsEligibleAsync(transaction,order.Company,"SAL-10",ct,sales:order);
        if(action != SalesMaterialAction.Derive || order.Source is null || order.Commitment is not null || order.Lines.Count == 0) return false;
        foreach (var line in order.Lines)
            if (line.Price is null || (order.Discount is null && await ReadSalesPriceAsync(transaction, order.Company, line.Product, ct) != line.Price)) return false;
        return await ValidateAsync(transaction, order, ct);
    }
}
