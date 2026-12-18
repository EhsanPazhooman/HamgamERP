using System;
using System.Diagnostics;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Party;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Fulfillment.Persistence;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Hamgam.Application.Fulfillment;

public sealed record FulfillmentCreateRecoveryResult(string Code, PlannedFulfillment? Plan = null, string? Version = null,
    JsonElement? OriginalRequest = null);

public sealed class SqlFulfillmentCreateRecovery(SqlFulfillmentPlanStore plans, IEffectiveContextAccessor? contexts,
    IPlanFulfillmentAuthorizer? authorization, SalesOrderPersistenceContext? sales = null,
    TimeProvider? clock = null, ILogger<SqlFulfillmentCreateRecovery>? logger = null)
{
    public Task<FulfillmentCreateRecoveryResult> ReadAsync(string source, string key, CancellationToken ct = default) =>
        LookupAsync(source, key, closeUnused: false, ct);

    public Task<FulfillmentCreateRecoveryResult> CloseUnusedAsync(string source, string key, CancellationToken ct = default) =>
        LookupAsync(source, key, closeUnused: true, ct);

    private async Task<FulfillmentCreateRecoveryResult> LookupAsync(string source, string key, bool closeUnused, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(source) || source.Length > InternalIdentityKeyV1.MaximumCodeUnits ||
            string.IsNullOrWhiteSpace(key) || key.Length > 200) return new("InvalidInput");
        try
        {
            if (contexts is null || authorization is null) return new("ContextUnavailable");
            var context = await contexts.GetAsync(ct);
            if (context?.Company is null || context.Actor is null) return new("ContextUnavailable");
            if (!await authorization.CanPlanAsync(context, ct)) return new("Unauthorized");

            if (closeUnused)
            {
                if (sales is null) return new("RecoveryUnavailable");
                var companyKey = InternalIdentityKeyV1.Encode(context.Company.Value);
                var sourceKey = InternalIdentityKeyV1.Encode(source);
                if (!await sales.DraftHeaders.AsNoTracking().AnyAsync(x => x.Company == companyKey && x.Id == sourceKey, ct))
                    return new("NotFound");
            }

            var keyBytes = JsonSerializer.SerializeToUtf8Bytes(new[] { context.Actor.Value, key });
            var outcome = await plans.LookupCreateKeyAsync(context.Company, source, keyBytes, closeUnused,
                (clock ?? TimeProvider.System).GetUtcNow(), ct);
            var result = outcome.Result;
            return result.Status switch
            {
                SqlPlanStatus.Success when result.Replayed && result.Plan is not null && outcome.OriginalRequest is not null
                    => new("Success", result.Plan, result.Version, outcome.OriginalRequest),
                SqlPlanStatus.NotApplied => new("NotApplied"),
                SqlPlanStatus.InProgress => new("InProgress"),
                SqlPlanStatus.CorrelationConflict => new("CorrelationConflict"),
                SqlPlanStatus.TechnicalFailure => new("RecoveryUnavailable"),
                _ => new("UnknownOutcome")
            };
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception error)
        {
            logger?.LogWarning("Fulfillment key recovery failed before returning a result; CloseUnused={CloseUnused}, TraceId={TraceId}, ExceptionType={ExceptionType}",
                closeUnused, Activity.Current?.TraceId.ToString(), error.GetType().Name);
            return new("RecoveryUnavailable");
        }
    }
}
