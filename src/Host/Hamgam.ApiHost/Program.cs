using Hamgam.Application.Visibility;
using Hamgam.Application.Workflow;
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
using Hamgam.Inventory.Contracts;
using Hamgam.Party.Contracts;
using Hamgam.Product.Contracts;
using Hamgam.ApiHost;
using Hamgam.ApiHost.G12;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("HamgamDb");
builder.Services.AddDbContext<PartyDbContext>(options => options.UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "party")));
builder.Services.AddScoped<IDbContextFactory<PartyDbContext>,PartyLifecycleDbFactory>();
builder.Services.AddSingleton<ILifecycleBucketHash,Sha256LifecycleBucketHash>();
builder.Services.AddScoped<ILifecycleBucketLock,SqlLifecycleBucketLock>();
builder.Services.AddScoped<IPartyLifecycleTransaction,EfPartyLifecycleTransaction>();
builder.Services.AddScoped(s=>new PartyLifecycleService(s.GetService<IEffectiveContextAccessor>(),s.GetService<IPartyOperationAuthorizer>(),s.GetRequiredService<IPartyLifecycleTransaction>(),s.GetService<TimeProvider>() ?? TimeProvider.System));
builder.Services.AddDbContext<ProductDbContext>(options => options.UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "product")));
builder.Services.AddDbContext<InventoryDbContext>(options => options.UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "inventory")));
builder.Services.AddDbContext<SalesOrderPersistenceContext>(options => options.UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "sales")));
builder.Services.AddScoped<ICustomerRelationshipStore,EfCustomerRelationshipStore>();
builder.Services.AddScoped<IProductUomHistoryGuard,SqlProductUomHistoryGuard>();
builder.Services.AddScoped<IProductStore,EfProductStore>();
builder.Services.AddScoped<IProductBundleStore,EfProductBundleStore>();
builder.Services.AddScoped<IFormulaSetStore,EfFormulaSetStore>();
builder.Services.AddScoped(services => new Hamgam.Application.Foundation.FormulaSetService(
    services.GetService<IEffectiveContextAccessor>(), services.GetService<Hamgam.Application.Foundation.IMasterDataAuthorizer>(),
    services.GetRequiredService<IFormulaSetStore>(), services.GetRequiredService<IProductStore>(),
    services.GetRequiredService<IProductBundleStore>(), services.GetService<ISalesCreateAuthorizer>()));
builder.Services.AddScoped(services => new Hamgam.Application.Foundation.ProductBundleService(
    services.GetService<IEffectiveContextAccessor>(), services.GetService<Hamgam.Application.Foundation.IMasterDataAuthorizer>(),
    services.GetService<ISalesCreateAuthorizer>(), services.GetRequiredService<IProductBundleStore>()));
builder.Services.AddScoped<IWarehouseStore,EfWarehouseStore>();
// Concrete services are available for controlled composition only; no writer contract or route is bound.
builder.Services.AddScoped<ICustomerCreateEnvironmentAuthority>(services => new SqlCustomerCreateEnvironmentAuthority(services.GetRequiredService<SalesOrderPersistenceContext>(),Environment.GetEnvironmentVariable("HAMGAM_CUSTOMER_CREATE_ENVIRONMENT")));
builder.Services.AddScoped<SqlCustomerOrderCreator>();
builder.Services.AddScoped(s=>new CustomerCreateReconciliation(s.GetService<IEffectiveContextAccessor>(),s.GetService<ICustomerCreateReconciliationAuthorizer>(),s.GetRequiredService<SqlCustomerOrderCreator>()));
builder.Services.AddScoped(services => new CoordinatedCustomerOrderCreator(services.GetRequiredService<SqlCustomerOrderCreator>(),services.GetRequiredService<SalesOrderPersistenceContext>(),
    services.GetService<ICustomerOrderUnitReferenceValidator>(),checkpointGoodOnly:builder.Environment.IsDevelopment() && bool.TryParse(builder.Configuration["CheckpointA:DevelopmentSecurity:Enabled"],out var requested) && requested,contexts:services.GetService<IEffectiveContextAccessor>()));
builder.Services.AddSingleton<ICustomerOrderIdGenerator,CustomerOrderIdGenerator>();
builder.Services.AddScoped(services => new CreateEmptyCustomerOrder(services.GetService<IEffectiveContextAccessor>(),services.GetService<ISalesCreateAuthorizer>(),
    services.GetRequiredService<ICustomerRelationshipStore>(),services.GetService<ICustomerOrderNumberIssuer>(),services.GetRequiredService<ICustomerOrderIdGenerator>(),services.GetService<ICustomerOrderStore>(),services.GetRequiredService<IProductStore>()));
builder.Services.AddScoped<SqlCustomerOrderReader>();
builder.Services.AddScoped(s=>new SqlSalesAttentionReader(s.GetRequiredService<SalesOrderPersistenceContext>(),s.GetService<IEffectiveContextAccessor>(),s.GetService<IVisibilityAuthorizer>(),s.GetService<ISalesDraftAuthorizer>(),s.GetRequiredService<ICustomerOrderReader>(),s.GetService<TimeProvider>() ?? TimeProvider.System,s.GetService<ISalesOrderActionAuthorizer>(),s.GetService<ICustomerRelationshipStore>(),s.GetService<IProductStore>(),s.GetService<SqlCheckpointApprovalPolicy>()));
builder.Services.AddScoped<ICustomerOrderReader>(services => services.GetRequiredService<SqlCustomerOrderReader>());
builder.Services.AddScoped<ICustomerOrderReadMaterialSource>(services => services.GetRequiredService<SqlCustomerOrderReader>());
builder.Services.AddScoped<IVersionedCustomerOrderReader,CustomerOrderMaterialReader>();
builder.Services.AddScoped<G12OrderReads>();
var uomConfigured=DevelopmentCustomerOrderUnitValidator.TryLoad(builder.Configuration,builder.Environment.IsDevelopment(),out var developmentUom,out var uomDiagnostic);
if(uomConfigured && developmentUom is not null && !builder.Services.Any(x=>x.ServiceType==typeof(ICustomerOrderUnitReferenceValidator)))
    builder.Services.AddSingleton<ICustomerOrderUnitReferenceValidator>(developmentUom);
// These components are resolvable for controlled composition. No route is mapped;
// absent identity, operation authorization, number issuance and UoM remain fail-closed.
builder.Services.AddScoped(services => new SqlCustomerOrderMaintenanceReferenceValidator(services.GetService<ICustomerOrderUnitReferenceValidator>()));
builder.Services.AddScoped<SqlCheckpointApprovalPolicy>();
builder.Services.AddScoped<IApprovalMaterialContextReader,SqlApprovalMaterialContextReader>();
builder.Services.AddScoped(s=>new SqlWorkflowCoordinator(s.GetRequiredService<SalesOrderPersistenceContext>(),s.GetService<IEffectiveContextAccessor>(),s.GetService<IWorkflowAuthorizer>(),s.GetRequiredService<IApprovalMaterialContextReader>(),s.GetService<TimeProvider>() ?? TimeProvider.System));
builder.Services.AddScoped<ISalesCommitPrerequisites>(s=>s.GetRequiredService<SqlCheckpointApprovalPolicy>());
builder.Services.AddScoped<ICustomerOrderAcceptancePrerequisites>(s=>s.GetRequiredService<SqlCheckpointApprovalPolicy>());
builder.Services.AddScoped<ICustomerOrderAcceptanceCoordinator,SqlCustomerOrderAcceptanceCoordinator>();
builder.Services.AddScoped<SqlCustomerOrderMaintenance>();
builder.Services.AddScoped(s=>new SqlCustomerOrderRejection(s.GetRequiredService<SalesOrderPersistenceContext>(),s.GetService<IEffectiveContextAccessor>(),s.GetService<ICustomerOrderRejectionAuthorizer>(),s.GetService<TimeProvider>() ?? TimeProvider.System));
builder.Services.AddScoped<ICustomerOrderMaintenanceTransaction>(services => new SqlCustomerOrderMaintenanceAdapter(services.GetRequiredService<SqlCustomerOrderMaintenance>(),services.GetRequiredService<SqlCustomerOrderMaintenanceReferenceValidator>()));
builder.Services.AddScoped<CustomerOrderActions>(services => {
    var context=services.GetService<IEffectiveContextAccessor>(); var coordinator=services.GetService<ICustomerOrderAcceptanceCoordinator>();
    if(context is null || coordinator is null) return null!;
    var acceptance=new SqlCustomerOrderAcceptanceAdapter(services.GetRequiredService<SqlCustomerOrderMaintenance>(),context,coordinator,services.GetRequiredService<SqlCustomerOrderMaintenanceReferenceValidator>(),
        checkpointGoodOnly:builder.Environment.IsDevelopment() && bool.TryParse(builder.Configuration["CheckpointA:DevelopmentSecurity:Enabled"],out var requested) && requested);
    return new CustomerOrderActions(context,services.GetService<ISalesOrderActionAuthorizer>(),services.GetRequiredService<ICustomerRelationshipStore>(),services.GetRequiredService<IProductStore>(),
        services.GetService<ICustomerOrderAcceptancePrerequisites>(),services.GetRequiredService<ICustomerOrderMaintenanceTransaction>(),acceptance,services.GetService<TimeProvider>() ?? TimeProvider.System);
});
builder.Services.AddScoped<SqlSalesDraftReferenceValidator>();
builder.Services.AddScoped<ISalesDraftReferenceValidator>(services => services.GetRequiredService<SqlSalesDraftReferenceValidator>());
builder.Services.AddScoped<ISalesMaterialTransactionGuard>(services => services.GetRequiredService<SqlSalesDraftReferenceValidator>());
builder.Services.AddScoped<SqlSalesDraftStore>();
builder.Services.AddScoped(s=>new SqlCompanyBottleneckReader(s.GetRequiredService<SqlSalesAttentionReader>(),s.GetRequiredService<SqlSalesOrderAttentionReader>(),s.GetRequiredService<SqlSalesExecutionAttentionReader>(),s.GetService<IEffectiveContextAccessor>(),s.GetService<IVisibilityAuthorizer>(),s.GetService<TimeProvider>() ?? TimeProvider.System));
builder.Services.AddScoped(s=>new SqlCompanyFulfillmentQuantityReader(s.GetRequiredService<FulfillmentDbContext>(),s.GetRequiredService<SqlFulfillmentPlanStore>(),s.GetRequiredService<ISalesDraftReferenceValidator>(),s.GetService<IEffectiveContextAccessor>(),s.GetService<IVisibilityAuthorizer>(),s.GetService<IFulfillmentProgressAuthorizer>(),s.GetService<ISalesDraftAuthorizer>(),s.GetService<TimeProvider>() ?? TimeProvider.System,s.GetService<SqlInventoryReservationCoverage>(),s.GetService<IStockDepartureHistoryAuthorizer>()));
builder.Services.AddScoped(s=>new SqlCompanyDepartureQuantityReader(s.GetRequiredService<InventoryDbContext>(),s.GetRequiredService<SqlStockDepartureStore>(),s.GetService<IEffectiveContextAccessor>(),s.GetService<IVisibilityAuthorizer>(),s.GetService<IStockDepartureHistoryAuthorizer>(),s.GetService<TimeProvider>() ?? TimeProvider.System));
builder.Services.AddScoped(s=>new SqlCompanyInventoryQuantityReader(s.GetRequiredService<InventoryDbContext>(),s.GetRequiredService<SqlStockDepartureStore>(),s.GetService<IEffectiveContextAccessor>(),s.GetService<IVisibilityAuthorizer>(),s.GetService<IReservationAuthorizer>(),s.GetService<TimeProvider>() ?? TimeProvider.System));
builder.Services.AddScoped(s=>new SqlCompanyCommittedQuantityReader(s.GetRequiredService<SalesOrderPersistenceContext>(),s.GetRequiredService<SqlSalesDraftStore>(),s.GetService<IEffectiveContextAccessor>(),s.GetService<IVisibilityAuthorizer>(),s.GetService<ISalesDraftAuthorizer>(),s.GetService<TimeProvider>() ?? TimeProvider.System,s.GetRequiredService<SqlFulfillmentProgressReader>()));
builder.Services.AddScoped(s=>new SqlSalesPriceRecovery(s.GetRequiredService<SalesOrderPersistenceContext>(),s.GetRequiredService<SqlSalesDraftStore>(),s.GetService<IEffectiveContextAccessor>(),s.GetService<ISalesDraftAuthorizer>(),s.GetService<TimeProvider>() ?? TimeProvider.System));
builder.Services.AddScoped(s=>new SqlSalesOrderAttentionReader(s.GetRequiredService<SalesOrderPersistenceContext>(),s.GetRequiredService<SqlSalesDraftStore>(),s.GetService<IEffectiveContextAccessor>(),s.GetService<IVisibilityAuthorizer>(),s.GetService<ISalesDraftAuthorizer>(),s.GetService<TimeProvider>() ?? TimeProvider.System,s.GetService<ICommitSalesOrderAuthorizer>(),s.GetService<ICustomerRelationshipStore>(),s.GetService<IProductStore>(),s.GetService<SqlCheckpointApprovalPolicy>()));
builder.Services.AddScoped<SqlSalesDraftBinding>();
if(builder.Environment.IsDevelopment())
{
    builder.Services.AddSingleton<ISalesDraftNumberPolicy,CheckpointSalesDraftNumberPolicy>();
    builder.Services.AddScoped<ISalesMaterialReplayStore,SqlSalesMaterialReplayStore>();
}
builder.Services.AddScoped<ISalesOrderReader>(services => services.GetRequiredService<SqlSalesDraftBinding>());
builder.Services.AddScoped<ISalesDraftMaintenanceTransaction>(services => services.GetRequiredService<SqlSalesDraftBinding>());
builder.Services.AddScoped(services => new SalesDraftAccess(services.GetService<IEffectiveContextAccessor>(), services.GetService<ISalesDraftAuthorizer>(),
    services.GetRequiredService<ISalesDraftMaintenanceTransaction>(), services.GetRequiredService<ISalesOrderReader>()));
