using System.Data;
using System.Data.Common;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;
using Hamgam.Party.Persistence;
using Hamgam.Product.Contracts;
using Hamgam.Product.Domain;
using Hamgam.Product.Persistence;
using Hamgam.Sales.Domain;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

// This contract does not select a UoM catalog or Product/UoM policy. A real
// owner must supply an approved implementation using the same transaction.
public interface ICustomerOrderUnitReferenceValidator
{
    Task<bool> ValidateAsync(DbTransaction transaction, CompanyId company, CustomerOrderLine line, CancellationToken ct);
}

// Candidate composition only; not registered. Party and Product remain owners
// of their reads. All contexts enlist in the caller-owned SQL transaction.
public sealed class SqlCustomerOrderMaintenanceReferenceValidator(ICustomerOrderUnitReferenceValidator? units) : ICustomerOrderMaintenanceReferenceValidator
{
    public async Task<bool> ValidateAsync(DbTransaction transaction, CustomerOrder order, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(order);
        return await ValidateReferencesAsync(transaction, order.Company, order.Relationship, order.Lines, ct);
    }
    public Task<bool> ValidateAcceptanceAsync(DbTransaction transaction,CustomerOrder order,CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(order);
        return ValidateReferencesAsync(transaction,order.Company,order.Relationship,order.Lines,ct,requireActive:true);
    }

    public async Task<bool> ValidateReferencesAsync(DbTransaction transaction, CompanyId company,
        CustomerRelationshipReference relationshipReference, IReadOnlyList<CustomerOrderLine> lines, CancellationToken ct,bool requireActive=false,bool requireGood=false)
    {
        ArgumentNullException.ThrowIfNull(transaction); ArgumentNullException.ThrowIfNull(company);
        ArgumentNullException.ThrowIfNull(relationshipReference); ArgumentNullException.ThrowIfNull(lines);
        ct.ThrowIfCancellationRequested();
        if (transaction.Connection is not SqlConnection connection || connection.State != ConnectionState.Open || transaction.IsolationLevel != IsolationLevel.Serializable)
            throw new InvalidOperationException("An open serializable SQL Server transaction is required.");
        if (lines.Count != 0 && units is null) throw new InvalidOperationException("Authoritative UoM validation is unavailable.");
        var partyOptions = new DbContextOptionsBuilder<PartyDbContext>().UseSqlServer(connection).Options;
        var productOptions = new DbContextOptionsBuilder<ProductDbContext>().UseSqlServer(connection).Options;
        await using var partyDb = new PartyDbContext(partyOptions);
        await using var productDb = new ProductDbContext(productOptions);
        await partyDb.Database.UseTransactionAsync(transaction, ct);
        await productDb.Database.UseTransactionAsync(transaction, ct);
        if (!ReferenceEquals(partyDb.Database.CurrentTransaction?.GetDbTransaction(), transaction) ||
            !ReferenceEquals(productDb.Database.CurrentTransaction?.GetDbTransaction(), transaction) ||
            !ReferenceEquals(partyDb.Database.GetDbConnection(), connection) || !ReferenceEquals(productDb.Database.GetDbConnection(), connection))
            throw new InvalidOperationException("Owner contexts must use the supplied transaction and connection.");
        ICustomerRelationshipStore relationships = new EfCustomerRelationshipStore(partyDb);
        var relationship = await relationships.FindByIdAsync(company, new CustomerRelationshipId(relationshipReference.Value), ct);
        if (relationship is null || relationship.Company != company || relationship.Id.Value != relationshipReference.Value || (requireActive && !relationship.CanAcceptNewOrder)) return false;
        IProductStore products = new EfProductStore(productDb);
        foreach (var line in lines)
        {
            var product = await products.FindAsync(company, new ProductId(line.Product.Value), ct);
            if (product is null || product.Company != company || product.Id.Value != line.Product.Value || (requireGood && product.Kind!=ProductKind.Good)) return false;
            if (!await units!.ValidateAsync(transaction, company, line, ct)) return false;
        }
        return true;
    }
}
