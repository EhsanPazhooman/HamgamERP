import {useEffect,useRef,useState} from 'react';
import {recoveryDecimal,recoveryFingerprint,useWorkflow,type WorkflowPending,type StoredWorkflowPending} from './workflow';
import {listPending,registerPending,resolvePending,clearResolved,isOperationBlocked,type PendingOperation} from './PendingOperationRegistryV2';
import {WorkflowBlockers} from './WorkflowBlockers';
import {OrderReadClient} from './order-read-client';
import {usePendingSelection} from './usePendingSelection';
import {planFingerprint,type PlanEvidence} from './planRecoveryEvidence';
import {OrderReferenceSelector,type OrderReference} from './OrderReferenceSelector';
import {MasterReferenceSelector} from './MasterReferenceSelector';
import {RelationshipSelector} from './RelationshipSelector';
import {UnitReferenceSelector} from './UnitReferenceSelector';
import './journey.css';

export type CheckpointAction = 'create'|'accept'|'derive'|'price'|'commit'|'plan'|'destination'|'depart'|'deliver';
type Fields = {relationship:string;customer:string;sales:string;fulfillment:string;line:string;sourceLine:string;product:string;warehouse:string;amount:string;uom:string;reservationId:string;reservedAmount:string;reservations:ReadonlyArray<{id:string;amount:string}>;price:string;currency:string;version:string;key:string;context:string;locality:string;address:string;receiver:string;occurredAt:string};
function moneyDecimal(value:string):string|null {const negative=value.startsWith('-');const unsigned=value.startsWith('-') || value.startsWith('+')?value.slice(1):value;const normalized=recoveryDecimal(unsigned);return normalized===null?null:negative && normalized!=='0'?`-${normalized}`:normalized;}
function deliveryInstant(value:string,strict:boolean):string|null {if(strict && !/^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d(?:\.\d{1,3})?(?:Z|[+-]\d\d:\d\d)$/i.test(value))return null;const d=new Date(value);return Number.isFinite(d.getTime())?d.toISOString():null;}
type DepartureEvidence={fulfillment:string;line:string;version:string;warehouse:string;amount:string;uom:string;occurrence:string;mapping:{id:string;amount:string;uom:string}[]};
async function departureFingerprint(x:DepartureEvidence):Promise<string>{const amount=typeof x?.amount==='string'?recoveryDecimal(x.amount):null;const time=typeof x?.occurrence==='string'?deliveryInstant(x.occurrence,false):null;if(!x || !x.fulfillment || !x.line || !x.version || !x.warehouse || !x.uom || !amount || !time || !Array.isArray(x.mapping))throw Error('Invalid departure');const mapping=x.mapping.map(m=>{const n=typeof m.amount==='string'?recoveryDecimal(m.amount):null;if(!m.id || !m.uom || !n)throw Error('Invalid mapping');return [m.id,n,m.uom];});return recoveryFingerprint([x.fulfillment,x.line,x.version,x.warehouse,amount,x.uom,time,mapping]);}
export type CheckpointCommandResult = {kind:'success';body:Record<string,unknown>} | {kind:'failure';code:string};
export interface CheckpointCommandService {
  enabled(action:CheckpointAction):boolean;
  execute(action:CheckpointAction,fields:Fields):Promise<CheckpointCommandResult>;
  recoverCreate?(fields:Fields):Promise<CheckpointCommandResult>;
  recoverAccept?(fields:Fields):Promise<CheckpointCommandResult>;
  recoverDerive?(fields:Fields):Promise<CheckpointCommandResult>;
  recoverCommit?(fields:Fields):Promise<CheckpointCommandResult>;
  recoverPlan?(fields:Fields):Promise<CheckpointCommandResult>;
  recoverDestination?(fields:Fields):Promise<CheckpointCommandResult>;
  recoverDeparture?(fields:Fields):Promise<CheckpointCommandResult>;
  recoverDelivery?(fields:Fields):Promise<CheckpointCommandResult>;
}
const actions:ReadonlyArray<[CheckpointAction,string]>=[['create','ایجاد سفارش مشتری'],['accept','پذیرش سفارش مشتری'],['derive','ایجاد سفارش فروش مشتق'],['price','ثبت قیمت خط فروش'],['commit','ثبت تعهد فروش'],['plan','برنامه‌ریزی اجرا'],['destination','ثبت مقصد'],['depart','ثبت خروج کالا'],['deliver','ثبت تحویل موفق']];
const fields:ReadonlyArray<[Exclude<keyof Fields,'reservations'>,string]>=[['relationship','رابطهٔ مشتری'],['customer','شناسهٔ سفارش مشتری'],['sales','شناسهٔ سفارش فروش'],['fulfillment','شناسهٔ اجرا'],['line','شناسهٔ خط'],['sourceLine','شناسهٔ خط فروش'],['product','شناسهٔ کالا'],['warehouse','شناسهٔ انبار'],['amount','مقدار'],['uom','واحد'],['reservationId','شناسهٔ رزرو'],['reservedAmount','مقدار مصرف رزرو'],['price','قیمت واحد'],['currency','ارز'],['version','نسخهٔ مورد انتظار'],['key','کلید فرمان'],['context','زمینهٔ مقصد'],['locality','شهر یا محدوده مقصد'],['address','نشانی کامل مقصد'],['receiver','دریافت‌کننده'],['occurredAt','زمان وقوع (ISO 8601)']];
type FieldName=Exclude<keyof Fields,'reservations'>;
const actionFields:Record<CheckpointAction,FieldName[]>={
  create:['relationship','line','product','amount','uom','key'],
  accept:['customer','version','key'],derive:['customer','version','key'],
  price:['sales','sourceLine','price','currency','version','key'],commit:['sales','version','key'],
  plan:['sales','warehouse','line','sourceLine','amount','uom','version','key'],
  destination:['fulfillment','context','locality','address','version','key'],
  depart:['fulfillment','warehouse','line','amount','uom','reservationId','reservedAmount','occurredAt','version','key'],
  deliver:['fulfillment','receiver','occurredAt','version','key']
};
const actionHelp:Record<CheckpointAction,string>={
  create:'سفارش مشتری را با رابطه و خط مورد نظر ثبت کنید. پذیرش در مرحله‌ای جداگانه انجام می‌شود.',
  accept:'سفارش مشتری را بررسی و پذیرش کنید؛ این اقدام سفارش فروش ایجاد نمی‌کند.',
  derive:'از سفارش مشتری پذیرفته‌شده، پیش‌نویس فروش ایجاد کنید. قیمت و تعهد جداگانه ثبت می‌شوند.',
  price:'قیمت و ارز خط فروش را در پیش‌نویس ثبت کنید.',commit:'پیش از تعهد، خطوط، قیمت و موانع اعلام‌شده را بررسی کنید.',
  plan:'برای تعهد فروش، اجرا و مقدار تخصیص را ثبت کنید. برنامه‌ریزی به معنی خروج کالا نیست.',
  destination:'مقصد اجرای انتخاب‌شده را ثبت کنید.',depart:'مقدار خروج و در صورت نیاز، رزروهای مصرف‌شده را مشخص کنید.',
  deliver:'پس از خروج کامل، دریافت‌کننده و زمان تحویل را ثبت کنید. ارسال جداگانه اختیاری است.'
};
const suggestedAction:Partial<Record<CheckpointAction,CheckpointAction>>={create:'accept',accept:'derive',derive:'price',price:'commit',commit:'plan',plan:'destination'};
const actionErrors:Record<string,string>={InvalidInput:'اطلاعات واردشده معتبر نیست؛ فیلدها را بررسی کنید.',BusinessPrecondition:'شرایط لازم برای این اقدام برقرار نیست. موانع نمایش‌داده‌شده را بررسی کنید.',BusinessRuleViolation:'این درخواست با شرایط سفارش سازگار نیست.',Unauthorized:'مجوز این اقدام در دسترس نیست.',NotFound:'مرجع مورد نظر یافت نشد.',StaleConflict:'اطلاعات تغییر کرده است؛ نسخه جاری را دوباره بخوانید و درخواست را بررسی کنید.',IdempotencyConflict:'این درخواست نیازمند بررسی و بازیابی نتیجه قبلی است.',TechnicalFailure:'ارتباط با خدمت در دسترس نیست.',UnknownOutcome:'نتیجه درخواست مشخص نیست؛ ابتدا نتیجه اصلی را بازیابی کنید.'};
function JourneyResult({value}:{value:string}) {
  let data:Record<string,unknown>|null=null;
  try {const parsed:unknown=JSON.parse(value);if(parsed && typeof parsed==='object' && !Array.isArray(parsed))data=parsed as Record<string,unknown>;}catch{/* Most results are already user-facing messages. */}
  if(!data){const failure=value.match(/^عملیات انجام نشد یا نتیجه قابل تأیید نیست: (.+)$/);return <p role="status" className="journey-result-message">{failure?(actionErrors[failure[1]] ?? value):value}</p>;}
  return <div role="status" className="journey-result"><strong>نتیجه ثبت شد</strong>{typeof data.number==='string' && <p>شماره: <bdi dir="ltr">{data.number}</bdi></p>}<details><summary>جزئیات مرجع و نتیجه</summary><pre dir="auto">{value}</pre></details></div>;
}
const initial={...Object.fromEntries(fields.map(([name])=>[name,''])),reservations:[]} as unknown as Fields;
function validDerivation(value:Record<string,unknown>,customer:string):boolean {
  const lines=value.lines;
  return value.sourceOrderId===customer && Array.isArray(lines) && lines.length>0 && !lines.some(l=>!l || typeof l.lineId!=='string' || !l.lineId || typeof l.sourceLineId!=='string' || !l.sourceLineId || typeof l.productId!=='string' || !l.productId || !l.quantity || typeof l.quantity.amount!=='string' || !/^(0|[1-9]\d*)(\.\d+)?$/.test(l.quantity.amount) || !/[1-9]/.test(l.quantity.amount) || typeof l.quantity.uom!=='string' || !l.quantity.uom) &&
    new Set(lines.map(l=>l.lineId)).size===lines.length && new Set(lines.map(l=>l.sourceLineId)).size===lines.length;
}
function validPlan(value:Record<string,unknown>,fields:Fields):boolean {
  const lines=value.lines;
  const decimal=(input:string)=>{ if(!/^\d+(\.\d+)?$/.test(input)) return null; const [whole,fraction='']=input.split('.'); return `${whole.replace(/^0+(?=\d)/,'')}.${fraction.replace(/0+$/,'')}`; };
  return value.salesOrderId===fields.sales && value.warehouseId===fields.warehouse && Array.isArray(lines) && lines.length===1 &&
    lines[0]?.lineId===fields.line && lines[0]?.salesOrderLineId===fields.sourceLine && lines[0]?.quantity?.uom===fields.uom &&
    typeof lines[0]?.quantity?.amount==='string' && decimal(fields.amount)!==null && decimal(lines[0].quantity.amount)===decimal(fields.amount);
}

