using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Product.Contracts;
using Hamgam.Product.Domain;

namespace Hamgam.Application.Foundation;

public sealed record FormulaTarget(FormulaBinding Binding, string Label, string? Code, string? Uom);
public sealed record FormulaSetView(FormulaSetDetail Detail, IReadOnlyList<FormulaTarget> Targets);
public sealed record FormulaCalculatedValue(string Identifier, string Label, decimal Value);
public sealed record FormulaProposedItem(string Identifier, FormulaTarget Target, decimal Quantity);
public sealed record FormulaPreview(IReadOnlyList<FormulaCalculatedValue> Results, IReadOnlyList<FormulaProposedItem> Items);
public sealed record OrderFormulaDefinition(Guid Id, string Version, IReadOnlyList<FormulaVariable> Variables);
public sealed record OrderFormulaLine(string ProductId, string Label, string Uom, decimal Quantity)
{
    [JsonIgnore] // Keep the current display code out of the order preview fingerprint.
    public string? Code { get; init; }
}
public sealed record OrderFormulaItem(FormulaTarget Target, decimal Quantity, string? BundleVersion, IReadOnlyList<OrderFormulaLine> Lines);
public sealed record OrderFormulaPreview(string CompanyId, string ActorId, string PreviewId, IReadOnlyList<OrderFormulaItem> Items);

