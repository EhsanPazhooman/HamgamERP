using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.Fulfillment.Persistence;

public sealed record FulfillmentDestinationOption(string Id, string Number);

public sealed partial class SqlFulfillmentPlanStore
{
    public async Task<FulfillmentDestinationOption[]> ListPlannedAsync(CompanyId company, string? prefix, string? after, int take,
        CancellationToken ct, bool includeInProgress = false, bool includeCompleted = false)
    {
        var owner = Key(company.Value);
        var plans = db.Plans.AsNoTracking().Where(plan => plan.Company == owner &&
            (plan.State == 0 || (includeInProgress && plan.State == 1) || (includeCompleted && plan.State == 2)));
        if (!string.IsNullOrEmpty(prefix)) plans = plans.Where(plan => plan.Number.StartsWith(prefix));
        if (!string.IsNullOrEmpty(after)) plans = plans.Where(plan => string.Compare(plan.Number, after) > 0);
        var rows = await plans.OrderBy(plan => plan.Number).Select(plan => new { plan.Id, plan.Number }).Take(take).ToArrayAsync(ct);
        return rows.Select(row => new FulfillmentDestinationOption(Unkey(row.Id), row.Number)).ToArray();
    }
}
