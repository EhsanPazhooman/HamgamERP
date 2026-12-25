// Generates a review-only OpenAPI candidate. No routes are registered or served.
import { writeFile } from 'node:fs/promises';
const string={type:'string',minLength:1}, ref=name=>({$ref:`#/components/schemas/${name}`});
const property=(properties,required=Object.keys(properties))=>({type:'object',additionalProperties:false,...(required.length?{required}:{}),properties});
const schemas={
  ResourceRef:property({companyId:string,objectType:{type:'string',enum:['CustomerOrder','SalesOrder','CustomerRelationship','Fulfillment','StockDeparture','Delivery','Document']},id:string}),
  Quantity:property({amount:{type:'string',pattern:'^[0-9]+(\\.[0-9]+)?$',description:'Exact decimal string; no floating-point rounding.'},uom:string}),
  Error:property({code:{type:'string',enum:['InvalidInput','Unauthorized','NotFound','BusinessPrecondition','MissingProductPrice','BusinessRuleViolation','StaleConflict','IdempotencyConflict','InProgress','TechnicalFailure','UnknownOutcome']},message:{type:'string'}}),
  Line:property({lineId:string,productId:string,quantity:ref('Quantity')}),
  Money:property({amount:{type:'string',description:'Exact decimal string; captured from Product on Sales Order line creation; historical amounts retain their original currency.'},currency:string}),
  SalesOrderLine:property({lineId:string,sourceLineId:string,productId:string,quantity:ref('Quantity'),price:ref('Money'),lineAmount:ref('Money')},['lineId','sourceLineId','productId','quantity']),
  FulfillmentLine:property({lineId:string,salesOrderLineId:string,quantity:ref('Quantity')}),
  DeliveryLine:property({fulfillmentLineId:string,salesOrderLineId:string,quantity:ref('Quantity')}),
  ReservationConsumption:property({reservationId:string,quantity:ref('Quantity')}),
  CustomerOrder:property({businessNumber:string,relationship:ref('ResourceRef'),state:{type:'string',enum:['Open','Accepted','Rejected']},lines:{type:'array',items:ref('Line')},decisionActorId:string,decisionOccurredAt:{type:'string',format:'date-time'}},['businessNumber','relationship','state','lines']),
  SalesOrder:property({businessNumber:string,relationship:ref('ResourceRef'),state:{type:'string',enum:['Draft','Committed']},source:ref('ResourceRef'),lines:{type:'array',items:ref('SalesOrderLine')},orderTotal:ref('Money')},['businessNumber','relationship','state','source','lines']),
  Fulfillment:property({businessNumber:string,salesOrder:ref('ResourceRef'),state:{type:'string',enum:['Planned','InProgress','Completed','Cancelled']},warehouseId:string,lines:{type:'array',items:ref('FulfillmentLine')}}),
  Departure:property({fulfillment:ref('ResourceRef'),lineId:string,goodId:string,quantity:ref('Quantity'),warehouseId:string,actorId:string,occurredAt:{type:'string',format:'date-time'},reservations:{type:'array',items:ref('ReservationConsumption')}}),
  Delivery:property({fulfillment:ref('ResourceRef'),fulfillmentState:{type:'string',enum:['Completed']},receiver:string,actorId:string,occurredAt:{type:'string',format:'date-time'},lines:{type:'array',items:ref('DeliveryLine')},historicalDestination:{type:'string',description:'Opaque owner-verified snapshot; encoding pending.'},document:ref('ResourceRef'),documentBusinessNumber:string}),
  FulfillmentProgress:property({fulfillment:ref('ResourceRef'),salesOrderLineId:string,committed:ref('Quantity'),delivered:ref('Quantity'),terminated:ref('Quantity'),remaining:ref('Quantity'),openAllocated:ref('Quantity'),unallocated:ref('Quantity'),departed:ref('Quantity'),undeparted:ref('Quantity')}),
  DepartureHistory:property({fulfillment:ref('ResourceRef'),departures:{type:'array',items:ref('Departure')},departed:ref('Quantity'),undeparted:ref('Quantity')}),
  Document:property({businessNumber:string,delivery:ref('ResourceRef'),fulfillment:ref('ResourceRef'),receiver:string,actorId:string,occurredAt:{type:'string',format:'date-time'},lines:{type:'array',items:ref('DeliveryLine')},historicalDestination:{type:'string',description:'Opaque owner-verified historical snapshot; encoding pending.'}}),
  ResourceView:property({ref:ref('ResourceRef'),version:string,facts:{type:'object',description:'Operation-specific authoritative facts; see x-result-schema.'}}),
  CommandResult:property({resource:ref('ResourceView'),replayed:{type:'boolean',description:'Original recorded outcome, including original owner-issued version.'}}),
  DecisionRequest:property({reason:{type:'string'}},[]),
  CreateCustomerRequest:property({relationshipId:string}),
  AddCustomerLineRequest:property({lineId:string,productId:string,quantity:ref('Quantity')}),
  SalesDraftMaintenanceRequest:property({lineId:string,productId:string,quantity:ref('Quantity')}),
  PlanRequest:property({salesOrderId:string,warehouseId:string,lines:{type:'array',minItems:1,items:ref('FulfillmentLine')}}),
  MaintainRequest:property({lines:{type:'array',minItems:1,items:ref('FulfillmentLine')}}),
  DepartureRequest:property({lineId:string,warehouseId:string,quantity:ref('Quantity'),occurredAt:{type:'string',format:'date-time'},reservations:{type:'array',items:property({reservationId:string,quantity:ref('Quantity')})}}),
  DeliveryRequest:property({receiver:string,occurredAt:{type:'string',format:'date-time'}}),
};
const operations=[
  ['post','/candidate/customer-orders','SAL-01','CustomerOrder','CreateCustomerRequest',false,false],
  ['patch','/candidate/customer-orders/{id}','SAL-03','CustomerOrder','AddCustomerLineRequest',true,false],
  ['get','/candidate/customer-orders/{id}','SAL-02','CustomerOrder',null,false,false],
  ['post','/candidate/customer-orders/{id}/actions/accept','SAL-04','CustomerOrder','DecisionRequest',true,true],
  ['post','/candidate/customer-orders/{id}/actions/reject','SAL-05','CustomerOrder','DecisionRequest',true,true],
  ['post','/candidate/customer-orders/{id}/actions/derive-sales-order','SAL-08','SalesOrder',null,true,true],
  ['get','/candidate/sales-orders/{id}','SAL-09','SalesOrder',null,false,false],
  ['patch','/candidate/sales-orders/{id}/draft','SAL-07','SalesOrder','SalesDraftMaintenanceRequest',true,false],
  ['post','/candidate/sales-orders/{id}/actions/commit','SAL-10','SalesOrder',null,true,true],
  ['post','/candidate/sales-orders/{id}/fulfillments','FUL-01','Fulfillment','PlanRequest',true,false],
  ['get','/candidate/fulfillments/{id}','FUL-02','Fulfillment',null,false,false],
  ['patch','/candidate/fulfillments/{id}/allocations','FUL-03','Fulfillment','MaintainRequest',true,false],
  ['get','/candidate/fulfillments/{id}/progress','FUL-07','FulfillmentProgress',null,false,false],
  ['post','/candidate/fulfillments/{id}/actions/depart','INV-04','Departure','DepartureRequest',true,true],
  ['get','/candidate/fulfillments/{id}/departures','INV-05','DepartureHistory',null,false,false],
  ['post','/candidate/fulfillments/{id}/actions/deliver','FUL-10','Delivery','DeliveryRequest',true,true],
  ['get','/candidate/fulfillments/{id}/delivery','FUL-11','Delivery',null,false,false],
  ['get','/candidate/delivery-documents/{id}','DOC-01','Document',null,false,false],
  ['get','/candidate/deliveries/{id}/document','DOC-01-by-delivery','Document',null,false,false],
  ['get','/candidate/delivery-documents/by-number/{id}','DOC-01-by-number','Document',null,false,false],
];
const paths={};
for(const [method,path,id,result,body,version,key] of operations){
  const headers=[]; if(version) headers.push({name:'If-Match',in:'header',required:true,schema:string,description:'CANDIDATE opaque expected version; exact encoding pending.'});
  if(key) headers.push({name:'Idempotency-Key',in:'header',required:true,schema:string,description:'CANDIDATE placement; scope, canonicalization and retention remain undecided.'});
  const response=(description,schema)=>({description,content:{'application/json':{schema}}});
  const errors={}; for(const status of ['400','401','403','404','409','500','503']) errors[status]=response(status==='503'?'Technical failure or unknown outcome, distinguished by error code.':'Typed semantic failure; proposed mapping only.',ref('Error'));
  const view=property({ref:ref('ResourceRef'),version:string,facts:ref(result)});
  const outcome=key?property({resource:view,replayed:{type:'boolean',description:'Original outcome replay.'}}):view;
  const op={operationId:id,summary:`${id} — PROPOSED ONLY`,description:'Company and Actor come exclusively from trusted server context; caller Company is never authoritative.', 'x-semantic-id':id.startsWith('DOC-01')?'DOC-01':id,'x-result-schema':result,'x-result-matches-target':!['SAL-01','SAL-08','FUL-01','INV-04','INV-05','FUL-10','FUL-11','DOC-01-by-delivery','DOC-01-by-number'].includes(id),'x-operation-kind':key?'material-command':method==='get'?'query':'resource-command',parameters:[...(path.includes('{id}')?[{name:'id',in:'path',required:true,schema:string}]:[]),...headers],responses:{'200':response('Candidate owner result; replay returns original recorded facts and version.',outcome),...errors}};
  if(body) op.requestBody={required:true,content:{'application/json':{schema:ref(body)}}};
  (paths[path]??={})[method]=op;
}
const document={openapi:'3.0.3',info:{title:'CANDIDATE — NOT APPROVED FOR PRODUCTION',version:'0.0.1',description:'TEST-ONLY semantic mapping proposal. No production service, authentication scheme, durable scope or recovery policy is approved.'},paths,components:{schemas}};
await writeFile(new URL('./candidate.openapi.json',import.meta.url),JSON.stringify(document,null,2)+'\n');
