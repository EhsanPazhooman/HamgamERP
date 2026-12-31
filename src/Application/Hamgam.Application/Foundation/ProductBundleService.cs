using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Application.Security;
using Hamgam.Product.Contracts;

namespace Hamgam.Application.Foundation;

public sealed class ProductBundleService(IEffectiveContextAccessor? contexts, IMasterDataAuthorizer? master,
    ISalesCreateAuthorizer? sales, IProductBundleStore store)
{
    private async ValueTask<(IEffectiveContext? Context, MasterResultCode Error)> ReadAccess(bool order, CancellationToken ct)
    {
        if (!order) return await MasterAccess.Check(contexts, master, MasterOperation.ReadProductPrice, ct);
        var context = contexts is null ? null : await contexts.GetAsync(ct);
        if (context?.Actor is null || context.Company is null) return (null, MasterResultCode.ContextUnavailable);
        return sales is not null && await sales.CanCreateCustomerOrderAsync(context, ct)
            ? (context, MasterResultCode.Success) : (null, MasterResultCode.Forbidden);
    }

    public async Task<MasterResult<MasterPage<BundleSummary>>> SearchAsync(bool order, string? query, string? cursor, CancellationToken ct, bool activeOnly = false)
    {
        var (context, error) = await ReadAccess(order, ct);
        if (context is null) return new(error);
        const int size = 25;
        var kind = (byte)(activeOnly ? 10 : 8);
        query = query?.Trim() ?? "";
        var offset = 0;
        if (query.Length > BundleDefinition.NameLimit || !MasterCursor.TryDecode(cursor, kind, context.Company!, out var position) ||
            (position is not null && (!int.TryParse(position, NumberStyles.None, CultureInfo.InvariantCulture, out offset) || offset > int.MaxValue - size)))
            return new(MasterResultCode.InvalidQuery);
        var rows = await store.SearchAsync(context.Company!, order || activeOnly, query, offset, size + 1, ct);
        return new(MasterResultCode.Success, new(rows.Take(size).ToArray(), rows.Count > size
            ? MasterCursor.Encode(kind, context.Company!, (offset + size).ToString(CultureInfo.InvariantCulture)) : null));
    }

    public async Task<MasterResult<BundleDetail>> ReadAsync(bool order, Guid id, CancellationToken ct)
    {
        var (context, error) = await ReadAccess(order, ct);
        if (context is null) return new(error);
        var detail = await store.ReadAsync(context.Company!, id, order, ct);
        return detail is null ? new(MasterResultCode.NotFound) : new(MasterResultCode.Success, detail);
    }

    public async Task<MasterResult<BundleWriteResult>> SaveAsync(Guid? id, string? expectedVersion, BundleDefinition definition, CancellationToken ct)
    {
        var (context, error) = await MasterAccess.Check(contexts, master,
            id is null ? MasterOperation.CreateProduct : MasterOperation.MaintainProductPrice, ct);
        if (context is null) return new(error);
        return new(MasterResultCode.Success, await store.SaveAsync(context.Company!, id, expectedVersion, definition, ct));
    }

    public async Task<MasterResult<BundleWriteResult>> DeactivateAsync(Guid id, string version, CancellationToken ct)
    {
        var (context, error) = await MasterAccess.Check(contexts, master, MasterOperation.MaintainProductPrice, ct);
        if (context is null) return new(error);
        return new(MasterResultCode.Success, await store.DeactivateAsync(context.Company!, id, version, ct));
    }
}
