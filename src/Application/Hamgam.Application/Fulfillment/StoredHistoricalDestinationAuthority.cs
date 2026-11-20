using System;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Inventory;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;

namespace Hamgam.Application.Fulfillment;

// Readback uses the persisted Fulfillment snapshot, never current Party master
// data or the address supplied by the Delivery caller.
public sealed class StoredHistoricalDestinationAuthority(IFulfillmentPlanReader reader,IFulfillmentDestinationCompleteness completeness) : IHistoricalDestinationAuthority
{
    public async ValueTask<HistoricalDestinationSnapshot?> ReadVerifiedAsync(CompanyId company,FulfillmentId fulfillment,CancellationToken ct)
    {
        var result=await reader.FindAsync(company,fulfillment,ct);
        var plan=result.Fulfillment;
        if(result.Code!=PlanFulfillmentCode.Success || plan?.Company!=company || plan.Id!=fulfillment || plan.Destination is null ||
           await completeness.IsCompleteAsync(plan.Destination,ct)!=true) return null;
        return Capture(plan.Destination);
    }
    public static HistoricalDestinationSnapshot Capture(FulfillmentDestination destination)
        => new(JsonSerializer.SerializeToUtf8Bytes(new { schema=1,context=destination.Context.ToArray(),address=destination.Address.ToArray() }));
}
