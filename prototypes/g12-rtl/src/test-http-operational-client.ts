// Explicit fixture-only adapter for the existing presentation interface; never a production binding.
import type { MaterialCommand, OperationalClient, OperationalView, Result } from './contracts';
import { TestHttpPlanClient } from './test-http-plan-client';

type FixtureConfig = Readonly<{kind:'test-only';baseUrl:string;company:string;salesOrderId:string;customerOrderId:string;
  reservedFulfillmentId:string;fulfillmentLineId:string;salesOrderLineId:string;warehouseId:string;uom:string;occurrence:()=>string}>;
const bad=(code:'NotFound'|'TechnicalFailure'|'UnknownOutcome'|'IdempotencyConflict'|'InProgress'):Result<never>=>({kind:'failure',code,message:'TEST-ONLY HTTP candidate failure'});
function exactInteger(value:string):number {
  if(!/^(0|[1-9]\d*)(\.0+)?$/.test(value)) throw new Error('Fixture UI only accepts exact integers');
  const n=Number(value); if(!Number.isSafeInteger(n)) throw new Error('Quantity exceeds safe integer');return n;
}
export class TestHttpOperationalClient implements OperationalClient {
  private readonly transport:TestHttpPlanClient;
  private readonly outcomes=new Map<string,{request:string;view:OperationalView}>();
  private uncertain=false;
  private inFlight=false;
  constructor(private readonly config:FixtureConfig) {
    if(config.kind!=='test-only' || !config.reservedFulfillmentId || !config.fulfillmentLineId || !config.salesOrderLineId || !config.warehouseId || !config.uom || typeof config.occurrence!=='function') throw new Error('Explicit fixture config required');
    this.transport=new TestHttpPlanClient({kind:'test-only',baseUrl:config.baseUrl,expectedCompany:config.company});
  }
  async read(company:string):Promise<Result<OperationalView>> {
    if(company!==this.config.company) return bad('NotFound');
    try {
      const c=this.config; const [customer,sales,state]=await Promise.all([this.transport.readCustomer(c.customerOrderId),this.transport.readSales(c.salesOrderId),this.transport.readFixtureState()]);
      if(customer.kind==='failure')return customer;if(sales.kind==='failure')return sales;if(state.kind==='failure')return state;
      if(sales.value.facts.source.id!==c.customerOrderId || sales.value.facts.lines.length!==1 || sales.value.facts.lines[0].lineId!==c.salesOrderLineId) return bad('TechnicalFailure');
      const committed=exactInteger(sales.value.facts.lines[0].quantity.amount), stock=exactInteger(state.value.onHand);
      const ful=await this.transport.readFulfillment(c.reservedFulfillmentId);
      if(ful.kind==='failure' && (ful.code!=='NotFound' || state.value.hasPlan))return ful;
      if(ful.kind==='success' && !state.value.hasPlan)return bad('TechnicalFailure');
      let phase:OperationalView['phase']='unplanned', allocated=0, departed=0, delivered=0, receiver='';
      let delivery:OperationalView['delivery']=null, document:OperationalView['document']=null, historicalDestination:string | null=null;
      let fulfillment={company,id:c.reservedFulfillmentId,version:'fixture-not-created'};
      if(ful.kind==='success') {
        if(ful.value.facts.salesOrder.objectType!=='SalesOrder' || ful.value.facts.salesOrder.id!==c.salesOrderId || ful.value.facts.warehouseId!==c.warehouseId ||
          ful.value.facts.lines.length!==1 || ful.value.facts.lines[0].lineId!==c.fulfillmentLineId || ful.value.facts.lines[0].salesOrderLineId!==c.salesOrderLineId) return bad('TechnicalFailure');
        const p=await this.transport.readProgress(c.reservedFulfillmentId);if(p.kind==='failure')return p;
        if(p.value.version!==ful.value.version || p.value.facts.salesOrderLineId!==c.salesOrderLineId)return bad('TechnicalFailure');
        fulfillment={company,id:ful.value.ref.id,version:ful.value.version}; allocated=exactInteger(ful.value.facts.lines[0].quantity.amount);
        departed=exactInteger(p.value.facts.departed.amount);delivered=exactInteger(p.value.facts.delivered.amount);
        phase=ful.value.facts.state==='Completed'?'completed':ful.value.facts.state==='InProgress'?'in-progress':'planned';
        if(phase==='completed') {
          const d=await this.transport.readDelivery(ful.value.ref.id);if(d.kind==='failure')return d;
          const doc=await this.transport.readDocument(d.value.facts.document.id);if(doc.kind==='failure')return doc;
          if(doc.value.facts.delivery.id!==d.value.ref.id || doc.value.facts.receiver!==d.value.facts.receiver || doc.value.facts.historicalDestination!==d.value.facts.historicalDestination || JSON.stringify(doc.value.facts.lines)!==JSON.stringify(d.value.facts.lines)) return bad('TechnicalFailure');
          delivery={company,id:d.value.ref.id,version:d.value.version};document={company,id:doc.value.ref.id,version:doc.value.version};receiver=d.value.facts.receiver;historicalDestination=doc.value.facts.historicalDestination;
        }
      }
      const view:OperationalView={company,customerOrder:{company,id:customer.value.ref.id,version:customer.value.version},salesOrder:{company,id:sales.value.ref.id,version:sales.value.version},fulfillment,delivery,document,historicalDestination,committed,allocated,departed,delivered,stock,destinationReady:state.value.destinationReady,receiver,phase};
      return {kind:'success',value:view,replayed:false};
    } catch {return bad('TechnicalFailure');}
  }
  async execute(command:MaterialCommand):Promise<Result<OperationalView>> {
    const c=this.config;if(command.target.company!==c.company)return bad('NotFound');
    if(this.uncertain)return bad('UnknownOutcome');
    if(this.inFlight)return bad('InProgress');
    const request=JSON.stringify(command);const previous=this.outcomes.get(command.idempotencyKey);
    if(previous)return previous.request===request?{kind:'success',value:structuredClone(previous.view),replayed:true}:bad('IdempotencyConflict');
    this.inFlight=true;
    try {
    let result;
    if(command.action.type==='plan') {
      if(!Number.isSafeInteger(command.action.amount) || command.action.amount<=0)return bad('TechnicalFailure');
      result=await this.transport.planFulfillment(command.target.id,command.expectedVersion,{salesOrderId:command.target.id,warehouseId:c.warehouseId,lines:[{lineId:c.fulfillmentLineId,salesOrderLineId:c.salesOrderLineId,quantity:{amount:String(command.action.amount),uom:c.uom}}]});
    } else if(command.action.type==='depart') {
      if(!Number.isSafeInteger(command.action.amount) || command.action.amount<=0)return bad('TechnicalFailure');
      result=await this.transport.depart(command.target.id,command.expectedVersion,command.idempotencyKey,{lineId:c.fulfillmentLineId,warehouseId:c.warehouseId,quantity:{amount:String(command.action.amount),uom:c.uom},occurredAt:c.occurrence(),reservations:[]});
    } else result=await this.transport.deliver(command.target.id,command.expectedVersion,command.idempotencyKey,command.action.receiver,c.occurrence());
    if(result.kind==='failure'){if(result.code==='UnknownOutcome')this.uncertain=true;return result;}
    // Replayed owner outcome without a matching recorded UI projection cannot be reconstructed from a current read.
    if(result.replayed){this.uncertain=true;return bad('UnknownOutcome');}
    const read=await this.read(c.company);if(read.kind==='failure' || read.value.fulfillment.version!==result.value.version){this.uncertain=true;return bad('UnknownOutcome');}
    this.outcomes.set(command.idempotencyKey,{request,view:structuredClone(read.value)});return read;
    } catch {this.uncertain=true;return bad('UnknownOutcome');} finally {this.inFlight=false;}
  }
}
