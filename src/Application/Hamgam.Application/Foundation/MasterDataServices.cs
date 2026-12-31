using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Product.Contracts;
using Hamgam.Product.Domain;
using Hamgam.Inventory.Contracts;
using Hamgam.Inventory.Domain;
using Hamgam.Foundation.Contracts;

namespace Hamgam.Application.Foundation;

public enum MasterOperation { CreateProduct, ReadProduct, CreateWarehouse, ReadWarehouse, MaintainProductPrice, ReadProductPrice }
public interface IMasterDataAuthorizer { ValueTask<bool> IsAllowedAsync(IEffectiveContext context, MasterOperation operation, CancellationToken ct); }
public enum MasterResultCode { Success, ContextUnavailable, Forbidden, NotFound, IdentityConflict, InvalidQuery, InvalidInput, StaleConflict, DuplicateCode }
public sealed record MasterResult<T>(MasterResultCode Code, T? Value = default);
public sealed record MasterPage<T>(IReadOnlyList<T> Items, string? NextCursor);

// Opaque transport token, not an authorization credential or a snapshot.
public static class MasterCursor
{
    public static string Encode(byte kind, CompanyId company, string id)
    {
        var c = InternalIdentityKeyV1.Encode(company.Value); var i = InternalIdentityKeyV1.Encode(id);
        var bytes = new byte[1 + c.Length + i.Length]; bytes[0] = kind;
        Buffer.BlockCopy(c, 0, bytes, 1, c.Length); Buffer.BlockCopy(i, 0, bytes, 1 + c.Length, i.Length);
        return Convert.ToBase64String(bytes);
    }
    public static bool TryDecode(string? cursor, byte kind, CompanyId company, out string? id)
    {
        id = null;
        if (cursor is null) return true;
        if (cursor.Length > 692 || cursor.Length == 0) return false;
        try
        {
            var bytes = Convert.FromBase64String(cursor);
            if (Convert.ToBase64String(bytes) != cursor || bytes.Length < 9 || bytes[0] != kind) return false;
            var length = 2 + ((bytes[1] << 8) | bytes[2]) * 2;
            if (length < 4 || length > InternalIdentityKeyV1.MaximumBytes || 1 + length >= bytes.Length) return false;
            var c = bytes.AsSpan(1, length).ToArray(); var i = bytes.AsSpan(1 + length).ToArray();
            if (InternalIdentityKeyV1.Decode(c) != company.Value) return false;
            id = InternalIdentityKeyV1.Decode(i); return true;
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or OverflowException) { return false; }
    }
}

internal static class MasterAccess
{
    internal static async ValueTask<(IEffectiveContext? Context, MasterResultCode Error)> Check(IEffectiveContextAccessor? contexts, IMasterDataAuthorizer? authorizer, MasterOperation operation, CancellationToken ct)
    {
        if (contexts is null) return (null, MasterResultCode.ContextUnavailable);
        var context = await contexts.GetAsync(ct);
        if (context?.Actor is null || context.Company is null) return (null, MasterResultCode.ContextUnavailable);
        if (authorizer is null || !await authorizer.IsAllowedAsync(context, operation, ct)) return (null, MasterResultCode.Forbidden);
        return (context, MasterResultCode.Success);
    }
}
public sealed class ProductApplicationService(IEffectiveContextAccessor? contexts, IMasterDataAuthorizer? authorizer, IProductStore store, IProductIdGenerator ids)
{
    public const int MaximumPageSize = 100;
    public ValueTask<MasterResult<Product.Domain.Product>> CreateAsync(ProductKind kind, CancellationToken ct = default)
        => CreateAsync(kind, null, null, ct);
    public async ValueTask<MasterResult<Product.Domain.Product>> CreateAsync(ProductKind kind, string? displayName, MonetaryAmount? price, CancellationToken ct = default, UomId? uom = null, string? code = null)
    {
        var (context, error) = await MasterAccess.Check(contexts, authorizer, MasterOperation.CreateProduct, ct);
        if (context is null) return new(error);
        if (kind == ProductKind.Good && (!Product.Domain.Product.IsValidSalesPrice(price) || uom is null)) return new(MasterResultCode.InvalidInput);
        var id = ids.NewId();
        Product.Domain.Product product;
        try { product = new Product.Domain.Product(id, context.Company, kind, displayName, price, uom: uom, code: code); }
        catch (ArgumentException) { return new(MasterResultCode.InvalidInput); }
        try
        {
            if (!await store.TryCreateAsync(product, ct)) return new(MasterResultCode.IdentityConflict);
        }
        catch (DuplicateProductCodeException) { return new(MasterResultCode.DuplicateCode); }
        return new(MasterResultCode.Success, await store.FindAsync(context.Company, id, ct) ?? product);
    }
    public ValueTask<MasterResult<Product.Domain.Product>> UpdateCodeAsync(ProductId id, string? expectedVersion, string? code, CancellationToken ct)
        => MaintainDetailsAsync(id, expectedVersion, null, code, codeOnly: true, ct);

