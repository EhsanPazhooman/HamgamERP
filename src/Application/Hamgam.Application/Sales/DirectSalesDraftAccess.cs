using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Domain;

namespace Hamgam.Application.Sales;

public interface IDirectSalesDraftMaintenanceAuthorizer { ValueTask<bool> CanMaintainDirectAsync(IEffectiveContext context,CancellationToken ct); }
public sealed class DirectSalesDraftAccess(IEffectiveContextAccessor contexts,IDirectSalesDraftMaintenanceAuthorizer authorizer,ISalesDraftMaintenanceTransaction transaction,ISalesOrderReader reader)
{
    private sealed class Adapter(IDirectSalesDraftMaintenanceAuthorizer authorizer) : ISalesDraftAuthorizer
    {
        public ValueTask<bool> CanMaintainAsync(IEffectiveContext context,CancellationToken ct)=>authorizer.CanMaintainDirectAsync(context,ct);
        public ValueTask<bool> CanReadAsync(IEffectiveContext context,CancellationToken ct)=>ValueTask.FromResult(false);
    }
    private SalesDraftAccess Access()=>new(contexts,new Adapter(authorizer),transaction,reader);
    public ValueTask<SalesOrderAccessResult> PutLineAsync(SalesOrderId id,SalesOrderVersion version,SalesOrderLineId line,CustomerOrderProductReference product,Quantity quantity,MonetaryAmount? price,CancellationToken ct)=>Access().PutDirectLineAsync(id,version,line,product,quantity,price,ct);
    public ValueTask<SalesOrderAccessResult> RemoveLineAsync(SalesOrderId id,SalesOrderVersion version,SalesOrderLineId line,CancellationToken ct)=>Access().RemoveDirectLineAsync(id,version,line,ct);
    public ValueTask<SalesOrderAccessResult> ChangeRelationshipAsync(SalesOrderId id,SalesOrderVersion version,CustomerRelationshipReference relationship,CancellationToken ct)=>Access().ChangeRelationshipAsync(id,version,relationship,ct);
}
