using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Fulfillment;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Fulfillment.Persistence;
using Hamgam.Inventory.Domain;
using Hamgam.Inventory.Persistence;

namespace Hamgam.Application.Inventory;

// Owner implementation must bind replay to the approved canonical request and
// retain its original outcome, while coordinating Fulfillment, destination,
// CP-01 and Fulfillment facts in the supplied Inventory transaction. Inventory
// itself validates and records Reservation consumption; Apply must not duplicate it.
// Begin may acquire only its replay lock. The concrete coordinator acquires the
// Fulfillment header and source lock before Load touches other owner facts; Inventory
// then takes the on-hand lock before Reservation locks. All participating writers
// must use this order. A deadlock can still abort a transaction; there is no retry here.
public interface IStockDepartureOwnerCoordinator
{
    Task<DepartureResult?> BeginAsync(DbTransaction tx,CompanyId company,ActorId actor,FulfillmentId fulfillment,FulfillmentLineId line,FulfillmentVersion version,string key,string warehouse,Quantity quantity,DateTimeOffset occurrence,IReadOnlyList<ReservationConsumption> mapping,CancellationToken ct);
    Task<DepartureOwnerFacts?> LoadAsync(DbTransaction tx,CompanyId company,FulfillmentId fulfillment,FulfillmentLineId line,FulfillmentVersion version,CancellationToken ct);
    Task<FulfillmentVersion?> ApplyAsync(DbTransaction tx,CompanyId company,ActorId actor,DepartureOwnerFacts facts,StockDeparture departure,CancellationToken ct);
    Task CompleteAsync(DbTransaction tx,CompanyId company,ActorId actor,FulfillmentId fulfillment,FulfillmentLineId line,FulfillmentVersion version,string key,string warehouse,Quantity quantity,DateTimeOffset occurrence,IReadOnlyList<ReservationConsumption> mapping,StockDeparture departure,FulfillmentVersion resultVersion,CancellationToken ct);
}

// Explicit binding only. No coordinator, replay policy or production route is registered.
public sealed class SqlStockDepartureBinding(SqlStockDepartureStore store,IStockDepartureOwnerCoordinator coordinator) : IStockDepartureTransaction
{
    public async ValueTask<DepartureResult> ExecuteAsync(CompanyId company,ActorId actor,FulfillmentId fulfillment,FulfillmentLineId line,FulfillmentVersion version,string key,string warehouse,Quantity quantity,DateTimeOffset occurrence,
        IReadOnlyList<ReservationConsumption> mapping,Func<DepartureOwnerFacts,CancellationToken,ValueTask<DepartureResult>> decide,CancellationToken ct)
    {
        DepartureResult? rejected=null; DepartureOwnerFacts? facts=null; FulfillmentVersion? resultVersion=null;
        var result=await store.ExecuteAsync(company,warehouse,fulfillment.Value,line.Value,
            async (tx,token)=> { rejected=await coordinator.BeginAsync(tx,company,actor,fulfillment,line,version,key,warehouse,quantity,occurrence,mapping,token); return rejected is null; },
            async (tx,token)=>
            {
                try { facts=await coordinator.LoadAsync(tx,company,fulfillment,line,version,token); }
                catch (StaleFulfillmentVersionException) { rejected=new(DepartureCode.StaleConflict); }
                catch (FulfillmentDepartureStateException) { rejected=new(DepartureCode.InvalidFulfillmentState); }
                if (facts is not null && facts.WarehouseId != warehouse)
                {
                    rejected=new(DepartureCode.WarehouseMismatch);
                    return null;
                }
                return facts?.GoodId;
            },
            async (tx,onHand,departed,reservations,token)=>
            {
                if(facts is null || facts.Company!=company || facts.Fulfillment!=fulfillment || facts.Line!=line || facts.WarehouseId!=warehouse) { rejected=new(DepartureCode.NotFound); return null; }
                // The SQL path must not substitute a detached destination read for
                // the owner facts held valid by this transaction.
                if(facts.DestinationReady is null) { rejected=new(DepartureCode.TechnicalFailure); return null; }
                var current=facts with { OnHand=onHand,Departed=departed,Reservations=System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(reservations,x=>new AvailableReservation(x.Id,x.Remaining))) };
                var outcome=await decide(current,token);
                if(outcome.Code!=DepartureCode.Success || outcome.Departure is null) { rejected=outcome.Code==DepartureCode.Success?new(DepartureCode.UnknownOutcome):new(outcome.Code); return null; }
                if(outcome.Departure.Actor!=actor || outcome.Departure.Quantity!=quantity || outcome.Departure.OccurredAt!=occurrence || !System.Linq.Enumerable.SequenceEqual(outcome.Departure.Consumption,mapping)) { rejected=new(DepartureCode.TechnicalFailure); return null; }
                resultVersion=await coordinator.ApplyAsync(tx,company,actor,current,outcome.Departure,token);
                if(resultVersion is null || string.IsNullOrWhiteSpace(resultVersion.OpaqueValue)) { rejected=new(DepartureCode.TechnicalFailure); return null; }
                return new InventoryDepartureDecision(outcome.Departure,current.Allocated);
            },
            async (tx,departure,token)=>await coordinator.CompleteAsync(tx,company,actor,fulfillment,line,version,key,warehouse,quantity,occurrence,mapping,departure,resultVersion!,token),ct);
        return result.Status switch {
            SqlDepartureStatus.Success when result.Departure is not null && resultVersion is not null=>new(DepartureCode.Success,result.Departure,resultVersion,InProgress:true),
            SqlDepartureStatus.NotFound=>rejected??new(DepartureCode.NotFound), SqlDepartureStatus.Conflict=>new(DepartureCode.StaleConflict),
            SqlDepartureStatus.ReservationConflict=>new(DepartureCode.ReservationConflict),
            SqlDepartureStatus.Rejected=>rejected??new(DepartureCode.BusinessPrecondition), SqlDepartureStatus.TechnicalFailure=>new(DepartureCode.TechnicalFailure),
            _=>new(DepartureCode.UnknownOutcome) };
    }
}
