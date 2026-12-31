using Hamgam.Application.Foundation;
using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Product.Contracts;
using Hamgam.Product.Domain;
using Hamgam.Product.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

public sealed class FormulaSetSqlTests
{
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access(CompanyId company, params MasterOperation[] allowed) : IEffectiveContextAccessor, IMasterDataAuthorizer
    {
        public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) =>
            ValueTask.FromResult<IEffectiveContext?>(new Context(new("tester"), company));
        public ValueTask<bool> IsAllowedAsync(IEffectiveContext context, MasterOperation operation, CancellationToken ct) =>
            ValueTask.FromResult(allowed.Contains(operation));
    }

    private sealed class SalesAccess(bool allowed) : ISalesCreateAuthorizer
    {
        public ValueTask<bool> CanCreateCustomerOrderAsync(IEffectiveContext context, CancellationToken ct) => ValueTask.FromResult(allowed);
    }

    [Fact]
    public async Task Order_formula_execution_checks_access_and_current_material_on_confirmation()
    {
        var server = Environment.GetEnvironmentVariable("HAMGAM_PRICING_SQL_SERVER");
        if (string.IsNullOrWhiteSpace(server)) Assert.Skip("Isolated SQL Server opt-in required.");
        var database = "HamgamOrderFormula_" + Guid.NewGuid().ToString("N");
        var options = new DbContextOptionsBuilder<ProductDbContext>()
            .UseSqlServer($"Server={server};Database={database};Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Pooling=False",
                sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "product")).Options;
        await using var db = new ProductDbContext(options);
        var ct = TestContext.Current.CancellationToken;
        var company = new CompanyId("seller-company");
        var products = new EfProductStore(db);
        var bundles = new EfProductBundleStore(db);
        var sets = new EfFormulaSetStore(db);
        var master = new Access(company, MasterOperation.ReadProductPrice, MasterOperation.CreateProduct, MasterOperation.MaintainProductPrice);
        var seller = new Access(company);
        var foreign = new Access(new("foreign"));
        var maintenance = new FormulaSetService(master, master, sets, products, bundles, new SalesAccess(false));
        var execution = new FormulaSetService(seller, seller, sets, products, bundles, new SalesAccess(true));
        var crossCompany = new FormulaSetService(foreign, foreign, sets, products, bundles, new SalesAccess(true));
        try
        {
            await db.Database.MigrateAsync(ct);
            foreach (var (productId, unit) in new[] { ("goods", "EA"), ("other-goods", "KG") })
                Assert.True(await products.TryCreateAsync(new(new(productId), company, ProductKind.Good, productId,
                    new(1, new("IRR")), uom: new(unit)), ct));
            Assert.True(await products.TryCreateAsync(new(new("service"), company, ProductKind.Service), ct));
            var kit = new BundleDefinition("KIT", "Kit", null, [new(new("goods"), 2.5m), new(new("other-goods"), 0.25m)]);
            var kitId = (await bundles.SaveAsync(company, null, null, kit, ct)).Id!.Value;
            var good = new FormulaBinding(FormulaBinding.Product, "goods");
            var bundle = new FormulaBinding(FormulaBinding.Bundle, kitId.ToString());
            var program = new FormulaProgram([new("width", "Width", "m", 2)],
                [new("units", "Units", "width * 1.25", good), new("repeat", "Repeat", "units", good),
                    new("kits", "Kits", "ROUNDDOWN(width, 0)", bundle), new("extraKit", "Extra Kit", "1", bundle),
                    new("skip", "Skip", "0", good)]);
            var definition = new FormulaSetDefinition("FORM-1", "Estimate", null, program);
            var id = (await maintenance.SaveAsync(null, null, definition, ct)).Value!.Id!.Value;
            var inactiveId = (await maintenance.SaveAsync(null, null, definition with { Code = "FORM-2" }, ct)).Value!.Id!.Value;
            var inactive = (await maintenance.ReadAsync(inactiveId, ct)).Value!.Detail.Set;
            await maintenance.DeactivateAsync(inactiveId, inactive.Version, ct);

            Assert.Equal(id, Assert.Single((await execution.SearchAsync("form", null, ct, forOrder: true)).Value!.Items).Id);
            Assert.Equal(id, Assert.Single((await execution.SearchAsync("estim", null, ct, forOrder: true)).Value!.Items).Id);
            Assert.Empty((await crossCompany.SearchAsync(null, null, ct, forOrder: true)).Value!.Items);
            Assert.Equal(MasterResultCode.NotFound, (await crossCompany.ReadForOrderAsync(id, ct)).Code);
            Assert.Equal(MasterResultCode.NotFound, (await execution.ReadForOrderAsync(inactiveId, ct)).Code);
            Assert.Equal(MasterResultCode.Forbidden, (await maintenance.SearchAsync(null, null, ct, forOrder: true)).Code);
            Assert.Equal(MasterResultCode.Forbidden, (await maintenance.ReadForOrderAsync(id, ct)).Code);
            Assert.Equal(MasterResultCode.Forbidden, (await execution.ReadAsync(id, ct)).Code);
            Assert.Equal(MasterResultCode.Forbidden, (await execution.SaveAsync(null, null, definition, ct)).Code);

            var selected = (await execution.ReadForOrderAsync(id, ct)).Value!;
            Assert.Equal(new FormulaVariable("width", "Width", "m", 2), Assert.Single(selected.Variables));
            var version = selected.Version;
            var input = new KeyValuePair<string, decimal>[] { new("width", 3) };
            Assert.Equal(MasterResultCode.Forbidden, (await maintenance.PreviewForOrderAsync(id, version, input, null, ct)).Code);
            Assert.Equal(MasterResultCode.NotFound, (await crossCompany.PreviewForOrderAsync(id, version, input, null, ct)).Code);
            var preview = (await execution.PreviewForOrderAsync(id, version, input, null, ct)).Value!;
            Assert.Equal(new[] { 3.75m, 3.75m, 3m, 1m }, preview.Items.Select(x => x.Quantity));
            Assert.Equal(new[] { "goods", "other-goods" }, preview.Items[2].Lines.Select(x => x.ProductId));
            Assert.Equal(new[] { 7.5m, 0.75m }, preview.Items[2].Lines.Select(x => x.Quantity));
            Assert.Equal(new[] { 2.5m, 0.25m }, preview.Items[3].Lines.Select(x => x.Quantity));
            var confirmation = (await execution.PreviewForOrderAsync(id, version, input, preview.PreviewId, ct)).Value!;
            Assert.Equal(preview.PreviewId, confirmation.PreviewId);
            Assert.Equal(preview.Items.SelectMany(x => x.Lines), confirmation.Items.SelectMany(x => x.Lines));
            var originalGood = (await products.FindAsync(company, new("goods"), ct))!;
            var recoded = (await products.UpdateCodeAsync(company, originalGood.Id, originalGood.Version!, "GOOD-EDITED", ct))!;
            var confirmedAfterCodeEdit = (await execution.PreviewForOrderAsync(id, version, input, preview.PreviewId, ct)).Value!;
            Assert.Equal(preview.PreviewId, confirmedAfterCodeEdit.PreviewId);
            Assert.Equal("GOOD-EDITED", confirmedAfterCodeEdit.Items[0].Target.Code);
            Assert.Equal("GOOD-EDITED", confirmedAfterCodeEdit.Items[2].Lines[0].Code);
            Assert.Equal(preview.Items.SelectMany(x => x.Lines).Select(x => (x.ProductId, x.Uom, x.Quantity)),
                confirmedAfterCodeEdit.Items.SelectMany(x => x.Lines).Select(x => (x.ProductId, x.Uom, x.Quantity)));
            Assert.Equal("goods", (await maintenance.ReadAsync(id, ct)).Value!.Targets.First().Binding.Id);
            var unchangedKit = (await bundles.ReadAsync(company, kitId, activeOnly: true, ct))!;
            Assert.Equal("goods", unchangedKit.Components[0].Product.Id.Value);
            Assert.Equal("GOOD-EDITED", unchangedKit.Components[0].Product.Code);
            Assert.Equal(2.5m, unchangedKit.Components[0].Quantity);
            Assert.Equal(MasterResultCode.StaleConflict, (await execution.PreviewForOrderAsync(id, version, [], preview.PreviewId, ct)).Code);
            Assert.Equal(MasterResultCode.StaleConflict, (await execution.PreviewForOrderAsync(id, version, input, new string('F', 64), ct)).Code);
            Assert.Equal(version, (await execution.ReadForOrderAsync(id, ct)).Value!.Version);
            Assert.Equal(2m, (await execution.ReadForOrderAsync(id, ct)).Value!.Variables[0].DefaultValue);

            Assert.NotNull(await products.UpdateDetailsAsync(company, recoded.Id, recoded.Version!, "Renamed Good", recoded.Code, ct));
            var readAfterRename = (await maintenance.ReadAsync(id, ct)).Value!;
            Assert.Equal((good, "Renamed Good"), (readAfterRename.Targets[0].Binding, readAfterRename.Targets[0].Label));
            var previewAfterRename = (await execution.PreviewForOrderAsync(id, version, input, null, ct)).Value!;
            Assert.Equal("Renamed Good", previewAfterRename.Items[2].Lines[0].Label);
            Assert.Equal(preview.Items.SelectMany(x => x.Lines).Select(x => (x.ProductId, x.Uom, x.Quantity)),
                previewAfterRename.Items.SelectMany(x => x.Lines).Select(x => (x.ProductId, x.Uom, x.Quantity)));
            Assert.Equal(MasterResultCode.StaleConflict, (await execution.PreviewForOrderAsync(id, version, input, preview.PreviewId, ct)).Code);

            var currentKit = (await bundles.ReadSummaryAsync(company, kitId, true, ct))!;
            Assert.Equal(BundleWriteCode.Success, (await bundles.SaveAsync(company, kitId, currentKit.Version, kit with { Name = "New Kit" }, ct)).Code);
            Assert.Equal(MasterResultCode.StaleConflict, (await execution.PreviewForOrderAsync(id, version, input, previewAfterRename.PreviewId, ct)).Code);
            var newPreview = (await execution.PreviewForOrderAsync(id, version, input, null, ct)).Value!;
            Assert.Equal("New Kit", newPreview.Items[2].Target.Label);
            await db.Database.ExecuteSqlRawAsync("UPDATE product.Products SET Uom = N'BOX' WHERE Id = {0}",
                [InternalIdentityKeyV1.Encode("goods")], ct);
            Assert.Equal(MasterResultCode.StaleConflict, (await execution.PreviewForOrderAsync(id, version, input, newPreview.PreviewId, ct)).Code);
            Assert.Equal("BOX", (await execution.PreviewForOrderAsync(id, version, input, null, ct)).Value!.Items[0].Lines[0].Uom);

            async Task ChangeKit(BundleComponent component)
            {
                var current = (await bundles.ReadSummaryAsync(company, kitId, true, ct))!;
                Assert.Equal(BundleWriteCode.Success, (await bundles.SaveAsync(company, kitId, current.Version, kit with { Components = [component] }, ct)).Code);
            }
            await ChangeKit(new(new("service"), 1));
            Assert.Equal("InvalidBundleComponent", (await Assert.ThrowsAsync<FormulaException>(
                () => execution.PreviewForOrderAsync(id, version, input, newPreview.PreviewId, ct))).Code);
            await ChangeKit(new(new("goods"), decimal.MaxValue));
            Assert.Equal("InvalidBundleQuantity", (await Assert.ThrowsAsync<FormulaException>(
                () => execution.PreviewForOrderAsync(id, version, input, null, ct))).Code);
            var latest = (await bundles.ReadSummaryAsync(company, kitId, true, ct))!;
            await bundles.DeactivateAsync(company, kitId, latest.Version, ct);
            Assert.Equal("InvalidBinding", (await Assert.ThrowsAsync<FormulaException>(
                () => execution.PreviewForOrderAsync(id, version, input, newPreview.PreviewId, ct))).Code);

            var revised = definition with { Program = new([], [new("fresh", "Fresh", "0", good)]) };
            Assert.Equal(FormulaWriteCode.Success, (await maintenance.SaveAsync(id, version, revised, ct)).Value!.Code);
            Assert.Equal(MasterResultCode.StaleConflict, (await execution.PreviewForOrderAsync(id, version, input, newPreview.PreviewId, ct)).Code);
            var newVersion = (await execution.ReadForOrderAsync(id, ct)).Value!.Version;
            Assert.Empty((await execution.PreviewForOrderAsync(id, newVersion, [], null, ct)).Value!.Items);
            await maintenance.DeactivateAsync(id, newVersion, ct);
            Assert.Equal(MasterResultCode.NotFound, (await execution.PreviewForOrderAsync(id, newVersion, [], null, ct)).Code);
        }
        finally { await db.Database.EnsureDeletedAsync(CancellationToken.None); }
    }

    [Fact]
    public async Task Formula_sets_isolate_companies_validate_outputs_and_preserve_defaults_and_versions()
    {
        var server = Environment.GetEnvironmentVariable("HAMGAM_PRICING_SQL_SERVER");
        if (string.IsNullOrWhiteSpace(server)) Assert.Skip("Isolated SQL Server opt-in required.");
        var database = "HamgamFormula_" + Guid.NewGuid().ToString("N");
        var options = new DbContextOptionsBuilder<ProductDbContext>()
            .UseSqlServer($"Server={server};Database={database};Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Pooling=False",
                sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "product")).Options;
        await using var db = new ProductDbContext(options);
        var ct = TestContext.Current.CancellationToken;
        var owner = new CompanyId("owner");
        var foreign = new CompanyId("foreign");
        var products = new EfProductStore(db);
        var bundles = new EfProductBundleStore(db);
        var sets = new EfFormulaSetStore(db);
        FormulaSetService Service(CompanyId company, params MasterOperation[] operations)
        {
            var access = new Access(company, operations);
            return new(access, access, sets, products, bundles);
        }
        var grants = new[] { MasterOperation.ReadProductPrice, MasterOperation.CreateProduct, MasterOperation.MaintainProductPrice };
        var service = Service(owner, grants);
        var other = Service(foreign, grants);
        var reader = Service(owner, MasterOperation.ReadProductPrice);
        var denied = Service(owner);
        try
        {
            await db.Database.MigrateAsync(ct);
            foreach (var (company, productId) in new[] { (owner, "good"), (foreign, "other-good") })
                Assert.True(await products.TryCreateAsync(new(new(productId), company, ProductKind.Good, productId, new(1, new("IRR")), uom: new("EA")), ct));
            Assert.True(await products.TryCreateAsync(new(new("service"), owner, ProductKind.Service), ct));
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE product.Products SET Uom = NULL WHERE Id = {0}", [InternalIdentityKeyV1.Encode("good")], ct);
            var legacy = new FormulaProgram([], [new("out", "Out", "1", new(FormulaBinding.Product, "good"))]);
            Assert.Equal("InvalidBinding", (await Assert.ThrowsAsync<FormulaException>(() => service.PreviewAsync(legacy, [], ct))).Code);
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE product.Products SET Uom = N'EA' WHERE Id = {0}", [InternalIdentityKeyV1.Encode("good")], ct);
            var bundleId = (await bundles.SaveAsync(owner, null, null, new("KIT", "Kit", null, [new(new("good"), 1)]), ct)).Id!.Value;
            var bundle = new FormulaBinding(FormulaBinding.Bundle, bundleId.ToString());
            var good = new FormulaBinding(FormulaBinding.Product, "good");
            var program = new FormulaProgram([new("count", "Count", null, 2)],
                [new("raw", "Raw", "count * 1.25"), new("productUnits", "Product", "raw", good),
                    new("kitUnits", "Kit", "ROUNDDOWN(raw, 0)", bundle), new("none", "None", "0", good)]);
            var definition = new FormulaSetDefinition(" CALC ", "Estimator", null, program);

            Assert.Equal(MasterResultCode.Forbidden, (await denied.PreviewAsync(program, [], ct)).Code);
            Assert.Equal(MasterResultCode.Forbidden, (await reader.SaveAsync(null, null, definition, ct)).Code);
            var id = (await service.SaveAsync(null, null, definition, ct)).Value!.Id!.Value;
            Assert.Equal(FormulaWriteCode.DuplicateCode, (await service.SaveAsync(null, null, definition with { Code = "calc" }, ct)).Value!.Code);
            Assert.Equal(FormulaWriteCode.Success, (await other.SaveAsync(null, null,
                definition with { Program = new([], [new("simple", "Simple", "5")]) }, ct)).Value!.Code);
            Assert.Equal(MasterResultCode.NotFound, (await other.ReadAsync(id, ct)).Code);
            Assert.Equal(FormulaWriteCode.NotFound, (await other.DeactivateAsync(id, "foreign", ct)).Value!.Code);
            Assert.Equal(FormulaWriteCode.NotFound, (await other.SaveAsync(id, "foreign",
                definition with { Program = new([], [new("simple", "Simple", "5")]) }, ct)).Value!.Code);
            Assert.Equal(id, Assert.Single((await reader.SearchAsync("estim", null, ct)).Value!.Items).Id);
            Assert.Equal(id, Assert.Single((await reader.SearchAsync("calc", null, ct)).Value!.Items).Id);
            for (var i = 0; i < 25; i++)
                Assert.Equal(FormulaWriteCode.Success, (await service.SaveAsync(null, null, definition with { Code = $"page-{i:D2}" }, ct)).Value!.Code);
            var cursor = (await reader.SearchAsync(null, null, ct)).Value!.NextCursor;
            Assert.NotNull(cursor);
            Assert.Single((await reader.SearchAsync(null, cursor, ct)).Value!.Items);
            Assert.Equal(MasterResultCode.InvalidQuery, (await other.SearchAsync(null, cursor, ct)).Code);

            var detail = (await reader.ReadAsync(id, ct)).Value!;
            Assert.Equal("CALC", detail.Detail.Set.Code);
            Assert.True(detail.Detail.Set.Active);
            Assert.Equal(new[] { "raw", "productUnits", "kitUnits", "none" }, detail.Detail.Program.Formulas.Select(x => x.Identifier));
            var preview = (await reader.PreviewAsync(detail.Detail.Program, [new("COUNT", 3)], ct)).Value!;
            Assert.Equal(new[] { 3.75m, 3m }, preview.Items.Select(x => x.Quantity));
            Assert.Equal("EA", preview.Items[0].Target.Uom);
            Assert.Equal(bundle, preview.Items[1].Target.Binding);
            Assert.Equal(2m, (await reader.ReadAsync(id, ct)).Value!.Detail.Program.Variables[0].DefaultValue);
            Assert.Equal(detail.Detail.Set.Version, (await reader.ReadAsync(id, ct)).Value!.Detail.Set.Version);

            async Task InvalidOutput(string expression, FormulaBinding binding, string code)
            {
                var invalid = program with { Formulas = [new("first", "First", "1", good), new("bad", "Bad", expression, binding)] };
                var error = await Assert.ThrowsAsync<FormulaException>(() => reader.PreviewAsync(invalid, [], ct));
                Assert.Equal(code, error.Code);
                Assert.Equal("bad", error.Identifier);
            }
            await InvalidOutput("-1", good, "InvalidOutput");
            await InvalidOutput("1.5", bundle, "InvalidOutput");
            await InvalidOutput("1", new(FormulaBinding.Product, "other-good"), "InvalidBinding");
            await InvalidOutput("1", new(FormulaBinding.Product, "service"), "InvalidBinding");
            Assert.Equal("InvalidBinding", (await Assert.ThrowsAsync<FormulaException>(() => other.PreviewAsync(
                new([], [new("amount", "Amount", "1", bundle)]), [], ct))).Code);

            var edited = program with { Variables = [new("count", "Count", "items", 4)] };
            Assert.Equal(FormulaWriteCode.Success, (await service.SaveAsync(id, detail.Detail.Set.Version, definition with { Program = edited }, ct)).Value!.Code);
            var updated = (await reader.ReadAsync(id, ct)).Value!;
            Assert.Equal(4m, updated.Detail.Program.Variables[0].DefaultValue);
            Assert.NotEqual(detail.Detail.Set.Version, updated.Detail.Set.Version);
            Assert.Equal(FormulaWriteCode.StaleConflict, (await service.DeactivateAsync(id, detail.Detail.Set.Version, ct)).Value!.Code);
            Assert.Equal(FormulaWriteCode.StaleConflict, (await service.SaveAsync(id, detail.Detail.Set.Version, definition, ct)).Value!.Code);
            Assert.Equal(FormulaWriteCode.Success, (await service.DeactivateAsync(id, updated.Detail.Set.Version, ct)).Value!.Code);
            Assert.False((await reader.ReadAsync(id, ct)).Value!.Detail.Set.Active);

            var kit = await bundles.ReadSummaryAsync(owner, bundleId, true, ct);
            Assert.Equal(BundleWriteCode.Success, (await bundles.DeactivateAsync(owner, bundleId, kit!.Version, ct)).Code);
            await InvalidOutput("1", bundle, "InvalidBinding");
        }
        finally { await db.Database.EnsureDeletedAsync(CancellationToken.None); }
    }
}
