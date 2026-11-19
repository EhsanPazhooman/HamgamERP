using Hamgam.Fulfillment.Persistence;
using Hamgam.Inventory.Persistence;
using Hamgam.Party.Persistence;
using Hamgam.Product.Persistence;
using Hamgam.Sales.Persistence;
using Hamgam.Sales.Contracts;
using Hamgam.Application.Sales;
using Hamgam.Application.Party;
using Hamgam.Application.Fulfillment;
using Hamgam.Application.Inventory;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("HamgamDb");
builder.Services.AddDbContext<PartyDbContext>(options => options.UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "party")));
builder.Services.AddDbContext<ProductDbContext>(options => options.UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "product")));
builder.Services.AddDbContext<InventoryDbContext>(options => options.UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "inventory")));
builder.Services.AddDbContext<SalesOrderPersistenceContext>(options => options.UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "sales")));
// Concrete services are available for controlled composition only; no writer contract or route is bound.
builder.Services.AddScoped<SqlCustomerOrderCreator>();
builder.Services.AddScoped<CoordinatedCustomerOrderCreator>();
builder.Services.AddScoped<SqlCustomerOrderReader>();
builder.Services.AddScoped<ICustomerOrderReader>(services => services.GetRequiredService<SqlCustomerOrderReader>());
builder.Services.AddScoped<ICustomerOrderReadMaterialSource>(services => services.GetRequiredService<SqlCustomerOrderReader>());
// These components are resolvable for controlled composition. No route is mapped;
// absent identity, operation authorization, number issuance and UoM remain fail-closed.
builder.Services.AddScoped(services => new SqlCustomerOrderMaintenanceReferenceValidator(services.GetService<ICustomerOrderUnitReferenceValidator>()));
builder.Services.AddScoped<ISalesDraftReferenceValidator, SqlSalesDraftReferenceValidator>();
builder.Services.AddScoped<SqlSalesDraftStore>();
builder.Services.AddScoped<SqlSalesDraftBinding>();
builder.Services.AddScoped<ISalesOrderReader>(services => services.GetRequiredService<SqlSalesDraftBinding>());
builder.Services.AddScoped<ISalesDraftMaintenanceTransaction>(services => services.GetRequiredService<SqlSalesDraftBinding>());
builder.Services.AddScoped(services => new SalesDraftAccess(services.GetService<IEffectiveContextAccessor>(), services.GetService<ISalesDraftAuthorizer>(),
    services.GetRequiredService<ISalesDraftMaintenanceTransaction>(), services.GetRequiredService<ISalesOrderReader>()));
builder.Services.AddScoped(services => new CreateDirectSalesDraft(services.GetService<IEffectiveContextAccessor>(), services.GetService<IDirectSalesDraftAuthorizer>(),
    services.GetRequiredService<SqlSalesDraftStore>(), services.GetService<ISalesDraftNumberIssuer>() ??
        (services.GetService<ISalesDraftNumberPolicy>() is { } policy ? new SqlSalesDraftNumberIssuer(services.GetRequiredService<SalesOrderPersistenceContext>(), policy) : null)));
builder.Services.AddDbContext<FulfillmentDbContext>(options => options.UseSqlServer(connectionString));
builder.Services.AddScoped<SqlFulfillmentPlanStore>();
builder.Services.AddScoped<SqlStockDepartureStore>();
builder.Services.AddScoped(services => {
    var replay=services.GetService<IFulfillmentCancellationCoordinator>();
    var reservationAuthority=services.GetService<IFulfillmentInventoryReservationAuthority>();
    var cancellation=replay is not null && reservationAuthority is not null
        ? new SqlFulfillmentCancellationCoordinator(replay,reservationAuthority,services.GetService<TimeProvider>() ?? TimeProvider.System) : null;
    var deliveryOwner=services.GetService<IFulfillmentDeliveryCoordinator>();
    var delivery=deliveryOwner is null ? null : new SqlFulfillmentDeliveryCoordinator(deliveryOwner);
    return new SqlFulfillmentPlanBinding(services.GetRequiredService<SqlFulfillmentPlanStore>(),
        services.GetService<IFulfillmentPlanningOwnerCoordinator>(),services.GetService<IFulfillmentWarehouseChangeGuard>(),cancellation,delivery);
});
builder.Services.AddScoped<IFulfillmentPlanReader>(services => services.GetRequiredService<SqlFulfillmentPlanBinding>());
builder.Services.AddScoped<IDeliveryHistoryReader>(services => services.GetRequiredService<SqlFulfillmentPlanBinding>());
builder.Services.AddScoped<IDeliveryTransaction>(services => services.GetRequiredService<SqlFulfillmentPlanBinding>());
builder.Services.AddScoped(services => new ReadDeliveryHistory(services.GetService<IEffectiveContextAccessor>(),services.GetService<IDeliveryHistoryAuthorizer>(),services.GetRequiredService<IDeliveryHistoryReader>()));
builder.Services.AddScoped(services => new RecordSuccessfulDelivery(services.GetService<IEffectiveContextAccessor>(),services.GetService<IDeliveryAuthorizer>(),services.GetService<IHistoricalDestinationAuthority>(),services.GetRequiredService<IDeliveryTransaction>()));
builder.Services.AddScoped<ICancelFulfillmentTransaction>(services => services.GetRequiredService<SqlFulfillmentPlanBinding>());
builder.Services.AddScoped(services => new CancelPlannedFulfillment(services.GetService<IEffectiveContextAccessor>(),
    services.GetService<ICancelFulfillmentAuthorizer>(),services.GetRequiredService<ICancelFulfillmentTransaction>(),services.GetService<TimeProvider>() ?? TimeProvider.System));
builder.Services.AddScoped(services => new StoredFulfillmentDestinationAuthority(services.GetRequiredService<IFulfillmentPlanReader>(),
    services.GetService<IFulfillmentDestinationCompleteness>()));
builder.Services.AddScoped(services => new ReadFulfillmentPlan(services.GetService<IEffectiveContextAccessor>(),
    services.GetService<IFulfillmentProgressAuthorizer>(), services.GetRequiredService<IFulfillmentPlanReader>()));
builder.Services.AddScoped(services => new ChangeFulfillmentDestination(services.GetService<IEffectiveContextAccessor>(),
    services.GetService<IDestinationChangeAuthorizer>(), services.GetRequiredService<SqlFulfillmentPlanStore>(), services.GetService<TimeProvider>() ?? TimeProvider.System));
var app = builder.Build();
if (args.Contains("--customer-order-create", StringComparer.Ordinal))
{
    Environment.ExitCode = CustomerOrderCli.Run(args, Console.Error, Environment.GetEnvironmentVariable("HAMGAM_CUSTOMER_ORDER_KEY"));
    return;
}
if (args.Contains("--verify-database", StringComparer.Ordinal))
{
    if (!app.Environment.IsDevelopment())
    {
        Console.Error.WriteLine("Database verification is available only in Development.");
        Environment.ExitCode = 1;
        return;
    }

    Environment.ExitCode = await DatabaseVerification.RunAsync(app.Services);
    return;
}
// No trusted identity source or use-case authorization is approved yet.
// Deny every request until a separately approved boundary replaces this guard.
app.Run(context =>
{
    context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
    context.Response.Headers.CacheControl = "no-store";
    return Task.CompletedTask;
});

app.Run();
