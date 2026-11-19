using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Domain;

namespace Hamgam.Application.Sales;

public enum SalesProgress { AcceptedWithoutSalesOrder, Draft, Committed }
public sealed record SalesProgressResult(SalesOrderAccessCode Code, SalesProgress? Progress = null, CustomerOrder? Source = null, SalesOrderDraft? Order = null);
public sealed record SalesSourceFacts(CustomerOrder? Source, SalesOrderDraft? Derived);
// A single owner read supplies actual source and lifetime-derived ownership, not a projection.
public interface ISalesSourceReader { ValueTask<SalesSourceFacts> FindAsync(CompanyId company, CustomerOrderId source, CancellationToken ct); }
public sealed class ReadSalesProgress(IEffectiveContextAccessor? contexts, ISalesDraftAuthorizer? authorizer, ISalesSourceReader? reader, ISalesOrderReader? orders = null)
{
    public async ValueTask<SalesProgressResult> ExecuteAsync(CustomerOrderId? id, CancellationToken ct = default)
    {
        if (contexts is null) return new(SalesOrderAccessCode.ContextUnavailable);
        IEffectiveContext? context;
        try
        {
            context = await contexts.GetAsync(ct);
            if (context?.Actor is null || context.Company is null) return new(SalesOrderAccessCode.ContextUnavailable);
            if (authorizer is null || !await authorizer.CanReadAsync(context, ct)) return new(SalesOrderAccessCode.Unauthorized);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return new(SalesOrderAccessCode.TechnicalFailure); }
        if (id is null) return new(SalesOrderAccessCode.InvalidInput);
        if (reader is null) return new(SalesOrderAccessCode.TechnicalFailure);
        try
        {
            var facts = await reader.FindAsync(context.Company, id, ct);
            var source = facts.Source; var derived = facts.Derived;
            if (source is null || source.Id != id || source.Company != context.Company) return new(SalesOrderAccessCode.NotFound);
            if (source.State != CustomerOrderState.Accepted) return new(SalesOrderAccessCode.BusinessPrecondition);
            if (derived is not null && (derived.Company != context.Company || derived.Source != source.Id || derived.Relationship != source.Relationship ||
                derived.Lines.Count != source.Lines.Count || derived.Lines.Select(x => x.SourceLineId).Distinct().Count() != derived.Lines.Count || derived.Lines.Any(line => !source.Lines.Any(original => original.Id == line.SourceLineId && original.Product == line.Product && original.Quantity == line.Quantity)))) return new(SalesOrderAccessCode.TechnicalFailure);
            return new(SalesOrderAccessCode.Success, derived is null ? SalesProgress.AcceptedWithoutSalesOrder : derived.Commitment is null ? SalesProgress.Draft : SalesProgress.Committed, source, derived);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return new(SalesOrderAccessCode.TechnicalFailure); }
    }
    // The source read must authoritatively include lifetime ownership, including future final outcomes.
    public async ValueTask<SalesProgressResult> BySalesOrderAsync(SalesOrderId? id, CancellationToken ct = default)
    {
        if (contexts is null) return new(SalesOrderAccessCode.ContextUnavailable);
        IEffectiveContext? context;
        try
        {
            context = await contexts.GetAsync(ct);
            if (context?.Actor is null || context.Company is null) return new(SalesOrderAccessCode.ContextUnavailable);
            if (authorizer is null || !await authorizer.CanReadAsync(context, ct)) return new(SalesOrderAccessCode.Unauthorized);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return new(SalesOrderAccessCode.TechnicalFailure); }
        if (id is null) return new(SalesOrderAccessCode.InvalidInput);
        if (orders is null) return new(SalesOrderAccessCode.TechnicalFailure);
        try
        {
            var record = await orders.FindAsync(context.Company, id, ct);
            if (record is null) return new(SalesOrderAccessCode.NotFound);
            if (record.Version is null || string.IsNullOrWhiteSpace(record.Version.OpaqueValue)) return new(SalesOrderAccessCode.TechnicalFailure);
            var order = record.Order;
            if (order is null || order.Company != context.Company || order.Id != id) return new(SalesOrderAccessCode.NotFound);
            if (order.Source is null) return new(SalesOrderAccessCode.Success, order.Commitment is null ? SalesProgress.Draft : SalesProgress.Committed, null, order);
            if (reader is null) return new(SalesOrderAccessCode.TechnicalFailure);
            var facts = await reader.FindAsync(context.Company, order.Source, ct);
            var source = facts.Source;
            if (source is null || source.Company != context.Company || source.Id != order.Source || source.State != CustomerOrderState.Accepted ||
                source.Relationship != order.Relationship || facts.Derived is null || !SalesOrderFacts.Equal(order, facts.Derived) ||
                source.Lines.Count != order.Lines.Count || order.Lines.Select(x => x.SourceLineId).Distinct().Count() != order.Lines.Count ||
                order.Lines.Any(line => !source.Lines.Any(original => original.Id == line.SourceLineId && original.Product == line.Product && original.Quantity == line.Quantity)))
                return new(SalesOrderAccessCode.TechnicalFailure);
            return new(SalesOrderAccessCode.Success, order.Commitment is null ? SalesProgress.Draft : SalesProgress.Committed, source, order);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return new(SalesOrderAccessCode.TechnicalFailure); }
    }}
