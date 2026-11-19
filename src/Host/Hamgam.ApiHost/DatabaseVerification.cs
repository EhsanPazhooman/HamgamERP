using Hamgam.Fulfillment.Persistence;
using Hamgam.Foundation.Contracts;
using Hamgam.Inventory.Persistence;
using Hamgam.Party.Persistence;
using Hamgam.Product.Persistence;
using Hamgam.Sales.Persistence;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

internal static class DatabaseVerification
{
    public static async Task<int> RunAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var contexts = new DbContext[]
        {
            scope.ServiceProvider.GetRequiredService<PartyDbContext>(),
            scope.ServiceProvider.GetRequiredService<ProductDbContext>(),
            scope.ServiceProvider.GetRequiredService<SalesOrderPersistenceContext>(),
            scope.ServiceProvider.GetRequiredService<InventoryDbContext>(),
            scope.ServiceProvider.GetRequiredService<FulfillmentDbContext>()
        };
        var success = true;
        foreach (var context in contexts)
        {
            try
            {
                // Open the registered connection directly to avoid logging connection details.
                var connection = context.Database.GetDbConnection();
                await connection.OpenAsync();
                await using var command = connection.CreateCommand();
                command.CommandText = "SELECT DB_NAME()";
                var database = await command.ExecuteScalarAsync() as string;
                var matches = string.Equals(database, "HamgamERP", StringComparison.OrdinalIgnoreCase);
                Console.WriteLine($"{context.GetType().Name}: {(matches ? "PASSED (HamgamERP)" : "FAILED (unexpected database)")}");
                success &= matches;
                await connection.CloseAsync();
            }
            catch (Exception ex)
            {
                // Do not print exception messages, which may contain sensitive configuration.
                var detail = ex is SqlException sql ? $"SQL error {sql.Number}" : ex.GetType().Name;
                Console.Error.WriteLine($"{context.GetType().Name}: FAILED ({detail})");
                success = false;
            }
        }
        try
        {
            // A random scoped identifier checks the registered read path without inserting data.
            var reader = scope.ServiceProvider.GetRequiredService<ICustomerOrderReader>();
            var marker = Guid.NewGuid().ToString("N");
            var result = await reader.FindByIdAsync(new CompanyId(marker), new CustomerOrderId(marker), CancellationToken.None);
            if (result is not null) throw new InvalidOperationException("Unexpected result for random verification identity.");
            Console.WriteLine("CustomerOrderReader: PASSED (read-only missing-order lookup)");
        }
        catch (Exception ex)
        {
            var detail = ex is SqlException sql ? $"SQL error {sql.Number}" : ex.GetType().Name;
            Console.Error.WriteLine($"CustomerOrderReader: FAILED ({detail})");
            success = false;
        }
        try
        {
            var sales = scope.ServiceProvider.GetRequiredService<SalesOrderPersistenceContext>();
            await using var transaction = await sales.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var marker = Guid.NewGuid().ToString("N");
            var found = await CoordinatedCustomerOrderCreator.PartyExistsWithinTransactionAsync(sales,
                new CompanyId(marker), new CustomerRelationshipReference(marker));
            if (found) throw new InvalidOperationException("Unexpected result for random verification identity.");
            await transaction.RollbackAsync();
            Console.WriteLine("PartySalesTransaction: PASSED (read-only missing-relationship lookup)");
        }
        catch (Exception ex)
        {
            var detail = ex is SqlException sql ? $"SQL error {sql.Number}" : ex.GetType().Name;
            Console.Error.WriteLine($"PartySalesTransaction: FAILED ({detail})");
            success = false;
        }
        try
        {
            var marker = Guid.NewGuid().ToString("N");
            var creator = scope.ServiceProvider.GetRequiredService<SqlCustomerOrderCreator>();
            var recovered = await creator.RecoverEmptyAsync(new CompanyId(marker), new CustomerRelationshipReference(marker), marker);
            if (recovered.Status != AtomicOrderCreateStatus.RecoveryUnavailable || recovered.Order is not null)
                throw new InvalidOperationException("Unexpected result for random recovery identity.");
            Console.WriteLine("CustomerOrderRecovery: PASSED (read-only missing-key lookup)");
        }
        catch (Exception ex)
        {
            var detail = ex is SqlException sql ? $"SQL error {sql.Number}" : ex.GetType().Name;
            Console.Error.WriteLine($"CustomerOrderRecovery: FAILED ({detail})");
            success = false;
        }
        return success ? 0 : 1;
    }
}
