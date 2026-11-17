using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Fulfillment.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.Application.Fulfillment;

// Unbound: matching policy, constraints, snapshot consistency and durable uniqueness remain open.
public sealed class G12DeliveryHistoryStoreReader(G12DeliveryReadContext db) : IDeliveryHistoryReader
{
    public ValueTask<DeliveryHistoryFacts?> ByFulfillmentAsync(CompanyId c,FulfillmentId id,CancellationToken ct) => Read(c,id.Value,0,ct);
    public ValueTask<DeliveryHistoryFacts?> ByDeliveryAsync(CompanyId c,DeliveryId id,CancellationToken ct) => Read(c,id.Value,1,ct);
    public ValueTask<DeliveryHistoryFacts?> ByDocumentAsync(CompanyId c,DeliveryDocumentId id,CancellationToken ct) => Read(c,id.Value,2,ct);
    // Business-number equality and lifetime ownership are not approved.
    public ValueTask<DeliveryHistoryFacts?> ByNumberAsync(CompanyId c,DeliveryDocumentNumber n,CancellationToken ct) { ct.ThrowIfCancellationRequested(); throw new NotSupportedException("Number matching is unbound."); }
    private async ValueTask<DeliveryHistoryFacts?> Read(CompanyId c,string id,int kind,CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(c); ct.ThrowIfCancellationRequested();
        var query=db.Deliveries.AsNoTracking().Include(x=>x.Lines).AsSingleQuery().Where(x=>x.Company==c.Value);
        query=kind switch { 0=>query.Where(x=>x.FulfillmentId==id),1=>query.Where(x=>x.DeliveryId==id),_=>query.Where(x=>x.DocumentId==id) };
        var row=await query.SingleOrDefaultAsync(ct); if(row is null) return null;
        var actual=kind==0 ? row.FulfillmentId : kind==1 ? row.DeliveryId : row.DocumentId;
        if(!StringComparer.Ordinal.Equals(row.Company,c.Value) || !StringComparer.Ordinal.Equals(actual,id)) throw new InvalidOperationException("Inconsistent owner lookup.");
        var facts=DeliveryHistoryMapper.Restore(row); return new(facts.Delivery,facts.Document);
    }
}
