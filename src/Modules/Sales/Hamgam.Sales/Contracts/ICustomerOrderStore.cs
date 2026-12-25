using System.Threading;
using System.Threading.Tasks;
using System;
using System.Collections.Generic;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Domain;

namespace Hamgam.Sales.Contracts;

// Implementations must atomically enforce ID and Company + Customer Order number uniqueness.
public interface ICustomerOrderStore
{
    ValueTask<CreateOrderStoreResult> TryCreateAsync(CustomerOrder order, CancellationToken cancellationToken);
}
// Failed means the adapter knows no order was committed. An exception after dispatch
// may instead leave the commit outcome unknown.
public enum CreateOrderStoreResult { Created, DuplicateNumber, DuplicateId, Failed }
public interface ICustomerOrderIdGenerator { CustomerOrderId NewId(); }
public interface ICustomerOrderNumberIssuer
{
    ValueTask<CustomerOrderBusinessNumber?> IssueAsync(CompanyId company, CancellationToken cancellationToken);
}

public enum AtomicOrderCreateStatus { Created, Replayed, Conflict, NumberExhausted, ReferenceUnavailable, PendingCommit, RecoveryUnavailable, LegacyRecoveryUnavailable, Prepared, Fenced }
public sealed record AtomicOrderCreateResult(AtomicOrderCreateStatus Status, CustomerOrder? Order = null, CustomerOrderVersion? Version = null);
// Candidate seam: implementations must preserve the owner validation through commit.
public interface IAtomicCustomerOrderCreator
{
    Task<AtomicOrderCreateResult> CreateAsync(CompanyId company, CustomerOrderId orderId,
        CustomerRelationshipReference relationship, IReadOnlyList<CustomerOrderLine> lines, string key,
        Func<CancellationToken, Task<bool>> validateOwnerReferences, CancellationToken ct = default);
    Task<AtomicOrderCreateResult> CreateAsync(CompanyId company, CustomerOrderId orderId,
        CustomerRelationshipReference relationship, IReadOnlyList<CustomerOrderLine> lines, string key,
        Func<CancellationToken, Task<bool>> validateOwnerReferences, CancellationToken ct, string? notes)
        => CustomerOrder.NormalizeNotes(notes) is null
            ? CreateAsync(company, orderId, relationship, lines, key, validateOwnerReferences, ct)
            : throw new NotSupportedException("This order creator cannot store notes.");
}
