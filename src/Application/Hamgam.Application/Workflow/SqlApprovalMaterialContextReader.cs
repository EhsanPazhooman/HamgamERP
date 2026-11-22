using System;
using System.Data;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Application.Fulfillment;
using Hamgam.Fulfillment.Persistence;
using Microsoft.EntityFrameworkCore;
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
public sealed record ApprovalProposal(string? LineId,string? Amount,string? Uom,string? Reason);
public interface IApprovalMaterialContextReader
{
    Task<ApprovalMaterialContext?> ReadAsync(CompanyId company,string action,string target,CancellationToken ct,ApprovalProposal? proposal=null);
}
public sealed class SqlApprovalMaterialContextReader(SalesOrderPersistenceContext db,SqlSalesDraftStore drafts,ISalesTerminationCoverageReader coverage) : IApprovalMaterialContextReader
{
    public async Task<ApprovalMaterialContext?> ReadAsync(CompanyId company,string action,string target,CancellationToken ct,ApprovalProposal? proposal=null)
    {
        var tx=db.Database.CurrentTransaction?.GetDbTransaction();
        if(tx?.Connection is null || tx.Connection.State!=ConnectionState.Open || tx.IsolationLevel!=IsolationLevel.Serializable)throw new InvalidOperationException("Serializable owner transaction required.");
        if(action is "SAL-04" or "SAL-10" && proposal is not null)return null;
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
        if(action is "SAL-13" or "SAL-14" or "SAL-15") {
            if(proposal is null || (action=="SAL-13" && (string.IsNullOrWhiteSpace(proposal.LineId) || string.IsNullOrWhiteSpace(proposal.Uom) || string.IsNullOrWhiteSpace(proposal.Reason) || !decimal.TryParse(proposal.Amount,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var amount) || amount<=0)) || (action=="SAL-14" && string.IsNullOrWhiteSpace(proposal.Reason)) || (action=="SAL-15" && (proposal.LineId is not null || proposal.Amount is not null || proposal.Uom is not null))) return null;
            if(action=="SAL-14" && (proposal.LineId is not null || proposal.Amount is not null || proposal.Uom is not null))return null;
            await using var fulfillment=new FulfillmentDbContext(new DbContextOptionsBuilder<FulfillmentDbContext>().UseSqlServer(tx.Connection).Options);
            await fulfillment.Database.UseTransactionAsync(tx,ct);var plans=new SqlFulfillmentPlanStore(fulfillment);
            var snapshots=await plans.ReadSourceSnapshotAsync(tx,company,target,ct);
            var material=await drafts.ReadSavedAsync(company,new SalesOrderId(target),ct);var order=material.Order;
            if(order?.Commitment is null || order.Finalization is not null || material.Version is null)return null;
            var terminated=await coverage.ReadAsync(tx,order,ct);if(terminated is null)return null;
            if(action=="SAL-13" && !order.Commitment.Lines.Any(x=>x.Id.Value==proposal.LineId && x.Quantity.Uom.Value==proposal.Uom))return null;
            var evidence=snapshots.OrderBy(x=>x.Plan.Id.Value,StringComparer.Ordinal).SelectMany(x=>x.Plan.Lines.OrderBy(l=>l.Id.Value,StringComparer.Ordinal).Select(l=>new[]{x.Plan.Id.Value,x.Version,x.State.ToString(),l.Id.Value,l.SalesOrderLineId,l.Quantity.Amount.ToString("G29",System.Globalization.CultureInfo.InvariantCulture),l.Quantity.Uom.Value,x.Delivery?.Delivery.Id.Value ?? ""})).ToArray();
            var termination=terminated.OrderBy(x=>x.Key,StringComparer.Ordinal).Select(x=>new[]{x.Key,x.Value.Amount.ToString("G29",System.Globalization.CultureInfo.InvariantCulture),x.Value.Uom.Value}).ToArray();
            var normalized=action=="SAL-13" ? new[]{proposal.LineId!,decimal.Parse(proposal.Amount!,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture).ToString("G29",System.Globalization.CultureInfo.InvariantCulture),proposal.Uom!,proposal.Reason!} : new[]{proposal.Reason is null?"0":"1",proposal.Reason ?? ""};
            using var stream=new MemoryStream();using var writer=new BinaryWriter(stream,Encoding.UTF8,true);writer.Write((byte)2);writer.Write(action);writer.Write(company.Value);writer.Write(target);writer.Write(material.Version);
            var sales=Hamgam.Application.Sales.SqlSalesMaterialReplayStore.CaptureSnapshot(order);writer.Write(sales.Length);writer.Write(sales);
            foreach(var group in new[]{normalized.Select(x=>new[]{x}).ToArray(),termination,evidence}) {writer.Write(group.Length);foreach(var line in group){writer.Write(line.Length);foreach(var value in line)writer.Write(value);}}writer.Flush();
            return new(action,target,material.Version,stream.ToArray(),new {proposal=normalized,termination,fulfillment=evidence});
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