    public ValueTask<MasterResult<Product.Domain.Product>> UpdateDetailsAsync(ProductId id, string? expectedVersion,
        string? displayName, string? code, CancellationToken ct)
        => MaintainDetailsAsync(id, expectedVersion, displayName, code, codeOnly: false, ct);

    private async ValueTask<MasterResult<Product.Domain.Product>> MaintainDetailsAsync(ProductId id, string? expectedVersion,
        string? displayName, string? code, bool codeOnly, CancellationToken ct)
    {
        var (context, error) = await MasterAccess.Check(contexts, authorizer, MasterOperation.MaintainProductPrice, ct);
        if (context is null) return new(error);
        if (string.IsNullOrWhiteSpace(expectedVersion)) return new(MasterResultCode.InvalidInput);
        string normalizedCode;
        string? normalizedName;
        try
        {
            normalizedCode = Product.Domain.Product.NormalizeCode(code);
            normalizedName = codeOnly ? null : Product.Domain.Product.NormalizeDisplayName(displayName);
        }
        catch (ArgumentException) { return new(MasterResultCode.InvalidInput); }
        var existing = await store.FindAsync(context.Company, id, ct);
        if (existing is null || existing.Company != context.Company || existing.Id != id) return new(MasterResultCode.NotFound);
        try
        {
            var updated = normalizedName is null
                ? await store.UpdateCodeAsync(context.Company, id, expectedVersion, normalizedCode, ct)
                : await store.UpdateDetailsAsync(context.Company, id, expectedVersion, normalizedName, normalizedCode, ct);
            return updated is null ? new(MasterResultCode.StaleConflict) : new(MasterResultCode.Success, updated);
        }
        catch (DuplicateProductCodeException) { return new(MasterResultCode.DuplicateCode); }
    }
    public async ValueTask<MasterResult<Product.Domain.Product>> UpdateSalesPriceAsync(ProductId id, string expectedVersion, MonetaryAmount price, CancellationToken ct = default)
    {
        var (context, error) = await MasterAccess.Check(contexts, authorizer, MasterOperation.MaintainProductPrice, ct);
        if (context is null) return new(error);
        if (string.IsNullOrWhiteSpace(expectedVersion) || !Product.Domain.Product.IsValidSalesPrice(price)) return new(MasterResultCode.InvalidInput);
        var existing = await store.FindAsync(context.Company, id, ct);
        if (existing is null || existing.Company != context.Company || existing.Id != id) return new(MasterResultCode.NotFound);
        if (existing.Kind != ProductKind.Good) return new(MasterResultCode.InvalidInput);
        var updated = await store.UpdateSalesPriceAsync(context.Company, id, expectedVersion, price, ct);
        return updated is null ? new(MasterResultCode.StaleConflict) : new(MasterResultCode.Success, updated);
    }
    public async ValueTask<MasterResult<Product.Domain.Product>> UpdateUomAsync(ProductId id, string expectedVersion, UomId uom, CancellationToken ct)
    {
        var (context, error) = await MasterAccess.Check(contexts, authorizer, MasterOperation.MaintainProductPrice, ct);
        if (context is null) return new(error);
        if (string.IsNullOrWhiteSpace(expectedVersion)) return new(MasterResultCode.InvalidInput);
        var existing = await store.FindAsync(context.Company, id, ct);
        if (existing is null || existing.Company != context.Company || existing.Id != id) return new(MasterResultCode.NotFound);
        if (existing.Kind != ProductKind.Good) return new(MasterResultCode.InvalidInput);
        var updated = await store.UpdateUomAsync(context.Company, id, expectedVersion, uom, ct);
        return updated is null ? new(MasterResultCode.StaleConflict) : new(MasterResultCode.Success, updated);
    }
    public async ValueTask<MasterResult<Product.Domain.Product>> ReadAsync(ProductId id, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(id);
        var (context, error) = await MasterAccess.Check(contexts, authorizer, MasterOperation.ReadProduct, ct);
        if (context is null) return new(error);
        var found = await store.FindAsync(context.Company, id, ct);
        return found is null || found.Company != context.Company || found.Id != id ? new(MasterResultCode.NotFound) : new(MasterResultCode.Success, found);
    }
    public async ValueTask<MasterResult<IReadOnlyList<Product.Domain.Product>>> ListAsync(int limit, CancellationToken ct = default)
    {
        var page = await PageAsync(limit, null, ct);
        return new(page.Code, page.Value?.Items);
    }
    public async ValueTask<MasterResult<MasterPage<Product.Domain.Product>>> PageAsync(int limit, string? cursor = null, CancellationToken ct = default, string? query = null)
    {
        var (context, error) = await MasterAccess.Check(contexts, authorizer, MasterOperation.ReadProduct, ct);
        if (context is null) return new(error);
        var search = query?.Trim();
        if (limit < 1 || limit > MaximumPageSize || search?.Length > Product.Domain.Product.DisplayNameLimit || !MasterCursor.TryDecode(cursor, 1, context.Company, out var after)) return new(MasterResultCode.InvalidQuery);
        var afterId = after is null ? null : new ProductId(after);
        var rows = string.IsNullOrEmpty(search)
            ? await store.ListAsync(context.Company, afterId, limit + 1, ct)
            : await store.SearchAsync(context.Company, search, afterId, limit + 1, ct);
        var ordered = rows.ToArray();
        if (ordered.Length > limit + 1 || ordered.Any(x => x.Company != context.Company || (after is not null && StringComparer.Ordinal.Compare(x.Id.Value, after) <= 0)) || ordered.Zip(ordered.Skip(1), (left, right) => StringComparer.Ordinal.Compare(left.Id.Value, right.Id.Value)).Any(c => c >= 0)) throw new InvalidOperationException("Product store violated page contract.");
        var page = ordered.Take(limit).ToArray();
        return new(MasterResultCode.Success, new(page, ordered.Length > limit ? MasterCursor.Encode(1, context.Company, page[^1].Id.Value) : null));
    }
}
public sealed class WarehouseApplicationService(IEffectiveContextAccessor? contexts, IMasterDataAuthorizer? authorizer, IWarehouseStore store, IWarehouseIdGenerator ids)
{
    public const int MaximumPageSize = 100;
    public async ValueTask<MasterResult<Warehouse>> CreateAsync(CancellationToken ct = default)
    {
        var (context, error) = await MasterAccess.Check(contexts, authorizer, MasterOperation.CreateWarehouse, ct);
        if (context is null) return new(error);
        var warehouse = new Warehouse(ids.NewId(), context.Company);
        return await store.TryCreateAsync(warehouse, ct) ? new(MasterResultCode.Success, warehouse) : new(MasterResultCode.IdentityConflict);
    }
    public async ValueTask<MasterResult<Warehouse>> ReadAsync(WarehouseId id, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(id);
        var (context, error) = await MasterAccess.Check(contexts, authorizer, MasterOperation.ReadWarehouse, ct);
        if (context is null) return new(error);
        var found = await store.FindAsync(context.Company, id, ct);
        return found is null || found.Company != context.Company || found.Id != id ? new(MasterResultCode.NotFound) : new(MasterResultCode.Success, found);
    }
    public async ValueTask<MasterResult<IReadOnlyList<Warehouse>>> ListAsync(int limit, CancellationToken ct = default)
    {
        var page = await PageAsync(limit, null, ct);
        return new(page.Code, page.Value?.Items);
    }
    public async ValueTask<MasterResult<MasterPage<Warehouse>>> PageAsync(int limit, string? cursor = null, CancellationToken ct = default, string? displayName = null)
    {
        var (context, error) = await MasterAccess.Check(contexts, authorizer, MasterOperation.ReadWarehouse, ct);
        if (context is null) return new(error);
        var name = displayName?.Trim();
        if (limit < 1 || limit > MaximumPageSize || name?.Length > 100 || !MasterCursor.TryDecode(cursor, 2, context.Company, out var after)) return new(MasterResultCode.InvalidQuery);
        var afterId = after is null ? null : new WarehouseId(after);
        var rows = string.IsNullOrEmpty(name)
            ? await store.ListAsync(context.Company, afterId, limit + 1, ct)
            : await store.SearchByDisplayNameAsync(context.Company, name, afterId, limit + 1, ct);
        var ordered = rows.ToArray();
        if (ordered.Length > limit + 1 || ordered.Any(x => x.Company != context.Company || (after is not null && StringComparer.Ordinal.Compare(x.Id.Value, after) <= 0)) || ordered.Zip(ordered.Skip(1), (left, right) => StringComparer.Ordinal.Compare(left.Id.Value, right.Id.Value)).Any(c => c >= 0)) throw new InvalidOperationException("Warehouse store violated page contract.");
        var page = ordered.Take(limit).ToArray();
        return new(MasterResultCode.Success, new(page, ordered.Length > limit ? MasterCursor.Encode(2, context.Company, page[^1].Id.Value) : null));
    }
}
