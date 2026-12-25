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

// Existing approved Development unit reference; the original tuple remains
// available to validate legacy lines. Configured Goods use Product-owned UoM.
public sealed class DevelopmentCustomerOrderUnitValidator : ICustomerOrderUnitReferenceValidator
{
    private readonly CompanyId company;
    private readonly string product,uom;
    private DevelopmentCustomerOrderUnitValidator(CompanyId company,string product,string uom) => (this.company,this.product,this.uom)=(company,product,uom);

    // Legacy binding for historical transactions created before Product UoM.
    public string? UnitFor(CompanyId requestedCompany,string requestedProduct) =>
        requestedCompany==company && StringComparer.Ordinal.Equals(product,requestedProduct) ? uom : null;

    public string? CatalogUnit(CompanyId requestedCompany) => requestedCompany == company ? uom : null;

    public static bool TryLoad(IConfiguration config,bool development,out DevelopmentCustomerOrderUnitValidator? validator,out string diagnostic)
    {
        validator=null; diagnostic="Development UoM binding is disabled.";
        const string prefix="CheckpointA:DevelopmentUom";
        if(!development || !bool.TryParse(config[$"{prefix}:Enabled"],out var enabled) || !enabled) return false;
        if(!bool.TryParse(config[$"{prefix}:OwnerApproved"],out var approved) || !approved)
        { diagnostic=$"Explicit owner approval is required before enabling {prefix}."; return false; }
        var company=config[$"{prefix}:CompanyId"]; var product=config[$"{prefix}:ProductId"]; var uom=config[$"{prefix}:UomId"];
        if(new[] { company,product,uom }.Any(x=>string.IsNullOrWhiteSpace(x) || x.Contains('<') || x.Contains('>')))
        { diagnostic=$"Configure owner-approved {prefix}:CompanyId, ProductId and UomId."; return false; }
        try {
            InternalIdentityKeyV1.Validate(product!); InternalIdentityKeyV1.Validate(uom!);
            validator=new(new CompanyId(company!),product!,uom!);
        } catch(ArgumentException) { diagnostic=$"Configure valid {prefix}:CompanyId, ProductId and UomId."; return false; }
        diagnostic="Development UoM binding is configured."; return true;
    }
    public Task<bool> ValidateAsync(DbTransaction transaction,CompanyId company,CustomerOrderLine line,CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(transaction); ArgumentNullException.ThrowIfNull(company); ArgumentNullException.ThrowIfNull(line);
        ct.ThrowIfCancellationRequested();
        if(transaction.Connection is not SqlConnection connection || connection.State!=ConnectionState.Open || transaction.IsolationLevel!=IsolationLevel.Serializable)
            throw new InvalidOperationException("An open serializable SQL Server transaction is required.");
        return Task.FromResult(company==this.company && StringComparer.Ordinal.Equals(line.Product.Value,product) &&
            StringComparer.Ordinal.Equals(line.Quantity.Uom.Value,uom) && line.Quantity.Amount>0);
    }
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
    public Task<bool> ValidateAcceptanceAsync(DbTransaction transaction,CustomerOrder order,CancellationToken ct,bool requireGood=false)
    {
        ArgumentNullException.ThrowIfNull(order);
        return ValidateReferencesAsync(transaction,order.Company,order.Relationship,order.Lines,ct,requireActive:true,requireGood:requireGood);
    }

    public async Task<bool> ValidateCommitmentAsync(DbTransaction transaction,SalesOrderDraft order,CancellationToken ct)
    {
        if(order.Commitment?.Party is null || order.Commitment.Lines.Count==0 || transaction.Connection is not SqlConnection connection ||
           connection.State!=ConnectionState.Open || transaction.IsolationLevel!=IsolationLevel.Serializable) return false;
        var lines=order.Lines.Select(x=>new CustomerOrderLine(new(x.Id.Value),x.Product,x.Quantity)).ToArray();
        if(!await ValidateReferencesAsync(transaction,order.Company,order.Relationship,lines,ct,requireActive:true,requireGood:true)) return false;
        await using var partyDb=new PartyDbContext(new DbContextOptionsBuilder<PartyDbContext>().UseSqlServer(connection).Options);
        await using var productDb=new ProductDbContext(new DbContextOptionsBuilder<ProductDbContext>().UseSqlServer(connection).Options);
        await partyDb.Database.UseTransactionAsync(transaction,ct); await productDb.Database.UseTransactionAsync(transaction,ct);
        var relationship=await new EfCustomerRelationshipStore(partyDb).FindByIdAsync(order.Company,new CustomerRelationshipId(order.Relationship.Value),ct);
        var expected=relationship?.Party switch {
            PartyReference.Person p => new CommittedPartyReference(CommittedPartyKind.Person,p.Id.Value),
            PartyReference.Company c => new CommittedPartyReference(CommittedPartyKind.Company,c.Id.Value), _ => null };
        if(expected is null || expected!=order.Commitment.Party) return false;
        var products=new EfProductStore(productDb);
        foreach(var line in order.Commitment.Lines)
        {
            var product=await products.FindAsync(order.Company,new ProductId(line.Product.Value),ct);
            if(product is null || product.Kind!=ProductKind.Good || line.ProductKind!=CommittedProductKind.Good) return false;
        }
        return true;
    }

    public async Task<MonetaryAmount?> ReadSalesPriceAsync(DbTransaction transaction, CompanyId company, CustomerOrderProductReference product, CancellationToken ct)
    {
        if (transaction.Connection is not SqlConnection connection || transaction.IsolationLevel != IsolationLevel.Serializable)
            throw new InvalidOperationException("A serializable owner transaction is required.");
        await using var productDb = new ProductDbContext(new DbContextOptionsBuilder<ProductDbContext>().UseSqlServer(connection).Options);
        await productDb.Database.UseTransactionAsync(transaction, ct);
        var found = await new EfProductStore(productDb).FindAsync(company, new ProductId(product.Value), ct);
        return found is { Kind: ProductKind.Good } && Hamgam.Product.Domain.Product.IsValidSalesPrice(found.SalesUnitPrice) ? found.SalesUnitPrice : null;
    }

    public async Task<bool> ValidateReferencesAsync(DbTransaction transaction, CompanyId company,
        CustomerRelationshipReference relationshipReference, IReadOnlyList<CustomerOrderLine> lines, CancellationToken ct,bool requireActive=false,bool requireGood=false,bool requireConfiguredUnit=false)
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
            if (product.Uom is not null)
            {
                if (product.Uom != line.Quantity.Uom) return false;
            }
            else if ((requireConfiguredUnit && product.Kind == ProductKind.Good) || !await units!.ValidateAsync(transaction, company, line, ct)) return false;
        }
        return true;
    }
}
