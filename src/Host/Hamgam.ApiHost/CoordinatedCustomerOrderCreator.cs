using System.Data;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;
using Hamgam.Party.Persistence;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Hamgam.Application.Party;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

// Candidate host composition only. Do not register until real transaction and
// concurrency tests establish this protocol on an authorized isolated target.
public sealed class CoordinatedCustomerOrderCreator(SqlCustomerOrderCreator sales, SalesOrderPersistenceContext transactionContext, ICustomerOrderUnitReferenceValidator? units = null, bool checkpointGoodOnly = false,IEffectiveContextAccessor? contexts=null) : IAtomicCustomerOrderCreator
{
    public bool CheckpointGoodOnly => checkpointGoodOnly;
    public async Task<AtomicOrderCreateResult> CreateAsync(CompanyId company, CustomerOrderId orderId,
        CustomerRelationshipReference relationship, IReadOnlyList<CustomerOrderLine> lines, string key,
        Func<CancellationToken, Task<bool>> validateOwnerReferences, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(validateOwnerReferences);
        ArgumentNullException.ThrowIfNull(lines);
        if (lines.Count != 0 && units is null) throw new NotSupportedException("An authoritative transaction-bound UoM provider is required for initial lines.");
        var context=contexts is null?null:await contexts.GetAsync(ct);
        if(context?.Actor is null || context.Company!=company)return new(AtomicOrderCreateStatus.RecoveryUnavailable);
        var snapshot = lines.ToArray();
        return await sales.CreateWithActorAsync(company, orderId, relationship, snapshot, key,
            async token => await new SqlCustomerOrderMaintenanceReferenceValidator(units).ValidateReferencesAsync(
                transactionContext.Database.CurrentTransaction?.GetDbTransaction() ?? throw new InvalidOperationException("A Sales transaction is required."),
                company, relationship, snapshot, token,requireActive:checkpointGoodOnly,requireGood:checkpointGoodOnly)
                && await validateOwnerReferences(token), context.Actor,ct);
    }

    public static async Task<bool> PartyExistsWithinTransactionAsync(SalesOrderPersistenceContext salesContext,
        CompanyId company, CustomerRelationshipReference relationship, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(salesContext);
        var current = salesContext.Database.CurrentTransaction ?? throw new InvalidOperationException("A Sales transaction is required.");
        var transaction = current.GetDbTransaction();
        var connection = salesContext.Database.GetDbConnection();
        if (transaction.Connection != connection || connection.State != ConnectionState.Open || transaction.IsolationLevel != IsolationLevel.Serializable)
            throw new InvalidOperationException("An open shared serializable transaction is required.");
        var options = new DbContextOptionsBuilder<PartyDbContext>().UseSqlServer(connection).Options;
        await using var party = new PartyDbContext(options);
        await party.Database.UseTransactionAsync(transaction, ct);
        ICustomerRelationshipStore owner = new EfCustomerRelationshipStore(party);
        var found = await owner.FindByIdAsync(company, new CustomerRelationshipId(relationship.Value), ct);
        // Active and inactive relationships both satisfy capture; current state is not an eligibility test here.
        return found is not null && found.Company == company && found.Id.Value == relationship.Value;
    }
}
