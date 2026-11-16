using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using FoundationCompany = Hamgam.Foundation.Contracts.CompanyId;

namespace Hamgam.ApiHost.G12;

// No implementation of the owner source is registered; no SQL or token is inferred here.
public sealed class CustomerOrderMaterialReader(ICustomerOrderReadMaterialSource source) : IVersionedCustomerOrderReader
{
    public async ValueTask<VersionedCustomerOrder?> FindAsync(FoundationCompany company, CustomerOrderId id, CancellationToken ct)
    {
        var material = await source.FindAsync(company,id,ct);
        if (material is null) return null;
        if (material.Company != company || material.Id != id) return null;
        var restored = CustomerOrderReadMaterialMapper.Restore(material);
        return new(restored.Order,restored.Version);
    }
}
