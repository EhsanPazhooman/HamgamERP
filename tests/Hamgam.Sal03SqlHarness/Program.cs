using System.Data.Common;
using Hamgam.Application.Sales;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

// Explicit fixture-only harness. No migration, database creation or cleanup.
if (args.Length != 1 || args[0] != "--allow-isolated-writes")
    throw new InvalidOperationException("Explicit --allow-isolated-writes is required.");
string Required(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : throw new InvalidOperationException($"{name} is required.");
var connectionString = Required("HAMGAM_SAL03_TEST_CONNECTION");
var target = new SqlConnectionStringBuilder(connectionString);
var approvedDatabase = Required("HAMGAM_SAL03_TEST_DATABASE");
var approvedServer = Required("HAMGAM_SAL03_TEST_SERVER");
if (!target.InitialCatalog.StartsWith("Hamgam_Sal03Test_", StringComparison.Ordinal) ||
    !string.Equals(target.InitialCatalog, approvedDatabase, StringComparison.Ordinal) ||
    !string.Equals(target.DataSource, approvedServer, StringComparison.OrdinalIgnoreCase) || target.AttachDBFilename.Length != 0)
    throw new InvalidOperationException("Target must be the explicitly named isolated Hamgam_Sal03Test_ database.");
var company = new CompanyId(Required("HAMGAM_SAL03_TEST_COMPANY"));
var orderId = new CustomerOrderId(Required("HAMGAM_SAL03_TEST_ORDER"));
var product = new CustomerOrderProductReference(Required("HAMGAM_SAL03_TEST_PRODUCT"));
var unit = new UomId(Required("HAMGAM_SAL03_TEST_UNIT"));
if (!company.Value.StartsWith("sal03-fixture-", StringComparison.Ordinal) || !orderId.Value.StartsWith("sal03-fixture-", StringComparison.Ordinal))
    throw new InvalidOperationException("Company and Order must be designated sal03-fixture- identities.");
var options = new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(connectionString).Options;
await using (var connection = new SqlConnection(connectionString))
{
    await connection.OpenAsync();
    await using var command = connection.CreateCommand(); command.CommandText = "SELECT DB_NAME()";
    if (!string.Equals((string?)await command.ExecuteScalarAsync(), approvedDatabase, StringComparison.Ordinal))
        throw new InvalidOperationException("Connected database does not match the explicitly named isolated database.");
}
async Task<RestoredCustomerOrderRead> Read()
{
    await using var db = new SalesOrderPersistenceContext(options);
    var material = await new SqlCustomerOrderReader(db).FindAsync(company, orderId, CancellationToken.None);
    return material is null ? throw new InvalidOperationException("Fixture order not found.") : CustomerOrderReadMaterialMapper.Restore(material);
}
async Task<CustomerOrderActionResult> Change(CustomerOrderVersion version, Func<CustomerOrder, CustomerOrder> change)
{
    await using var db = new SalesOrderPersistenceContext(options);
    var adapter = new SqlCustomerOrderMaintenanceAdapter(new SqlCustomerOrderMaintenance(db), new SqlCustomerOrderMaintenanceReferenceValidator(new FixtureUnit(unit)));
    return await adapter.ExecuteAsync(company, orderId, version, (order, ct) => ValueTask.FromResult(new CustomerOrderActionResult(CustomerOrderActionCode.Success, change(order))), CancellationToken.None);
}
void Require(bool condition, string label) { if (!condition) throw new InvalidOperationException(label + " FAILED"); Console.WriteLine(label + " PASSED"); }
var initial = await Read();
Require(initial.Order.State == CustomerOrderState.Open && initial.Order.Lines.Count == 0, "Open empty designated fixture");
var line = new CustomerOrderLine(new("sal03-line-" + Guid.NewGuid().ToString("N")), product, new Quantity(1, unit));
var add = await Change(initial.Version, order => order.AddLine(line));
Require(add.Code == CustomerOrderActionCode.Success, "Add and transaction-bound owner validation");
var afterAdd = await Read();
Require(afterAdd.Order.Lines.Count == 1 && afterAdd.Order.Lines[0].Id == line.Id && afterAdd.Version != initial.Version, "Committed readback and rowversion advancement");
var stale = await Change(initial.Version, order => order.DeleteLine(line.Id));
Require(stale.Code == CustomerOrderActionCode.StaleConflict, "Stale version rejected");
var edit = await Change(afterAdd.Version, order => order.EditLine(new CustomerOrderLine(line.Id, product, new Quantity(2, unit))));
Require(edit.Code == CustomerOrderActionCode.Success, "Edit stable line");
var afterEdit = await Read();
Require(afterEdit.Order.Lines.Single().Quantity.Amount == 2 && afterEdit.Order.Lines.Single().Id == line.Id, "Edited committed readback");
var invalid = await Change(afterEdit.Version, order => order.ChangeRelationship(new CustomerRelationshipReference("sal03-missing-" + Guid.NewGuid().ToString("N"))));
Require(invalid.Code == CustomerOrderActionCode.InvalidInput, "Missing Party rejected");
var afterInvalid = await Read();
Require(afterInvalid.Version == afterEdit.Version && afterInvalid.Order.Relationship == afterEdit.Order.Relationship, "Failed validation leaves order unchanged");
var delete = await Change(afterInvalid.Version, order => order.DeleteLine(line.Id));
Require(delete.Code == CustomerOrderActionCode.Success && (await Read()).Order.Lines.Count == 0, "Delete last line and committed readback");
Console.WriteLine("Harness complete. Fixture and committed history remain in the explicitly isolated database; no cleanup was attempted.");

// Controlled fixture only, not an authoritative UoM provider or policy.
sealed class FixtureUnit(UomId expected) : ICustomerOrderUnitReferenceValidator
{
    public Task<bool> ValidateAsync(DbTransaction transaction, CompanyId company, CustomerOrderLine line, CancellationToken ct)
        => Task.FromResult(transaction.Connection is { State: System.Data.ConnectionState.Open } && line.Quantity.Uom == expected);
}