builder.Services.AddScoped(services => new CreateDirectSalesDraft(services.GetService<IEffectiveContextAccessor>(), services.GetService<IDirectSalesDraftAuthorizer>(),
    services.GetRequiredService<SqlSalesDraftStore>(), services.GetService<ISalesDraftNumberIssuer>() ??
        (services.GetService<ISalesDraftNumberPolicy>() is { } policy ? new SqlSalesDraftNumberIssuer(services.GetRequiredService<SalesOrderPersistenceContext>(), policy) : null)));
builder.Services.AddScoped(s=>new SqlDirectSalesCoordinator(s.GetRequiredService<SalesOrderPersistenceContext>(),s.GetRequiredService<SqlSalesDraftStore>(),s.GetService<ISalesDraftNumberIssuer>() ?? new SqlSalesDraftNumberIssuer(s.GetRequiredService<SalesOrderPersistenceContext>(),s.GetRequiredService<ISalesDraftNumberPolicy>()),s.GetService<IEffectiveContextAccessor>(),s.GetService<IDirectSalesDraftAuthorizer>(),s.GetService<IDirectSalesDraftMaintenanceAuthorizer>()));
builder.Services.AddScoped<DirectSalesDraftAccess>();
builder.Services.AddScoped(services => {
    var issuer=services.GetService<ISalesDraftNumberIssuer>() ?? (services.GetService<ISalesDraftNumberPolicy>() is { } policy ? new SqlSalesDraftNumberIssuer(services.GetRequiredService<SalesOrderPersistenceContext>(),policy) : null);
    var replay=services.GetService<ISalesMaterialReplayStore>(); var guard=services.GetService<ISalesMaterialTransactionGuard>();
    IDerivedOrderTransaction? tx=issuer is not null && replay is not null && guard is not null ? new SqlDeriveSalesOrderTransaction(services.GetRequiredService<SalesOrderPersistenceContext>(),services.GetRequiredService<SqlSalesDraftStore>(),issuer,replay,guard) : null;
    return new DeriveSalesOrder(services.GetService<IEffectiveContextAccessor>(),services.GetService<IDerivedOrderAuthorizer>(),services.GetRequiredService<ICustomerRelationshipStore>(),services.GetRequiredService<IProductStore>(),tx);
});
builder.Services.AddScoped(services => {
    var replay=services.GetService<ISalesMaterialReplayStore>(); var guard=services.GetService<ISalesMaterialTransactionGuard>();
    ICommitSalesOrderTransaction? tx=replay is not null && guard is not null ? new SqlCommitSalesOrderTransaction(services.GetRequiredService<SalesOrderPersistenceContext>(),services.GetRequiredService<SqlSalesDraftStore>(),replay,guard) : null;
    return new CommitSalesOrder(services.GetService<IEffectiveContextAccessor>(),services.GetService<ICommitSalesOrderAuthorizer>(),services.GetRequiredService<ICustomerRelationshipStore>(),services.GetRequiredService<IProductStore>(),services.GetService<ISalesCommitPrerequisites>(),tx,services.GetService<TimeProvider>() ?? TimeProvider.System,services.GetRequiredService<ICustomerOrderReader>());
});
builder.Services.AddScoped(s=>new RecoverSalesCommitment(s.GetService<IEffectiveContextAccessor>(),s.GetService<ICommitSalesOrderAuthorizer>(),s.GetRequiredService<SalesOrderPersistenceContext>(),s.GetService<ISalesMaterialReplayStore>()));
builder.Services.AddDbContext<FulfillmentDbContext>(options => options.UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "fulfillment")));
builder.Services.AddScoped<SqlFulfillmentPlanStore>();
builder.Services.AddScoped<SqlFulfillmentCancellationReplay>();
builder.Services.AddScoped<IFulfillmentCancellationReplay>(s=>s.GetRequiredService<SqlFulfillmentCancellationReplay>());
builder.Services.AddScoped<SqlFulfillmentProgressReader>();
builder.Services.AddScoped(s=>new SqlOperationsAttentionReader(s.GetRequiredService<FulfillmentDbContext>(),s.GetRequiredService<SqlFulfillmentPlanStore>(),s.GetRequiredService<ISalesDraftReferenceValidator>(),s.GetRequiredService<ISalesTerminationCoverageReader>(),s.GetRequiredService<SqlInventoryReservationCoverage>(),s.GetRequiredService<SqlCheckpointReservationPolicy>(),s.GetRequiredService<IFulfillmentDestinationCompleteness>(),s.GetService<IEffectiveContextAccessor>(),s.GetService<IVisibilityAuthorizer>(),s.GetService<IReservationAuthorizer>(),s.GetService<IStockDepartureHistoryAuthorizer>(),s.GetService<IDeliveryHistoryAuthorizer>(),s.GetService<IShipmentAuthorizer>(),s.GetService<IDepartureAuthorizer>(),s.GetService<IDeliveryAuthorizer>(),s.GetService<TimeProvider>() ?? TimeProvider.System,s.GetService<ICancelFulfillmentAuthorizer>(),s.GetService<IDestinationChangeAuthorizer>(),s.GetService<IMaintainFulfillmentAuthorizer>(),s.GetService<IPlanFulfillmentAuthorizer>()));
builder.Services.AddScoped(s=>new SqlDeliveryAttentionReader(s.GetRequiredService<FulfillmentDbContext>(),s.GetRequiredService<SqlFulfillmentPlanStore>(),s.GetRequiredService<SqlInventoryReservationCoverage>(),s.GetRequiredService<IFulfillmentDestinationCompleteness>(),s.GetService<IEffectiveContextAccessor>(),s.GetService<IVisibilityAuthorizer>(),s.GetService<IDeliveryHistoryAuthorizer>(),s.GetService<IStockDepartureHistoryAuthorizer>(),s.GetService<IDeliveryAuthorizer>(),s.GetService<IShipmentAuthorizer>(),s.GetService<TimeProvider>() ?? TimeProvider.System));
builder.Services.AddScoped(s=>new SqlSalesExecutionAttentionReader(s.GetRequiredService<SqlFulfillmentProgressReader>(),s.GetService<IEffectiveContextAccessor>(),s.GetService<IVisibilityAuthorizer>(),s.GetService<TimeProvider>() ?? TimeProvider.System));
builder.Services.AddScoped(s=>new SqlManagementStageReader(s.GetRequiredService<SqlSalesOrderAttentionReader>(),s.GetRequiredService<SqlSalesExecutionAttentionReader>(),s.GetService<IEffectiveContextAccessor>(),s.GetService<IVisibilityAuthorizer>(),s.GetService<TimeProvider>() ?? TimeProvider.System));
builder.Services.AddScoped(s=>new SqlCompanyManagementScanReader(s.GetRequiredService<SqlManagementStageReader>(),s.GetRequiredService<SqlSalesAttentionReader>(),s.GetService<IEffectiveContextAccessor>(),s.GetService<IVisibilityAuthorizer>(),s.GetService<TimeProvider>() ?? TimeProvider.System));
builder.Services.AddScoped(s=>new SqlCustomerManagementAggregateReader(s.GetRequiredService<SalesOrderPersistenceContext>(),s.GetRequiredService<SqlSalesAttentionReader>(),s.GetService<IEffectiveContextAccessor>(),s.GetService<IVisibilityAuthorizer>(),s.GetService<ISalesDraftAuthorizer>(),s.GetService<TimeProvider>() ?? TimeProvider.System));
builder.Services.AddScoped(s=>new SqlSalesManagementAggregateReader(s.GetRequiredService<SalesOrderPersistenceContext>(),s.GetRequiredService<SqlSalesOrderAttentionReader>(),s.GetService<IEffectiveContextAccessor>(),s.GetService<IVisibilityAuthorizer>(),s.GetService<ISalesDraftAuthorizer>(),s.GetService<TimeProvider>() ?? TimeProvider.System));
builder.Services.AddScoped(s=>new SqlFulfillmentManagementAggregateReader(s.GetRequiredService<FulfillmentDbContext>(),s.GetService<IEffectiveContextAccessor>(),s.GetService<IVisibilityAuthorizer>(),s.GetService<IFulfillmentProgressAuthorizer>(),s.GetService<IDeliveryHistoryAuthorizer>(),s.GetService<IShipmentAuthorizer>(),s.GetService<TimeProvider>() ?? TimeProvider.System));
builder.Services.AddScoped<SqlShipmentCoordinator>();
builder.Services.AddScoped<SqlFulfillmentCreateRecovery>();
builder.Services.AddScoped<SqlDeliveryKeyRecovery>();
builder.Services.AddScoped(s=>new SqlSuccessfulDeliveryWorkspace(
    s.GetRequiredService<FulfillmentDbContext>(),s.GetRequiredService<SqlFulfillmentPlanStore>(),s.GetRequiredService<ISalesDraftReferenceValidator>(),
    s.GetRequiredService<ISalesTerminationCoverageReader>(),s.GetRequiredService<SqlInventoryReservationCoverage>(),s.GetRequiredService<IFulfillmentDestinationCompleteness>(),
    s.GetService<IEffectiveContextAccessor>(),s.GetService<ISalesDraftAuthorizer>(),s.GetService<IStockDepartureHistoryAuthorizer>(),
    s.GetService<IDeliveryHistoryAuthorizer>(),s.GetService<IDeliveryAuthorizer>(),s.GetRequiredService<ICustomerRelationshipStore>(),s.GetService<TimeProvider>()));
builder.Services.AddScoped<SqlDepartureKeyRecovery>();
builder.Services.AddSingleton<IFulfillmentDestinationCompleteness,CheckpointDestinationSnapshot>();
builder.Services.AddScoped<ISalesTerminationCoverageReader,SqlCheckpointTerminationCoverageReader>();
builder.Services.AddScoped(s=>new SqlSalesTerminationCoordinator(s.GetRequiredService<SalesOrderPersistenceContext>(),s.GetRequiredService<SqlSalesDraftStore>(),s.GetRequiredService<ISalesTerminationCoverageReader>(),s.GetRequiredService<SqlCheckpointApprovalPolicy>(),s.GetRequiredService<IApprovalMaterialContextReader>(),s.GetService<IEffectiveContextAccessor>(),s.GetService<ISalesTerminationAuthorizer>(),s.GetService<TimeProvider>() ?? TimeProvider.System));
builder.Services.AddScoped(s=>new SqlSalesFinalizationCoordinator(s.GetRequiredService<SalesOrderPersistenceContext>(),s.GetRequiredService<SqlSalesDraftStore>(),s.GetRequiredService<ISalesTerminationCoverageReader>(),s.GetRequiredService<SqlCheckpointApprovalPolicy>(),s.GetRequiredService<IApprovalMaterialContextReader>(),s.GetService<IEffectiveContextAccessor>(),s.GetService<ISalesFinalizationAuthorizer>(),s.GetService<TimeProvider>() ?? TimeProvider.System));
builder.Services.AddScoped<SqlSalesFinalizationRead>();
builder.Services.AddScoped<IFulfillmentPlanningOwnerCoordinator>(services => new SqlFulfillmentPlanningCoordinator(
    services.GetRequiredService<SqlFulfillmentPlanStore>(), services.GetRequiredService<ISalesDraftReferenceValidator>(),
    services.GetService<ISalesTerminationCoverageReader>()));