// This transport never supplies Actor or Company and never retries a material command.
// Availability is an explicit host-provided capability; the server remains authoritative.
export class CheckpointHttpCommands implements CheckpointCommandService {
  constructor(private readonly send:(path:string,init:RequestInit)=>Promise<Response>,private readonly available:ReadonlySet<CheckpointAction>) {}
  static async fromAuthorizedHost(send:(path:string,init:RequestInit)=>Promise<Response>):Promise<CheckpointHttpCommands> {
    try {
      const response=await send('/candidate/checkpoint/capabilities',{method:'GET',cache:'no-store'});
      if(response.ok) {
        const body=await response.json() as {actions?:unknown};
        if(Array.isArray(body?.actions) && body.actions.every(a=>typeof a==='string')) {
          const known=new Set<string>(actions.map(([action])=>action));
          return new CheckpointHttpCommands(send,new Set<CheckpointAction>(body.actions.filter((a:string)=>known.has(a)) as CheckpointAction[]));
        }
      }
    } catch { /* An unavailable capability source grants nothing. */ }
    return new CheckpointHttpCommands(send,new Set<CheckpointAction>());
  }
  enabled(action:CheckpointAction) { return this.available.has(action); }
  async recoverCreate(f:Fields):Promise<CheckpointCommandResult> {
    if(!this.enabled('create')) return {kind:'failure',code:'Unavailable'};
    try {
      const response=await this.send('/candidate/checkpoint/customer-orders/recover-create',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({relationshipId:f.relationship,idempotencyKey:f.key,lines:[{lineId:f.line,productOrSalesLineId:f.product,amount:f.amount,uom:f.uom}]})});
      const value=await response.json().catch(()=>null) as Record<string,unknown>|null;
      if(response.ok && value && ['id','number','version'].every(name=>typeof value[name]==='string' && (value[name] as string).trim()) && value.replayed===true) return {kind:'success',body:value};
      return {kind:'failure',code:typeof value?.code==='string'?value.code:response.status===403?'Unauthorized':'UnknownOutcome'};
    } catch { return {kind:'failure',code:'UnknownOutcome'}; }
  }
  async recoverDerive(f:Fields):Promise<CheckpointCommandResult> {
    if(!this.enabled('derive')) return {kind:'failure',code:'Unavailable'};
    try {
      const response=await this.send(`/candidate/checkpoint/customer-orders/${encodeURIComponent(f.customer)}/recover-derivation`,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({expectedVersion:f.version,idempotencyKey:f.key})});
      const value=await response.json().catch(()=>null) as Record<string,unknown>|null;
      if(response.ok && value && value.replayed===true && ['id','number','version'].every(name=>typeof value[name]==='string' && (value[name] as string).trim()) && validDerivation(value,f.customer)) return {kind:'success',body:value};
      return {kind:'failure',code:typeof value?.code==='string'?value.code:response.status===403?'Unauthorized':'UnknownOutcome'};
    } catch { return {kind:'failure',code:'UnknownOutcome'}; }
  }
  async recoverAccept(f:Fields):Promise<CheckpointCommandResult> {
    if(!this.enabled('accept')) return {kind:'failure',code:'Unavailable'};
    try {
      const response=await this.send(`/candidate/checkpoint/customer-orders/${encodeURIComponent(f.customer)}/recover-acceptance`,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({expectedVersion:f.version,idempotencyKey:f.key})});
      const value=await response.json().catch(()=>null) as Record<string,unknown>|null;
      if(response.ok && value && value.replayed===true && value.id===f.customer && typeof value.version==='string' && value.version.trim()) return {kind:'success',body:value};
      return {kind:'failure',code:typeof value?.code==='string'?value.code:response.status===403?'Unauthorized':'UnknownOutcome'};
    } catch { return {kind:'failure',code:'UnknownOutcome'}; }
  }
  async recoverCommit(f:Fields):Promise<CheckpointCommandResult> {
    if(!this.enabled('commit')) return {kind:'failure',code:'Unavailable'};
    try {
      const response=await this.send(`/candidate/checkpoint/sales-orders/${encodeURIComponent(f.sales)}/recover-commit`,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({expectedVersion:f.version,idempotencyKey:f.key})});
      const value=await response.json().catch(()=>null) as Record<string,unknown>|null;
      if(response.ok && value && value.replayed===true && value.id===f.sales && typeof value.version==='string' && value.version.trim()) return {kind:'success',body:value};
      return {kind:'failure',code:typeof value?.code==='string'?value.code:response.status===403?'Unauthorized':'UnknownOutcome'};
    } catch { return {kind:'failure',code:'UnknownOutcome'}; }
  }
  async recoverPlan(f:Fields):Promise<CheckpointCommandResult> {
    if(!this.enabled('plan')) return {kind:'failure',code:'Unavailable'};
    try {
      const response=await this.send('/candidate/checkpoint/fulfillments/recover-create',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({salesOrderId:f.sales,expectedVersion:f.version,warehouseId:f.warehouse,requestKey:f.key,lines:[{lineId:f.line,productOrSalesLineId:f.sourceLine,amount:f.amount,uom:f.uom}]})});
      const value=await response.json().catch(()=>null) as Record<string,unknown>|null;
      if(response.ok && value && ['id','number','version'].every(name=>typeof value[name]==='string' && (value[name] as string).trim()) && validPlan(value,f)) return {kind:'success',body:value};
      return {kind:'failure',code:typeof value?.code==='string'?value.code:response.status===403?'Unauthorized':'UnknownOutcome'};
    } catch { return {kind:'failure',code:'UnknownOutcome'}; }
  }
  async recoverDestination(f:Fields):Promise<CheckpointCommandResult> {
    if(!this.enabled('destination')) return {kind:'failure',code:'Unavailable'};
    try {
      const response=await this.send(`/candidate/checkpoint/fulfillments/${encodeURIComponent(f.fulfillment)}/recover-destination`,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({expectedVersion:f.version,context:f.context,locality:f.locality,fullAddress:f.address})});
      const value=await response.json().catch(()=>null) as Record<string,unknown>|null;
      if(response.ok && value && value.id===f.fulfillment && typeof value.version==='string' && value.version.trim()) return {kind:'success',body:value};
      return {kind:'failure',code:typeof value?.code==='string'?value.code:response.status===403?'Unauthorized':'UnknownOutcome'};
    } catch { return {kind:'failure',code:'UnknownOutcome'}; }
  }
  private departureBody(f:Fields) { const all=[...(f.reservations ?? []),...(f.reservationId?[{id:f.reservationId,amount:f.reservedAmount}]:[])]; return {expectedVersion:f.version,idempotencyKey:f.key,lineId:f.line,warehouseId:f.warehouse,amount:f.amount,uom:f.uom,occurredAt:f.occurredAt,reservations:all.map(x=>({reservationId:x.id,amount:x.amount,uom:f.uom}))}; }
  async recoverDeparture(f:Fields):Promise<CheckpointCommandResult> {
    if(!this.enabled('depart')) return {kind:'failure',code:'Unavailable'};
    try {
      const response=await this.send(`/candidate/checkpoint/fulfillments/${encodeURIComponent(f.fulfillment)}/recover-departure`,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(this.departureBody(f))});
      const value=await response.json().catch(()=>null) as Record<string,unknown>|null;
      if(response.ok && value && value.replayed===true && value.fulfillmentId===f.fulfillment && value.lineId===f.line && typeof value.id==='string' && value.id && typeof value.version==='string' && value.version) return {kind:'success',body:value};
      return {kind:'failure',code:typeof value?.code==='string'?value.code:response.status===403?'Unauthorized':'UnknownOutcome'};
    } catch { return {kind:'failure',code:'UnknownOutcome'}; }
  }
  async recoverDelivery(f:Fields):Promise<CheckpointCommandResult> {
    if(!this.enabled('deliver')) return {kind:'failure',code:'Unavailable'};
    try {
      const response=await this.send(`/candidate/checkpoint/fulfillments/${encodeURIComponent(f.fulfillment)}/recover-delivery`,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({expectedVersion:f.version,idempotencyKey:f.key,receiver:f.receiver,occurredAt:f.occurredAt})});
      const value=await response.json().catch(()=>null) as Record<string,unknown>|null;
      if(response.ok && value && value.replayed===true && ['deliveryId','documentId','number','version'].every(name=>typeof value[name]==='string' && (value[name] as string).trim())) return {kind:'success',body:{...value,id:value.deliveryId}};
      return {kind:'failure',code:typeof value?.code==='string'?value.code:response.status===403?'Unauthorized':'UnknownOutcome'};
    } catch { return {kind:'failure',code:'UnknownOutcome'}; }
  }
  async execute(action:CheckpointAction,f:Fields):Promise<CheckpointCommandResult> {
    if(!this.enabled(action)) return {kind:'failure',code:'Unavailable'};
    const version={expectedVersion:f.version,idempotencyKey:f.key};
    const line={lineId:f.line,productOrSalesLineId:action==='create'?f.product:f.sourceLine,amount:f.amount,uom:f.uom};
    const routes:Record<CheckpointAction,[string,object]>={
      create:['customer-orders',{relationshipId:f.relationship,idempotencyKey:f.key,lines:[line]}],
      accept:[`customer-orders/${encodeURIComponent(f.customer)}/accept`,version],derive:[`customer-orders/${encodeURIComponent(f.customer)}/derive-sales-order`,version],
      price:[`sales-orders/${encodeURIComponent(f.sales)}/line-price-correlated`,{expectedVersion:f.version,idempotencyKey:f.key,lineId:f.sourceLine,amount:f.price||null,currency:f.currency||null}],
      commit:[`sales-orders/${encodeURIComponent(f.sales)}/commit`,version],plan:['fulfillments',{salesOrderId:f.sales,expectedVersion:f.version,warehouseId:f.warehouse,requestKey:f.key,lines:[line]}],
      destination:[`fulfillments/${encodeURIComponent(f.fulfillment)}/destination-correlated`,{expectedVersion:f.version,idempotencyKey:f.key,context:f.context,locality:f.locality,fullAddress:f.address}],
      depart:[`fulfillments/${encodeURIComponent(f.fulfillment)}/departures`,this.departureBody(f)],
      deliver:[`fulfillments/${encodeURIComponent(f.fulfillment)}/delivery`,{...version,receiver:f.receiver,occurredAt:f.occurredAt}]};
    try {
      const [path,body]=routes[action]; const response=await this.send(`/candidate/checkpoint/${path}`,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body)});
      const value=await response.json().catch(()=>null) as Record<string,unknown>|null;
      if(response.ok && value && typeof value==='object') {
        const required=action==='deliver'?['deliveryId','documentId','number','version']:action==='create' || action==='derive' || action==='plan'?['id','number','version']:['id','version'];
        const validFields=required.every(name=>typeof value[name]==='string' && (value[name] as string).trim());
        if((action==='accept' && value.id!==f.customer) || ((action==='price' || action==='commit') && value.id!==f.sales) || (action==='destination' && value.id!==f.fulfillment)) return {kind:'failure',code:'UnknownOutcome'};
        if(action==='derive' && !validDerivation(value,f.customer)) return {kind:'failure',code:'UnknownOutcome'};
        if(action==='plan' && !validPlan(value,f)) return {kind:'failure',code:'UnknownOutcome'};
        if(validFields) return {kind:'success',body:value};
        return {kind:'failure',code:'UnknownOutcome'};
      }
      return {kind:'failure',code:typeof value?.code==='string'?value.code:response.status===403?'Unauthorized':'UnknownOutcome'};
    } catch { return {kind:'failure',code:'UnknownOutcome'}; }
  }
}

