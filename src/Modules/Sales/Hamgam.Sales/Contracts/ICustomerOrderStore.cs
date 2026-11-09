using System.Threading;
using System.Threading.Tasks;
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