builder.Services.AddScoped<SqlStockDepartureStore>();
builder.Services.AddScoped(s=>new SqlWarehouseAttentionReader(s.GetRequiredService<InventoryDbContext>(),s.GetRequiredService<SqlStockDepartureStore>(),s.GetService<IEffectiveContextAccessor>(),s.GetService<IVisibilityAuthorizer>(),s.GetService<IReservationAuthorizer>(),s.GetService<TimeProvider>() ?? TimeProvider.System));
builder.Services.AddScoped<SqlCheckpointReservationPolicy>();
builder.Services.AddScoped<SqlInventoryReservationCoverage>();
builder.Services.AddScoped<IFulfillmentInventoryReservationAuthority>(s=>s.GetRequiredService<SqlInventoryReservationCoverage>());
builder.Services.AddScoped<SqlStockDepartureReplay>();
builder.Services.AddScoped<SqlReservationCoordinator>();
builder.Services.AddScoped<SqlDepartureProposalReader>();
builder.Services.AddScoped<SqlReservationPolicyCoordinator>();
builder.Services.AddScoped<IStockDepartureOwnerCoordinator,SqlStockDepartureOwnerCoordinator>();
builder.Services.AddScoped(s=>new RecoverStockDeparture(s.GetService<IEffectiveContextAccessor>(),s.GetService<IDepartureAuthorizer>(),s.GetRequiredService<InventoryDbContext>(),s.GetRequiredService<SqlStockDepartureReplay>()));
builder.Services.AddScoped(services => {
    var replay=services.GetService<IFulfillmentCancellationReplay>();
    var reservationAuthority=services.GetService<IFulfillmentInventoryReservationAuthority>();
    var cancellation=replay is not null && reservationAuthority is not null
        ? new SqlFulfillmentCancellationCoordinator(replay,reservationAuthority,services.GetService<TimeProvider>() ?? TimeProvider.System) : null;
    var deliveryOwner=services.GetService<IFulfillmentDeliveryCoordinator>();
    var delivery=deliveryOwner is null ? null : new SqlFulfillmentDeliveryCoordinator(deliveryOwner,services.GetRequiredService<ISalesDraftReferenceValidator>(),services.GetService<IFulfillmentDestinationCompleteness>());
    return new SqlFulfillmentPlanBinding(services.GetRequiredService<SqlFulfillmentPlanStore>(),
        services.GetService<IFulfillmentPlanningOwnerCoordinator>(),services.GetService<IFulfillmentWarehouseChangeGuard>(),cancellation,delivery,services.GetService<SqlInventoryReservationCoverage>());
});
builder.Services.AddScoped<IFulfillmentPlanReader>(services => services.GetRequiredService<SqlFulfillmentPlanBinding>());
builder.Services.AddScoped<SqlDeliveryOwnerCoordinator>();
builder.Services.AddScoped<IFulfillmentDeliveryCoordinator>(s=>s.GetRequiredService<SqlDeliveryOwnerCoordinator>());
builder.Services.AddScoped(s=>new RecoverSuccessfulDelivery(s.GetService<IEffectiveContextAccessor>(),s.GetService<IDeliveryAuthorizer>(),s.GetRequiredService<FulfillmentDbContext>(),s.GetRequiredService<SqlDeliveryOwnerCoordinator>()));
builder.Services.AddScoped(services => new PlanFulfillment(services.GetService<IEffectiveContextAccessor>(),services.GetService<IPlanFulfillmentAuthorizer>(),services.GetRequiredService<IWarehouseStore>(),services.GetRequiredService<SqlFulfillmentPlanBinding>(),services.GetService<TimeProvider>()));
builder.Services.AddScoped<IDeliveryHistoryReader>(services => services.GetRequiredService<SqlFulfillmentPlanBinding>());
builder.Services.AddScoped<IDeliveryTransaction>(services => services.GetRequiredService<SqlFulfillmentPlanBinding>());
builder.Services.AddScoped<IHistoricalDestinationAuthority,StoredHistoricalDestinationAuthority>();
builder.Services.AddScoped(services => new ReadDeliveryHistory(services.GetService<IEffectiveContextAccessor>(),services.GetService<IDeliveryHistoryAuthorizer>(),services.GetRequiredService<IDeliveryHistoryReader>()));
builder.Services.AddScoped(services => new RecordSuccessfulDelivery(services.GetService<IEffectiveContextAccessor>(),services.GetService<IDeliveryAuthorizer>(),services.GetService<IHistoricalDestinationAuthority>(),services.GetRequiredService<IDeliveryTransaction>(),services.GetService<TimeProvider>()));
builder.Services.AddScoped<ICancelFulfillmentTransaction>(services => services.GetRequiredService<SqlFulfillmentPlanBinding>());
builder.Services.AddScoped(services => new CancelPlannedFulfillment(services.GetService<IEffectiveContextAccessor>(),
    services.GetService<ICancelFulfillmentAuthorizer>(),services.GetRequiredService<ICancelFulfillmentTransaction>(),services.GetService<TimeProvider>() ?? TimeProvider.System));
builder.Services.AddScoped(services => new StoredFulfillmentDestinationAuthority(services.GetRequiredService<IFulfillmentPlanReader>(),
    services.GetService<IFulfillmentDestinationCompleteness>()));
builder.Services.AddScoped(services => {
    var owner=services.GetService<IStockDepartureOwnerCoordinator>(); var completeness=services.GetService<IFulfillmentDestinationCompleteness>();
    var reservations=services.GetService<IFulfillmentInventoryReservationAuthority>();
    IStockDepartureTransaction? tx=owner is not null && completeness is not null && reservations is not null ? new SqlStockDepartureBinding(services.GetRequiredService<SqlStockDepartureStore>(),new SqlFulfillmentDepartureCoordinator(owner,completeness,services.GetRequiredService<ISalesDraftReferenceValidator>(),reservations)) : null;
    return new RecordStockDeparture(services.GetService<IEffectiveContextAccessor>(),services.GetService<IDepartureAuthorizer>(),services.GetRequiredService<StoredFulfillmentDestinationAuthority>(),tx,services.GetService<TimeProvider>());
});
builder.Services.AddScoped(services => new ReadFulfillmentPlan(services.GetService<IEffectiveContextAccessor>(),
    services.GetService<IFulfillmentProgressAuthorizer>(), services.GetRequiredService<IFulfillmentPlanReader>(), services.GetRequiredService<SqlFulfillmentPlanStore>()));
builder.Services.AddScoped(services => new ChangeFulfillmentDestination(services.GetService<IEffectiveContextAccessor>(),
    services.GetService<IDestinationChangeAuthorizer>(), services.GetRequiredService<SqlFulfillmentPlanStore>(), services.GetService<TimeProvider>() ?? TimeProvider.System,services.GetService<IFulfillmentDestinationCompleteness>()));

var configured=DevelopmentCustomerOrderSecurity.TryLoad(builder.Configuration,builder.Environment.IsDevelopment(),out var demoSecurity,out var demoDiagnostic);
var demoIssuer=DevelopmentDemoIssuer.Create(builder.Configuration,builder.Environment);
if(demoIssuer is not null && (!configured || demoSecurity is null))throw new InvalidOperationException("Demo login requires an explicit Development security mapping.");
var createEnabled=false; var acceptEnabled=false; var deriveEnabled=false; var priceEnabled=false; var commitEnabled=false; var planEnabled=false; var destinationEnabled=false; var departureEnabled=false; var departureReadEnabled=false; var reservationEnabled=false; var deliveryEnabled=false; var deliveryReadEnabled=false; var orderReadEnabled=false;
if(configured && demoSecurity is not null)
{
    // The approved checkpoint binding is available only with both explicitly
    // configured Development security and the scoped UoM authority. The
    // creator owns numbering, replay and the Sales transaction; its reference
    // checks enlist the Party and Product owners in that same transaction.
    if(demoSecurity.AllowCreate && uomConfigured && !string.IsNullOrWhiteSpace(connectionString))
        builder.Services.AddScoped<IAtomicCustomerOrderCreator>(services => services.GetRequiredService<CoordinatedCustomerOrderCreator>());
    builder.Services.AddSingleton<IExternalActorDirectory>(demoSecurity);
    builder.Services.AddSingleton<IInstanceCompanyResolver>(demoSecurity);
    builder.Services.AddSingleton<IActorCompanyResolver>(demoSecurity);
    builder.Services.AddSingleton<ICustomerOrderCommandPolicy>(demoSecurity);
    builder.Services.AddKeycloakCustomerOrderSecurity(new(builder.Configuration["CheckpointA:DevelopmentSecurity:Authority"]!,builder.Configuration["CheckpointA:DevelopmentSecurity:Audience"]!));
    if(demoIssuer is not null) {builder.Services.AddSingleton(demoIssuer);builder.Services.PostConfigure<Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerOptions>(KeycloakReadAuthentication.Scheme,demoIssuer.Configure);builder.Services.AddScoped<IFulfillmentProgressAuthorizer,DemoFulfillmentReadAuthorizer>();builder.Services.AddScoped<Hamgam.Application.Foundation.IMasterDataAuthorizer,DevelopmentDemoMasterReadAuthorizer>();builder.Services.AddScoped<DevelopmentDemoRelationshipReadAuthorizer>();}
    bool Has(Type type)=>builder.Services.Any(x=>x.ServiceType==type);
    // These contracts must be explicitly supplied by their owners. A configured
    // identity or grant is never evidence that a business transaction is safe.
    createEnabled=demoSecurity.AllowCreate && Has(typeof(IAtomicCustomerOrderCreator)) && Has(typeof(ICustomerOrderUnitReferenceValidator));
    acceptEnabled=demoSecurity.AllowAccept && Has(typeof(ICustomerOrderAcceptanceCoordinator)) && Has(typeof(ICustomerOrderAcceptancePrerequisites)) && Has(typeof(ICustomerOrderUnitReferenceValidator));
    deriveEnabled=Has(typeof(IDerivedOrderAuthorizer)) && Has(typeof(ISalesMaterialReplayStore)) && Has(typeof(ISalesMaterialTransactionGuard)) &&
        (Has(typeof(ISalesDraftNumberIssuer)) || Has(typeof(ISalesDraftNumberPolicy))) && Has(typeof(ICustomerOrderUnitReferenceValidator)) && !string.IsNullOrWhiteSpace(connectionString);
    priceEnabled=Has(typeof(ISalesDraftAuthorizer)) && Has(typeof(ICustomerOrderUnitReferenceValidator)) && !string.IsNullOrWhiteSpace(connectionString);
    commitEnabled=Has(typeof(ICommitSalesOrderAuthorizer)) && Has(typeof(ISalesCommitPrerequisites)) && Has(typeof(ISalesMaterialReplayStore)) && Has(typeof(ISalesMaterialTransactionGuard)) && Has(typeof(ICustomerOrderUnitReferenceValidator)) && !string.IsNullOrWhiteSpace(connectionString);
    planEnabled=Has(typeof(IPlanFulfillmentAuthorizer)) && Has(typeof(IFulfillmentPlanningOwnerCoordinator)) && Has(typeof(ISalesTerminationCoverageReader)) && !string.IsNullOrWhiteSpace(connectionString);
    // A separate owner-supplied authorizer is mandatory. SAL-01/SAL-04 grants
    // never imply permission to change a Fulfillment destination.
    destinationEnabled=Has(typeof(IDestinationChangeAuthorizer)) && Has(typeof(IFulfillmentDestinationCompleteness)) && !string.IsNullOrWhiteSpace(connectionString);
    departureEnabled=Has(typeof(IDepartureAuthorizer)) && Has(typeof(IStockDepartureOwnerCoordinator)) && Has(typeof(IFulfillmentInventoryReservationAuthority)) && Has(typeof(IFulfillmentDestinationCompleteness)) && !string.IsNullOrWhiteSpace(connectionString);
    reservationEnabled=Has(typeof(IReservationAuthorizer)) && Has(typeof(IStockDepartureOwnerCoordinator)) && Has(typeof(IFulfillmentInventoryReservationAuthority)) && !string.IsNullOrWhiteSpace(connectionString);
    departureReadEnabled=Has(typeof(IStockDepartureHistoryAuthorizer)) && !string.IsNullOrWhiteSpace(connectionString);
    // Delivery requires an independently supplied action authorizer and the
    // owner binding responsible for replay, numbering and historical facts.
    deliveryEnabled=Has(typeof(IDeliveryAuthorizer)) && Has(typeof(IFulfillmentDeliveryCoordinator)) && Has(typeof(IHistoricalDestinationAuthority)) && !string.IsNullOrWhiteSpace(connectionString);
    deliveryReadEnabled=Has(typeof(IDeliveryHistoryAuthorizer)) && !string.IsNullOrWhiteSpace(connectionString);
    orderReadEnabled=Has(typeof(IG12ReadAuthorizer)) && !string.IsNullOrWhiteSpace(connectionString);
    if(!createEnabled && !acceptEnabled && !deriveEnabled && !priceEnabled && !commitEnabled && !planEnabled && !destinationEnabled && !deliveryEnabled)
        demoDiagnostic="Development command routes disabled: required owner bindings are unavailable.";
}
if(args.Contains("--initialize-demo-data",StringComparer.Ordinal)) {
    Environment.ExitCode=await DevelopmentDemoDataBootstrap.RunAsync(builder.Configuration,builder.Environment);return;
}
var customerCreateIntentTestEnabled=builder.Environment.IsDevelopment() && createEnabled && string.Equals(builder.Configuration["CheckpointA:CustomerCreateIntent:TestOnlyEnabled"],"true",StringComparison.OrdinalIgnoreCase);
var customerCreateClosureEnabled=builder.Configuration.GetValue<bool>("CheckpointA:CustomerCreateIntent:LocalClosureEnabled");
if(customerCreateClosureEnabled)
{
    var sql=new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connectionString);
    if(demoIssuer is null || demoSecurity is null || !createEnabled || customerCreateIntentTestEnabled ||
        !sql.IntegratedSecurity || !string.Equals(sql.DataSource,Environment.MachineName,StringComparison.OrdinalIgnoreCase) || sql.InitialCatalog!="HamgamERP")
        throw new InvalidOperationException("Customer creation closure requires the single-writer local demo binding.");
    builder.Services.AddSingleton<ICustomerCreateReconciliationAuthorizer>(demoSecurity);
}
var app = builder.Build();
if(builder.Environment.IsDevelopment() && bool.TryParse(builder.Configuration["CheckpointA:DevelopmentUom:Enabled"],out var uomRequested) && uomRequested && !uomConfigured)
    app.Logger.LogWarning("{Diagnostic}",uomDiagnostic);