export function CheckpointCommands({commands,onDocument,onOpenDocument,directDraft,send}:{commands?:CheckpointCommandService;onDocument?:(id:string)=>void;onOpenDocument?:(id:string)=>void;directDraft?:{id:string;version:string}|null;send?:(path:string,init:RequestInit)=>Promise<Response>}) {
  const workflow=useWorkflow();
  const [action,setAction]=useState<CheckpointAction>('create'); const [review,setReview]=useState(false); const [reviewedValues,setReviewedValues]=useState(''); const [suggested,setSuggested]=useState<CheckpointAction|null>(null);
  const [lookupGrants,setLookupGrants]=useState<Set<string>>(new Set()); const [lookupBusy,setLookupBusy]=useState(false); const [lookupError,setLookupError]=useState('');
  const [sourceLines,setSourceLines]=useState<{orderId:string;version:string;lines:ReadonlyArray<{lineId:string;productId:string;quantity:{amount:string;uom:string}}> }|null>(null);
  const [values,setValues]=useState<Fields>(initial); const [pending,setPending]=useState(false); const [result,setResult]=useState(''); const [uncertain,setUncertain]=useState(false);
  const pendingRef=useRef(false); const uncertainRef=useRef(false); const recoveryRequest=useRef<Fields|null>(null); const recoveryAction=useRef<'create'|'accept'|'derive'|'price'|'commit'|'plan'|'destination'|'depart'|'deliver'|null>(null);
  const durablePrice=useRef<StoredWorkflowPending|null>(null);const durableDestination=useRef<StoredWorkflowPending|null>(null);const durableCreate=useRef<StoredWorkflowPending|null>(null);const durableAccept=useRef<StoredWorkflowPending|null>(null);const durableDerive=useRef<StoredWorkflowPending|null>(null);const durableCommit=useRef<StoredWorkflowPending|null>(null);const durablePlan=useRef<StoredWorkflowPending|null>(null);const durableDeparture=useRef<StoredWorkflowPending|null>(null);const durableDelivery=useRef<StoredWorkflowPending|null>(null);const [scope,setScope]=useState<{companyId:string;actorId:string}|null>(null);
  useEffect(()=>{if(!send)return;let active=true;void send('/candidate/checkpoint/capabilities',{method:'GET',cache:'no-store'}).then(r=>r.ok?r.json():null).then(v=>{if(active && Array.isArray(v?.actions))setLookupGrants(new Set(v.actions.filter((x:unknown):x is string=>typeof x==='string')));}).catch(()=>{});return ()=>{active=false;};},[send]);
  usePendingSelection(scope,['CO-create','CO-accept','DerivedSalesCreate','SalesCommit','StockDeparture','SuccessfulDelivery','FulfillmentDestination','SalesPrice'],saved=>{if(pendingRef.current)return false;durablePrice.current=saved.operation==='SalesPrice'?saved:null;durableDestination.current=saved.operation==='FulfillmentDestination'?saved:null;durableCreate.current=saved.operation==='CO-create'?saved:null;durableAccept.current=saved.operation==='CO-accept'?saved:null;durableDerive.current=saved.operation==='DerivedSalesCreate'?saved:null;durableCommit.current=saved.operation==='SalesCommit'?saved:null;durableDeparture.current=saved.operation==='StockDeparture'?saved:null;durableDelivery.current=saved.operation==='SuccessfulDelivery'?saved:null;recoveryAction.current=saved.operation==='SalesPrice'?'price':saved.operation==='FulfillmentDestination'?'destination':saved.operation==='CO-create'?'create':saved.operation==='CO-accept'?'accept':saved.operation==='DerivedSalesCreate'?'derive':saved.operation==='SalesCommit'?'commit':saved.operation==='StockDeparture'?'depart':'deliver';recoveryRequest.current=null;uncertainRef.current=true;setUncertain(true);workflow?.setUncertain('checkpoint');setResult('درخواست انتخاب شد؛ نتیجه اصلی را بازیابی کنید.');return true;},'checkpoint-recovery');
  useEffect(()=>{if(!send)return;let active=true;void send('/candidate/checkpoint/capabilities',{method:'GET',cache:'no-store'}).then(r=>r.ok?r.json():null).then(v=>{if(!active || typeof v?.companyId!=='string' || !v.companyId || typeof v?.actorId!=='string' || !v.actorId)return;setScope({companyId:v.companyId,actorId:v.actorId});try{const saved=listPending({companyId:v.companyId,actorId:v.actorId}).find(x=>x.operation==='CO-create' || x.operation==='CO-accept' || x.operation==='DerivedSalesCreate' || x.operation==='SalesCommit' || x.operation==='StockDeparture' || x.operation==='SuccessfulDelivery' || x.operation==='FulfillmentDestination' || x.operation==='SalesPrice');if(saved){if(saved.operation==='SalesPrice')durablePrice.current=saved;else if(saved.operation==='FulfillmentDestination')durableDestination.current=saved;else if(saved.operation==='CO-create')durableCreate.current=saved;else if(saved.operation==='CO-accept')durableAccept.current=saved;else if(saved.operation==='DerivedSalesCreate')durableDerive.current=saved;else if(saved.operation==='SalesCommit')durableCommit.current=saved;else if(saved.operation==='StockDeparture')durableDeparture.current=saved;else durableDelivery.current=saved;recoveryAction.current=saved.operation==='SalesPrice'?'price':saved.operation==='FulfillmentDestination'?'destination':saved.operation==='CO-create'?'create':saved.operation==='CO-accept'?'accept':saved.operation==='DerivedSalesCreate'?'derive':saved.operation==='SalesCommit'?'commit':saved.operation==='StockDeparture'?'depart':'deliver';uncertainRef.current=true;setUncertain(true);setResult('نتیجه سفارش پیشین را بازیابی کنید.');}}catch{workflow?.setUncertain('checkpoint');setResult('اطلاعات بازیابی قابل خواندن نیست.');}}).catch(()=>{});return ()=>{active=false;};},[send]);
  useEffect(()=>{if(directDraft && !uncertainRef.current && !pendingRef.current) setValues(current=>({...current,sales:directDraft.id,version:directDraft.version,customer:'',fulfillment:'',sourceLine:''}));},[directDraft]);
  useEffect(()=>{setSourceLines(null);const id=workflow?.current.salesId;const version=workflow?.current.salesVersion;if(!send || !scope || !id || workflow?.uncertain)return;let active=true;const abort=new AbortController();void new OrderReadClient(send,scope.companyId).sales(id,abort.signal).then(result=>{if(active && result.kind==='success' && (!version || result.value.version===version)){setSourceLines({orderId:id,version:result.value.version,lines:result.value.facts.lines});if(!version)workflow?.update({salesId:id,salesVersion:result.value.version});}}).catch(()=>{});return ()=>{active=false;abort.abort();};},[send,scope?.companyId,workflow?.current.salesId,workflow?.current.salesVersion,workflow?.uncertain]);
  useEffect(()=>{if(workflow?.current.fulfillmentId && !uncertainRef.current && !pendingRef.current) setValues(current=>({...current,fulfillment:workflow.current.fulfillmentId!,version:workflow.current.fulfillmentVersion ?? current.version,warehouse:workflow.current.warehouseId ?? current.warehouse,line:workflow.current.lineId ?? current.line,uom:workflow.current.uom ?? current.uom,reservationId:workflow.current.reservationId ?? current.reservationId}));},[workflow?.current.fulfillmentId,workflow?.current.fulfillmentVersion,workflow?.current.warehouseId,workflow?.current.lineId,workflow?.current.uom,workflow?.current.reservationId]);
  function publish(action:CheckpointAction,body:Record<string,unknown>) {
    if(!workflow || typeof body.version!=='string') return;
    if(action==='create' || action==='accept') workflow.update({customerId:String(body.id),customerVersion:body.version});
    if(action==='derive' || action==='price' || action==='commit') workflow.update({salesId:action==='derive'?String(body.id):values.sales,salesVersion:body.version});
    if(action==='plan') workflow.update({salesId:values.sales,fulfillmentId:String(body.id),fulfillmentVersion:body.version,warehouseId:values.warehouse,lineId:values.line,uom:values.uom});
    if(action==='destination' || action==='depart' || action==='deliver') workflow.update({fulfillmentId:values.fulfillment,fulfillmentVersion:body.version,departureId:action==='depart'?String(body.id):workflow.current.departureId,deliveryId:action==='deliver'?String(body.deliveryId):workflow.current.deliveryId,documentId:action==='deliver'?String(body.documentId):workflow.current.documentId});
  }
  // Permit only dependencies whose distinct object and version came from the
  // authenticated workflow. All unclassified or missing evidence stays locked.
  function pendingBlocks(action:CheckpointAction):boolean {
    if(!send)return !!workflow?.uncertain;
    if(workflow?.uncertain && workflow.uncertain!=='registry')return true;
    if(!scope)return true;
    try {if(listPending(scope).length===0)return !!workflow?.uncertain;}catch{return true;}
    if(!workflow || workflow.uncertain!=='registry' || workflow.current.companyId!==scope.companyId)return true;
    const operations:Partial<Record<CheckpointAction,PendingOperation>>={price:'SalesPrice',commit:'SalesCommit',plan:'FulfillmentPlan',destination:'FulfillmentDestination',depart:'StockDeparture',deliver:'SuccessfulDelivery'};
    const operation=operations[action];if(!operation)return true;
    const sales=action==='price' || action==='commit' || action==='plan';
    const target=sales?values.sales:values.fulfillment;const ownerId=sales?workflow.current.salesId:workflow.current.fulfillmentId;const ownerVersion=sales?workflow.current.salesVersion:workflow.current.fulfillmentVersion;
    if(!target || target!==ownerId || !values.version || values.version!==ownerVersion)return true;
    return isOperationBlocked(scope,operation,target);
  }
  async function run(action:CheckpointAction) {
    if(!commands?.enabled(action) || pendingRef.current || uncertainRef.current || pendingBlocks(action)) return;
    pendingRef.current=true;setPending(true);setResult('');setSuggested(null);
    recoveryAction.current=action==='create' || action==='accept' || action==='derive' || action==='price' || action==='commit' || action==='plan' || action==='destination' || action==='depart' || action==='deliver'?action:null;
    let request=values;
    try {
      if(action==='create' && send){const normalized=recoveryDecimal(values.amount);if(!scope || !normalized || !values.relationship) {recoveryRequest.current=null;recoveryAction.current=null;setResult('اطلاعات هویت یا درخواست برای بازیابی معتبر نیست.');return;}try{request={...values,key:crypto.randomUUID()};const saved:WorkflowPending={...scope,operation:'CO-create',key:request.key,target:values.relationship,submittedAt:new Date().toISOString(),contextIdentity:await recoveryFingerprint([values.relationship,values.line,values.product,normalized,values.uom])};durableCreate.current=registerPending(saved);workflow?.setUncertain('checkpoint');}catch{recoveryRequest.current=null;recoveryAction.current=null;setResult('ذخیره اطلاعات بازیابی ممکن نیست؛ درخواست ارسال نشد.');return;}}
      recoveryRequest.current=recoveryAction.current?{...request}:null;
      if(action==='accept' && send){if(!scope || !values.customer || !values.version || !values.key || values.key.length>200){recoveryRequest.current=null;recoveryAction.current=null;setResult('اطلاعات هویت یا درخواست برای بازیابی معتبر نیست.');return;}try{const saved:WorkflowPending={...scope,operation:'CO-accept',key:values.key,target:values.customer,expectedVersion:values.version,submittedAt:new Date().toISOString()};durableAccept.current=registerPending(saved);workflow?.setUncertain('checkpoint');}catch{recoveryRequest.current=null;recoveryAction.current=null;setResult('ذخیره اطلاعات بازیابی ممکن نیست؛ درخواست ارسال نشد.');return;}}
      if(action==='derive' && send){if(!scope || !values.customer || !values.version || !values.key || values.key.length>200){setResult('اطلاعات درخواست مشتق‌سازی معتبر نیست.');return;}try{durableDerive.current=registerPending({...scope,operation:'DerivedSalesCreate',key:values.key,target:values.customer,expectedVersion:values.version,submittedAt:new Date().toISOString(),contextIdentity:await recoveryFingerprint([values.customer,values.version])});workflow?.setUncertain('checkpoint');}catch{setResult('ذخیره اطلاعات بازیابی ممکن نیست؛ درخواست ارسال نشد.');return;}}
      if(action==='commit' && send){if(!scope || !values.sales || !values.version || !values.key || values.key.length>200){setResult('اطلاعات هویت یا درخواست تعهد معتبر نیست.');return;}try{const saved:WorkflowPending={...scope,operation:'SalesCommit',key:values.key,target:values.sales,expectedVersion:values.version,submittedAt:new Date().toISOString(),contextIdentity:await recoveryFingerprint([values.sales,values.version])};durableCommit.current=registerPending(saved);workflow?.setUncertain('checkpoint');}catch{setResult('ذخیره اطلاعات بازیابی ممکن نیست؛ درخواست ارسال نشد.');return;}}
      if(action==='plan' && send){if(!scope || !values.sales || !values.version || !values.key || values.key.length>200){setResult('اطلاعات درخواست برنامه‌ریزی معتبر نیست.');return;}try{const evidence:PlanEvidence={source:values.sales,version:values.version,warehouse:values.warehouse,lines:[{id:values.line,source:values.sourceLine,amount:values.amount,uom:values.uom}],destinationContext:null,destinationAddress:null};durablePlan.current=registerPending({...scope,operation:'FulfillmentPlan',target:values.sales,key:values.key,expectedVersion:values.version,submittedAt:new Date().toISOString(),contextIdentity:await planFingerprint(evidence)});workflow?.setUncertain('checkpoint');}catch{setResult('اطلاعات برنامه‌ریزی یا بازیابی معتبر نیست؛ درخواست ارسال نشد.');return;}}
      if(action==='deliver' && send){const time=deliveryInstant(values.occurredAt,true);if(!scope || !values.fulfillment || !values.version || !values.key || values.key.length>200 || !values.receiver || !time){setResult('اطلاعات تحویل یا زمان با منطقه زمانی و حداکثر سه رقم اعشار معتبر نیست.');return;}try{durableDelivery.current=registerPending({...scope,operation:'SuccessfulDelivery',key:values.key,target:values.fulfillment,expectedVersion:values.version,submittedAt:new Date().toISOString(),contextIdentity:await recoveryFingerprint([values.fulfillment,values.version,values.receiver,time])});workflow?.setUncertain('checkpoint');}catch{setResult('ذخیره اطلاعات بازیابی ممکن نیست؛ درخواست ارسال نشد.');return;}}
      if(action==='price' && send){const amount=values.price?moneyDecimal(values.price):null;if(!scope || !values.sales || !values.sourceLine || !values.version || !values.key || values.key.length>200 || (!!values.price!==!!values.currency) || (values.price && amount===null)){setResult('اطلاعات قیمت یا بازیابی معتبر نیست.');return;}try{durablePrice.current=registerPending({...scope,operation:'SalesPrice',target:values.sales,key:values.key,expectedVersion:values.version,submittedAt:new Date().toISOString(),contextIdentity:await recoveryFingerprint([values.sales,values.version,values.sourceLine,amount,values.currency||null])});workflow?.setUncertain('checkpoint');}catch{setResult('ذخیره اطلاعات بازیابی ممکن نیست.');return;}}
      if(action==='destination' && send){if(!scope || !values.fulfillment || !values.version || !values.key || values.key.length>200 || !values.context.trim() || !values.locality.trim() || !values.address.trim()){setResult('\u0627\u0637\u0644\u0627\u0639\u0627\u062a \u0645\u0642\u0635\u062f \u0645\u0639\u062a\u0628\u0631 \u0646\u06cc\u0633\u062a.');return;}try{durableDestination.current=registerPending({...scope,operation:'FulfillmentDestination',target:values.fulfillment,key:values.key,expectedVersion:values.version,submittedAt:new Date().toISOString(),contextIdentity:await recoveryFingerprint([values.fulfillment,values.version,values.context,values.locality,values.address])});workflow?.setUncertain('checkpoint');}catch{setResult('\u0630\u062e\u06cc\u0631\u0647 \u0627\u0637\u0644\u0627\u0639\u0627\u062a \u0628\u0627\u0632\u06cc\u0627\u0628\u06cc \u0645\u0645\u06a9\u0646 \u0646\u06cc\u0633\u062a.');return;}}
      if(action==='depart' && send){const time=deliveryInstant(values.occurredAt,true);if(!scope || !values.fulfillment || !values.version || !values.key || values.key.length>200 || !time){setResult('اطلاعات خروج یا زمان با منطقه زمانی معتبر نیست.');return;}try{const mapping=[...values.reservations,...(values.reservationId?[{id:values.reservationId,amount:values.reservedAmount}]:[])].map(x=>({...x,uom:values.uom}));const evidence:DepartureEvidence={fulfillment:values.fulfillment,line:values.line,version:values.version,warehouse:values.warehouse,amount:values.amount,uom:values.uom,occurrence:time,mapping};durableDeparture.current=registerPending({...scope,operation:'StockDeparture',key:values.key,target:values.fulfillment,expectedVersion:values.version,submittedAt:new Date().toISOString(),contextIdentity:await departureFingerprint(evidence)});workflow?.setUncertain('checkpoint');}catch{setResult('اطلاعات خروج یا بازیابی معتبر نیست؛ درخواست ارسال نشد.');return;}}
      const outcome=await commands.execute(action,request);
      if(outcome.kind==='success') {
        const body=outcome.body;
        if(action==='price' && durablePrice.current){await finishPrice(durablePrice.current);setSuggested(suggestedAction[action] ?? null);return;}
        if(action==='destination' && durableDestination.current){await finishDestination(durableDestination.current);return;}
        if(action==='deliver' && durableDelivery.current){await finishDelivery(durableDelivery.current);return;}
        if(action==='depart' && durableDeparture.current){await finishDeparture(durableDeparture.current);return;}
        if(action==='plan' && durablePlan.current){await finishPlan(durablePlan.current);setSuggested(suggestedAction[action] ?? null);return;}
        if(action==='accept' && durableAccept.current && ((body.acceptance as {actorId?:unknown}|undefined)?.actorId!==durableAccept.current.actorId || body.id!==durableAccept.current.target)){uncertainRef.current=true;setUncertain(true);workflow?.setUncertain('checkpoint');setResult('نتیجه پذیرش قابل تأیید نیست.');return;}
        if(action==='commit' && durableCommit.current && ((body.commitment as {actorId?:unknown}|undefined)?.actorId!==durableCommit.current.actorId || body.id!==durableCommit.current.target)){uncertainRef.current=true;setUncertain(true);workflow?.setUncertain('checkpoint');setResult('نتیجه تعهد قابل تأیید نیست.');return;}
        if(typeof body.version!=='string' || !body.version.trim() || (['create','derive','plan'].includes(action) && (typeof body.id!=='string' || !body.id.trim())) || (action==='deliver' && (typeof body.documentId!=='string' || !body.documentId.trim()))) { uncertainRef.current=true;setUncertain(true);workflow?.setUncertain('checkpoint');setResult('نتیجه قابل تأیید نیست؛ بازیابی لازم است.');return; }
        setValues(current=>{
          const next={...current,version:body.version as string,key:''};
          if(action==='create' && typeof body.id==='string') { next.customer=body.id;next.sales='';next.fulfillment='';next.sourceLine=''; }
          if(action==='derive' && typeof body.id==='string') { next.sales=body.id;next.fulfillment='';next.line=''; const lines=body.lines;next.sourceLine=Array.isArray(lines) && lines.length===1 && typeof lines[0]?.lineId==='string'?lines[0].lineId:''; }
          if(action==='plan' && typeof body.id==='string') next.fulfillment=body.id;
          return next;
        });
        publish(action,body); if(action==='deliver') onDocument?.(body.documentId as string);
        if(action==='create' && durableCreate.current){resolvePending(durableCreate.current!,durableCreate.current!.recordId);clearResolved(durableCreate.current!,durableCreate.current!.recordId);durableCreate.current=null;workflow?.setUncertain(null);}
        if(action==='accept' && durableAccept.current){resolvePending(durableAccept.current!,durableAccept.current!.recordId);clearResolved(durableAccept.current!,durableAccept.current!.recordId);durableAccept.current=null;workflow?.setUncertain(null);}
        if(action==='derive' && durableDerive.current){resolvePending(durableDerive.current,durableDerive.current.recordId);clearResolved(durableDerive.current,durableDerive.current.recordId);durableDerive.current=null;workflow?.setUncertain(null);}
        if(action==='commit' && durableCommit.current){resolvePending(durableCommit.current,durableCommit.current.recordId);clearResolved(durableCommit.current,durableCommit.current.recordId);durableCommit.current=null;workflow?.setUncertain(null);}
        recoveryRequest.current=null;recoveryAction.current=null;
        setResult(JSON.stringify(body));setSuggested(suggestedAction[action] ?? null);
      }
      else { if(outcome.code==='UnknownOutcome' || outcome.code==='TechnicalFailure' || ((action==='create' && durableCreate.current || action==='accept' && durableAccept.current || action==='derive' && durableDerive.current || action==='commit' && durableCommit.current || action==='plan' && durablePlan.current || action==='depart' && durableDeparture.current || action==='deliver' && durableDelivery.current || action==='destination' && durableDestination.current || action==='price' && durablePrice.current) && (outcome.code==='IdempotencyConflict' || outcome.code==='LegacyRecoveryUnavailable' || outcome.code==='InProgress'))){uncertainRef.current=true;setUncertain(true);workflow?.setUncertain('checkpoint');} else if(action==='create' && durableCreate.current || action==='accept' && durableAccept.current || action==='derive' && durableDerive.current || action==='commit' && durableCommit.current || action==='plan' && durablePlan.current || action==='depart' && durableDeparture.current || action==='deliver' && durableDelivery.current || action==='destination' && durableDestination.current || action==='price' && durablePrice.current){const saved=durableCreate.current ?? durableAccept.current ?? durableDerive.current ?? durableCommit.current ?? durablePlan.current ?? durableDeparture.current ?? durableDelivery.current ?? durableDestination.current ?? durablePrice.current;if(saved){resolvePending(saved,saved.recordId);clearResolved(saved,saved.recordId);}durableCreate.current=null;durableAccept.current=null;durableDerive.current=null;durableCommit.current=null;durablePlan.current=null;durableDeparture.current=null;durableDelivery.current=null;durableDestination.current=null;durablePrice.current=null;workflow?.setUncertain(null);} setResult(`عملیات انجام نشد یا نتیجه قابل تأیید نیست: ${outcome.code}`); }
    } catch { uncertainRef.current=true;setUncertain(true);workflow?.setUncertain('checkpoint');setResult('نتیجه نامشخص است؛ تا بازیابی نتیجه فرمان دیگری ارسال نکنید.'); } finally { pendingRef.current=false;setPending(false); }
  }
  async function finishPlan(saved:StoredWorkflowPending) {
    if(!send || !scope || saved.operation!=='FulfillmentPlan' || saved.companyId!==scope.companyId || saved.actorId!==scope.actorId || !saved.expectedVersion)throw Error('Invalid scope');
    const response=await send(`/candidate/checkpoint/sales-orders/${encodeURIComponent(saved.target)}/recover-fulfillment-key`,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({idempotencyKey:saved.key})});const value=await response.json().catch(()=>null);const original=value?.originalRequest as PlanEvidence|undefined;const plan=value?.plan;
    if(!response.ok || value?.replayed!==true || !original || original.source!==saved.target || original.version!==saved.expectedVersion || await planFingerprint(original)!==saved.contextIdentity || !plan || typeof plan.id!=='string' || !plan.id || typeof plan.version!=='string' || !plan.version || plan.salesOrderId!==saved.target || plan.warehouseId!==original.warehouse || !Array.isArray(plan.lines) || plan.lines.length!==original.lines.length || !original.lines.every(x=>plan.lines.some((y:{lineId?:string;salesOrderLineId?:string;quantity?:{amount?:string;uom?:string}})=>y.lineId===x.id && y.salesOrderLineId===x.source && y.quantity?.uom===x.uom && typeof y.quantity.amount==='string' && recoveryDecimal(y.quantity.amount)===recoveryDecimal(x.amount))))throw Error('Invalid plan outcome');
    let currentVersion:string|undefined;try{const r=await send(`/candidate/checkpoint/sales-orders/${encodeURIComponent(saved.target)}/fulfillment-progress`,{method:'GET',cache:'no-store'});const current=await r.json();if(r.ok && current?.salesOrderId===saved.target && Array.isArray(current.fulfillments)){const found=current.fulfillments.find((x:{id?:string})=>x.id===plan.id);if(found && typeof found.version==='string')currentVersion=found.version;}}catch{/* Do not substitute an original version for current state. */}
    resolvePending(saved,saved.recordId);clearResolved(saved,saved.recordId);durablePlan.current=null;recoveryRequest.current=null;recoveryAction.current=null;uncertainRef.current=false;setUncertain(false);workflow?.setUncertain(null);setValues(old=>({...old,sales:saved.target,fulfillment:plan.id,version:currentVersion ?? '',key:''}));workflow?.update({salesId:saved.target,fulfillmentId:plan.id,fulfillmentVersion:currentVersion,warehouseId:plan.warehouseId,lineId:original.lines.length===1?original.lines[0].id:undefined,uom:original.lines.length===1?original.lines[0].uom:undefined});setResult(currentVersion?'نتیجه برنامه‌ریزی و نسخه جاری بازیابی شد.':'نتیجه برنامه‌ریزی بازیابی شد؛ نسخه جاری اجرا را دوباره بخوانید.');
  }
  async function finishDeparture(saved:StoredWorkflowPending) {
    if(!send || !scope || saved.operation!=='StockDeparture' || saved.companyId!==scope.companyId || saved.actorId!==scope.actorId || !saved.expectedVersion)throw Error('Invalid scope');
    const response=await send(`/candidate/checkpoint/fulfillments/${encodeURIComponent(saved.target)}/recover-departure-key`,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({idempotencyKey:saved.key})});const value=await response.json().catch(()=>null);const original=value?.originalRequest as DepartureEvidence|undefined;const fact=value?.departure;
    if(!response.ok || value?.replayed!==true || !original || original.fulfillment!==saved.target || original.version!==saved.expectedVersion || await departureFingerprint(original)!==saved.contextIdentity || !fact || fact.replayed!==true || !fact.id || !fact.version || fact.fulfillmentId!==saved.target || fact.actorId!==saved.actorId || fact.lineId!==original.line || fact.warehouseId!==original.warehouse || fact.quantity?.uom!==original.uom || recoveryDecimal(fact.quantity?.amount ?? '')!==recoveryDecimal(original.amount) || deliveryInstant(fact.occurredAt,false)!==deliveryInstant(original.occurrence,false))throw Error('Invalid departure outcome');
    resolvePending(saved,saved.recordId);clearResolved(saved,saved.recordId);durableDeparture.current=null;recoveryRequest.current=null;recoveryAction.current=null;uncertainRef.current=false;setUncertain(false);workflow?.setUncertain(null);setValues(old=>({...old,fulfillment:saved.target,line:fact.lineId,warehouse:fact.warehouseId,uom:fact.quantity.uom,version:'',key:''}));workflow?.update({fulfillmentId:saved.target,fulfillmentVersion:undefined,departureId:fact.id,lineId:fact.lineId,warehouseId:fact.warehouseId,uom:fact.quantity.uom});setResult('نتیجه اصلی خروج بازیابی شد؛ نسخه جاری اجرا را دوباره بخوانید.');
  }
  async function finishDelivery(saved:StoredWorkflowPending) {
    if(!send || !scope || saved.operation!=='SuccessfulDelivery' || saved.companyId!==scope.companyId || saved.actorId!==scope.actorId || !saved.expectedVersion)throw Error('Invalid scope');
    const response=await send(`/candidate/checkpoint/fulfillments/${encodeURIComponent(saved.target)}/recover-delivery-key`,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({idempotencyKey:saved.key})});const value=await response.json().catch(()=>null);const original=value?.originalRequest;
    const time=typeof original?.occurrence==='string'?deliveryInstant(original.occurrence,false):null;const outcomeTime=typeof value?.occurredAt==='string'?deliveryInstant(value.occurredAt,false):null;
    if(!response.ok || value?.replayed!==true || value.fulfillmentId!==saved.target || value.actorId!==saved.actorId || !value.deliveryId || !value.documentId || !value.version || !Array.isArray(value.lines) || !value.lines.length || original?.fulfillment!==saved.target || original.version!==saved.expectedVersion || typeof original.receiver!=='string' || value.receiver!==original.receiver || !time || time!==outcomeTime || await recoveryFingerprint([saved.target,saved.expectedVersion,original.receiver,time])!==saved.contextIdentity)throw Error('Invalid delivery outcome');
    resolvePending(saved,saved.recordId);clearResolved(saved,saved.recordId);durableDelivery.current=null;recoveryRequest.current=null;recoveryAction.current=null;uncertainRef.current=false;setUncertain(false);workflow?.setUncertain(null);setValues(old=>({...old,fulfillment:saved.target,version:'',key:''}));workflow?.update({fulfillmentId:saved.target,fulfillmentVersion:undefined,deliveryId:value.deliveryId,documentId:value.documentId});onDocument?.(value.documentId);setResult('نتیجه اصلی تحویل بازیابی شد؛ نسخه جاری اجرا را دوباره بخوانید.');
  }
  async function finishPrice(saved:StoredWorkflowPending) {
    if(!send || !scope || saved.companyId!==scope.companyId || saved.actorId!==scope.actorId || !saved.expectedVersion)throw Error('Invalid scope');
    const response=await send(`/candidate/checkpoint/sales-orders/${encodeURIComponent(saved.target)}/recover-line-price-key`,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({idempotencyKey:saved.key}),cache:'no-store'});const value=await response.json().catch(()=>null);const original=value?.originalRequest;
    const amount=original?.amount===null?null:typeof original?.amount==='string'?moneyDecimal(original.amount):undefined;
    if(!response.ok || value?.replayed!==true || value.id!==saved.target || value.actorId!==saved.actorId || !value.version || original?.schema!==1 || original.id!==saved.target || original.version!==saved.expectedVersion || typeof original.line!=='string' || !original.line || amount===undefined || (original.amount!==null && amount===null) || (original.currency!==null && typeof original.currency!=='string') || await recoveryFingerprint([saved.target,saved.expectedVersion,original.line,amount,original.currency])!==saved.contextIdentity)throw Error('Invalid price outcome');
    let currentVersion:string|undefined;try{const current=await new OrderReadClient(send,scope.companyId).sales(saved.target);if(current.kind==='success')currentVersion=current.value.version;}catch{/* The original outcome remains established. */}
    resolvePending(saved,saved.recordId);clearResolved(saved,saved.recordId);durablePrice.current=null;recoveryRequest.current=null;recoveryAction.current=null;uncertainRef.current=false;setUncertain(false);workflow?.setUncertain(null);workflow?.update({salesId:saved.target,salesVersion:currentVersion});setValues(old=>({...old,sales:saved.target,sourceLine:original.line,version:currentVersion ?? '',key:'',price:'',currency:''}));setResult(currentVersion?'نتیجه قیمت بازیابی و سفارش جاری خوانده شد.':'نتیجه قیمت بازیابی شد؛ نسخه جاری را بخوانید.');
  }
  async function finishDestination(saved:StoredWorkflowPending) {
    if(!send || !scope || saved.companyId!==scope.companyId || saved.actorId!==scope.actorId || !saved.expectedVersion)throw Error('Invalid scope');
    const response=await send(`/candidate/checkpoint/fulfillments/${encodeURIComponent(saved.target)}/recover-destination-key`,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({idempotencyKey:saved.key}),cache:'no-store'});const value=await response.json().catch(()=>null);
    const decode=(x:string)=>JSON.parse(new TextDecoder('utf-8',{fatal:true}).decode(Uint8Array.from(atob(x),c=>c.charCodeAt(0))));
    const context=decode(value?.destination?.contextBase64);const address=decode(value?.destination?.addressBase64);
    if(!response.ok || value?.replayed!==true || value.id!==saved.target || value.actorId!==saved.actorId || value.expectedVersion!==saved.expectedVersion || !value.version || context?.Schema!==1 || address?.Schema!==1 || typeof context.Context!=='string' || typeof address.Locality!=='string' || typeof address.FullAddress!=='string' || await recoveryFingerprint([saved.target,saved.expectedVersion,context.Context,address.Locality,address.FullAddress])!==saved.contextIdentity)throw Error('Invalid destination outcome');
    let currentVersion:string|undefined;let salesId:string|undefined;
    try {const read=await send(`/candidate/checkpoint/fulfillments/${encodeURIComponent(saved.target)}/destination-history`,{method:'GET',cache:'no-store'});const facts=await read.json();if(read.ok && facts?.id===saved.target && Array.isArray(facts.history)) {
      if(value.historyPosition!==null){const fact=facts.history.find((x:{position:number})=>x.position===value.historyPosition);if(!fact || fact.actorId!==saved.actorId || fact.contextBase64!==value.destination.contextBase64 || fact.addressBase64!==value.destination.addressBase64)throw Error('Inconsistent destination history');}
      if(typeof facts.version==='string' && facts.version)currentVersion=facts.version;if(typeof facts.salesOrderId==='string' && facts.salesOrderId)salesId=facts.salesOrderId;
    }}catch(error){if(error instanceof Error && error.message==='Inconsistent destination history')throw error;}
    resolvePending(saved,saved.recordId);clearResolved(saved,saved.recordId);durableDestination.current=null;recoveryRequest.current=null;recoveryAction.current=null;uncertainRef.current=false;setUncertain(false);workflow?.setUncertain(null);workflow?.update({salesId,fulfillmentId:saved.target,fulfillmentVersion:currentVersion});setValues(old=>({...old,fulfillment:saved.target,version:currentVersion ?? '',key:'',context:'',locality:'',address:''}));setResult(currentVersion?'\u0646\u062a\u06cc\u062c\u0647 \u0645\u0642\u0635\u062f \u0628\u0627\u0632\u06cc\u0627\u0628\u06cc \u0634\u062f.':'\u0646\u062a\u06cc\u062c\u0647 \u0645\u0642\u0635\u062f \u0628\u0627\u0632\u06cc\u0627\u0628\u06cc \u0634\u062f\u061b \u0646\u0633\u062e\u0647 \u062c\u0627\u0631\u06cc \u0631\u0627 \u0628\u062e\u0648\u0627\u0646\u06cc\u062f.');
  }
  async function recoverCommand() {
    if(recoveryAction.current==='price' && durablePrice.current){if(pendingRef.current || !uncertainRef.current)return;pendingRef.current=true;setPending(true);try{await finishPrice(durablePrice.current);}catch{setResult('نتیجه اصلی قیمت قابل تأیید نیست.');}finally{pendingRef.current=false;setPending(false);}return;}
    if(recoveryAction.current==='destination' && durableDestination.current){if(pendingRef.current || !uncertainRef.current)return;pendingRef.current=true;setPending(true);try{await finishDestination(durableDestination.current);}catch{setResult('\u0646\u062a\u06cc\u062c\u0647 \u0645\u0642\u0635\u062f \u0642\u0627\u0628\u0644 \u062a\u0623\u06cc\u06cc\u062f \u0646\u06cc\u0633\u062a.');}finally{pendingRef.current=false;setPending(false);}return;}
    if(recoveryAction.current==='plan' && durablePlan.current) {
      if(pendingRef.current || !uncertainRef.current)return;pendingRef.current=true;setPending(true);
      try{await finishPlan(durablePlan.current);}catch{setResult('بازیابی برنامه‌ریزی قابل تأیید نیست.');}finally{pendingRef.current=false;setPending(false);}return;
    }
    if(recoveryAction.current==='depart' && durableDeparture.current) {
      if(pendingRef.current || !uncertainRef.current)return;pendingRef.current=true;setPending(true);
      try{await finishDeparture(durableDeparture.current);}catch{setResult('بازیابی خروج قابل تأیید نیست.');}finally{pendingRef.current=false;setPending(false);}return;
    }
    if(recoveryAction.current==='deliver' && durableDelivery.current) {
      if(pendingRef.current || !uncertainRef.current)return;pendingRef.current=true;setPending(true);
      try{await finishDelivery(durableDelivery.current);}catch{setResult('بازیابی تحویل قابل تأیید نیست.');}finally{pendingRef.current=false;setPending(false);}return;
    }
    if(recoveryAction.current==='derive' && durableDerive.current && send && scope) {
      if(pendingRef.current || !uncertainRef.current)return;const saved=durableDerive.current;pendingRef.current=true;setPending(true);
      try{if(saved.companyId!==scope.companyId || saved.actorId!==scope.actorId || !saved.expectedVersion || await recoveryFingerprint([saved.target,saved.expectedVersion])!==saved.contextIdentity)throw Error();
        const response=await send(`/candidate/checkpoint/customer-orders/${encodeURIComponent(saved.target)}/recover-derivation`,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({expectedVersion:saved.expectedVersion,idempotencyKey:saved.key})});const value=await response.json().catch(()=>null);
        if(!response.ok || value?.replayed!==true || typeof value.id!=='string' || !value.id || typeof value.version!=='string' || !value.version || !validDerivation(value,saved.target)){setResult(`بازیابی نتیجه را تأیید نکرد: ${value?.code ?? 'UnknownOutcome'}`);return;}
        const current=await new OrderReadClient(send,scope.companyId).sales(value.id);const currentVersion=current.kind==='success' && current.value.facts.source?.id===saved.target?current.value.version:undefined;
        resolvePending(saved,saved.recordId);clearResolved(saved,saved.recordId);durableDerive.current=null;recoveryRequest.current=null;recoveryAction.current=null;uncertainRef.current=false;setUncertain(false);workflow?.setUncertain(null);setValues(old=>({...old,customer:saved.target,sales:value.id,version:currentVersion ?? '',key:'',fulfillment:'',sourceLine:value.lines.length===1?value.lines[0].lineId:''}));workflow?.update({customerId:saved.target,customerVersion:undefined,salesId:value.id,salesVersion:currentVersion});setResult(currentVersion?'نتیجه مشتق‌سازی بازیابی و وضعیت جاری خوانده شد.':'نتیجه مشتق‌سازی بازیابی شد؛ وضعیت جاری سفارش را دوباره بخوانید.');
      }catch{setResult('بازیابی نتیجه در دسترس نیست.');}finally{pendingRef.current=false;setPending(false);}return;
    }
    if(recoveryAction.current==='commit' && durableCommit.current && send && scope) {
      if(pendingRef.current || !uncertainRef.current)return;const saved=durableCommit.current;pendingRef.current=true;setPending(true);
      try{if(saved.companyId!==scope.companyId || saved.actorId!==scope.actorId || !saved.expectedVersion || await recoveryFingerprint([saved.target,saved.expectedVersion])!==saved.contextIdentity)throw Error();
        const response=await send(`/candidate/checkpoint/sales-orders/${encodeURIComponent(saved.target)}/recover-commit`,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({expectedVersion:saved.expectedVersion,idempotencyKey:saved.key})});const value=await response.json().catch(()=>null);
        if(!response.ok || value?.replayed!==true || value.id!==saved.target || value.commitment?.actorId!==saved.actorId || typeof value.version!=='string' || !value.version){setResult(`بازیابی نتیجه را تأیید نکرد: ${value?.code ?? 'UnknownOutcome'}`);return;}
        const current=await new OrderReadClient(send,scope.companyId).sales(saved.target);const currentVersion=current.kind==='success' && current.value.facts.state!=='Draft'?current.value.version:undefined;
        resolvePending(saved,saved.recordId);clearResolved(saved,saved.recordId);durableCommit.current=null;recoveryRequest.current=null;recoveryAction.current=null;uncertainRef.current=false;setUncertain(false);workflow?.setUncertain(null);setValues(old=>({...old,sales:saved.target,version:currentVersion ?? '',key:''}));workflow?.update({salesId:saved.target,salesVersion:currentVersion});setResult(currentVersion?'نتیجه تعهد بازیابی و وضعیت جاری خوانده شد.':'نتیجه تعهد بازیابی شد؛ وضعیت جاری سفارش را دوباره بخوانید.');
      }catch{setResult('بازیابی نتیجه در دسترس نیست.');}finally{pendingRef.current=false;setPending(false);}return;
    }
    if(recoveryAction.current==='accept' && durableAccept.current && send) {
      if(pendingRef.current || !uncertainRef.current)return;const saved=durableAccept.current;pendingRef.current=true;setPending(true);
      try{const response=await send(`/candidate/checkpoint/customer-orders/${encodeURIComponent(saved.target)}/recover-acceptance`,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({expectedVersion:saved.expectedVersion,idempotencyKey:saved.key})});const value=await response.json().catch(()=>null);
        if(!response.ok || value?.replayed!==true || value.id!==saved.target || value.acceptance?.actorId!==saved.actorId || typeof value.version!=='string' || !value.version){setResult(`بازیابی نتیجه را تأیید نکرد: ${value?.code ?? 'UnknownOutcome'}`);return;}
        resolvePending(durableAccept.current!,durableAccept.current!.recordId);clearResolved(durableAccept.current!,durableAccept.current!.recordId);durableAccept.current=null;recoveryRequest.current=null;recoveryAction.current=null;uncertainRef.current=false;setUncertain(false);workflow?.setUncertain(null);setValues(current=>({...current,customer:value.id,version:value.version,key:''}));workflow?.update({customerId:value.id,customerVersion:value.version});setResult('نتیجه اصلی پذیرش بازیابی شد.');
      }catch{setResult('بازیابی نتیجه در دسترس نیست.');}finally{pendingRef.current=false;setPending(false);}return;
    }
    if(recoveryAction.current==='create' && durableCreate.current && send) {
      if(pendingRef.current || !uncertainRef.current)return;const saved=durableCreate.current;pendingRef.current=true;setPending(true);
      try{const response=await send('/candidate/checkpoint/customer-orders/recover-create-key',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({idempotencyKey:saved.key})});const value=await response.json().catch(()=>null);const line=Array.isArray(value?.lines) && value.lines.length===1?value.lines[0]:null;
        if(!response.ok || value?.replayed!==true || value.actorId!==saved.actorId || value.relationshipId!==saved.target || typeof value.id!=='string' || !value.id || typeof value.number!=='string' || !value.number || typeof value.version!=='string' || !value.version || !line || await recoveryFingerprint([value.relationshipId,line.lineId,line.productId,recoveryDecimal(line.amount),line.uom])!==saved.contextIdentity){setResult('نتیجه ایجاد سفارش تأیید نشد و همچنان نامشخص است. درخواست جدید ثبت نکنید؛ برای بررسی با پشتیبانی تماس بگیرید.');return;}
        resolvePending(durableCreate.current!,durableCreate.current!.recordId);clearResolved(durableCreate.current!,durableCreate.current!.recordId);durableCreate.current=null;recoveryRequest.current=null;recoveryAction.current=null;uncertainRef.current=false;setUncertain(false);workflow?.setUncertain(null);setValues(current=>({...current,customer:value.id,version:value.version,key:'',sales:'',fulfillment:'',sourceLine:''}));workflow?.update({customerId:value.id,customerVersion:value.version});setResult('نتیجه اصلی ایجاد سفارش بازیابی شد.');
      }catch{setResult('بازیابی نتیجه در دسترس نیست و نتیجه همچنان نامشخص است. اتصال را بررسی کنید؛ اگر مشکل ادامه داشت با پشتیبانی تماس بگیرید.');}finally{pendingRef.current=false;setPending(false);}return;
    }
    const action=recoveryAction.current; const recover=action==='create'?commands?.recoverCreate?.bind(commands):action==='accept'?commands?.recoverAccept?.bind(commands):action==='derive'?commands?.recoverDerive?.bind(commands):action==='commit'?commands?.recoverCommit?.bind(commands):action==='plan'?commands?.recoverPlan?.bind(commands):action==='destination'?commands?.recoverDestination?.bind(commands):action==='depart'?commands?.recoverDeparture?.bind(commands):action==='deliver'?commands?.recoverDelivery?.bind(commands):undefined;
    if(!recover || !recoveryRequest.current || pendingRef.current || !uncertainRef.current) return;
    pendingRef.current=true;setPending(true);
    try {
      const outcome=await recover(recoveryRequest.current);
      if(outcome.kind==='success' && typeof outcome.body.id==='string' && outcome.body.id.trim() && typeof outcome.body.version==='string' && outcome.body.version.trim()) {
        setValues(current=>{
          const next={...current,version:outcome.body.version as string,key:'',fulfillment:'',sourceLine:''};
          if(action==='create') { next.customer=outcome.body.id as string;next.sales=''; }
          if(action==='accept') next.customer=outcome.body.id as string;
          if(action==='derive') { next.sales=outcome.body.id as string;next.line=''; const lines=outcome.body.lines;next.sourceLine=Array.isArray(lines) && lines.length===1 && typeof lines[0]?.lineId==='string'?lines[0].lineId:''; }
          if(action==='plan') next.fulfillment=outcome.body.id as string;
          if(action==='destination') next.fulfillment=outcome.body.id as string;
          return next;
        });
        if(action==='deliver' && typeof outcome.body.documentId==='string') onDocument?.(outcome.body.documentId);
        if(action) publish(action,outcome.body); recoveryRequest.current=null;recoveryAction.current=null;uncertainRef.current=false;setUncertain(false);workflow?.setUncertain(null);setResult(JSON.stringify(outcome.body));
      } else setResult(`بازیابی نتیجه را تأیید نکرد: ${outcome.kind==='failure'?outcome.code:'UnknownOutcome'}`);
    } catch { setResult('نتیجه بازیابی نامشخص است.'); }
    finally { pendingRef.current=false;setPending(false); }
  }
  function chooseAction(next:CheckpointAction) {
    setAction(next);setReview(false);setSuggested(null);
    if(!workflow || uncertainRef.current || pendingRef.current)return;
    const current=workflow.current;
    setValues(old=>{
      if((next==='accept' || next==='derive') && current.customerId) return {...old,customer:current.customerId,version:current.customerVersion ?? ''};
      if((next==='price' || next==='commit' || next==='plan') && current.salesId) return {...old,sales:current.salesId,version:current.salesVersion ?? ''};
      if((next==='destination' || next==='depart' || next==='deliver') && current.fulfillmentId) return {...old,fulfillment:current.fulfillmentId,version:current.fulfillmentVersion ?? '',warehouse:current.warehouseId ?? old.warehouse,line:current.lineId ?? old.line,uom:current.uom ?? old.uom};
      return old;
    });
  }
  async function selectOrder(item:OrderReference) {
    if(!send || !scope || pending || uncertain || review || lookupBusy)return;
    setLookupBusy(true);setLookupError('');
    try {
      const client=new OrderReadClient(send,scope.companyId);
      const response=item.objectType==='CustomerOrder'?await client.customer(item.objectId):await client.sales(item.objectId);
      if(response.kind!=='success' || response.value.ref.id!==item.objectId || response.value.ref.companyId!==scope.companyId) {setLookupError('خواندن نسخه جاری سفارش مجاز یا در دسترس نیست؛ انتخاب انجام نشد.');return;}
      const version=response.value.version;
      if(item.objectType==='CustomerOrder'){setValues(old=>({...old,customer:item.objectId,version}));workflow?.update({customerId:item.objectId,customerVersion:version});}
      else {const source='source' in response.value.facts ? response.value.facts.source?.id : undefined;setSourceLines({orderId:item.objectId,version,lines:response.value.facts.lines});setValues(old=>({...old,customer:source ?? '',sales:item.objectId,version,sourceLine:''}));workflow?.update({customerId:source,customerVersion:undefined,salesId:item.objectId,salesVersion:version});}
    } catch {setLookupError('خواندن نسخه جاری سفارش ممکن نیست؛ انتخاب انجام نشد.');} finally {setLookupBusy(false);}
  }
  const actionLabel=actions.find(([id])=>id===action)![1];
  return <section aria-label="فرمان‌های مسیر سفارش تا تحویل" className="journey-workspace"><h2>مسیر سفارش تا تحویل</h2>
    <p className="journey-intro">یک اقدام را انتخاب کنید. اطلاعات واردشده هنگام جابه‌جایی میان اقدامات حفظ می‌شود؛ هر ثبت نیاز به تأیید جداگانه دارد.</p>
    <div className="journey-context" aria-label="مراجع انتخاب‌شده"><strong>مراجع جاری</strong><span>سفارش مشتری: {workflow?.current.customerId ? <bdi>{workflow.current.customerId}</bdi> : 'انتخاب نشده'}</span><span>سفارش فروش: {workflow?.current.salesId ? <bdi>{workflow.current.salesId}</bdi> : 'انتخاب نشده'}</span><span>اجرا: {workflow?.current.fulfillmentId ? <bdi>{workflow.current.fulfillmentId}</bdi> : 'انتخاب نشده'}</span><span>سند تحویل: {workflow?.current.documentId ? <bdi>{workflow.current.documentId}</bdi> : 'ثبت نشده یا انتخاب نشده'}</span></div>
    <div className="journey-action-picker"><label htmlFor="journey-action">انتخاب اقدام</label><select id="journey-action" value={action} disabled={pending || lookupBusy} onChange={e=>chooseAction(e.target.value as CheckpointAction)}>{actions.map(([id,label])=><option key={id} value={id}>{label}</option>)}</select><p>{actionHelp[action]}</p>{action!=='create' && <button type="button" disabled={pending || lookupBusy || uncertain || review || !workflow} onClick={()=>chooseAction(action)}>استفاده از مرجع جاری</button>}</div>
    <div className="journey-form"><h3>{actionLabel}</h3><p>اطلاعات این اقدام را بررسی کنید. نسخه و مرجع باید از نتیجهٔ معتبر سرور باشند.</p>
    {send && !review && !uncertain && (action==='accept' || action==='derive') && lookupGrants.has('visibility-sales-attention') && <OrderReferenceSelector send={send} type="CustomerOrder" onSelect={item=>void selectOrder(item)} />}
    {send && !review && !uncertain && (action==='price' || action==='commit' || action==='plan') && lookupGrants.has('visibility-sales-orders') && <OrderReferenceSelector send={send} type="SalesOrder" onSelect={item=>void selectOrder(item)} />}
    {lookupBusy && <p role="status">در حال خواندن سفارش و نسخهٔ جاری…</p>}{lookupError && <p role="alert">{lookupError}</p>}
    {send && scope && action==='create' && <><RelationshipSelector send={send} companyId={scope.companyId} value={values.relationship} disabled={pending || review || uncertain} onSelect={id=>setValues(old=>({...old,relationship:id}))}/><MasterReferenceSelector send={send} companyId={scope.companyId} type="Product" value={values.product} disabled={pending || review || uncertain} onSelect={id=>setValues(old=>({...old,product:id,...(id!==old.product?{uom:''}:{})}))}/><UnitReferenceSelector send={send} productId={values.product} value={values.uom} disabled={pending || review || uncertain} onSelect={uom=>setValues(old=>({...old,uom}))}/></>}
    {send && scope && action==='plan' && <MasterReferenceSelector send={send} companyId={scope.companyId} type="Warehouse" value={values.warehouse} disabled={pending || review || uncertain} onSelect={id=>setValues(old=>({...old,warehouse:id}))}/>}
    {(action==='price' || action==='plan') && sourceLines?.orderId===values.sales && sourceLines.version===values.version && sourceLines.lines.length>0 && <label>انتخاب خط سفارش فروش<select value={values.sourceLine} disabled={pending || review} onChange={e=>{const line=sourceLines.lines.find(x=>x.lineId===e.target.value);setValues(old=>({...old,sourceLine:e.target.value,...(action==='plan' && line?{uom:line.quantity.uom}:{})}));}}><option value="">انتخاب کنید</option>{sourceLines.lines.map(line=><option key={line.lineId} value={line.lineId}>{line.productId} · {line.quantity.amount} {line.quantity.uom} · {line.lineId}</option>)}</select></label>}
    <div className="journey-fields">
    {fields.filter(([name])=>actionFields[action].includes(name) && !(send && action==='create' && name==='key')).map(([name,label])=><label key={name}>فرمان · {label}<input dir={name==='address'||name==='locality'||name==='context'||name==='receiver'?'auto':'ltr'} disabled={pending || review} value={values[name]} onChange={e=>setValues(current=>({...current,[name]:e.target.value}))} /></label>)}
    </div>
    {action==='depart' && <><button type="button" disabled={pending || uncertain || review || !values.reservationId || !values.reservedAmount} onClick={()=>setValues(current=>({...current,reservations:[...current.reservations,{id:current.reservationId,amount:current.reservedAmount}],reservationId:'',reservedAmount:''}))}>افزودن رزرو دیگر</button>
    {values.reservations.length>0 && <ul>{values.reservations.map((entry,index)=><li key={`${entry.id}-${index}`}><bdi>{entry.id} · {entry.amount}</bdi> <button type="button" disabled={pending || uncertain || review} onClick={()=>setValues(current=>({...current,reservations:current.reservations.filter((_,i)=>i!==index)}))}>حذف</button></li>)}</ul>}</>}
    {send && action==='accept' && commands?.enabled('accept') && <WorkflowBlockers send={send} action="SAL-04" target={values.customer} proposal={null} />}
    {send && action==='commit' && commands?.enabled('commit') && <WorkflowBlockers send={send} action="SAL-10" target={values.sales} proposal={null} />}
    {!commands?.enabled(action) && <p role="status">این اقدام در دسترسی فعلی در دسترس نیست.</p>}
    {!review ? <button type="button" className="button" disabled={!commands?.enabled(action) || pending || uncertain || pendingBlocks(action)} onClick={()=>{setReviewedValues(JSON.stringify(values));setReview(true);}}>بازبینی {actionLabel}</button> : <div className="journey-confirm" role="group" aria-label="بازبینی و تأیید اقدام"><strong>تأیید {actionLabel}</strong><p>پیش از ثبت، مقادیر بالا و مرجع انتخاب‌شده را بررسی کنید.</p><button type="button" className="button" disabled={pending || uncertain || pendingBlocks(action)} onClick={()=>{setReview(false);if(reviewedValues!==JSON.stringify(values)){setResult('اطلاعات تغییر کرده است؛ لطفاً دوباره بازبینی کنید.');return;}void run(action);}}>تأیید و {actionLabel}</button> <button type="button" disabled={pending} onClick={()=>setReview(false)}>بازگشت به ویرایش</button></div>}
    </div>
    {uncertain && <p role="alert">نتیجهٔ فرمان نامشخص است؛ ابتدا نتیجهٔ اصلی را بازیابی کنید.</p>}
    {uncertain && (recoveryRequest.current || durableCreate.current) && recoveryAction.current==='create' && (commands?.recoverCreate || durableCreate.current) && <button id="checkpoint-recovery" type="button" disabled={pending} onClick={()=>void recoverCommand()}>بازیابی نتیجهٔ ایجاد سفارش مشتری</button>}
    {uncertain && (recoveryRequest.current || durableAccept.current) && recoveryAction.current==='accept' && (commands?.recoverAccept || durableAccept.current) && <button id="checkpoint-recovery" type="button" disabled={pending} onClick={()=>void recoverCommand()}>بازیابی نتیجهٔ پذیرش سفارش مشتری</button>}
    {uncertain && (recoveryRequest.current || durableDerive.current) && recoveryAction.current==='derive' && (commands?.recoverDerive || durableDerive.current) && <button id="checkpoint-recovery" type="button" disabled={pending} onClick={()=>void recoverCommand()}>بازیابی نتیجهٔ ایجاد سفارش فروش</button>}
    {uncertain && (recoveryRequest.current || durableCommit.current) && recoveryAction.current==='commit' && (commands?.recoverCommit || durableCommit.current) && <button id="checkpoint-recovery" type="button" disabled={pending} onClick={()=>void recoverCommand()}>بازیابی نتیجهٔ تعهد فروش</button>}
    {uncertain && (recoveryRequest.current || durablePlan.current) && recoveryAction.current==='plan' && (commands?.recoverPlan || durablePlan.current) && <button type="button" disabled={pending} onClick={()=>void recoverCommand()}>بازیابی نتیجهٔ برنامه‌ریزی اجرا</button>}
    {uncertain && durablePrice.current && recoveryAction.current==='price' && <button id="checkpoint-recovery" type="button" disabled={pending} onClick={()=>void recoverCommand()}>{'\u0628\u0627\u0632\u06cc\u0627\u0628\u06cc \u0642\u06cc\u0645\u062a'}</button>}
    {uncertain && (recoveryRequest.current || durableDestination.current) && recoveryAction.current==='destination' && (commands?.recoverDestination || durableDestination.current) && <button id="checkpoint-recovery" type="button" disabled={pending} onClick={()=>void recoverCommand()}>بازیابی مقصد</button>}
    {uncertain && (recoveryRequest.current || durableDeparture.current) && recoveryAction.current==='depart' && (commands?.recoverDeparture || durableDeparture.current) && <button id="checkpoint-recovery" type="button" disabled={pending} onClick={()=>void recoverCommand()}>بازیابی خروج کالا</button>}
    {uncertain && (recoveryRequest.current || durableDelivery.current) && recoveryAction.current==='deliver' && (commands?.recoverDelivery || durableDelivery.current) && <button id="checkpoint-recovery" type="button" disabled={pending} onClick={()=>void recoverCommand()}>بازیابی تحویل</button>}
    {result && <JourneyResult value={result}/>}
    {suggested && !uncertain && commands?.enabled(suggested) && <div className="journey-next"><div><strong>ادامهٔ مسیر</strong><p>در صورت نیاز، اطلاعات اقدام بعدی را بررسی کنید. هیچ عملی به‌صورت خودکار ثبت نمی‌شود.</p></div><button type="button" disabled={pending} onClick={()=>chooseAction(suggested)}>بررسی {actions.find(([id])=>id===suggested)?.[1]}</button></div>}
    {workflow?.current.documentId && onOpenDocument && !uncertain && <div className="journey-next"><div><strong>سند تحویل مرتبط</strong><p>جزئیات سند ثبت‌شده را مشاهده کنید.</p></div><button type="button" onClick={()=>onOpenDocument(workflow.current.documentId!)}>مشاهده سند تحویل</button></div>}
  </section>;
}
