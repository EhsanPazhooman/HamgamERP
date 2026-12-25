using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Domain;

namespace Hamgam.Sales.Contracts;

// Owner supplies one consistent historical snapshot and its version; no storage schema is implied.
public sealed record CustomerOrderReadMaterial(CustomerOrderId Id, CompanyId Company, CustomerRelationshipReference Relationship,
    CustomerOrderBusinessNumber Number, IReadOnlyList<CustomerOrderLine> Lines, CustomerOrderState State,
    CustomerOrderAcceptance? Acceptance, CustomerOrderRejection? Rejection, CustomerOrderVersion Version, string? Notes = null, AcceptancePricing? Pricing = null);
public interface ICustomerOrderReadMaterialSource
{
    ValueTask<CustomerOrderReadMaterial?> FindAsync(CompanyId company, CustomerOrderId id, CancellationToken ct);
}
public sealed record RestoredCustomerOrderRead(CustomerOrder Order, CustomerOrderVersion Version);
public static class CustomerOrderReadMaterialMapper
{
    public static RestoredCustomerOrderRead Restore(CustomerOrderReadMaterial material)
    {
        ArgumentNullException.ThrowIfNull(material);
        var snapshot = new CustomerOrderSnapshot(material.Id,material.Company,material.Relationship,material.Number,
            material.Lines,material.State,material.Acceptance,material.Rejection,material.Version,material.Notes,material.Pricing);
        return new(snapshot.Restore(),snapshot.Version);
    }
}