if(builder.Environment.IsDevelopment() && bool.TryParse(builder.Configuration["CheckpointA:DevelopmentSecurity:Enabled"],out var demoRequested) && demoRequested && (!configured || (!createEnabled && !acceptEnabled && !deriveEnabled && !priceEnabled && !commitEnabled && !planEnabled && !destinationEnabled && !deliveryEnabled)))
    app.Logger.LogWarning("{Diagnostic}",demoDiagnostic);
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
if(demoIssuer is not null) app.Use(async (http,next)=> {
    if(http.Request.Path=="/demo/session") {await demoIssuer.HandleAsync(http);return;}
    await next();
});

// Liveness reports only that the process can answer. Readiness never turns
// missing security, owner bindings or database connectivity into a ready state.
app.Use(async (http,next)=> {
    if(HttpMethods.IsGet(http.Request.Method) && http.Request.Path=="/health/live") {
        http.Response.Headers.CacheControl="no-store";await http.Response.WriteAsJsonAsync(new {status="live"});return;
    }
    if(HttpMethods.IsGet(http.Request.Method) && http.Request.Path=="/health/ready") {
        var bindingsReady=configured && uomConfigured && createEnabled && acceptEnabled && deriveEnabled && priceEnabled && commitEnabled && planEnabled && destinationEnabled && departureEnabled && departureReadEnabled && reservationEnabled && deliveryEnabled && deliveryReadEnabled && orderReadEnabled;
        var databaseReady=false;
        if(bindingsReady) {try {
            var contexts=new DbContext[] {http.RequestServices.GetRequiredService<PartyDbContext>(),http.RequestServices.GetRequiredService<ProductDbContext>(),http.RequestServices.GetRequiredService<InventoryDbContext>(),http.RequestServices.GetRequiredService<SalesOrderPersistenceContext>(),http.RequestServices.GetRequiredService<FulfillmentDbContext>()};
            databaseReady=true;foreach(var context in contexts) {if(!await context.Database.CanConnectAsync(http.RequestAborted) || (await context.Database.GetPendingMigrationsAsync(http.RequestAborted)).Any()){databaseReady=false;break;}}
        }catch(OperationCanceledException) when(http.RequestAborted.IsCancellationRequested){throw;}catch{databaseReady=false;}}
        http.Response.StatusCode=bindingsReady && databaseReady?StatusCodes.Status200OK:StatusCodes.Status503ServiceUnavailable;
        http.Response.Headers.CacheControl="no-store";await http.Response.WriteAsJsonAsync(new {status=bindingsReady && databaseReady?"ready":"unavailable"});return;
    }
    await next();
});
if(createEnabled || acceptEnabled || deriveEnabled || priceEnabled || commitEnabled || planEnabled || destinationEnabled || departureEnabled || departureReadEnabled || reservationEnabled || deliveryEnabled || deliveryReadEnabled || orderReadEnabled)
{
    app.UseRouting(); app.UseAuthentication();
    app.Use(async (http,next) => {
        if(http.Request.Path.StartsWithSegments("/candidate/workflow")) http.Response.Headers.CacheControl="no-store";
        await next();
    });
#pragma warning disable ASP0014 // Explicit endpoint dispatch must run before the terminal deny-all middleware.
    app.UseEndpoints(endpoints => {
        G12MasterReferenceLookups.Map(endpoints);
        G12ProductBundles.Map(endpoints);
        G12FormulaSets.Map(endpoints);
        if(createEnabled) G12FormulaSets.MapForOrder(endpoints);
        G12CustomerMaster.Map(endpoints);
        if(uomConfigured) endpoints.MapGet("/candidate/reference/units", DevelopmentUnitReferences.ReadAsync);
        endpoints.MapGet("/candidate/reference/customer-relationships",G12RelationshipReferences.ReadAsync);
        endpoints.MapGet("/candidate/checkpoint/capabilities",async (HttpContext http,KeycloakCustomerOrderSecurity security,CancellationToken ct) => {
            http.Response.Headers.CacheControl="no-store";
            try {
                var context=await security.GetAsync(ct); if(context is null) return Results.Unauthorized();
                var actions=new List<string>();
                if(await security.IsAllowedAsync(context,PartyOperation.ReadRelationships,ct)) actions.Add("customer-master-read");
                if(await security.IsAllowedAsync(context,PartyOperation.CreateRelationship,ct)) actions.Add("customer-master-create");
                if(await security.IsAllowedAsync(context,PartyOperation.MaintainCustomerMaster,ct)) actions.Add("customer-master-maintain");
                if(await security.IsAllowedAsync(context,PartyOperation.InactivateRelationship,ct)) actions.Add("customer-master-delete");
                var master=http.RequestServices.GetService<Hamgam.Application.Foundation.IMasterDataAuthorizer>();
                if(master is not null) {
                    if(await master.IsAllowedAsync(context,Hamgam.Application.Foundation.MasterOperation.ReadProductPrice,ct)) actions.Add("product-price-read");
                    if(await master.IsAllowedAsync(context,Hamgam.Application.Foundation.MasterOperation.CreateProduct,ct)) actions.Add("product-create");
                    if(await master.IsAllowedAsync(context,Hamgam.Application.Foundation.MasterOperation.MaintainProductPrice,ct)) actions.Add("product-price-maintain");
                }
                if(reservationEnabled && departureReadEnabled && deliveryReadEnabled && await security.CanReadOperationsAttentionAsync(context,ct) && await ((IReservationAuthorizer)security).CanReadAsync(context,ct) && await ((IStockDepartureHistoryAuthorizer)security).CanReadAsync(context,ct) && await ((IDeliveryHistoryAuthorizer)security).CanReadAsync(context,ct)) actions.Add("visibility-operations-attention");
                if(departureReadEnabled && deliveryReadEnabled && await security.CanReadDeliveryAttentionAsync(context,ct) && await ((IStockDepartureHistoryAuthorizer)security).CanReadAsync(context,ct) && await ((IDeliveryHistoryAuthorizer)security).CanReadAsync(context,ct)) actions.Add("visibility-delivery-attention");
                if(reservationEnabled && await security.CanReadWarehouseAttentionAsync(context,ct) && await ((IReservationAuthorizer)security).CanReadAsync(context,ct)) actions.Add("visibility-warehouse-attention");
                if(await security.CanReadSalesAttentionAsync(context,ct) && await security.CanReadCustomerOrdersAsync(context,ct)) actions.Add("visibility-sales-attention");
                if(await security.CanReadSalesAttentionAsync(context,ct) && await ((ISalesDraftAuthorizer)security).CanReadAsync(context,ct)) actions.Add("visibility-sales-orders");
                if(orderReadEnabled && reservationEnabled && departureReadEnabled && deliveryReadEnabled && await security.CanReadSalesAttentionAsync(context,ct) && await ((ISalesDraftAuthorizer)security).CanReadAsync(context,ct) && await ((IReservationAuthorizer)security).CanReadAsync(context,ct) && await ((IStockDepartureHistoryAuthorizer)security).CanReadAsync(context,ct) && await ((IDeliveryHistoryAuthorizer)security).CanReadAsync(context,ct)) actions.Add("visibility-sales-execution");
                if(orderReadEnabled && reservationEnabled && departureReadEnabled && deliveryReadEnabled && await security.CanReadManagementAsync(context,ct) && await security.CanReadSalesAttentionAsync(context,ct) && await ((ISalesDraftAuthorizer)security).CanReadAsync(context,ct) && await ((IReservationAuthorizer)security).CanReadAsync(context,ct) && await ((IStockDepartureHistoryAuthorizer)security).CanReadAsync(context,ct) && await ((IDeliveryHistoryAuthorizer)security).CanReadAsync(context,ct)) actions.Add("visibility-management-page");
                if(await security.IsAllowedAsync(context,WorkflowPermission.ReadPolicy,ct)) actions.Add("workflow-policy-read");
                if(await security.IsAllowedAsync(context,WorkflowPermission.ManagePolicy,ct)) actions.Add("workflow-policy-manage");
                if(await security.IsAllowedAsync(context,WorkflowPermission.ReadApplicability,ct)) actions.Add("workflow-applicability");
                if(await security.IsAllowedAsync(context,WorkflowPermission.ReadHistory,ct)) actions.Add("workflow-history");
                if(await security.IsAllowedAsync(context,WorkflowPermission.RecordDecision,ct)) actions.Add("workflow-record");
                if(await security.IsAllowedAsync(context,WorkflowPermission.RevokeDecision,ct)) actions.Add("workflow-revoke");
                if(createEnabled && await security.CanCreateCustomerOrderAsync(context,ct)) actions.Add("create");
                if(customerCreateClosureEnabled && await demoSecurity!.CanReconcileAsync(context,ct)) actions.Add("close-customer-create-key");
                if(acceptEnabled && await security.CanAcceptAsync(context,ct)) actions.Add("accept");
                if(orderReadEnabled && await http.RequestServices.GetRequiredService<ICustomerOrderRejectionAuthorizer>().CanRejectAsync(context,ct)) actions.Add("reject");
                if(orderReadEnabled) {var party=http.RequestServices.GetRequiredService<IPartyOperationAuthorizer>();
                    if(await party.IsAllowedAsync(context,PartyOperation.ReadEligibility,ct)) actions.Add("relationship-read");
                    if(await party.IsAllowedAsync(context,PartyOperation.InactivateRelationship,ct)) actions.Add("relationship-inactivate");
                    if(await party.IsAllowedAsync(context,PartyOperation.ReactivateRelationship,ct)) actions.Add("relationship-reactivate"); }
                if(deriveEnabled && await http.RequestServices.GetRequiredService<IDerivedOrderAuthorizer>().CanDeriveAsync(context,ct)) actions.Add("derive");
                // Historical price recovery remains available; no pricing action is advertised.
                if(orderReadEnabled && await security.CanReadCustomerOrdersAsync(context,ct)) actions.Add("customer-read");
                if(orderReadEnabled && await http.RequestServices.GetRequiredService<ISalesDraftAuthorizer>().CanReadAsync(context,ct)) actions.Add("sales-read");
                if(deliveryReadEnabled && await ((IDeliveryHistoryAuthorizer)security).CanReadAsync(context,ct)) actions.Add("document-read");
                if(commitEnabled && await http.RequestServices.GetRequiredService<ICommitSalesOrderAuthorizer>().CanCommitAsync(context,ct)) actions.Add("commit");
                if(planEnabled && await http.RequestServices.GetRequiredService<IPlanFulfillmentAuthorizer>().CanPlanAsync(context,ct)) actions.Add("plan");
                if(planEnabled && await http.RequestServices.GetRequiredService<ISalesTerminationAuthorizer>().CanTerminateAsync(context,ct)) actions.Add("sales-terminate");
                if(planEnabled) {var final=http.RequestServices.GetRequiredService<ISalesFinalizationAuthorizer>();if(await final.CanCancelAsync(context,ct))actions.Add("sales-cancel");if(await final.CanCloseAsync(context,ct))actions.Add("sales-close");}
                if(reservationEnabled && await http.RequestServices.GetRequiredService<ICancelFulfillmentAuthorizer>().CanCancelAsync(context,ct)) actions.Add("fulfillment-cancel");
                if(destinationEnabled && await http.RequestServices.GetRequiredService<IDestinationChangeAuthorizer>().CanChangeDestinationAsync(context,ct)) actions.Add("destination");
                if(departureEnabled && await http.RequestServices.GetRequiredService<IDepartureAuthorizer>().CanDepartAsync(context,ct)) actions.Add("depart");
                if(reservationEnabled) {
                    var reservation=http.RequestServices.GetRequiredService<IReservationAuthorizer>();
                    if(await reservation.CanCreateAsync(context,ct)) actions.Add("reservation-create");
                    if(await reservation.CanReleaseAsync(context,ct)) actions.Add("reservation-release");
                    if(await reservation.CanReadAsync(context,ct)) actions.Add("reservation-read");
                    if(await reservation.CanManagePolicyAsync(context,ct)) actions.Add("reservation-policy");
                }
                if(priceEnabled) {
                    if(await http.RequestServices.GetRequiredService<IDirectSalesDraftAuthorizer>().CanCreateAsync(context,ct)) actions.Add("direct-create");
                    if(await http.RequestServices.GetRequiredService<IDirectSalesDraftMaintenanceAuthorizer>().CanMaintainDirectAsync(context,ct)) actions.Add("direct-maintain");
                }
                if(reservationEnabled) {
                    var shipment=http.RequestServices.GetRequiredService<IShipmentAuthorizer>();
                    if(await shipment.CanRecordAsync(context,ct)) actions.Add("shipment-record");
                    if(await shipment.CanReadAsync(context,ct)) actions.Add("shipment-read");
                }
                if(deliveryEnabled && await http.RequestServices.GetRequiredService<IDeliveryAuthorizer>().CanDeliverAsync(context,ct)) actions.Add("deliver");
                return Results.Ok(new { companyId=context.Company!.Value,actorId=context.Actor!.Value,actions });
            } catch(OperationCanceledException) { throw; } catch(Exception) { return Results.StatusCode(StatusCodes.Status503ServiceUnavailable); }
        });
        if(orderReadEnabled) {
            endpoints.MapGet("/candidate/visibility/management/bottlenecks",async (HttpContext http,SqlCompanyBottleneckReader reader,CancellationToken ct)=>{http.Response.Headers.CacheControl="no-store";var result=await reader.ReadAsync(ct);return result.Code switch {"Success"=>Results.Ok(result.View),"Unauthorized"=>Results.StatusCode(403),_=>Results.Json(new {code=result.Code},statusCode:503)};});
            endpoints.MapGet("/candidate/visibility/management/bottlenecks/constituents",async (HttpContext http,SqlCompanyBottleneckReader reader,string? category,int? limit,string? cursor,CancellationToken ct)=>{http.Response.Headers.CacheControl="no-store";var result=await reader.ConstituentsAsync(category,limit ?? 25,cursor,ct);return result.Code switch {"Success"=>Results.Ok(result.View),"Unauthorized"=>Results.StatusCode(403),"InvalidInput"=>Results.BadRequest(new {code=result.Code}),_=>Results.Json(new {code=result.Code},statusCode:503)};});
            endpoints.MapGet("/candidate/visibility/management/fulfillment-quantity",async (HttpContext http,SqlCompanyFulfillmentQuantityReader reader,CancellationToken ct)=>{http.Response.Headers.CacheControl="no-store";var result=await reader.ReadAsync(ct);return result.Code switch {"Success"=>Results.Ok(result.View),"Unauthorized"=>Results.StatusCode(403),_=>Results.Json(new {code=result.Code},statusCode:503)};});
            endpoints.MapGet("/candidate/visibility/management/fulfillment-quantity/constituents",async (HttpContext http,SqlCompanyFulfillmentQuantityReader reader,int? limit,string? after,CancellationToken ct)=>{http.Response.Headers.CacheControl="no-store";var result=await reader.ConstituentsAsync(limit ?? 25,after,ct);return result.Code switch {"Success"=>Results.Ok(result.View),"Unauthorized"=>Results.StatusCode(403),"InvalidInput"=>Results.BadRequest(new {code=result.Code}),_=>Results.Json(new {code=result.Code},statusCode:503)};});
            endpoints.MapGet("/candidate/visibility/management/departure-quantity",async (HttpContext http,SqlCompanyDepartureQuantityReader reader,CancellationToken ct)=>{http.Response.Headers.CacheControl="no-store";var result=await reader.ReadAsync(ct);return result.Code switch {"Success"=>Results.Ok(result.View),"Unauthorized"=>Results.StatusCode(403),_=>Results.Json(new {code=result.Code},statusCode:503)};});
            endpoints.MapGet("/candidate/visibility/management/departure-quantity/constituents",async (HttpContext http,SqlCompanyDepartureQuantityReader reader,int? limit,string? after,CancellationToken ct)=>{http.Response.Headers.CacheControl="no-store";var result=await reader.ConstituentsAsync(limit ?? 25,after,ct);return result.Code switch {"Success"=>Results.Ok(result.View),"Unauthorized"=>Results.StatusCode(403),"InvalidInput"=>Results.BadRequest(new {code=result.Code}),_=>Results.Json(new {code=result.Code},statusCode:503)};});
            endpoints.MapGet("/candidate/visibility/management/inventory-quantity",async (HttpContext http,SqlCompanyInventoryQuantityReader reader,CancellationToken ct)=>{http.Response.Headers.CacheControl="no-store";var result=await reader.ReadAsync(ct);return result.Code switch {"Success"=>Results.Ok(result.View),"Unauthorized"=>Results.StatusCode(403),_=>Results.Json(new {code=result.Code},statusCode:503)};});
            endpoints.MapGet("/candidate/visibility/management/inventory-quantity/constituents",async (HttpContext http,SqlCompanyInventoryQuantityReader reader,int? limit,string? after,CancellationToken ct)=>{http.Response.Headers.CacheControl="no-store";var result=await reader.ConstituentsAsync(limit ?? 25,after,ct);return result.Code switch {"Success"=>Results.Ok(result.View),"Unauthorized"=>Results.StatusCode(403),"InvalidInput"=>Results.BadRequest(new {code=result.Code}),_=>Results.Json(new {code=result.Code},statusCode:503)};});
            endpoints.MapGet("/candidate/visibility/management/committed-quantity",async (HttpContext http,SqlCompanyCommittedQuantityReader reader,CancellationToken ct)=>{http.Response.Headers.CacheControl="no-store";var result=await reader.ReadAsync(ct);return result.Code switch {"Success"=>Results.Ok(result.View),"Unauthorized"=>Results.StatusCode(403),_=>Results.Json(new {code=result.Code},statusCode:503)};});
            endpoints.MapGet("/candidate/visibility/management/committed-quantity/constituents",async (HttpContext http,SqlCompanyCommittedQuantityReader reader,int? limit,string? cursor,CancellationToken ct)=>{http.Response.Headers.CacheControl="no-store";var result=await reader.ConstituentsAsync(limit ?? 25,cursor,ct);return result.Code switch {"Success"=>Results.Ok(result.View),"Unauthorized"=>Results.StatusCode(403),"InvalidInput"=>Results.BadRequest(new {code=result.Code}),_=>Results.Json(new {code=result.Code},statusCode:503)};});
            endpoints.MapGet("/candidate/visibility/management/sales-aggregate",async (HttpContext http,SqlSalesManagementAggregateReader reader,CancellationToken ct)=>{http.Response.Headers.CacheControl="no-store";var result=await reader.ReadAsync(ct);return result.Code switch {"Success"=>Results.Ok(result.View),"Unauthorized"=>Results.StatusCode(403),_=>Results.Json(new {code=result.Code},statusCode:503)};});
            endpoints.MapGet("/candidate/visibility/management/sales-aggregate/{stage}",async (HttpContext http,SqlSalesManagementAggregateReader reader,string stage,int? limit,string? cursor,CancellationToken ct)=>{http.Response.Headers.CacheControl="no-store";var result=await reader.DrillThroughAsync(stage,limit ?? 25,cursor,ct);return result.Code switch {"Success"=>Results.Ok(result.View),"Unauthorized"=>Results.StatusCode(403),"InvalidInput"=>Results.BadRequest(new {code=result.Code}),_=>Results.Json(new {code=result.Code},statusCode:503)};});
            endpoints.MapGet("/candidate/workflow/policy/{action}",async (string action,SqlWorkflowCoordinator workflow,CancellationToken ct)=>WorkflowHttp(await workflow.ReadPolicyAsync(action,ct)));
            endpoints.MapPost("/candidate/workflow/policy",async (ApprovalPolicyChange command,SqlWorkflowCoordinator workflow,CancellationToken ct)=>WorkflowHttp(await workflow.ChangePolicyAsync(command,false,ct)));
            endpoints.MapPost("/candidate/workflow/policy/recover",async (ApprovalPolicyChange command,SqlWorkflowCoordinator workflow,CancellationToken ct)=>WorkflowHttp(await workflow.ChangePolicyAsync(command,true,ct)));
            endpoints.MapPost("/candidate/workflow/recovery",async (WorkflowRecovery request,SqlWorkflowCoordinator workflow,CancellationToken ct)=>WorkflowHttp(await workflow.RecoverByKeyAsync(request,ct)));
            endpoints.MapPost("/candidate/workflow/decisions",async (ApprovalDecision command,SqlWorkflowCoordinator workflow,CancellationToken ct)=>WorkflowHttp(await workflow.RecordAsync(command,false,ct)));
            endpoints.MapPost("/candidate/workflow/decisions/recover",async (ApprovalDecision command,SqlWorkflowCoordinator workflow,CancellationToken ct)=>WorkflowHttp(await workflow.RecordAsync(command,true,ct)));
            endpoints.MapPost("/candidate/workflow/revocations",async (ApprovalRevocation command,SqlWorkflowCoordinator workflow,CancellationToken ct)=>WorkflowHttp(await workflow.RevokeAsync(command,false,ct)));
            endpoints.MapPost("/candidate/workflow/revocations/recover",async (ApprovalRevocation command,SqlWorkflowCoordinator workflow,CancellationToken ct)=>WorkflowHttp(await workflow.RevokeAsync(command,true,ct)));
            endpoints.MapPost("/candidate/workflow/applicability",async (ApprovalApplicabilityRequest request,SqlWorkflowCoordinator workflow,CancellationToken ct)=>WorkflowHttp(await workflow.ApplicabilityAsync(request.Action,request.Target,ct,request.Proposal)));
            endpoints.MapGet("/candidate/workflow/applicability/{action}/{target}",async (string action,string target,SqlWorkflowCoordinator workflow,CancellationToken ct)=>WorkflowHttp(await workflow.ApplicabilityAsync(action,target,ct)));
            endpoints.MapPost("/candidate/workflow/history",async (ApprovalApplicabilityRequest request,SqlWorkflowCoordinator workflow,CancellationToken ct)=>WorkflowHttp(await workflow.HistoryAsync(request.Action,request.Target,ct,request.Proposal)));
            endpoints.MapGet("/candidate/workflow/history/{action}/{target}",async (string action,string target,SqlWorkflowCoordinator workflow,CancellationToken ct)=>WorkflowHttp(await workflow.HistoryAsync(action,target,ct)));
        }
        if(deliveryReadEnabled) {
            endpoints.MapGet("/candidate/visibility/management/fulfillment-aggregate",async (HttpContext http,SqlFulfillmentManagementAggregateReader reader,CancellationToken ct)=>{http.Response.Headers.CacheControl="no-store";var result=await reader.ReadAsync(ct);return result.Code switch {"Success"=>Results.Ok(result.View),"Unauthorized"=>Results.StatusCode(403),_=>Results.Json(new {code=result.Code},statusCode:503)};});
            endpoints.MapGet("/candidate/visibility/management/fulfillment-aggregate/{stage}",async (HttpContext http,SqlFulfillmentManagementAggregateReader reader,string stage,int? limit,string? cursor,CancellationToken ct)=>{http.Response.Headers.CacheControl="no-store";var result=await reader.DrillThroughAsync(stage,limit ?? 25,cursor,ct);return result.Code switch {"Success"=>Results.Ok(result.View),"Unauthorized"=>Results.StatusCode(403),"InvalidInput"=>Results.BadRequest(new {code=result.Code}),_=>Results.Json(new {code=result.Code},statusCode:503)};});
        }
        if(createEnabled) endpoints.MapPost("/candidate/checkpoint/customer-orders",async (HttpContext http,CustomerCreateRequest request,CancellationToken ct) =>
            await AuthenticatedCommand(http,ct,controller=>controller.Create(request,ct),request.ExpectedCompanyId,request.ExpectedActorId));
        if(orderReadEnabled && reservationEnabled && departureReadEnabled && deliveryReadEnabled) endpoints.MapGet("/candidate/visibility/management/company-scan",async (HttpContext http,SqlCompanyManagementScanReader reader,string? category,int? offset,int? dimensionOffset,string? product,string? uom,int? lineOffset,CancellationToken ct)=>{http.Response.Headers.CacheControl="no-store";var result=await reader.ReadAsync(category,offset ?? 0,dimensionOffset ?? 0,product,uom,lineOffset ?? 0,ct);return result.Code switch {"Success"=>Results.Ok(result.View),"Unauthorized"=>Results.StatusCode(403),"InvalidInput"=>Results.BadRequest(new {code=result.Code}),_=>Results.Json(new {code=result.Code},statusCode:503)};});
        if(orderReadEnabled) {
            endpoints.MapGet("/candidate/visibility/management/customer-aggregate",async (HttpContext http,SqlCustomerManagementAggregateReader reader,CancellationToken ct)=>{http.Response.Headers.CacheControl="no-store";var result=await reader.ReadAsync(ct);return result.Code switch {"Success"=>Results.Ok(result.View),"Unauthorized"=>Results.StatusCode(403),_=>Results.Json(new {code=result.Code},statusCode:503)};});
            endpoints.MapGet("/candidate/visibility/management/customer-aggregate/{category}",async (HttpContext http,SqlCustomerManagementAggregateReader reader,string category,int? limit,string? cursor,CancellationToken ct)=>{http.Response.Headers.CacheControl="no-store";var result=await reader.DrillThroughAsync(category,limit ?? 25,cursor,ct);return result.Code switch {"Success"=>Results.Ok(result.View),"Unauthorized"=>Results.StatusCode(403),"InvalidInput"=>Results.BadRequest(new {code=result.Code}),_=>Results.Json(new {code=result.Code},statusCode:503)};});
        }
        if(orderReadEnabled && reservationEnabled && departureReadEnabled && deliveryReadEnabled) endpoints.MapGet("/candidate/visibility/management/stages",async (HttpContext http,SqlManagementStageReader reader,int? limit,string? cursor,CancellationToken ct)=>{http.Response.Headers.CacheControl="no-store";var result=await reader.ReadAsync(limit ?? 10,cursor,ct);return result.Code switch {"Success"=>Results.Ok(result.View),"Unauthorized"=>Results.StatusCode(403),"InvalidInput"=>Results.BadRequest(new {code=result.Code}),_=>Results.Json(new {code=result.Code},statusCode:503)};});
        if(orderReadEnabled && reservationEnabled && departureReadEnabled && deliveryReadEnabled) endpoints.MapGet("/candidate/visibility/sales-orders/{id}/execution",async (HttpContext http,string id,SqlSalesExecutionAttentionReader reader,CancellationToken ct)=>{http.Response.Headers.CacheControl="no-store";var result=await reader.ReadAsync(id,ct);return result.Code switch {"Success"=>Results.Ok(result.View),"Unauthorized"=>Results.StatusCode(403),"NotFound"=>Results.NotFound(new {code=result.Code}),"InvalidInput"=>Results.BadRequest(new {code=result.Code}),_=>Results.Json(new {code=result.Code},statusCode:503)};});
        if(reservationEnabled && departureReadEnabled && deliveryReadEnabled) endpoints.MapGet("/candidate/visibility/operations",async (HttpContext http,SqlOperationsAttentionReader reader,string? filter,int? limit,string? after,CancellationToken ct)=>{http.Response.Headers.CacheControl="no-store";var result=await reader.ReadAsync(filter ?? "all",limit ?? 20,after,ct);return result.Code switch {"Success"=>Results.Ok(result.View),"Unauthorized"=>Results.StatusCode(403),"InvalidInput"=>Results.BadRequest(new {code=result.Code}),_=>Results.Json(new {code=result.Code},statusCode:503)};});
        if(departureReadEnabled && deliveryReadEnabled) endpoints.MapGet("/candidate/visibility/delivery",async (HttpContext http,SqlDeliveryAttentionReader reader,int? limit,string? after,CancellationToken ct)=>{http.Response.Headers.CacheControl="no-store";var result=await reader.ReadAsync(limit ?? 20,after,ct);return result.Code switch {"Success"=>Results.Ok(result.View),"Unauthorized"=>Results.StatusCode(403),"InvalidInput"=>Results.BadRequest(new {code=result.Code}),_=>Results.Json(new {code=result.Code},statusCode:503)};});
        if(reservationEnabled) endpoints.MapGet("/candidate/visibility/warehouses/{warehouse}/stock",async (HttpContext http,string warehouse,SqlWarehouseAttentionReader reader,string? filter,int? limit,string? after,CancellationToken ct)=>{http.Response.Headers.CacheControl="no-store";var result=await reader.ReadAsync(warehouse,filter ?? "all",limit ?? 25,after,ct);return result.Code switch {"Success"=>Results.Ok(result.View),"Unauthorized"=>Results.StatusCode(403),"InvalidInput"=>Results.BadRequest(new {code=result.Code}),_=>Results.Json(new {code=result.Code},statusCode:503)};});
        if(orderReadEnabled) endpoints.MapGet("/candidate/visibility/sales-orders",async (HttpContext http,SqlSalesOrderAttentionReader reader,string? state,int? limit,string? cursor,CancellationToken ct)=>{http.Response.Headers.CacheControl="no-store";var result=await reader.ReadAsync(state ?? "all",limit ?? 25,cursor,ct);return result.Code switch {"Success"=>Results.Ok(result.View),"Unauthorized"=>Results.StatusCode(403),"InvalidInput"=>Results.BadRequest(new {code=result.Code}),_=>Results.Json(new {code=result.Code},statusCode:503)};});
        if(orderReadEnabled) endpoints.MapGet("/candidate/visibility/sales-orders/{id}/commitment-readiness", async (HttpContext http, SqlSalesOrderAttentionReader reader, string id, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            var result = await reader.CommitmentReadinessAsync(id, ct);
            return result.Code switch
            {
                "Success" => Results.Ok(result.View),
                "Unauthorized" => Results.StatusCode(403),
                "InvalidInput" => Results.BadRequest(new { code = result.Code }),
                "NotFound" => Results.NotFound(new { code = result.Code }),
                _ => Results.Json(new { code = result.Code }, statusCode: 503)
            };
        });
        if(orderReadEnabled) endpoints.MapGet("/candidate/visibility/sales-attention",async (HttpContext http,SqlSalesAttentionReader reader,string? kind,int? limit,string? cursor,CancellationToken ct)=>{http.Response.Headers.CacheControl="no-store";var result=await reader.ReadAsync(kind ?? "all",limit ?? 25,cursor,ct);return result.Code switch {"Success"=>Results.Ok(result.View),"Unauthorized"=>Results.StatusCode(403),"InvalidInput"=>Results.BadRequest(new {code=result.Code}),_=>Results.Json(new {code=result.Code},statusCode:503)};});
        if(orderReadEnabled) endpoints.MapGet("/candidate/visibility/customer-orders/{id}/acceptance-readiness", async (HttpContext http, SqlSalesAttentionReader reader, string id, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            var result = await reader.CustomerReadinessAsync(id, ct);
            return result.Code switch
            {
                "Success" => Results.Ok(result.View),
                "Unauthorized" => Results.StatusCode(403),
                "InvalidInput" => Results.BadRequest(new { code = result.Code }),
                "NotFound" => Results.NotFound(new { code = result.Code }),
                _ => Results.Json(new { code = result.Code }, statusCode: 503)
            };
        });
        if(orderReadEnabled) endpoints.MapGet("/candidate/customer-orders/{id}/derived-sales-order", async (HttpContext http, SqlSalesAttentionReader reader, string id, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            var result = await reader.DerivationLinkAsync(id, ct);
            return result.Code switch
            {
                "Success" => Results.Ok(result.View),
                "Unauthorized" => Results.StatusCode(403),
                "InvalidInput" => Results.BadRequest(new { code = result.Code }),
                "NotFound" => Results.NotFound(new { code = result.Code }),
                _ => Results.Json(new { code = result.Code }, statusCode: 503)
            };
        });
        if(orderReadEnabled) endpoints.MapGet("/candidate/customer-orders/by-number",async (HttpContext http,string? number,G12OrderReads reads,CancellationToken ct) => { http.Response.Headers.CacheControl="no-store"; var services=http.RequestServices;var r=await G12CustomerNumberLookup.ReadAsync(number,services.GetService<IG12TrustedIdentityProvider>(),services.GetService<IG12ReadAuthorizer>(),services.GetService<ICustomerOrderReader>(),reads,ct);return Results.Json(r.Body,statusCode:r.Status); });
        if(orderReadEnabled) endpoints.MapGet("/candidate/customer-orders/{id}",async (G12OrderReads reads,string id,CancellationToken ct) => { var r=await reads.CustomerAsync(id,ct); return Results.Json(r.Body,statusCode:r.Status); });
        if(orderReadEnabled) endpoints.MapGet("/candidate/sales-orders/by-number", async (HttpContext http, G12OrderReads reads, string? number, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            var result = await reads.SalesByNumberAsync(number, http.RequestServices.GetService<SqlSalesDraftStore>(),
                http.RequestServices.GetService<ISalesDraftNumberPolicy>(), ct);
            return Results.Json(result.Body, statusCode: result.Status);
        });
        if(orderReadEnabled) endpoints.MapGet("/candidate/sales-orders/{id}",async (G12OrderReads reads,string id,CancellationToken ct) => { var r=await reads.SalesAsync(id,ct); return Results.Json(r.Body,statusCode:r.Status); });
        if(orderReadEnabled) endpoints.MapGet("/candidate/checkpoint/sales-orders/{id}/finalization-readiness",async (HttpContext http,string id,CancellationToken ct)=>await AuthenticatedCommand(http,ct,c=>c.SalesFinalizationRead(id,ct)));
        if(orderReadEnabled && reservationEnabled && departureReadEnabled && deliveryReadEnabled) endpoints.MapGet("/candidate/checkpoint/sales-orders/{id}/fulfillment-progress",async (HttpContext http,string id,CancellationToken ct) => await AuthenticatedCommand(http,ct,c=>c.FulfillmentProgress(id,ct)));
        if(customerCreateIntentTestEnabled) {
            endpoints.MapGet("/candidate/checkpoint/customer-order-intents/capability",async (HttpContext http,CancellationToken ct)=>await AuthenticatedCommand(http,ct,c=>c.CustomerCreateIntentCapability(ct)));
            endpoints.MapPost("/candidate/checkpoint/customer-order-intents/prepare",async (HttpContext http,CustomerCreateIntentRequest request,CancellationToken ct)=>await AuthenticatedCommand(http,ct,c=>c.PrepareCustomerCreate(request,ct)));
            endpoints.MapPost("/candidate/checkpoint/customer-order-intents/execute",async (HttpContext http,CustomerCreateIntentRequest request,CancellationToken ct)=>await AuthenticatedCommand(http,ct,c=>c.ExecuteCustomerCreate(request,ct)));
            endpoints.MapPost("/candidate/checkpoint/customer-order-intents/recover",async (HttpContext http,CustomerCreateIntentRecoveryRequest request,CancellationToken ct)=>await AuthenticatedCommand(http,ct,c=>c.RecoverCustomerCreateIntent(request,ct)));
        }
        if(createEnabled) endpoints.MapPost("/candidate/checkpoint/customer-orders/recover-create",async (HttpContext http,CustomerCreateRequest request,CancellationToken ct) =>
            await AuthenticatedCommand(http,ct,controller=>controller.RecoverCreate(request,ct)));
        if(createEnabled) endpoints.MapPost("/candidate/checkpoint/customer-orders/recover-create-key",async (HttpContext http,CustomerCreateKeyRecoveryRequest request,CancellationToken ct) =>
            await AuthenticatedCommand(http,ct,controller=>controller.RecoverCreateByKey(request,ct)));
        if(customerCreateClosureEnabled) endpoints.MapPost("/candidate/checkpoint/customer-orders/close-create-key",async (HttpContext http,CustomerCreateKeyClosureRequest request,CancellationToken ct) =>
            http.Connection.RemoteIpAddress is { } remote && System.Net.IPAddress.IsLoopback(remote)
                ? await AuthenticatedCommand(http,ct,controller=>controller.CloseCreateByKey(request,ct),request.ExpectedCompanyId,request.ExpectedActorId)
                : Results.NotFound());
        if(acceptEnabled) endpoints.MapGet("/candidate/checkpoint/customer-orders/{id}/pricing",G12AcceptancePricing.QuoteAsync);
        if(acceptEnabled) endpoints.MapPost("/candidate/checkpoint/customer-orders/{id}/accept",async (HttpContext http,string id,VersionedCommand request,CancellationToken ct) =>
            await AuthenticatedCommand(http,ct,controller=>controller.Accept(id,request,ct)));
        if(orderReadEnabled) {
            endpoints.MapGet("/candidate/checkpoint/relationships/{id}/lifecycle",async (HttpContext http,string id,CancellationToken ct)=>await AuthenticatedCommand(http,ct,c=>c.RelationshipLifecycle(id,null,false,ct)));
            endpoints.MapPost("/candidate/checkpoint/relationships/{id}/lifecycle",async (HttpContext http,string id,RelationshipLifecycleRequest request,CancellationToken ct)=>await AuthenticatedCommand(http,ct,c=>c.RelationshipLifecycle(id,request,false,ct)));
            endpoints.MapPost("/candidate/checkpoint/relationships/{id}/recover-lifecycle",async (HttpContext http,string id,RelationshipLifecycleRequest request,CancellationToken ct)=>await AuthenticatedCommand(http,ct,c=>c.RelationshipLifecycle(id,request,true,ct)));
            endpoints.MapPost("/candidate/checkpoint/customer-orders/{id}/reject",async (HttpContext http,string id,CustomerRejectionRequest request,CancellationToken ct)=>await AuthenticatedCommand(http,ct,c=>c.Reject(id,request,false,ct)));
            endpoints.MapPost("/candidate/checkpoint/customer-orders/{id}/recover-rejection",async (HttpContext http,string id,CustomerRejectionRequest request,CancellationToken ct)=>await AuthenticatedCommand(http,ct,c=>c.Reject(id,request,true,ct)));
        }
        if(acceptEnabled) endpoints.MapPost("/candidate/checkpoint/customer-orders/{id}/recover-acceptance",async (HttpContext http,string id,VersionedCommand request,CancellationToken ct) =>
            await AuthenticatedCommand(http,ct,controller=>controller.RecoverAcceptance(id,request,ct)));
        if(acceptEnabled) endpoints.MapPost("/candidate/checkpoint/customer-orders/{id}/close-acceptance-key",async (HttpContext http,string id,VersionedCommand request,CancellationToken ct) =>
            await AuthenticatedCommand(http,ct,controller=>controller.RecoverAcceptance(id,request,ct,true)));
        if(deriveEnabled) endpoints.MapPost("/candidate/checkpoint/customer-orders/{id}/derive-sales-order",async (HttpContext http,string id,VersionedCommand request,CancellationToken ct) =>
            await AuthenticatedCommand(http,ct,controller=>controller.Derive(id,request,ct)));
        if(deriveEnabled) endpoints.MapPost("/candidate/checkpoint/customer-orders/{id}/recover-derivation",async (HttpContext http,string id,VersionedCommand request,CancellationToken ct) =>
            await AuthenticatedCommand(http,ct,controller=>controller.RecoverDerivation(id,request,ct)));
        if(priceEnabled) endpoints.MapPost("/candidate/checkpoint/sales-orders/{id}/line-price-correlated",async (HttpContext http,string id,CorrelatedSalesPriceRequest request,CancellationToken ct)=>{http.Response.Headers.CacheControl="no-store";return await AuthenticatedCommand(http,ct,c=>c.CorrelatedPrice(id,request,ct));});
        if(priceEnabled) endpoints.MapPost("/candidate/checkpoint/sales-orders/{id}/recover-line-price-key",async (HttpContext http,string id,CustomerCreateKeyRecoveryRequest request,CancellationToken ct)=>{http.Response.Headers.CacheControl="no-store";return await AuthenticatedCommand(http,ct,c=>c.RecoverPriceKey(id,request,ct));});
        if(priceEnabled) endpoints.MapPost("/candidate/checkpoint/sales-orders/{id}/line-price",async (HttpContext http,string id,SalesPriceRequest request,CancellationToken ct) =>
            await AuthenticatedCommand(http,ct,controller=>controller.SetPrice(id,request,ct)));
        if(priceEnabled) {
            endpoints.MapPost("/candidate/checkpoint/sales-orders/direct",async (HttpContext http,DirectSalesCreateRequest request,CancellationToken ct)=>await AuthenticatedCommand(http,ct,c=>c.DirectSalesCreate(request,false,ct)));
            endpoints.MapPost("/candidate/checkpoint/sales-orders/direct/recover",async (HttpContext http,DirectSalesCreateRequest request,CancellationToken ct)=>await AuthenticatedCommand(http,ct,c=>c.DirectSalesCreate(request,true,ct)));
            endpoints.MapPost("/candidate/checkpoint/sales-orders/direct/{relationship}/recover-key",async (HttpContext http,string relationship,CustomerCreateKeyRecoveryRequest request,CancellationToken ct)=>await AuthenticatedCommand(http,ct,c=>c.RecoverDirectSalesByKey("create",relationship,request,ct)));
            endpoints.MapPost("/candidate/checkpoint/sales-orders/{id}/direct-maintenance",async (HttpContext http,string id,DirectSalesMaintenanceRequest request,CancellationToken ct)=>await AuthenticatedCommand(http,ct,c=>c.DirectSalesMaintain(id,request,ct)));
            endpoints.MapPost("/candidate/checkpoint/sales-orders/{id}/recover-direct-maintenance",async (HttpContext http,string id,DirectSalesMaintenanceRequest request,CancellationToken ct)=>await AuthenticatedCommand(http,ct,c=>c.DirectSalesMaintain(id,request,ct,true)));
            endpoints.MapPost("/candidate/checkpoint/sales-orders/{id}/recover-direct-maintenance-key",async (HttpContext http,string id,CustomerCreateKeyRecoveryRequest request,CancellationToken ct)=>await AuthenticatedCommand(http,ct,c=>c.RecoverDirectSalesByKey("maintain",id,request,ct)));
        }
        if(commitEnabled) endpoints.MapPost("/candidate/checkpoint/sales-orders/{id}/commit",async (HttpContext http,string id,VersionedCommand request,CancellationToken ct) =>
            await AuthenticatedCommand(http,ct,controller=>controller.Commit(id,request,ct)));
        if(planEnabled) {
            endpoints.MapPost("/candidate/checkpoint/sales-orders/{id}/termination",async (HttpContext http,string id,SalesTerminationRequest request,CancellationToken ct)=>await AuthenticatedCommand(http,ct,c=>c.SalesTermination(id,request,false,ct)));
            endpoints.MapPost("/candidate/checkpoint/sales-orders/{id}/recover-termination",async (HttpContext http,string id,SalesTerminationRequest request,CancellationToken ct)=>await AuthenticatedCommand(http,ct,c=>c.SalesTermination(id,request,true,ct)));
            endpoints.MapPost("/candidate/checkpoint/sales-orders/{id}/recover-termination-key",async (HttpContext http,string id,SalesOutcomeRecoveryRequest request,CancellationToken ct)=>await AuthenticatedCommand(http,ct,c=>c.RecoverSalesOutcome(id,request,true,ct)));
            endpoints.MapPost("/candidate/checkpoint/sales-orders/{id}/recover-finalization-key",async (HttpContext http,string id,SalesOutcomeRecoveryRequest request,CancellationToken ct)=>await AuthenticatedCommand(http,ct,c=>c.RecoverSalesOutcome(id,request,false,ct)));
            endpoints.MapPost("/candidate/checkpoint/sales-orders/{id}/finalize",async (HttpContext http,string id,SalesFinalizationRequest request,CancellationToken ct)=>await AuthenticatedCommand(http,ct,c=>c.SalesFinalization(id,request,false,ct)));
            endpoints.MapPost("/candidate/checkpoint/sales-orders/{id}/recover-finalization",async (HttpContext http,string id,SalesFinalizationRequest request,CancellationToken ct)=>await AuthenticatedCommand(http,ct,c=>c.SalesFinalization(id,request,true,ct)));
        }
        if(commitEnabled) endpoints.MapPost("/candidate/checkpoint/sales-orders/{id}/recover-commit",async (HttpContext http,string id,VersionedCommand request,CancellationToken ct) =>
            await AuthenticatedCommand(http,ct,controller=>controller.RecoverCommit(id,request,ct)));
        if(planEnabled) endpoints.MapPost("/candidate/checkpoint/fulfillments",async (HttpContext http,PlanRequest request,CancellationToken ct) =>
            await AuthenticatedCommand(http,ct,controller=>controller.Plan(request,ct)));
        if(planEnabled) endpoints.MapPost("/candidate/checkpoint/fulfillments/recover-create",async (HttpContext http,PlanRequest request,CancellationToken ct) =>
            await AuthenticatedCommand(http,ct,controller=>controller.RecoverPlan(request,ct)));
        if(planEnabled) endpoints.MapPost("/candidate/checkpoint/sales-orders/{id}/recover-fulfillment-key",async (HttpContext http,string id,CustomerCreateKeyRecoveryRequest request,CancellationToken ct)=>await AuthenticatedCommand(http,ct,c=>c.RecoverPlanByKey(id,request,ct)));
        if(planEnabled) endpoints.MapPost("/candidate/checkpoint/sales-orders/{id}/close-unused-fulfillment-key",async (HttpContext http,string id,CustomerCreateKeyRecoveryRequest request,CancellationToken ct)=>await AuthenticatedCommand(http,ct,c=>c.RecoverPlanByKey(id,request,ct,closeUnused:true)));
        if(reservationEnabled) {
            endpoints.MapPost("/candidate/checkpoint/fulfillments/{id}/recover-reservation-key",async (HttpContext http,string id,CustomerCreateKeyRecoveryRequest request,CancellationToken ct)=>await AuthenticatedCommand(http,ct,c=>c.RecoverReservationByKey("create",id,request,ct)));
            endpoints.MapPost("/candidate/checkpoint/reservations/{id}/recover-release-key",async (HttpContext http,string id,CustomerCreateKeyRecoveryRequest request,CancellationToken ct)=>await AuthenticatedCommand(http,ct,c=>c.RecoverReservationByKey("release",id,request,ct)));
            endpoints.MapPost("/candidate/checkpoint/fulfillments/{id}/cancel",async (HttpContext http,string id,FulfillmentCancellationRequest request,CancellationToken ct)=>await AuthenticatedCommand(http,ct,c=>c.CancelFulfillment(id,request,false,ct)));
            endpoints.MapPost("/candidate/checkpoint/fulfillments/{id}/recover-cancel",async (HttpContext http,string id,FulfillmentCancellationRequest request,CancellationToken ct)=>await AuthenticatedCommand(http,ct,c=>c.CancelFulfillment(id,request,true,ct)));
        }
        if(destinationEnabled) endpoints.MapGet("/candidate/checkpoint/destination-fulfillments",async (HttpContext http,string? q,string? cursor,int? limit,CancellationToken ct)=>await AuthenticatedCommand(http,ct,c=>c.DestinationCandidates(q,cursor,limit ?? 25,ct)));
        if(destinationEnabled) endpoints.MapGet("/candidate/checkpoint/fulfillments/{id}/destination-workspace",async (HttpContext http,string id,CancellationToken ct)=>await AuthenticatedCommand(http,ct,c=>c.DestinationWorkspace(id,ct)));
        if(destinationEnabled) endpoints.MapGet("/candidate/checkpoint/fulfillments/{id}/destination-history",async (HttpContext http,string id,CancellationToken ct)=>{http.Response.Headers.CacheControl="no-store";return await AuthenticatedCommand(http,ct,c=>c.DestinationHistory(id,ct));});
        if(destinationEnabled) endpoints.MapPost("/candidate/checkpoint/fulfillments/{id}/destination-correlated",async (HttpContext http,string id,CorrelatedDestinationRequest request,CancellationToken ct)=>{http.Response.Headers.CacheControl="no-store";return await AuthenticatedCommand(http,ct,c=>c.CorrelatedDestination(id,request,ct));});
        if(destinationEnabled) endpoints.MapPost("/candidate/checkpoint/fulfillments/{id}/recover-destination-key",async (HttpContext http,string id,CustomerCreateKeyRecoveryRequest request,CancellationToken ct)=>{http.Response.Headers.CacheControl="no-store";return await AuthenticatedCommand(http,ct,c=>c.RecoverDestinationKey(id,request,ct));});
        if(destinationEnabled) endpoints.MapPost("/candidate/checkpoint/fulfillments/{id}/destination",async (HttpContext http,string id,DestinationRequest request,CancellationToken ct) =>
            await AuthenticatedCommand(http,ct,controller=>controller.Destination(id,request,ct)));
        if(destinationEnabled) endpoints.MapPost("/candidate/checkpoint/fulfillments/{id}/recover-destination",async (HttpContext http,string id,DestinationRequest request,CancellationToken ct) =>
            await AuthenticatedCommand(http,ct,controller=>controller.RecoverDestination(id,request,ct)));
        if(departureEnabled) endpoints.MapPost("/candidate/checkpoint/fulfillments/{id}/departures",async (HttpContext http,string id,DepartureRequest request,CancellationToken ct) =>
            await AuthenticatedCommand(http,ct,controller=>controller.Depart(id,request,ct)));
        if(departureEnabled) endpoints.MapPost("/candidate/checkpoint/fulfillments/{id}/recover-departure-key",async (HttpContext http,string id,CustomerCreateKeyRecoveryRequest request,CancellationToken ct)=>await AuthenticatedCommand(http,ct,c=>c.RecoverDepartureByKey(id,request,ct)));
        if(departureEnabled) endpoints.MapPost("/candidate/checkpoint/fulfillments/{id}/close-departure-key",async (HttpContext http,string id,CustomerCreateKeyRecoveryRequest request,CancellationToken ct)=>
            await AuthenticatedCommand(http,ct,c=>c.RecoverDepartureByKey(id,request,ct,true)));
        if(departureEnabled && departureReadEnabled && reservationEnabled && orderReadEnabled)
        {
            endpoints.MapGet("/candidate/checkpoint/departure-fulfillments",async (HttpContext http,string? q,string? cursor,int? limit,CancellationToken ct)=>
                await AuthenticatedCommand(http,ct,c=>c.DestinationCandidates(q,cursor,limit ?? 25,ct,true)));
            endpoints.MapGet("/candidate/checkpoint/fulfillments/{id}/departure-workspace",async (HttpContext http,string id,CancellationToken ct)=>
                await AuthenticatedCommand(http,ct,c=>c.DepartureWorkspace(id,ct)));
            endpoints.MapPost("/candidate/checkpoint/fulfillments/{id}/departure-readiness",async (HttpContext http,string id,DepartureReviewRequest request,CancellationToken ct)=>
                await AuthenticatedCommand(http,ct,c=>c.DepartureReadiness(id,request,ct)));
        }
        if(departureEnabled) endpoints.MapPost("/candidate/checkpoint/fulfillments/{id}/recover-departure",async (HttpContext http,string id,DepartureRequest request,CancellationToken ct) =>
            await AuthenticatedCommand(http,ct,controller=>controller.RecoverDeparture(id,request,ct)));
        if(departureReadEnabled) endpoints.MapGet("/candidate/checkpoint/departures/{id}",async (HttpContext http,string id,CancellationToken ct) =>
            await AuthenticatedCommand(http,ct,controller=>controller.ReadDeparture(id,ct)));
        if(reservationEnabled) {
            endpoints.MapPost("/candidate/checkpoint/fulfillments/{id}/shipment",async (HttpContext http,string id,ShipmentRequest request,CancellationToken ct) => await AuthenticatedCommand(http,ct,c=>c.Shipment(id,request,false,ct)));
            endpoints.MapPost("/candidate/checkpoint/fulfillments/{id}/recover-shipment",async (HttpContext http,string id,ShipmentRequest request,CancellationToken ct) => await AuthenticatedCommand(http,ct,c=>c.Shipment(id,request,true,ct)));
            endpoints.MapPost("/candidate/checkpoint/fulfillments/{id}/recover-shipment-key",async (HttpContext http,string id,CustomerCreateKeyRecoveryRequest request,CancellationToken ct) => await AuthenticatedCommand(http,ct,c=>c.RecoverShipmentByKey(id,request,ct)));
            endpoints.MapGet("/candidate/checkpoint/fulfillments/{id}/shipment",async (HttpContext http,string id,CancellationToken ct) => await AuthenticatedCommand(http,ct,c=>c.ReadShipment(id,ct)));
            endpoints.MapPost("/candidate/checkpoint/fulfillments/{id}/reservations",async (HttpContext http,string id,ReservationRequest request,CancellationToken ct) => await AuthenticatedCommand(http,ct,c=>c.Reservation("create",id,request,false,ct)));
            endpoints.MapPost("/candidate/checkpoint/fulfillments/{id}/recover-reservation",async (HttpContext http,string id,ReservationRequest request,CancellationToken ct) => await AuthenticatedCommand(http,ct,c=>c.Reservation("create",id,request,true,ct)));
            endpoints.MapPost("/candidate/checkpoint/reservations/{id}/release",async (HttpContext http,string id,ReservationRequest request,CancellationToken ct) => await AuthenticatedCommand(http,ct,c=>c.Reservation("release",id,request,false,ct)));
            endpoints.MapPost("/candidate/checkpoint/reservations/{id}/recover-release",async (HttpContext http,string id,ReservationRequest request,CancellationToken ct) => await AuthenticatedCommand(http,ct,c=>c.Reservation("release",id,request,true,ct)));
            endpoints.MapGet("/candidate/checkpoint/reservations/{id}",async (HttpContext http,string id,CancellationToken ct) => await AuthenticatedCommand(http,ct,c=>c.ReadReservation(id,ct)));
            endpoints.MapGet("/candidate/checkpoint/warehouses/{warehouse}/goods/{good}/reservations",async (HttpContext http,string warehouse,string good,CancellationToken ct) => await AuthenticatedCommand(http,ct,c=>c.ReadStockSituation(warehouse,good,ct)));
            endpoints.MapGet("/candidate/checkpoint/reservation-policy",async (HttpContext http,CancellationToken ct) => await AuthenticatedCommand(http,ct,c=>c.ReservationPolicy(null,false,ct)));
            endpoints.MapPost("/candidate/checkpoint/reservation-policy",async (HttpContext http,ReservationPolicyRequest request,CancellationToken ct) => await AuthenticatedCommand(http,ct,c=>c.ReservationPolicy(request,false,ct)));
            endpoints.MapPost("/candidate/checkpoint/reservation-policy/recover",async (HttpContext http,ReservationPolicyRequest request,CancellationToken ct) => await AuthenticatedCommand(http,ct,c=>c.ReservationPolicy(request,true,ct)));
        }
        if(deliveryReadEnabled && departureReadEnabled && orderReadEnabled)
        {
            endpoints.MapGet("/candidate/checkpoint/delivery-fulfillments",async (HttpContext http,string? q,string? cursor,int? limit,CancellationToken ct)=>
                await AuthenticatedCommand(http,ct,c=>c.DestinationCandidates(q,cursor,limit ?? 25,ct,true,true)));
            endpoints.MapGet("/candidate/checkpoint/fulfillments/{id}/delivery-workspace",async (HttpContext http,string id,CancellationToken ct)=>
                await AuthenticatedCommand(http,ct,c=>c.DeliveryWorkspace(id,null,ct)));
            if(deliveryEnabled) endpoints.MapPost("/candidate/checkpoint/fulfillments/{id}/delivery-review",async (HttpContext http,string id,DeliveryReviewRequest request,CancellationToken ct)=>
                await AuthenticatedCommand(http,ct,c=>c.DeliveryWorkspace(id,request,ct)));
        }
        if(deliveryEnabled) endpoints.MapPost("/candidate/checkpoint/fulfillments/{id}/delivery",async (HttpContext http,string id,DeliveryRequest request,CancellationToken ct) =>
            await AuthenticatedCommand(http,ct,controller=>controller.Deliver(id,request,ct)));
        if(deliveryEnabled) endpoints.MapPost("/candidate/checkpoint/fulfillments/{id}/recover-delivery",async (HttpContext http,string id,DeliveryRequest request,CancellationToken ct) =>
            await AuthenticatedCommand(http,ct,controller=>controller.RecoverDelivery(id,request,ct)));
        if(deliveryEnabled) endpoints.MapPost("/candidate/checkpoint/fulfillments/{id}/recover-delivery-key",async (HttpContext http,string id,CustomerCreateKeyRecoveryRequest request,CancellationToken ct)=>await AuthenticatedCommand(http,ct,c=>c.RecoverDeliveryByKey(id,request,ct)));
        if(deliveryEnabled) endpoints.MapPost("/candidate/checkpoint/fulfillments/{id}/close-delivery-key",async (HttpContext http,string id,CustomerCreateKeyRecoveryRequest request,CancellationToken ct)=>await AuthenticatedCommand(http,ct,c=>c.RecoverDeliveryByKey(id,request,ct,true)));
        if(deliveryReadEnabled) {
            endpoints.MapGet("/candidate/delivery-documents",async (HttpContext http,string? q,string? cursor,int? limit,CancellationToken ct) =>
                await AuthenticatedCommand(http,ct,controller=>controller.ListDocuments(q,cursor,limit ?? 25,ct)));
            endpoints.MapGet("/candidate/delivery-documents/by-number",async (HttpContext http,string? number,CancellationToken ct) =>
                await AuthenticatedCommand(http,ct,controller=>controller.ReadDocumentByNumber(number,ct)));
            endpoints.MapGet("/candidate/delivery-documents/{id}",async (HttpContext http,string id,CancellationToken ct) =>
                await AuthenticatedCommand(http,ct,controller=>controller.ReadDocument(id,ct)));
        }
    });
#pragma warning restore ASP0014
}
// Every route not explicitly authorized above remains denied.
app.Run(context =>
{
    context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
    context.Response.Headers.CacheControl = "no-store";
    return Task.CompletedTask;
});

