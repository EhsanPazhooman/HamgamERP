// Each entry has its own localStorage key: independent operations never rewrite
// a shared JSON array. The server owns command outcomes.
export type PendingOperation='CO-create'|'CO-accept'|'CO-reject'|'RelationshipLifecycle'|'DerivedSalesCreate'|'DirectSalesCreate'|'DirectSalesMaintain'|'SalesCommit'|'SalesPrice'|'FulfillmentPlan'|'FulfillmentCancel'|'FulfillmentDestination'|'ReservationCreate'|'ReservationRelease'|'ReservationPolicy'|'StockDeparture'|'ShipmentRecord'|'SuccessfulDelivery'|'SAL-13'|'SAL-14'|'SAL-15'|'WF-01'|'WF-02'|'CFG-04';
export type PendingScope={companyId:string;actorId:string};
export type PendingInput=PendingScope & {operation:PendingOperation;key:string;target:string;submittedAt:string;businessNumber?:string;customerOrderId?:string|null;contextIdentity?:string;expectedVersion?:string;expectedRevision?:number;action?:string;decision?:string;prerequisite?:string;planRequest?:string;departureRequest?:string;deliveryRequest?:string;policyRequest?:string;acceptanceRequest?:string;createRequest?:string};
export type PendingRecord=PendingInput & {recordId:string;schema:2;endpoint:string;state:'Pending'|'RecoveryNeeded'|'AuthenticationRejected'|'Resolved'};
const prefix='hamgam.workflow.pending.v2.';
const legacyKey='hamgam.workflow.pending.v1';
const operations:PendingOperation[]=['CO-create','CO-accept','CO-reject','RelationshipLifecycle','DerivedSalesCreate','DirectSalesCreate','DirectSalesMaintain','SalesCommit','SalesPrice','FulfillmentPlan','FulfillmentCancel','FulfillmentDestination','ReservationCreate','ReservationRelease','ReservationPolicy','StockDeparture','ShipmentRecord','SuccessfulDelivery','SAL-13','SAL-14','SAL-15','WF-01','WF-02','CFG-04'];
const endpoints:Record<PendingOperation,string>={'CO-create':'customer-create-key','CO-accept':'customer-accept','CO-reject':'customer-reject','RelationshipLifecycle':'relationship-lifecycle','DerivedSalesCreate':'derived-sales','DirectSalesCreate':'direct-sales-create','DirectSalesMaintain':'direct-sales-maintain','SalesCommit':'sales-commit','SalesPrice':'sales-price','FulfillmentPlan':'fulfillment-plan','FulfillmentCancel':'fulfillment-cancel','FulfillmentDestination':'fulfillment-destination','ReservationCreate':'reservation-create','ReservationRelease':'reservation-release','ReservationPolicy':'reservation-policy','StockDeparture':'stock-departure','ShipmentRecord':'shipment-key','SuccessfulDelivery':'delivery','SAL-13':'sales-termination-key','SAL-14':'sales-finalization-key','SAL-15':'sales-finalization-key','WF-01':'workflow-decision-key','WF-02':'workflow-revoke-key','CFG-04':'workflow-policy-key'};
const fields=['companyId','actorId','operation','key','target','submittedAt','businessNumber','customerOrderId','contextIdentity','expectedVersion','expectedRevision','action','decision','prerequisite','planRequest','departureRequest','deliveryRequest','policyRequest','acceptanceRequest','createRequest'];
function changed(){window.dispatchEvent(new Event('hamgam-pending-changed'));}
function parseInput(value:unknown):PendingInput {
  if(!value || typeof value!=='object' || Array.isArray(value))throw Error('Invalid pending record');
  const v=value as Record<string,unknown>;
  if(!operations.includes(v.operation as PendingOperation) || typeof v.companyId!=='string' || !v.companyId || typeof v.actorId!=='string' || !v.actorId || typeof v.target!=='string' || !v.target || typeof v.key!=='string' || !v.key || v.key.length>200 || typeof v.submittedAt!=='string' || !Number.isFinite(Date.parse(v.submittedAt)))throw Error('Invalid pending scope');
  for(const field of ['businessNumber','contextIdentity','expectedVersion','action','decision','prerequisite'])if(v[field]!==undefined && (typeof v[field]!=='string' || !v[field]))throw Error('Invalid pending correlation');
  if(v.customerOrderId!==undefined && v.customerOrderId!==null && (typeof v.customerOrderId!=='string' || !v.customerOrderId))throw Error('Invalid source correlation');
  if(v.planRequest!==undefined && (v.operation!=='FulfillmentPlan' || typeof v.planRequest!=='string' || !v.planRequest))throw Error('Invalid saved planning request');
  if(v.departureRequest!==undefined && (v.operation!=='StockDeparture' || typeof v.departureRequest!=='string' || !v.departureRequest))throw Error('Invalid saved departure request');
  if(v.deliveryRequest!==undefined && (v.operation!=='SuccessfulDelivery' || typeof v.deliveryRequest!=='string' || !v.deliveryRequest))throw Error('Invalid saved delivery request');
  if(v.acceptanceRequest!==undefined && (v.operation!=='CO-accept' || typeof v.acceptanceRequest!=='string' || !v.acceptanceRequest))throw Error('Invalid saved acceptance request');
  if(v.createRequest!==undefined && (v.operation!=='CO-create' || typeof v.createRequest!=='string' || !v.createRequest))throw Error('Invalid saved creation request');
  if(v.policyRequest!==undefined && (v.operation!=='ReservationPolicy' || typeof v.policyRequest!=='string' || !v.policyRequest))throw Error('Invalid saved policy request');
  if(v.operation==='ReservationPolicy' && (v.expectedRevision===undefined || !v.contextIdentity || !v.policyRequest))throw Error('Missing policy correlation');
  if(v.expectedRevision!==undefined && (typeof v.expectedRevision!=='number' || !Number.isSafeInteger(v.expectedRevision) || v.expectedRevision<0))throw Error('Invalid pending revision');
  if((v.operation==='RelationshipLifecycle' || v.operation==='CO-reject' || v.operation==='ShipmentRecord' || v.operation==='DirectSalesMaintain' || v.operation==='SalesCommit' || v.operation==='SalesPrice' || v.operation==='DerivedSalesCreate' || v.operation==='FulfillmentPlan' || v.operation==='FulfillmentCancel' || v.operation==='FulfillmentDestination' || v.operation==='ReservationCreate' || v.operation==='ReservationRelease' || v.operation==='StockDeparture' || v.operation==='SuccessfulDelivery' || String(v.operation).startsWith('SAL-')) && (!v.expectedVersion || !v.contextIdentity))throw Error('Missing pending correlation');
  if(v.operation==='RelationshipLifecycle' && !['Active','Inactive'].includes(String(v.action)))throw Error('Invalid relationship action');
  if(v.operation==='DirectSalesMaintain' && !['put','remove','relationship'].includes(String(v.action)))throw Error('Invalid maintenance operation');
  if(v.operation==='DirectSalesCreate' && !v.contextIdentity)throw Error('Missing creation correlation');
  if(v.operation==='CO-create' && !v.contextIdentity || v.operation==='CO-accept' && !v.expectedVersion || v.operation==='CFG-04' && (v.expectedRevision===undefined || !v.contextIdentity) || v.operation==='WF-01' && (!v.action || !v.contextIdentity || (v.decision!=='Approved' && v.decision!=='Rejected')))throw Error('Missing pending correlation');
  return Object.fromEntries(fields.filter(k=>v[k]!==undefined).map(k=>[k,v[k]])) as PendingInput;
}
function parseRecord(raw:string,key:string):PendingRecord {
  const v=JSON.parse(raw) as Record<string,unknown>;const input=parseInput(v);
  if(v.schema!==2 || typeof v.recordId!=='string' || key!==prefix+v.recordId || v.endpoint!==endpoints[input.operation] || !['Pending','RecoveryNeeded','AuthenticationRejected','Resolved'].includes(String(v.state)) ||
     (v.state==='AuthenticationRejected' && !input.createRequest))throw Error('Invalid registry record');
  return {...input,recordId:v.recordId,schema:2,endpoint:v.endpoint as string,state:v.state as PendingRecord['state']};
}
function all():PendingRecord[] {
  const result:PendingRecord[]=[];
  for(let i=0;i<localStorage.length;i++){const key=localStorage.key(i);if(key?.startsWith(prefix)){const raw=localStorage.getItem(key);if(raw===null)throw Error('Registry changed');result.push(parseRecord(raw,key));}}
  return result.sort((a,b)=>a.submittedAt.localeCompare(b.submittedAt)||a.recordId.localeCompare(b.recordId));
}
function scoped(record:PendingRecord,scope:PendingScope){return record.companyId===scope.companyId && record.actorId===scope.actorId;}
export function migrateLegacyPending(scope:PendingScope):void {
  const raw=localStorage.getItem(legacyKey);if(raw===null)return;
  const input=parseInput(JSON.parse(raw));
  // Leave another actor or company's legacy record for its original session.
  if(input.companyId!==scope.companyId || input.actorId!==scope.actorId)return;
  const key=prefix+'legacy';const existing=localStorage.getItem(key);
  if(existing!==null){const found=parseRecord(existing,key);if(JSON.stringify(parseInput(found))!==JSON.stringify(input))throw Error('Legacy migration conflict');}
  else localStorage.setItem(key,JSON.stringify({...input,recordId:'legacy',schema:2,endpoint:endpoints[input.operation],state:'RecoveryNeeded'}));
  localStorage.removeItem(legacyKey);
  changed();
}
export function listPending(scope:PendingScope):PendingRecord[]{migrateLegacyPending(scope);return all().filter(x=>scoped(x,scope) && x.state!=='Resolved');}
export function getPending(scope:PendingScope,id:string):PendingRecord|null {return listPending(scope).find(x=>x.recordId===id) ?? null;}
export function registerPending(input:PendingInput):PendingRecord {
  const valid=parseInput(input);migrateLegacyPending(valid);
  if(listPending(valid).some(x=>x.operation===valid.operation && x.key===valid.key))throw Error('Pending identity already exists');
  if(listPending(valid).some(x=>x.operation===valid.operation && x.target===valid.target))throw Error('Pending target already exists');
  const record:PendingRecord={...valid,recordId:crypto.randomUUID(),schema:2,endpoint:endpoints[valid.operation],state:'Pending'};
  localStorage.setItem(prefix+record.recordId,JSON.stringify(record));changed();return record;
}
function transition(scope:PendingScope,id:string,state:PendingRecord['state']):void {
  const key=prefix+id;const raw=localStorage.getItem(key);
  if(raw===null)throw Error('Pending missing');
  const item=parseRecord(raw,key);
  if(!scoped(item,scope) || item.state==='Resolved')throw Error('Pending scope mismatch');
  if(state==='AuthenticationRejected' && (item.state!=='Pending' || !item.createRequest))return;
  localStorage.setItem(key,JSON.stringify({...item,state}));changed();
}
export function markAuthenticationRejected(scope:PendingScope,id:string):void {transition(scope,id,'AuthenticationRejected');}
export function markRecoveryNeeded(scope:PendingScope,id:string):void {transition(scope,id,'RecoveryNeeded');}
export function resolvePending(scope:PendingScope,id:string):void {transition(scope,id,'Resolved');}
export function clearResolved(scope:PendingScope,id:string):void {const key=prefix+id;const raw=localStorage.getItem(key);if(raw===null)throw Error('Pending missing');const item=parseRecord(raw,key);if(!scoped(item,scope) || item.state!=='Resolved')throw Error('Unresolved operation');localStorage.removeItem(key);changed();}
// Only establish independence where the unresolved write has no effects outside
// its identified material object. Unknown operation relationships fail closed.
export type OperationDependencies={customerOrderId?:string|null;salesOrderId?:string;fulfillmentId?:string;verifiedTarget?:boolean};
const customerCommands:PendingOperation[]=['CO-accept','CO-reject','DerivedSalesCreate'];
const salesCommands:PendingOperation[]=['DirectSalesMaintain','SalesPrice','SalesCommit','FulfillmentPlan','SAL-13','SAL-14','SAL-15'];
const executionCommands:PendingOperation[]=['FulfillmentCancel','FulfillmentDestination','StockDeparture','SuccessfulDelivery','ShipmentRecord','ReservationCreate','ReservationRelease'];
export function conflictsWithPending(item:PendingRecord,operation:PendingOperation,target:string,deps:OperationDependencies={}):boolean {
  if(item.state==='AuthenticationRejected')return operation==='CO-create' && (!target || item.target===target);
  if(operation==='CO-create') {
    if(item.operation==='CO-create')return !target || item.target===target;
    return ['RelationshipLifecycle','CFG-04','WF-01','WF-02'].includes(item.operation);
  }
  // SAL-04/05 change only the identified Customer Order decision. A new customer
  // order or direct sales draft has no source dependency. Owner reads establish
  // the source of other orders; absence of source evidence is ambiguous.
  if(item.operation==='CO-accept' || item.operation==='CO-reject') {
    if(operation==='DirectSalesCreate')return false;
    if(operation==='ReservationPolicy')return false; // CP-01 governs stock reservation, not SAL-04/05.
    if(operation==='CFG-04')return !target || target==='SAL-04'; // CP-02 policies are action scoped.
    if(customerCommands.includes(operation))return !target || !deps.verifiedTarget || item.target===target;
    if(salesCommands.includes(operation) || executionCommands.includes(operation))return deps.customerOrderId===undefined || deps.customerOrderId===item.target;
    return true; // Party or policy writes can affect acceptance prerequisites.
  }
  if(customerCommands.includes(operation)){
    if(item.operation==='DerivedSalesCreate')return !deps.verifiedTarget || !target || item.target===target;
    if(salesCommands.includes(item.operation) || executionCommands.includes(item.operation))return !deps.verifiedTarget || item.customerOrderId===undefined || item.customerOrderId===target;
    if(item.operation==='DirectSalesCreate' || item.operation==='ReservationPolicy')return !deps.verifiedTarget;
  }
  if(item.operation==='SalesPrice' && ['SalesPrice','SalesCommit','FulfillmentPlan'].includes(operation))return !target || item.target===target;
  if(item.operation==='FulfillmentDestination' && ['FulfillmentDestination','StockDeparture','SuccessfulDelivery'].includes(operation))return !target || item.target===target;
  // Inventory, workflow, cross-owner and other unclassified writes require
  // evidence of independence, including shared resource and prerequisite effects.
  return true;
}
export function isOperationBlocked(scope:PendingScope,operation:PendingOperation,target:string,deps:OperationDependencies={}):boolean {
  if(!target && operation!=='CO-create' && operation!=='DirectSalesCreate')return true;
  try {return listPending(scope).some(item=>{
    return conflictsWithPending(item,operation,target,deps);
  });}catch{return true;}
}
export function hasAnyPending():boolean {try{if(localStorage.getItem(legacyKey)!==null)return true;return all().some(x=>x.state!=='Resolved');}catch{return true;}}
