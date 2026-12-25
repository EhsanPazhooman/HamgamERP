using System.Data;
using System.Globalization;
using System.IO;
using Hamgam.Foundation.Contracts;
using Hamgam.Inventory.Domain;
using Hamgam.Inventory.Persistence;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;
using Hamgam.Party.Persistence;
using Hamgam.Product.Domain;
using Hamgam.Product.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.ApiHost;

// Explicit fixture provisioning, never an Inventory receipt or a business action.
// The CLI is gated by Development and an independently verified local database.
internal static class DevelopmentDemoDataBootstrap
{
    private const string Company="HAMGAM-DEMO", Customer="DEMO-CUSTOMER", Person="DEMO-PERSON", Product="DEMO-PRODUCT", Warehouse="DEMO-WAREHOUSE", Unit="EA";
    private const string CustomerName="مشتری نمونه همگام", ProductName="کالای نمونه همگام", WarehouseName="انبار اصلی همگام";
    private const decimal Opening=100m;
    private static byte[] Key(string value)=>InternalIdentityKeyV1.Encode(value);
    private static byte[] Quantity(decimal value) { using var stream=new MemoryStream(); using var writer=new BinaryWriter(stream);foreach(var part in decimal.GetBits(value))writer.Write(part);return stream.ToArray(); }
    private static decimal ReadQuantity(byte[] bytes) {if(bytes.Length!=16)throw new InvalidOperationException("Invalid on-hand encoding.");using var reader=new BinaryReader(new MemoryStream(bytes));return new decimal([reader.ReadInt32(),reader.ReadInt32(),reader.ReadInt32(),reader.ReadInt32()]);}
    public static async Task<int> RunAsync(IConfiguration configuration,IHostEnvironment environment,CancellationToken ct=default)
    {
        if(!environment.IsDevelopment()){Console.Error.WriteLine("Demo fixtures require the Development environment.");return 1;}
        var value=configuration.GetConnectionString("HamgamDb");if(string.IsNullOrWhiteSpace(value)){Console.Error.WriteLine("Development connection is missing.");return 1;}
        try {
            var target=new SqlConnectionStringBuilder(value);
            if(!string.Equals(target.DataSource,"DESKTOP-6BCK795",StringComparison.OrdinalIgnoreCase) || !string.Equals(target.InitialCatalog,"HamgamERP",StringComparison.Ordinal) || !target.IntegratedSecurity || !string.Equals(Environment.MachineName,"DESKTOP-6BCK795",StringComparison.OrdinalIgnoreCase)){Console.Error.WriteLine("Refusing unverified Development connection.");return 1;}
            await using var connection=new SqlConnection(value);await connection.OpenAsync(ct);
            await using(var verify=connection.CreateCommand()) {verify.CommandText="SELECT CONVERT(nvarchar(128),SERVERPROPERTY('MachineName')),DB_NAME(),CONVERT(nvarchar(128),SERVERPROPERTY('InstanceName'))";await using var result=await verify.ExecuteReaderAsync(ct);
                if(!await result.ReadAsync(ct) || !string.Equals(result.GetString(0),"DESKTOP-6BCK795",StringComparison.OrdinalIgnoreCase) || result.GetString(1)!="HamgamERP" || !result.IsDBNull(2)){Console.Error.WriteLine("Refusing non-demo SQL target.");return 1;}}
            await using var transaction=(SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            await using(var gate=connection.CreateCommand()){gate.Transaction=transaction;gate.CommandText="DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource=N'Hamgam.DemoFixture.HAMGAM-DEMO.v1', @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=15000; SELECT @r;";if(Convert.ToInt32(await gate.ExecuteScalarAsync(ct),CultureInfo.InvariantCulture)<0)throw new InvalidOperationException("Could not acquire fixture lock.");}
            await using(var marker=connection.CreateCommand()) {marker.Transaction=transaction;marker.CommandText="IF OBJECT_ID(N'[dbo].[HamgamDemoFixtureProvenance]',N'U') IS NULL CREATE TABLE [dbo].[HamgamDemoFixtureProvenance] ([Fixture] nvarchar(80) NOT NULL PRIMARY KEY,[Company] nvarchar(128) NOT NULL,[Customer] nvarchar(128) NOT NULL,[Person] nvarchar(128) NOT NULL,[Product] nvarchar(128) NOT NULL,[Warehouse] nvarchar(128) NOT NULL,[Uom] nvarchar(128) NOT NULL,[OpeningQuantity] decimal(18,3) NOT NULL,[CreatedAt] datetimeoffset NOT NULL,[Purpose] nvarchar(200) NOT NULL);";await marker.ExecuteNonQueryAsync(ct);}
            bool exists;
            await using(var check=connection.CreateCommand()){check.Transaction=transaction;check.CommandText="SELECT COUNT(*) FROM [dbo].[HamgamDemoFixtureProvenance] WHERE [Fixture]=N'HamgamDemo.v1' AND [Company]=N'HAMGAM-DEMO' AND [Customer]=N'DEMO-CUSTOMER' AND [Person]=N'DEMO-PERSON' AND [Product]=N'DEMO-PRODUCT' AND [Warehouse]=N'DEMO-WAREHOUSE' AND [Uom]=N'EA' AND [OpeningQuantity]=100";exists=Convert.ToInt32(await check.ExecuteScalarAsync(ct),CultureInfo.InvariantCulture)==1;}
            var company=new Hamgam.Foundation.Contracts.CompanyId(Company);
            await using var party=new PartyDbContext(new DbContextOptionsBuilder<PartyDbContext>().UseSqlServer(connection).Options);await party.Database.UseTransactionAsync(transaction,ct);
            await using var product=new ProductDbContext(new DbContextOptionsBuilder<ProductDbContext>().UseSqlServer(connection).Options);await product.Database.UseTransactionAsync(transaction,ct);
            await using var inventory=new InventoryDbContext(new DbContextOptionsBuilder<InventoryDbContext>().UseSqlServer(connection).Options);await inventory.Database.UseTransactionAsync(transaction,ct);
            var parties=new EfCustomerRelationshipStore(party);var products=new EfProductStore(product);var warehouses=new EfWarehouseStore(inventory);
            var customer=await parties.FindByIdAsync(company,new CustomerRelationshipId(Customer),ct);var good=await products.FindAsync(company,new ProductId(Product),ct);var warehouse=await warehouses.FindAsync(company,new WarehouseId(Warehouse),ct);
            if(exists) {
                if(customer is null || customer.Party is not PartyReference.Person person || person.Id.Value!=Person || good is null || good.Kind!=ProductKind.Good || warehouse is null)throw new InvalidOperationException("Fixture references no longer match; no changes made.");
                await using var stock=connection.CreateCommand();stock.Transaction=transaction;stock.CommandText="SELECT [Uom],[AmountBits] FROM [inventory].[OnHand] WHERE [Company]=@company AND [Warehouse]=@warehouse AND [Good]=@product";stock.Parameters.Add("@company",SqlDbType.VarBinary,258).Value=Key(Company);stock.Parameters.Add("@warehouse",SqlDbType.VarBinary,258).Value=Key(Warehouse);stock.Parameters.Add("@product",SqlDbType.VarBinary,258).Value=Key(Product);
                await using(var row=await stock.ExecuteReaderAsync(ct)){if(!await row.ReadAsync(ct) || !((byte[])row[0]).AsSpan().SequenceEqual(Key(Unit)) || ReadQuantity((byte[])row[1])<0)throw new InvalidOperationException("Fixture on-hand unavailable or invalid; no changes made.");}
                // Only the exact provenance-validated fixture may receive missing labels.
                // Existing names are user data and are never replaced.
                await using(var labels=connection.CreateCommand()){
                    labels.Transaction=transaction;
                    labels.CommandText="UPDATE [party].[CustomerRelationships] SET [DisplayName]=@customerName WHERE [CompanyKey]=@company AND [Id]=@customer AND [DisplayName] IS NULL; UPDATE [product].[Products] SET [DisplayName]=@productName WHERE [CompanyKey]=@company AND [Id]=@product AND [DisplayName] IS NULL; UPDATE [inventory].[Warehouses] SET [DisplayName]=@warehouseName WHERE [CompanyKey]=@company AND [Id]=@warehouse AND [DisplayName] IS NULL;";
                    labels.Parameters.Add("@company",SqlDbType.VarBinary,258).Value=Key(Company);labels.Parameters.Add("@customer",SqlDbType.VarBinary,258).Value=Key(Customer);labels.Parameters.Add("@product",SqlDbType.VarBinary,258).Value=Key(Product);labels.Parameters.Add("@warehouse",SqlDbType.VarBinary,258).Value=Key(Warehouse);
                    labels.Parameters.Add("@customerName",SqlDbType.NVarChar,200).Value=CustomerName;labels.Parameters.Add("@productName",SqlDbType.NVarChar,200).Value=ProductName;labels.Parameters.Add("@warehouseName",SqlDbType.NVarChar,200).Value=WarehouseName;
                    await labels.ExecuteNonQueryAsync(ct);
                }
                await transaction.CommitAsync(ct);Console.WriteLine("Demo fixture verified; existing stock was not changed.");return 0;
            }
            // A missing or mismatched marker never permits taking over existing data.
            await using(var collision=connection.CreateCommand()){collision.Transaction=transaction;collision.CommandText="SELECT CASE WHEN EXISTS(SELECT 1 FROM [dbo].[HamgamDemoFixtureProvenance] WHERE [Fixture]=N'HamgamDemo.v1') OR EXISTS(SELECT 1 FROM [party].[CustomerRelationships] WHERE [CompanyKey]=@company) OR EXISTS(SELECT 1 FROM [product].[Products] WHERE [CompanyKey]=@company) OR EXISTS(SELECT 1 FROM [inventory].[Warehouses] WHERE [CompanyKey]=@company) OR EXISTS(SELECT 1 FROM [inventory].[OnHand] WHERE [Company]=@company) OR EXISTS(SELECT 1 FROM [sales].[CustomerOrders] WHERE [Company]=@company) OR EXISTS(SELECT 1 FROM [sales].[SalesOrders] WHERE [Company]=@company) OR EXISTS(SELECT 1 FROM [fulfillment].[Fulfillments] WHERE [Company]=@company) OR EXISTS(SELECT 1 FROM [configuration].[CheckpointReservationPolicyHistory] WHERE [Company]=@company) OR EXISTS(SELECT 1 FROM [configuration].[CheckpointApprovalPolicyHistory] WHERE [Company]=@company) THEN 1 ELSE 0 END";collision.Parameters.Add("@company",SqlDbType.VarBinary,258).Value=Key(Company);if(Convert.ToInt32(await collision.ExecuteScalarAsync(ct),CultureInfo.InvariantCulture)!=0 || customer is not null || good is not null || warehouse is not null)throw new InvalidOperationException("Demo identity collides with existing data; no changes made.");}
            if(await parties.TryCreateAsync(new CustomerRelationship(new(Customer),new PartyReference.Person(new(Person)),company,CustomerName),ct)!=CreateRelationshipStoreResult.Created)throw new InvalidOperationException("Relationship identity collision.");
            // A newly initialized, explicitly isolated demo fixture has a synthetic test price.
            // Existing fixture Products are never backfilled by bootstrap.
            if(!await products.TryCreateAsync(new Hamgam.Product.Domain.Product(new(Product),company,ProductKind.Good,ProductName,new(100_000,new("IRR")),uom:new(Unit)),ct))throw new InvalidOperationException("Product identity collision.");
            if(!await warehouses.TryCreateAsync(new Hamgam.Inventory.Domain.Warehouse(new(Warehouse),company,WarehouseName),ct))throw new InvalidOperationException("Warehouse identity collision.");
            await using(var insert=connection.CreateCommand()){insert.Transaction=transaction;insert.CommandText="INSERT INTO [inventory].[OnHand] ([Company],[Warehouse],[Good],[Uom],[AmountBits]) VALUES (@company,@warehouse,@product,@uom,@amount); INSERT INTO [dbo].[HamgamDemoFixtureProvenance] ([Fixture],[Company],[Customer],[Person],[Product],[Warehouse],[Uom],[OpeningQuantity],[CreatedAt],[Purpose]) VALUES (N'HamgamDemo.v1',N'HAMGAM-DEMO',N'DEMO-CUSTOMER',N'DEMO-PERSON',N'DEMO-PRODUCT',N'DEMO-WAREHOUSE',N'EA',100,SYSDATETIMEOFFSET(),N'Development-only controlled opening balance; not a receipt');";insert.Parameters.Add("@company",SqlDbType.VarBinary,258).Value=Key(Company);insert.Parameters.Add("@warehouse",SqlDbType.VarBinary,258).Value=Key(Warehouse);insert.Parameters.Add("@product",SqlDbType.VarBinary,258).Value=Key(Product);insert.Parameters.Add("@uom",SqlDbType.VarBinary,258).Value=Key(Unit);insert.Parameters.Add("@amount",SqlDbType.Binary,16).Value=Quantity(Opening);await insert.ExecuteNonQueryAsync(ct);}
            await transaction.CommitAsync(ct);Console.WriteLine("Development demo fixture initialized: HAMGAM-DEMO, DEMO-CUSTOMER, DEMO-PRODUCT, DEMO-WAREHOUSE, EA; opening 100 EA. CP-01 Optional and CP-02 empty defaults apply.");return 0;
        } catch(OperationCanceledException) when(ct.IsCancellationRequested){throw;} catch(Exception e) {Console.Error.WriteLine("Demo fixture initialization failed: "+e.GetType().Name+". No incomplete fixture was committed.");return 1;}
    }
}
