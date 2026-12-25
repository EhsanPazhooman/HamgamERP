using System.Data;
using System.Data.Common;
using Hamgam.Foundation.Contracts;
using Hamgam.Product.Contracts;
using Hamgam.Product.Domain;
using Microsoft.Data.SqlClient;

// System-wide unique Product identity and serializable transaction keep the
// Product assignment consistent with existing Sales and Inventory facts.
public sealed class SqlProductUomHistoryGuard : IProductUomHistoryGuard
{
    public async Task<bool> IsCompatibleAsync(DbTransaction transaction, ProductId product, UomId unit, bool changing, CancellationToken ct)
    {
        if (transaction is not SqlTransaction sql || sql.IsolationLevel != IsolationLevel.Serializable || sql.Connection is null)
            throw new InvalidOperationException("A serializable owner transaction is required.");
        await using var command = sql.Connection.CreateCommand();
        command.Transaction = sql;
        command.CommandText = """
            SELECT CASE WHEN EXISTS (
                SELECT [Uom] FROM [sales].[CustomerOrderLines] WHERE [Product] = @product AND (@changing = 1 OR [Uom] <> @unit)
                UNION ALL SELECT [Uom] FROM [sales].[SalesOrderLines] WHERE [Product] = @product AND (@changing = 1 OR [Uom] <> @unit)
                UNION ALL SELECT [Uom] FROM [sales].[SalesOrderCommitmentLines] WHERE [Product] = @product AND (@changing = 1 OR [Uom] <> @unit)
                UNION ALL SELECT [Uom] FROM [sales].[TerminationFacts] WHERE [Product] = @product AND (@changing = 1 OR [Uom] <> @unit)
                UNION ALL SELECT [Uom] FROM [inventory].[OnHand] WHERE [Good] = @product AND (@changing = 1 OR [Uom] <> @unit)
                UNION ALL SELECT [Uom] FROM [inventory].[StockDepartures] WHERE [Good] = @product AND (@changing = 1 OR [Uom] <> @unit)
                UNION ALL SELECT [Uom] FROM [inventory].[Reservations] WHERE [Good] = @product AND (@changing = 1 OR [Uom] <> @unit)
            ) OR (@changing = 1 AND (
                EXISTS (SELECT 1 FROM [sales].[CustomerOrderCreateRequests] WHERE CHARINDEX(CONVERT(varchar(max), @customerEncoding, 2), CONVERT(varchar(max), [RequestBytes], 2)) > 0)
                OR EXISTS (SELECT 1 FROM [sales].[CustomerCreateIntents] WHERE CHARINDEX(CONVERT(varchar(max), @customerEncoding, 2), CONVERT(varchar(max), [RequestBytes], 2)) > 0)
                OR EXISTS (SELECT 1 FROM [sales].[SalesMaterialRequests] WHERE
                    CHARINDEX(CONVERT(varchar(max), @salesEncoding, 2), CONVERT(varchar(max), [RequestBytes], 2)) > 0
                    OR CHARINDEX(CONVERT(varchar(max), @salesEncoding, 2), CONVERT(varchar(max), [Outcome], 2)) > 0)
            )) THEN 1 ELSE 0 END
            """;
        command.Parameters.Add("@product", SqlDbType.VarBinary, 258).Value = InternalIdentityKeyV1.Encode(product.Value);
        command.Parameters.Add("@unit", SqlDbType.VarBinary, 258).Value = InternalIdentityKeyV1.Encode(unit.Value);
        command.Parameters.Add("@changing", SqlDbType.Bit).Value = changing;
        // Customer create receipts use a little-endian length and UTF-16 code
        // units. Sales material receipts use JSON strings. A conservative match
        // also protects lines removed from an Open order or direct Draft.
        using var buffer = new MemoryStream();
        using (var writer = new BinaryWriter(buffer, System.Text.Encoding.UTF8, leaveOpen:true))
        {
            writer.Write(product.Value.Length);
            foreach (var character in product.Value) writer.Write((ushort)character);
        }
        command.Parameters.Add("@customerEncoding", SqlDbType.VarBinary, -1).Value = buffer.ToArray();
        command.Parameters.Add("@salesEncoding", SqlDbType.VarBinary, -1).Value = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(product.Value);
        return (int)(await command.ExecuteScalarAsync(ct) ?? 1) == 0;
    }
}
