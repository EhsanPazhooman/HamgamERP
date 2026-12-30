using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Fulfillment;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.Application.Sales;

// This is a certificate of the bounded checkpoint lifecycle, not a fabricated
// termination fact. New Sales schema migrations require this reader to be
// deliberately revised to consult the authoritative termination owner.
public sealed class SqlCheckpointTerminationCoverageReader : ISalesTerminationCoverageReader
{
    private const string LastCoveredMigration="20261120192345_AddCheckpointReservationPolicy";
    private const string TerminationMigration="20261121193940_AddSalesTerminationFacts";
    private const string FinalizationMigration="20261121194609_AddSalesFinalization";
    private const string WorkflowMigration="20261122055908_AddWorkflowOwnerFacts";
    private const string ApprovalPrerequisitesMigration="20261122071250_AddApprovalPrerequisites";
    private const string CustomerActorEvidenceMigration="20261122080204_AddCustomerCreateActorEvidence";
    // Adds nullable request Actor evidence only; termination and finalization facts are unchanged.
    private const string SalesMaterialActorEvidenceMigration="20261122110000_AddSalesMaterialActorEvidence";
    // Both migrations create isolated Customer Order command tables.
    private const string CustomerCreateIntentMigration="20261129183635_AddCustomerCreateIntentModel";
    private const string CustomerCreateEnvironmentMigration="20261129192628_AddCustomerCreateEnvironment";
    // Adds only the Customer Order Acceptance unused-key closure table.
    private const string AcceptanceClosureMigration="20261220183834_CloseUnusedCustomerOrderAcceptanceKeys";
    private const string CustomerOrderNotesMigration="20261223223744_AddCustomerOrderNotes";
    private const string AcceptedOrderFinancialsMigration="20261223230417_AddAcceptedOrderFinancials";
    private const string CustomerOrderBundleMigration="20261230190110_AddCustomerOrderBundleSnapshots";
    private static bool IsIndependentMigration(string id) => id is WorkflowMigration or ApprovalPrerequisitesMigration
        or CustomerActorEvidenceMigration or SalesMaterialActorEvidenceMigration or CustomerCreateIntentMigration
        or CustomerCreateEnvironmentMigration or AcceptanceClosureMigration or CustomerOrderNotesMigration
        or AcceptedOrderFinancialsMigration or CustomerOrderBundleMigration;
    public async Task<bool> IsFinalizationAvailableAsync(DbTransaction transaction,CancellationToken ct)
    {
        if(transaction.Connection is not SqlConnection connection || connection.State!=ConnectionState.Open || transaction.IsolationLevel!=IsolationLevel.Serializable)return false;
        await using var db=new SalesOrderPersistenceContext(new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(connection,sql=>sql.MigrationsHistoryTable("__EFMigrationsHistory","sales")).Options);await db.Database.UseTransactionAsync(transaction,ct);
        var applied=(await db.Database.GetAppliedMigrationsAsync(ct)).Order(StringComparer.Ordinal).ToArray();var expected=db.Database.GetMigrations().Where(x=>StringComparer.Ordinal.Compare(x,FinalizationMigration)<=0 || (IsIndependentMigration(x) && applied.Contains(x,StringComparer.Ordinal))).Order(StringComparer.Ordinal).ToArray();return applied.Contains(FinalizationMigration,StringComparer.Ordinal) && applied.SequenceEqual(expected,StringComparer.Ordinal);
    }
    public async Task<IReadOnlyList<SalesTerminationView>?> ReadHistoryAsync(DbTransaction transaction,SalesOrderDraft order,CancellationToken ct)
    {
        if(await ReadAsync(transaction,order,ct) is null || transaction.Connection is not SqlConnection connection) return null;
        await using var db=new SalesOrderPersistenceContext(new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(connection,sql=>sql.MigrationsHistoryTable("__EFMigrationsHistory","sales")).Options);
        await db.Database.UseTransactionAsync(transaction,ct);
        if(!(await db.Database.GetAppliedMigrationsAsync(ct)).Contains(TerminationMigration,StringComparer.Ordinal)) return Array.Empty<SalesTerminationView>();
        var id=InternalIdentityKeyV1.Encode(order.Id.Value);var rows=await db.Terminations.AsNoTracking().Where(x=>x.OrderId==id).OrderBy(x=>x.Sequence).ToArrayAsync(ct);
        return rows.Select(x=> {using var r=new BinaryReader(new MemoryStream(x.AmountBits));var amount=new decimal([r.ReadInt32(),r.ReadInt32(),r.ReadInt32(),r.ReadInt32()]);return new SalesTerminationView(InternalIdentityKeyV1.Decode(x.Id),order.Id.Value,InternalIdentityKeyV1.Decode(x.LineId),InternalIdentityKeyV1.Decode(x.Product),amount.ToString("G29",System.Globalization.CultureInfo.InvariantCulture),InternalIdentityKeyV1.Decode(x.Uom),x.Reason,InternalIdentityKeyV1.Decode(x.Actor),x.At,x.SourceAction,Convert.ToBase64String(x.ResultVersion));}).ToArray();
    }
    public async Task<IReadOnlyDictionary<string,Quantity>?> ReadAsync(DbTransaction transaction,SalesOrderDraft order,CancellationToken ct)
    {
        if(transaction.Connection is not SqlConnection connection || connection.State!=ConnectionState.Open || transaction.IsolationLevel!=IsolationLevel.Serializable || order.Commitment is null) return null;
        var options=new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(connection,sql=>sql.MigrationsHistoryTable("__EFMigrationsHistory","sales")).Options;
        await using var db=new SalesOrderPersistenceContext(options);
        await db.Database.UseTransactionAsync(transaction,ct);
        var applied=(await db.Database.GetAppliedMigrationsAsync(ct)).ToArray();
        var hasTermination=applied.Contains(TerminationMigration,StringComparer.Ordinal);var hasFinalization=applied.Contains(FinalizationMigration,StringComparer.Ordinal);
        var last=hasFinalization?FinalizationMigration:hasTermination?TerminationMigration:LastCoveredMigration;
        var expected=db.Database.GetMigrations().Where(x=>StringComparer.Ordinal.Compare(x,last)<=0 || (IsIndependentMigration(x) && applied.Contains(x,StringComparer.Ordinal))).ToArray();
        if(!applied.Order(StringComparer.Ordinal).SequenceEqual(expected.Order(StringComparer.Ordinal),StringComparer.Ordinal) || !applied.Contains(last,StringComparer.Ordinal)) return null;
        var id=InternalIdentityKeyV1.Encode(order.Id.Value); var company=InternalIdentityKeyV1.Encode(order.Company.Value);
        var header=await db.DraftHeaders.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id && x.Company==company && (x.State==1 || x.State==2 || x.State==3),ct);
        var certificate=await db.CheckpointCoverage.AsNoTracking().SingleOrDefaultAsync(x=>x.OrderId==id,ct);
        if(header is null || certificate is null || header.Version is not {Length:8} || certificate.Version is not {Length:8} ||
           certificate.SnapshotHash is not {Length:32} || !SqlSalesMaterialReplayStore.MatchesCoverageSnapshot(order,certificate.SnapshotHash) ||
           order.Commitment.Lines.Count==0) return null;
        var goods=order.Commitment.Lines.Where(x=>x.ProductKind==CommittedProductKind.Good).ToDictionary(x=>x.Id.Value,StringComparer.Ordinal);
        var totals=goods.ToDictionary(x=>x.Key,x=>new Quantity(0,x.Value.Quantity.Uom),StringComparer.Ordinal);
        var previous=certificate.Version;
        if(hasTermination) {
            var rows=await db.Terminations.AsNoTracking().Where(x=>x.OrderId==id).OrderBy(x=>x.Sequence).ToArrayAsync(ct);
            for(var i=0;i<rows.Length;i++) {
                var row=rows[i]; if(!row.Company.SequenceEqual(company) || row.Sequence!=i+1 || row.PreviousVersion is not {Length:8} || row.ResultVersion is not {Length:8} || !row.PreviousVersion.SequenceEqual(previous) || row.ResultVersion.SequenceEqual(previous) || row.AmountBits is not {Length:16} || row.SourceAction is not ("SAL-13" or "SAL-14") || string.IsNullOrWhiteSpace(row.Reason) || row.At==default) return null;
                string lineId; try { lineId=InternalIdentityKeyV1.Decode(row.LineId); _=InternalIdentityKeyV1.Decode(row.Actor); _=InternalIdentityKeyV1.Decode(row.Id); } catch(ArgumentException) {return null;}
                if(!goods.TryGetValue(lineId,out var line) || !row.Product.SequenceEqual(InternalIdentityKeyV1.Encode(line.Product.Value)) || !row.Uom.SequenceEqual(InternalIdentityKeyV1.Encode(line.Quantity.Uom.Value))) return null;
                decimal amount; try {using var reader=new BinaryReader(new MemoryStream(row.AmountBits));amount=new decimal([reader.ReadInt32(),reader.ReadInt32(),reader.ReadInt32(),reader.ReadInt32()]);} catch(ArgumentException) {return null;}
                if(amount<=0) return null;var total=checked(totals[lineId].Amount+amount); if(total>line.Quantity.Amount) return null;totals[lineId]=new(total,line.Quantity.Uom);previous=row.ResultVersion;
            }
        }
        if(hasFinalization) {
            var final=await db.Finalizations.AsNoTracking().SingleOrDefaultAsync(x=>x.OrderId==id,ct);
            if(header.State==1 && final is not null) return null;
            if(header.State is 2 or 3) {
                if(final is null || !final.Company.SequenceEqual(company) || final.State!=header.State || final.PreviousVersion is not {Length:8} || final.ResultVersion is not {Length:8} || !final.PreviousVersion.SequenceEqual(previous) || final.ResultVersion.SequenceEqual(previous) || final.At==default || order.Finalization is null || (int)order.Finalization.State!=header.State || (header.State==2 && string.IsNullOrWhiteSpace(final.Reason))) return null;
                try {if(InternalIdentityKeyV1.Decode(final.Actor)!=order.Finalization.Actor.Value)return null;} catch(ArgumentException) {return null;}
                if(final.At!=order.Finalization.At || final.Reason!=order.Finalization.Reason)return null;previous=final.ResultVersion;
            }
        } else if(header.State!=1 || order.Finalization is not null) return null;
        if(!header.Version.SequenceEqual(previous)) return null;
        return totals;
    }
}
