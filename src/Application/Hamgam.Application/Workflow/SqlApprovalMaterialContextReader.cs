using System;
using System.Data;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Application.Workflow;

public sealed record ApprovalMaterialContext(string Action,string Target,string Version,byte[] Canonical,object Summary)
{
    public string Identity=>Convert.ToHexString(SHA256.HashData(Canonical));
}

// This contract reads material under the caller's serializable owner transaction.
public interface IApprovalMaterialContextReader
{
    Task<ApprovalMaterialContext?> ReadAsync(CompanyId company,string action,string target,CancellationToken ct);
}
public sealed class SqlApprovalMaterialContextReader(SalesOrderPersistenceContext db,SqlSalesDraftStore drafts) : IApprovalMaterialContextReader
{
    public async Task<ApprovalMaterialContext?> ReadAsync(CompanyId company,string action,string target,CancellationToken ct)
    {
        var tx=db.Database.CurrentTransaction?.GetDbTransaction();
        if(tx?.Connection is null || tx.Connection.State!=ConnectionState.Open || tx.IsolationLevel!=IsolationLevel.Serializable)throw new InvalidOperationException("Serializable owner transaction required.");
        if(action=="SAL-04") {
            var material=await new SqlCustomerOrderReader(db).FindAsync(company,new CustomerOrderId(target),ct);
            if(material is null || material.State!=CustomerOrderState.Open)return null;
            var order=CustomerOrderReadMaterialMapper.Restore(material).Order;
            return Customer(order,material.Version.OpaqueValue);
        }
        if(action=="SAL-10") {
            var material=await drafts.ReadSavedAsync(company,new SalesOrderId(target),ct);
            if(material.Order is null || material.Version is null || material.Order.Commitment is not null)return null;
            return Sales(material.Order,material.Version);
        }
        return null;
    }
    public static ApprovalMaterialContext Customer(CustomerOrder order,string version)
    {
        var lines=order.Lines.Select(l=>new {id=l.Id.Value,product=l.Product.Value,amount=l.Quantity.Amount.ToString("G29",System.Globalization.CultureInfo.InvariantCulture),uom=l.Quantity.Uom.Value}).ToArray();
        return Create("SAL-04",order.Company.Value,order.Id.Value,version,order.Relationship.Value,null,lines.Select(l=>new[]{l.id,l.product,l.amount,l.uom}).ToArray());
    }
    public static ApprovalMaterialContext Sales(SalesOrderDraft order,string version)
    {
        var lines=order.Lines.Select(l=>new[]{l.Id.Value,l.SourceLineId?.Value ?? "",l.Product.Value,l.Quantity.Amount.ToString("G29",System.Globalization.CultureInfo.InvariantCulture),l.Quantity.Uom.Value,l.Price?.Amount.ToString("G29",System.Globalization.CultureInfo.InvariantCulture) ?? "",l.Price?.Currency.Value ?? ""}).ToArray();
        return Create("SAL-10",order.Company.Value,order.Id.Value,version,order.Relationship.Value,order.Source?.Value,lines);
    }
    private static ApprovalMaterialContext Create(string action,string company,string target,string version,string relationship,string? source,string[][] lines)
    {
        if(string.IsNullOrWhiteSpace(version))throw new InvalidOperationException("Owner version required.");
        using var stream=new MemoryStream();using var writer=new BinaryWriter(stream,Encoding.UTF8,true);
        writer.Write((byte)1);writer.Write(action);writer.Write(company);writer.Write(target);writer.Write(version);writer.Write(relationship);writer.Write(source is not null);if(source is not null)writer.Write(source);
        writer.Write(lines.Length);foreach(var line in lines){writer.Write(line.Length);foreach(var value in line)writer.Write(value);}writer.Flush();
        return new(action,target,version,stream.ToArray(),new {relationship,source,lines});
    }
}