public sealed class FormulaSetService(IEffectiveContextAccessor? contexts, IMasterDataAuthorizer? authorizer,
    IFormulaSetStore store, IProductStore products, IProductBundleStore bundles, ISalesCreateAuthorizer? sales = null)
{
    private const int MaximumOrderLinesPerPreview = 512;

    public async Task<MasterResult<MasterPage<FormulaSetSummary>>> SearchAsync(string? query, string? cursor, CancellationToken ct,
        bool forOrder = false)
    {
        var (context, error) = forOrder ? await OrderAccess(ct) : await MasterAccess.Check(contexts, authorizer, MasterOperation.ReadProductPrice, ct);
        if (context is null) return new(error);
        const int size = 25;
        var kind = (byte)(forOrder ? 11 : 9);
        query = query?.Trim() ?? "";
        var offset = 0;
        if (query.Length > FormulaSetDefinition.NameLimit || !MasterCursor.TryDecode(cursor, kind, context.Company, out var position) ||
            (position is not null && (!int.TryParse(position, NumberStyles.None, CultureInfo.InvariantCulture, out offset) || offset > int.MaxValue - size)))
            return new(MasterResultCode.InvalidQuery);
        var rows = await store.SearchAsync(context.Company, query, offset, size + 1, ct, activeOnly: forOrder);
        return new(MasterResultCode.Success, new(rows.Take(size).ToArray(), rows.Count > size
            ? MasterCursor.Encode(kind, context.Company, (offset + size).ToString(CultureInfo.InvariantCulture)) : null));
    }

    public async Task<MasterResult<FormulaSetView>> ReadAsync(Guid id, CancellationToken ct)
    {
        var (context, error) = await MasterAccess.Check(contexts, authorizer, MasterOperation.ReadProductPrice, ct);
        if (context is null) return new(error);
        var detail = await store.ReadAsync(context.Company, id, ct);
        if (detail is null) return new(MasterResultCode.NotFound);
        var targets = await ResolveTargets(context.Company, detail.Program, false, ct);
        return new(MasterResultCode.Success, new(detail, targets.Values.ToArray()));
    }

    public async Task<MasterResult<FormulaWriteResult>> SaveAsync(Guid? id, string? version, FormulaSetDefinition definition, CancellationToken ct)
    {
        var (context, error) = await MasterAccess.Check(contexts, authorizer,
            id is null ? MasterOperation.CreateProduct : MasterOperation.MaintainProductPrice, ct);
        if (context is null) return new(error);
        var code = definition.Code?.Trim();
        var name = definition.Name?.Trim();
        var description = definition.Description?.Trim();
        if (string.IsNullOrEmpty(code) || code.Length > FormulaSetDefinition.CodeLimit ||
            string.IsNullOrEmpty(name) || name.Length > FormulaSetDefinition.NameLimit ||
            description?.Length > FormulaSetDefinition.DescriptionLimit || (id is not null && string.IsNullOrWhiteSpace(version)))
            return new(MasterResultCode.InvalidInput);

        _ = new FormulaEvaluator(definition.Program);
        await ResolveTargets(context.Company, definition.Program, true, ct);
        var normalized = definition with { Code = code, Name = name, Description = string.IsNullOrEmpty(description) ? null : description };
        return new(MasterResultCode.Success, await store.SaveAsync(context.Company, id, version, normalized, ct));
    }

    public async Task<MasterResult<FormulaWriteResult>> DeactivateAsync(Guid id, string? version, CancellationToken ct)
    {
        var (context, error) = await MasterAccess.Check(contexts, authorizer, MasterOperation.MaintainProductPrice, ct);
        if (context is null) return new(error);
        if (string.IsNullOrWhiteSpace(version)) return new(MasterResultCode.InvalidInput);
        return new(MasterResultCode.Success, await store.DeactivateAsync(context.Company, id, version, ct));
    }

    public async Task<MasterResult<FormulaPreview>> PreviewAsync(FormulaProgram program,
        IReadOnlyList<KeyValuePair<string, decimal>> inputs, CancellationToken ct)
    {
        var (context, error) = await MasterAccess.Check(contexts, authorizer, MasterOperation.ReadProductPrice, ct);
        if (context is null) return new(error);
        return new(MasterResultCode.Success, await Calculate(context.Company, program, inputs, ct));
    }

    public async Task<MasterResult<OrderFormulaDefinition>> ReadForOrderAsync(Guid id, CancellationToken ct)
    {
        var (context, error) = await OrderAccess(ct);
        if (context is null) return new(error);
        var detail = await store.ReadAsync(context.Company, id, ct);
        return detail?.Set.Active == true
            ? new(MasterResultCode.Success, new(id, detail.Set.Version, detail.Program.Variables))
            : new(MasterResultCode.NotFound);
    }

    public async Task<MasterResult<OrderFormulaPreview>> PreviewForOrderAsync(Guid id, string? expectedVersion,
        IReadOnlyList<KeyValuePair<string, decimal>> inputs, string? expectedPreview, CancellationToken ct)
    {
        var (context, error) = await OrderAccess(ct);
        if (context is null) return new(error);
        if (string.IsNullOrWhiteSpace(expectedVersion)) return new(MasterResultCode.InvalidInput);
        var detail = await store.ReadAsync(context.Company, id, ct);
        if (detail?.Set.Active != true) return new(MasterResultCode.NotFound);
        if (detail.Set.Version != expectedVersion) return new(MasterResultCode.StaleConflict);

        var calculation = await Calculate(context.Company, detail.Program, inputs, ct);
        var items = new List<OrderFormulaItem>(calculation.Items.Count);
        var bundleDetails = new Dictionary<Guid, BundleDetail>();
        var lineCount = 0;
        foreach (var item in calculation.Items)
        {
            if (item.Target.Binding.Kind == FormulaBinding.Product)
            {
                if (++lineCount > MaximumOrderLinesPerPreview) throw new FormulaException("TooManyOrderLines");
                items.Add(new(item.Target, item.Quantity, null,
                    [new(item.Target.Binding.Id, item.Target.Label, item.Target.Uom!, item.Quantity) { Code = item.Target.Code }]));
                continue;
            }

            var bundleId = Guid.Parse(item.Target.Binding.Id);
            if (!bundleDetails.TryGetValue(bundleId, out var bundle))
            {
                bundle = await bundles.ReadAsync(context.Company, bundleId, activeOnly: true, ct,
                    componentLimit: MaximumOrderLinesPerPreview - lineCount + 1);
                if (bundle is null) throw new FormulaException("InvalidBinding", item.Identifier);
                bundleDetails.Add(bundleId, bundle);
            }
            lineCount += bundle.Components.Count;
            if (lineCount > MaximumOrderLinesPerPreview) throw new FormulaException("TooManyOrderLines");
            if (bundle.Components.Count == 0) throw new FormulaException("InvalidBundleComponent", item.Identifier);

            var lines = new List<OrderFormulaLine>(bundle.Components.Count);
            foreach (var (product, quantity) in bundle.Components)
            {
                if (product.Company != context.Company || product.Kind != ProductKind.Good || product.Uom is null)
                    throw new FormulaException("InvalidBundleComponent", item.Identifier);
                var scaled = ScaleComponent(quantity, item.Quantity, item.Identifier);
                lines.Add(new(product.Id.Value, product.DisplayName ?? product.Id.Value, product.Uom.Value, scaled) { Code = product.Code });
            }
            var target = item.Target with { Code = bundle.Bundle.Code, Label = bundle.Bundle.Name };
            items.Add(new(target, item.Quantity, bundle.Bundle.Version, lines));
        }
        // Compare the current plan with the preview. This fingerprint is a
        // concurrency precondition. The Product code is display data and does not affect the plan.
        var companyId = context.Company.Value;
        var actorId = context.Actor.Value;
        var previewId = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            companyId, actorId, id, expectedVersion, inputs,
            items = items.Select(item => item.Target.Binding.Kind == FormulaBinding.Product
                ? item with { Target = item.Target with { Code = null } }
                : item)
        })));
        return expectedPreview is null || expectedPreview == previewId
            ? new(MasterResultCode.Success, new(companyId, actorId, previewId, items))
            : new(MasterResultCode.StaleConflict);
    }

    private static decimal ScaleComponent(decimal quantity, decimal wholeFactor, string identifier)
    {
        if (quantity <= 0) throw new FormulaException("InvalidBundleComponent", identifier);
        // A decimal multiply may round if the exact scaled value exceeds its available precision.
        var text = FormulaNumber.Text(quantity);
        var point = text.IndexOf('.');
        var scale = point < 0 ? 0 : text.Length - point - 1;
        var digits = BigInteger.Parse(text.Replace(".", ""), CultureInfo.InvariantCulture);
        var scaled = (digits * new BigInteger(wholeFactor)).ToString(CultureInfo.InvariantCulture).PadLeft(scale + 1, '0');
        if (scale != 0) scaled = scaled.Insert(scaled.Length - scale, ".");
        return FormulaNumber.TryParse(scaled, out var value) ? value : throw new FormulaException("InvalidBundleQuantity", identifier);
    }

    private async ValueTask<(IEffectiveContext? Context, MasterResultCode Error)> OrderAccess(CancellationToken ct)
    {
        var context = contexts is null ? null : await contexts.GetAsync(ct);
        if (context?.Actor is null || context.Company is null) return (null, MasterResultCode.ContextUnavailable);
        return sales is not null && await sales.CanCreateCustomerOrderAsync(context, ct)
            ? (context, MasterResultCode.Success) : (null, MasterResultCode.Forbidden);
    }

    private async Task<FormulaPreview> Calculate(CompanyId company, FormulaProgram program,
        IReadOnlyList<KeyValuePair<string, decimal>> inputs, CancellationToken ct)
    {
        var values = new FormulaEvaluator(program).Evaluate(inputs);
        var targets = await ResolveTargets(company, program, true, ct);
        var results = new List<FormulaCalculatedValue>(values.Count);
        var items = new List<FormulaProposedItem>();
        for (var i = 0; i < values.Count; i++)
        {
            var formula = program.Formulas[i];
            var amount = values[i];
            if (formula.Binding is { } binding)
            {
                if (amount < 0 || (binding.Kind == FormulaBinding.Bundle && amount != decimal.Truncate(amount)))
                    throw new FormulaException("InvalidOutput", formula.Identifier);
                if (amount > 0) items.Add(new(formula.Identifier, targets[binding], amount));
            }
            results.Add(new(formula.Identifier, formula.Label, amount));
        }
        return new(results, items);
    }

    private async Task<Dictionary<FormulaBinding, FormulaTarget>> ResolveTargets(CompanyId company, FormulaProgram program,
        bool requireEligible, CancellationToken ct)
    {
        var targets = new Dictionary<FormulaBinding, FormulaTarget>();
        foreach (var formula in program.Formulas)
        {
            if (formula.Binding is not { } binding || targets.ContainsKey(binding)) continue;
            FormulaTarget? target = null;
            if (binding.Kind == FormulaBinding.Product && binding.Id is { Length: > 0 and <= 128 })
            {
                ProductId id;
                try { id = new ProductId(binding.Id); }
                catch (ArgumentException) { throw new FormulaException("InvalidBinding", formula.Identifier); }
                var product = await products.FindAsync(company, id, ct);
                if (product?.Company == company && product.Id == id && product is { Kind: ProductKind.Good, Uom: not null })
                    target = new(binding, product.DisplayName ?? id.Value, product.Code, product.Uom.Value);
            }
            else if (binding.Kind == FormulaBinding.Bundle && Guid.TryParseExact(binding.Id, "D", out var id))
            {
                var bundle = await bundles.ReadSummaryAsync(company, id, activeOnly: true, ct);
                if (bundle is not null) target = new(binding, bundle.Name, bundle.Code, null);
            }
            if (target is not null) targets.Add(binding, target);
            else if (requireEligible) throw new FormulaException("InvalidBinding", formula.Identifier);
        }
        return targets;
    }
}
