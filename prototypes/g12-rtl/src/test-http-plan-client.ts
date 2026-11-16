// TEST-ONLY cross-process candidate transport. Not a production client or OperationalClient.
// Narrow test-only candidate operations; broader OperationalClient/UI projection remains unbound.
import type { FailureCode, Result } from './contracts';

type Ref = Readonly<{ companyId:string; objectType:string; id:string }>;
type Quantity = Readonly<{ amount:string; uom:string }>;
type SalesFacts = Readonly<{ businessNumber:string; relationship:Ref; state:'Committed'; source:Ref; lines:ReadonlyArray<{lineId:string;sourceLineId:string;productId:string;quantity:Quantity}> }>;
type CustomerFacts = Readonly<{businessNumber:string;relationship:Ref;state:'Accepted';lines:ReadonlyArray<{lineId:string;productId:string;quantity:Quantity}>}>;
type FulfillmentFacts = Readonly<{ businessNumber:string; salesOrder:Ref; state:'Planned'|'InProgress'|'Completed'; warehouseId:string; lines:ReadonlyArray<{lineId:string;salesOrderLineId:string;quantity:Quantity}> }>;
type ProgressFacts = Readonly<{fulfillment:Ref;salesOrderLineId:string;committed:Quantity;delivered:Quantity;terminated:Quantity;remaining:Quantity;openAllocated:Quantity;unallocated:Quantity;departed:Quantity;undeparted:Quantity}>;
type DepartureFacts = Readonly<{fulfillment:Ref;lineId:string;goodId:string;quantity:Quantity;warehouseId:string;actorId:string;occurredAt:string;reservations:ReadonlyArray<{reservationId:string;quantity:Quantity}>}>;
type DeliveryLine = Readonly<{fulfillmentLineId:string;salesOrderLineId:string;quantity:Quantity}>;
type DeliveryFacts = Readonly<{fulfillment:Ref;fulfillmentState:'Completed';receiver:string;actorId:string;occurredAt:string;lines:ReadonlyArray<DeliveryLine>;historicalDestination:string;document:Ref;documentBusinessNumber:string}>;
type DocumentFacts = Readonly<{businessNumber:string;delivery:Ref;fulfillment:Ref;receiver:string;actorId:string;occurredAt:string;lines:ReadonlyArray<DeliveryLine>;historicalDestination:string}>;
type View<T> = Readonly<{ref:Ref;version:string;facts:T}>;
export type PlanRequest = Readonly<{salesOrderId:string;warehouseId:string;lines:ReadonlyArray<{lineId:string;salesOrderLineId:string;quantity:Quantity}>}>;
export type DepartureRequest = Readonly<{lineId:string;warehouseId:string;quantity:Quantity;occurredAt:string;reservations:ReadonlyArray<{reservationId:string;quantity:Quantity}>}>;
const allowed = new Set<FailureCode>(['InvalidInput','Unauthorized','NotFound','BusinessPrecondition','BusinessRuleViolation','StaleConflict','IdempotencyConflict','InProgress','TechnicalFailure','UnknownOutcome']);
const failure=(code:FailureCode):Result<never>=>({kind:'failure',code,message:'TEST-ONLY HTTP candidate failure'});
export class TestHttpPlanClient {
  private readonly base: string;
  constructor(config:{kind:'test-only';baseUrl:string;expectedCompany:string}) {
    const url=new URL(config.baseUrl);
    if(config.kind!=='test-only' || url.protocol!=='http:' || url.hostname!=='127.0.0.1' || !url.port || !config.expectedCompany) throw new Error('Explicit loopback fixture configuration required');
    this.base=url.origin; this.company=config.expectedCompany;
  }
  private readonly company:string;
  private async call<T>(path:string, init:RequestInit, expectedType:string, expectedId:string | null, mutation:boolean, material=false):Promise<Result<View<T>>> {
    try {
      const response=await fetch(this.base+path,init);
      if(response.headers.get('X-Hamgam-Fixture')!=='TEST-ONLY-NON-AUTHORITATIVE') return failure(mutation?'UnknownOutcome':'TechnicalFailure');
      const body:unknown=await response.json();
      if(!response.ok) {
        const code=(body as {code?:string})?.code;
        return failure(code && allowed.has(code as FailureCode) ? code as FailureCode : mutation?'UnknownOutcome':'TechnicalFailure');
      }
      if(response.status!==200) return failure(mutation?'UnknownOutcome':'TechnicalFailure');
      const envelope=body as {resource?:View<T>;replayed?:unknown};
      if(material && typeof envelope?.replayed!=='boolean') return failure('UnknownOutcome');
      const value=(material ? envelope.resource : body) as View<T>;
      if(!value || !value.ref || value.ref.companyId!==this.company || value.ref.objectType!==expectedType || !value.ref.id ||
        (expectedId!==null && value.ref.id!==expectedId) || !value.version?.trim() || !value.facts || typeof value.facts!=='object') return failure(mutation?'UnknownOutcome':'TechnicalFailure');
      return {kind:'success',value,replayed:material ? envelope.replayed as boolean : false};
    } catch {return failure(mutation?'UnknownOutcome':'TechnicalFailure');}
  }
  async readSales(id:string):Promise<Result<View<SalesFacts>>> {
    if(!id) return failure('InvalidInput');
    const result=await this.call<SalesFacts>(`/candidate/sales-orders/${encodeURIComponent(id)}`,{},'SalesOrder',id,false);
    if(result.kind==='success' && (result.value.facts.state!=='Committed' || !Array.isArray(result.value.facts.lines) || result.value.facts.lines.length===0 ||
      result.value.facts.source?.companyId!==this.company || result.value.facts.source?.objectType!=='CustomerOrder' || result.value.facts.relationship?.companyId!==this.company || result.value.facts.relationship?.objectType!=='CustomerRelationship')) return failure('TechnicalFailure');
    return result;
  }
  async readCustomer(id:string):Promise<Result<View<CustomerFacts>>> {
    if(!id) return failure('InvalidInput');
    const result=await this.call<CustomerFacts>(`/candidate/customer-orders/${encodeURIComponent(id)}`,{},'CustomerOrder',id,false);
    if(result.kind==='success' && (result.value.facts.state!=='Accepted' || result.value.facts.relationship?.companyId!==this.company || result.value.facts.relationship?.objectType!=='CustomerRelationship' || !Array.isArray(result.value.facts.lines) || !result.value.facts.lines.length)) return failure('TechnicalFailure');
    return result;
  }
  async readFixtureState():Promise<Result<{onHand:string;destinationReady:boolean;hasPlan:boolean}>> {
    try {const response=await fetch(this.base+'/_fixture/state');const data=await response.json();
      if(!response.ok || response.headers.get('X-Hamgam-Fixture')!=='TEST-ONLY-NON-AUTHORITATIVE' || data.companyId!==this.company || typeof data.onHand!=='string' || typeof data.destinationReady!=='boolean' || typeof data.hasPlan!=='boolean') return failure('TechnicalFailure');
      return {kind:'success',value:{onHand:data.onHand,destinationReady:data.destinationReady,hasPlan:data.hasPlan},replayed:false};
    } catch {return failure('TechnicalFailure');}
  }
  async planFulfillment(id:string, expectedVersion:string, request:PlanRequest):Promise<Result<View<FulfillmentFacts>>> {
    if(!id || !expectedVersion || request.salesOrderId!==id || !request.warehouseId || !request.lines.length) return failure('InvalidInput');
    const result=await this.call<FulfillmentFacts>(`/candidate/sales-orders/${encodeURIComponent(id)}/fulfillments`,{method:'POST',headers:{'Content-Type':'application/json','If-Match':expectedVersion},body:JSON.stringify(request)},'Fulfillment',null,true);
    if(result.kind==='success') {
      const f=result.value.facts;
      if(f.state!=='Planned' || f.salesOrder?.companyId!==this.company || f.salesOrder?.objectType!=='SalesOrder' || f.salesOrder?.id!==id || f.warehouseId!==request.warehouseId ||
        !Array.isArray(f.lines) || f.lines.length!==request.lines.length || f.lines.some((line,i)=>line.lineId!==request.lines[i].lineId || line.salesOrderLineId!==request.lines[i].salesOrderLineId || line.quantity?.amount!==request.lines[i].quantity.amount || line.quantity?.uom!==request.lines[i].quantity.uom)) return failure('UnknownOutcome');
    }
    return result;
  }
  async readProgress(id:string):Promise<Result<View<ProgressFacts>>> {
    if(!id) return failure('InvalidInput');
    const result=await this.call<ProgressFacts>(`/candidate/fulfillments/${encodeURIComponent(id)}/progress`,{},'Fulfillment',id,false);
    if(result.kind==='success' && (result.value.facts.fulfillment?.companyId!==this.company || result.value.facts.fulfillment?.objectType!=='Fulfillment' || result.value.facts.fulfillment?.id!==id || !result.value.facts.departed?.amount || !result.value.facts.undeparted?.amount)) return failure('TechnicalFailure');
    return result;
  }
  async readFulfillment(id:string):Promise<Result<View<FulfillmentFacts>>> {
    if(!id) return failure('InvalidInput');
    const result=await this.call<FulfillmentFacts>(`/candidate/fulfillments/${encodeURIComponent(id)}`,{},'Fulfillment',id,false);
    if(result.kind==='success' && (!['Planned','InProgress','Completed'].includes(result.value.facts.state) || result.value.facts.salesOrder?.companyId!==this.company || !Array.isArray(result.value.facts.lines))) return failure('TechnicalFailure');
    return result;
  }
  async depart(id:string,expectedVersion:string,key:string,request:DepartureRequest):Promise<Result<View<DepartureFacts>>> {
    if(!id || !expectedVersion || !key || !request.lineId || !request.warehouseId || !request.quantity?.amount || !request.quantity.uom || !request.occurredAt || !Array.isArray(request.reservations)) return failure('InvalidInput');
    const result=await this.call<DepartureFacts>(`/candidate/fulfillments/${encodeURIComponent(id)}/actions/depart`,{method:'POST',headers:{'Content-Type':'application/json','If-Match':expectedVersion,'Idempotency-Key':key},body:JSON.stringify(request)},'StockDeparture',null,true,true);
    if(result.kind==='success') {
      const f=result.value.facts;
      if(f.fulfillment?.companyId!==this.company || f.fulfillment?.objectType!=='Fulfillment' || f.fulfillment?.id!==id || f.lineId!==request.lineId || f.warehouseId!==request.warehouseId ||
        f.quantity?.amount!==request.quantity.amount || f.quantity.uom!==request.quantity.uom || !Number.isFinite(Date.parse(f.occurredAt)) || Date.parse(f.occurredAt)!==Date.parse(request.occurredAt) || !f.goodId || !f.actorId || !Array.isArray(f.reservations) || f.reservations.length!==request.reservations.length ||
        f.reservations.some((r,i)=>r.reservationId!==request.reservations[i].reservationId || r.quantity?.amount!==request.reservations[i].quantity.amount || r.quantity.uom!==request.reservations[i].quantity.uom)) return failure('UnknownOutcome');
    }
    return result;
  }
  async deliver(id:string,expectedVersion:string,key:string,receiver:string,occurredAt:string):Promise<Result<View<DeliveryFacts>>> {
    if(!id || !expectedVersion || !key || !receiver.trim() || !occurredAt) return failure('InvalidInput');
    const result=await this.call<DeliveryFacts>(`/candidate/fulfillments/${encodeURIComponent(id)}/actions/deliver`,{method:'POST',headers:{'Content-Type':'application/json','If-Match':expectedVersion,'Idempotency-Key':key},body:JSON.stringify({receiver,occurredAt})},'Delivery',null,true,true);
    if(result.kind==='success' && (!this.validDelivery(result.value.facts,id,receiver) || !Number.isFinite(Date.parse(result.value.facts.occurredAt)) || Date.parse(result.value.facts.occurredAt)!==Date.parse(occurredAt))) return failure('UnknownOutcome');
    return result;
  }
  private validDelivery(f:DeliveryFacts,id:string,receiver?:string):boolean {
    return !!f && f.fulfillment?.companyId===this.company && f.fulfillment?.objectType==='Fulfillment' && f.fulfillment?.id===id && f.fulfillmentState==='Completed' &&
      !!f.receiver && (receiver===undefined || f.receiver===receiver) && !!f.actorId && !!f.occurredAt && Array.isArray(f.lines) && f.lines.length>0 &&
      f.lines.every(l=>!!l.fulfillmentLineId && !!l.salesOrderLineId && !!l.quantity?.amount && !!l.quantity.uom) && !!f.historicalDestination &&
      f.document?.companyId===this.company && f.document?.objectType==='Document' && !!f.document.id && !!f.documentBusinessNumber;
  }
  async readDelivery(id:string):Promise<Result<View<DeliveryFacts>>> {
    if(!id) return failure('InvalidInput');
    const result=await this.call<DeliveryFacts>(`/candidate/fulfillments/${encodeURIComponent(id)}/delivery`,{},'Delivery',null,false);
    if(result.kind==='success' && !this.validDelivery(result.value.facts,id)) return failure('TechnicalFailure');
    return result;
  }
  async readDocument(id:string):Promise<Result<View<DocumentFacts>>> {
    if(!id) return failure('InvalidInput');
    const result=await this.call<DocumentFacts>(`/candidate/delivery-documents/${encodeURIComponent(id)}`,{},'Document',id,false);
    if(result.kind==='success') { const f=result.value.facts;
      if(f.delivery?.companyId!==this.company || f.delivery.objectType!=='Delivery' || !f.delivery.id || f.fulfillment?.companyId!==this.company || f.fulfillment.objectType!=='Fulfillment' ||
        !f.fulfillment.id || !f.receiver || !f.actorId || !f.occurredAt || !f.businessNumber || !f.historicalDestination || !Array.isArray(f.lines) || !f.lines.length ||
        f.lines.some(l=>!l.fulfillmentLineId || !l.salesOrderLineId || !l.quantity?.amount || !l.quantity.uom)) return failure('TechnicalFailure');
    }
    return result;
  }
}