app.Run();

static IResult CommandResponse(IActionResult result) => result is ObjectResult value
    ? Results.Json(value.Value,statusCode:value.StatusCode ?? StatusCodes.Status500InternalServerError)
    : Results.StatusCode(StatusCodes.Status503ServiceUnavailable);

static async Task<IResult> AuthenticatedCommand(HttpContext http,CancellationToken ct,Func<G12CheckpointCommands,Task<IActionResult>> action,
    string? expectedCompanyId=null,string? expectedActorId=null)
{
    http.Response.Headers.CacheControl="no-store";
    http.Response.Headers["X-Correlation-ID"]=System.Diagnostics.Activity.Current?.TraceId.ToString() ?? http.TraceIdentifier;
    try
    {
        var context=await http.RequestServices.GetRequiredService<KeycloakCustomerOrderSecurity>().GetAsync(ct);
        if(context is null) return Results.Json(new {code="AuthenticationRequiredBeforeExecution"},statusCode:401);
        if((expectedCompanyId is not null || expectedActorId is not null) &&
            (context.Company?.Value!=expectedCompanyId || context.Actor?.Value!=expectedActorId))
            return Results.Json(new {code="CorrelationConflict"},statusCode:409);
    }
    catch(OperationCanceledException) { throw; }
    catch(Exception) { return Results.Json(new { code="TechnicalFailure" },statusCode:503); }
    try { return CommandResponse(await action(ActivatorUtilities.CreateInstance<G12CheckpointCommands>(http.RequestServices))); }
    catch(OperationCanceledException) { throw; }
    catch(Exception error)
    {
        http.RequestServices.GetRequiredService<ILogger<G12CheckpointCommands>>()
            .LogWarning("Checkpoint command response unavailable; TraceId={TraceId}, ExceptionType={ExceptionType}",
                http.Response.Headers["X-Correlation-ID"].ToString(),error.GetType().Name);
        return Results.Json(new { code="UnknownOutcome" },statusCode:503);
    }
}

static IResult WorkflowHttp(WorkflowResult result)=>result.Code switch {
    "Success"=>Results.Ok(new {value=result.Value,replayed=result.Replayed}), "Unauthorized"=>Results.StatusCode(403), "InvalidInput"=>Results.BadRequest(new {code=result.Code}),
    "BusinessPrecondition"=>Results.UnprocessableEntity(new {code=result.Code}), "NotFound"=>Results.NotFound(new {code=result.Code}), "StaleConflict" or "IdempotencyConflict"=>Results.Conflict(new {code=result.Code}), _=>Results.Json(new {code=result.Code},statusCode:503) };

internal sealed class CustomerOrderIdGenerator : ICustomerOrderIdGenerator
{
    public Hamgam.Sales.Domain.CustomerOrderId NewId() => new(Guid.NewGuid().ToString("N"));
}
