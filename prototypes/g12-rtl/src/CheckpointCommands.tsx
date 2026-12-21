import {positiveQuantity} from './quantity-input';
import {useEffect,useRef,useState} from 'react';
import {recoveryDecimal,recoveryFingerprint,useWorkflow,type WorkflowPending,type StoredWorkflowPending} from './workflow';
import {listPending,registerPending,resolvePending,clearResolved,markRecoveryNeeded,isOperationBlocked,type PendingOperation} from './PendingOperationRegistryV2';
import {OrderReadClient} from './order-read-client';
import {usePendingSelection,useScopedPending,matchingPending} from './usePendingSelection';
import {BusinessTime} from './BusinessTime';
import {FulfillmentPlanning} from './FulfillmentPlanning';
import {FulfillmentDestination} from './FulfillmentDestination';
import {PhysicalDeparture} from './PhysicalDeparture';
import {SuccessfulDelivery} from './SuccessfulDelivery';
import {CustomerOrderReferenceSelector,type OrderCreateReference} from './CustomerOrderReferenceSelector';
import {CustomerAcceptanceConditions,CustomerAcceptanceResult,CustomerAcceptanceSelector,CustomerAcceptanceSummary,readAcceptedResult,useCustomerOrderAcceptance} from './CustomerOrderAcceptance';
import {DerivationConditions,DerivationResult,DerivationReview,matchesDerivedScope,type DerivedSalesOutcome} from './DerivedSalesCreation';
import {PricingContext,PricingLines,PricingOrderSelector,PricingProposal,SavedPriceResult,useSalesOrderPricing,type PricingEdit} from './SalesOrderPricing';
import {canonicalMoney,inputMoney,savedMoney} from './sales-money';
import {CommitmentConditions,CommitmentEffects,CommitmentResult,commitmentConditions,readCommitment,useCommitmentChecks,type CommitmentOutcome} from './SalesCommitment';
import {UnitReferenceSelector} from './UnitReferenceSelector';
import './journey.css';

export type CheckpointAction = 'create'|'accept'|'derive'|'price'|'commit'|'plan'|'destination'|'depart'|'deliver';
type Fields = {relationship:string;customer:string;sales:string;fulfillment:string;line:string;sourceLine:string;product:string;warehouse:string;amount:string;uom:string;reservationId:string;reservedAmount:string;reservations:ReadonlyArray<{id:string;amount:string}>;price:string;currency:string;version:string;key:string;context:string;locality:string;address:string;receiver:string;occurredAt:string};
export type CheckpointCommandResult = {kind:'success';body:Record<string,unknown>} | {kind:'failure';code:string};
export interface CheckpointCommandService {
  enabled(action:CheckpointAction):boolean;
  execute(action:CheckpointAction,fields:Fields):Promise<CheckpointCommandResult>;
  recoverCreate?(fields:Fields):Promise<CheckpointCommandResult>;
  recoverAccept?(fields:Fields):Promise<CheckpointCommandResult>;
  recoverDerive?(fields:Fields):Promise<CheckpointCommandResult>;
  recoverCommit?(fields:Fields):Promise<CheckpointCommandResult>;
  recoverPlan?(fields:Fields):Promise<CheckpointCommandResult>;
  recoverDeparture?(fields:Fields):Promise<CheckpointCommandResult>;
  recoverDelivery?(fields:Fields):Promise<CheckpointCommandResult>;
}
const actions:ReadonlyArray<[CheckpointAction,string]>=[['create','ایجاد سفارش مشتری'],['accept','پذیرش سفارش مشتری'],['derive','ایجاد سفارش فروش از سفارش مشتری'],['price','قیمت‌گذاری سفارش فروش'],['commit','ثبت تعهد فروش'],['plan','برنامه‌ریزی اجرا'],['destination','ثبت مقصد تحویل'],['depart','ثبت خروج فیزیکی کالا'],['deliver','ثبت تحویل موفق']];
const fields:ReadonlyArray<[Exclude<keyof Fields,'reservations'>,string]>=[['relationship','رابطهٔ مشتری'],['customer','شناسهٔ سفارش مشتری'],['sales','شناسهٔ سفارش فروش'],['fulfillment','شناسهٔ اجرا'],['line','شناسهٔ خط'],['sourceLine','شناسهٔ خط فروش'],['product','شناسهٔ کالا'],['warehouse','شناسهٔ انبار'],['amount','مقدار'],['uom','واحد'],['reservationId','شناسهٔ رزرو'],['reservedAmount','مقدار مصرف رزرو'],['price','قیمت واحد'],['currency','ارز'],['version','نسخهٔ مورد انتظار'],['key','کلید فرمان'],['context','زمینهٔ مقصد'],['locality','شهر یا محدوده مقصد'],['address','نشانی کامل مقصد'],['receiver','دریافت‌کننده'],['occurredAt','زمان وقوع (ISO 8601)']];
const actionHelp:Record<CheckpointAction,string>={
  create:'مشتری را انتخاب کنید. افزودن کالا در زمان ایجاد سفارش اختیاری است.',
  accept:'اطلاعات سفارش و شرایط پذیرش را پیش از ثبت تصمیم بررسی کنید.',
  derive:'از سفارش مشتری پذیرفته‌شده، پیش‌نویس فروش ایجاد کنید. قیمت و تعهد جداگانه ثبت می‌شوند.',
  price:'یک ردیف پیش‌نویس را برای ثبت یا ویرایش قیمت انتخاب کنید.',commit:'پیش از تعهد، خطوط، قیمت و موانع اعلام‌شده را بررسی کنید.',
  plan:'برای تعهد فروش، اجرا و مقدار تخصیص را ثبت کنید. برنامه‌ریزی به معنی خروج کالا نیست.',
  destination:'',depart:'',
  deliver:'پس از خروج کامل، دریافت‌کننده و زمان تحویل را ثبت کنید. ارسال جداگانه اختیاری است.'
};
const suggestedAction:Partial<Record<CheckpointAction,CheckpointAction>>={create:'accept',accept:'derive',derive:'price',price:'commit',commit:'plan'};
const actionErrors:Record<string,string>={InvalidInput:'اطلاعات واردشده معتبر نیست؛ فیلدها را بررسی کنید.',BusinessPrecondition:'شرایط لازم برای این اقدام برقرار نیست. موانع نمایش‌داده‌شده را بررسی کنید.',BusinessRuleViolation:'این درخواست با شرایط سفارش سازگار نیست.',Unauthorized:'مجوز این اقدام در دسترس نیست.',NotFound:'مرجع مورد نظر یافت نشد.',StaleConflict:'اطلاعات تغییر کرده است؛ نسخه جاری را دوباره بخوانید و درخواست را بررسی کنید.',IdempotencyConflict:'این درخواست نیازمند بررسی و بازیابی نتیجه قبلی است.',TechnicalFailure:'ارتباط با خدمت در دسترس نیست.',UnknownOutcome:'نتیجه درخواست مشخص نیست؛ ابتدا نتیجه اصلی را بازیابی کنید.'};
function JourneyResult({value,showDetails}:{value:string;showDetails:boolean}) {
  let data:Record<string,unknown>|null=null;
  try {const parsed:unknown=JSON.parse(value);if(parsed && typeof parsed==='object' && !Array.isArray(parsed))data=parsed as Record<string,unknown>;}catch{/* Most results are already user-facing messages. */}
  if(!data){const failure=value.match(/^عملیات انجام نشد یا نتیجه قابل تأیید نیست: (.+)$/);return <p role="status" className="journey-result-message">{failure?(actionErrors[failure[1]] ?? value):value}</p>;}
  return <div role="status" className="journey-result"><strong>نتیجه ثبت شد</strong>{typeof data.number==='string' && <p>شماره: <bdi dir="ltr">{data.number}</bdi></p>}{showDetails && <details><summary>جزئیات مرجع و نتیجه</summary><pre dir="auto">{value}</pre></details>}</div>;
}
const initial={...Object.fromEntries(fields.map(([name])=>[name,''])),reservations:[]} as unknown as Fields;
function createPayload(f:Fields) {
  return {relationshipId:f.relationship,idempotencyKey:f.key,lines:f.line?[{lineId:f.line,productOrSalesLineId:f.product,amount:f.amount,uom:f.uom}]:[]};
}

function createEvidence(relationship:string, lines:{lineId:string;productId:string;amount:string;uom:string}[]) {
  if(lines.length===0)return recoveryFingerprint([relationship,[]]);
  // Keep the existing single-line fingerprint so pending requests survive upgrades.
  const [line]=lines;
  const amount=typeof line?.amount==='string'?recoveryDecimal(line.amount):null;
  if(lines.length!==1 || !line?.lineId || !line.productId || !amount || amount==='0' || !line.uom)throw Error('Invalid order line evidence');
  return recoveryFingerprint([relationship,line.lineId,line.productId,amount,line.uom]);
}
function validDerivation(value:Record<string,unknown>,customer:string):value is Record<string,unknown> & DerivedSalesOutcome {
  const lines=value.lines;
  return value.sourceOrderId===customer && ['id','number','version'].every(name=>typeof value[name]==='string' && (value[name] as string).trim()) && Array.isArray(lines) && lines.length>0 && !lines.some(l=>!l || typeof l.lineId!=='string' || !l.lineId || typeof l.sourceLineId!=='string' || !l.sourceLineId || typeof l.productId!=='string' || !l.productId || !l.quantity || typeof l.quantity.amount!=='string' || !/^(0|[1-9]\d*)(\.\d+)?$/.test(l.quantity.amount) || !/[1-9]/.test(l.quantity.amount) || typeof l.quantity.uom!=='string' || !l.quantity.uom) &&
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
      const response=await this.send('/candidate/checkpoint/customer-orders/recover-create',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(createPayload(f))});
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
      create:['customer-orders',createPayload(f)],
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
      if(action==='accept'){
        if(response.status===401)return {kind:'failure',code:'AuthenticationRequired'};
        const known:Record<number,string[]>={400:['InvalidInput'],403:['Unauthorized'],404:['NotFound'],409:['StaleConflict','NotApplied','InProgress','IdempotencyConflict'],422:['BusinessPrecondition','BusinessRuleViolation'],503:['TechnicalFailure','UnknownOutcome','RecoveryUnavailable']};
        return {kind:'failure',code:typeof value?.code==='string' && known[response.status]?.includes(value.code)?value.code:'UnknownOutcome'};
      }
      return {kind:'failure',code:typeof value?.code==='string'?value.code:response.status===403?'Unauthorized':'UnknownOutcome'};
    } catch { return {kind:'failure',code:'UnknownOutcome'}; }
  }
}

export function CheckpointCommands({commands,onOpenDocument,onOpenSales,onOpenApproval,directDraft,send,planningEntry,departureEntry,onOpenOperations,journeyVisible=true}:{planningEntry?:{id?:string};departureEntry?:{id:string};onOpenOperations?:()=>void;commands?:CheckpointCommandService;onOpenDocument?:(id:string)=>void;onOpenSales?:(id:string)=>void;onOpenApproval?:(id:string)=>void;directDraft?:{id:string;version:string}|null;send?:(path:string,init:RequestInit)=>Promise<Response>;journeyVisible?:boolean}) {
  const workflow=useWorkflow();
  const [action,setAction]=useState<CheckpointAction>('create'); const [review,setReview]=useState(false); const [reviewedValues,setReviewedValues]=useState(''); const [suggested,setSuggested]=useState<CheckpointAction|null>(null);
  const [lookupGrants,setLookupGrants]=useState<Set<string>>(new Set());
  const [planningStart,setPlanningStart]=useState<{id?:string;entry:number}>({entry:0});
  const [destinationEntry,setDestinationEntry]=useState(0);
  const [departureStart,setDepartureStart]=useState<{entry:number;id?:string}>({entry:0});
  const [deliveryStart,setDeliveryStart]=useState<{entry:number;id?:string}>({entry:0});
  useEffect(()=>{
    if(!planningEntry)return;
    setPlanningStart(previous=>({id:planningEntry.id,entry:previous.entry+1}));
    setAction('plan');setReview(false);setSuggested(null);setResult('');
  },[planningEntry]);
  useEffect(()=>{
    if(!departureEntry)return;
    setDepartureStart(previous=>({id:departureEntry.id,entry:previous.entry+1}));
    setAction('depart');setReview(false);setSuggested(null);setResult('');
  },[departureEntry]);
  const [values,setValues]=useState<Fields>(initial); const [pending,setPending]=useState(false); const [result,setResult]=useState(''); const [uncertain,setUncertain]=useState(false);
  const [customerSelection,setCustomerSelection]=useState<OrderCreateReference|null>(null);
  const [productSelection,setProductSelection]=useState<OrderCreateReference|null>(null);
  const [createQuantity,setCreateQuantity]=useState('');
  const [createUnit,setCreateUnit]=useState({code:'',label:''});
  const [acceptanceOverride,setAcceptanceOverride]=useState<string|null|undefined>(undefined);
  const [acceptanceRevision,setAcceptanceRevision]=useState(0);
  const [acceptedResult,setAcceptedResult]=useState<ReturnType<typeof readAcceptedResult>>(null);
  const [derivationOverride,setDerivationOverride]=useState<string|null|undefined>(undefined);
  const [derivationRevision,setDerivationRevision]=useState(0);
  const [pricingOverride,setPricingOverride]=useState<string|null|undefined>(undefined);
  const [pricingRevision,setPricingRevision]=useState(0);
  const [commitOverride,setCommitOverride]=useState<string|null|undefined>(undefined);
  const [commitRevision,setCommitRevision]=useState(0);
  const [committedResult,setCommittedResult]=useState<{value:CommitmentOutcome;recovered:boolean}|null>(null);
  const [pricingEdit,setPricingEdit]=useState<PricingEdit|null>(null);
  const [savedPrice,setSavedPrice]=useState<{amount:string|null;currency:string|null}|null>(null);
  const [derivedResult,setDerivedResult]=useState<(DerivedSalesOutcome & {
    source:NonNullable<ReturnType<typeof useCustomerOrderAcceptance>['order']>;
    evidence:ReturnType<typeof useCustomerOrderAcceptance>['evidence'];
  })|null>(null);
  const pendingRef=useRef(false); const uncertainRef=useRef(false); const recoveryRequest=useRef<Fields|null>(null); const recoveryAction=useRef<'create'|'accept'|'derive'|'price'|'commit'|null>(null);
  const durablePrice=useRef<StoredWorkflowPending|null>(null);const durableCreate=useRef<StoredWorkflowPending|null>(null);const durableAccept=useRef<StoredWorkflowPending|null>(null);const durableDerive=useRef<StoredWorkflowPending|null>(null);const durableCommit=useRef<StoredWorkflowPending|null>(null);const [scope,setScope]=useState<{companyId:string;actorId:string}|null>(null);
  useEffect(()=>{if(!send)return;let active=true;void send('/candidate/checkpoint/capabilities',{method:'GET',cache:'no-store'}).then(r=>r.ok?r.json():null).then(v=>{if(active && Array.isArray(v?.actions))setLookupGrants(new Set(v.actions.filter((x:unknown):x is string=>typeof x==='string')));}).catch(()=>{});return ()=>{active=false;};},[send]);
  const [createRecoveryTarget,setCreateRecoveryTarget]=useState<string|undefined>();
  const [recoveryChecks,setRecoveryChecks]=useState<Record<string,string>>({});
  const pendingRecords=useScopedPending(scope);
  function bindRecovery(saved:StoredWorkflowPending) {
    durablePrice.current=saved.operation==='SalesPrice'?saved:null;
    durableCreate.current=saved.operation==='CO-create'?saved:null;
    durableAccept.current=saved.operation==='CO-accept'?saved:null;
    durableDerive.current=saved.operation==='DerivedSalesCreate'?saved:null;
    durableCommit.current=saved.operation==='SalesCommit'?saved:null;
    recoveryAction.current=saved.operation==='SalesPrice'?'price':saved.operation==='CO-create'?'create':saved.operation==='CO-accept'?'accept':saved.operation==='DerivedSalesCreate'?'derive':'commit';
    recoveryRequest.current=null;uncertainRef.current=true;setUncertain(true);
  }
  function selectRecovery(saved:StoredWorkflowPending) {
    if(pendingRef.current)return false;
    bindRecovery(saved);
    if(saved.operation==='CO-accept'){setAcceptanceOverride(saved.target);setAcceptanceRevision(x=>x+1);setAcceptedResult(null);}
    else if(saved.operation==='DerivedSalesCreate'){setDerivationOverride(saved.target);setDerivationRevision(x=>x+1);setDerivedResult(null);}
    else if(saved.operation==='SalesPrice'){setPricingOverride(saved.target);setPricingRevision(x=>x+1);setPricingEdit(null);setSavedPrice(null);}
    else if(saved.operation==='SalesCommit'){setCommitOverride(saved.target);setCommitRevision(x=>x+1);setCommittedResult(null);}
    else {setCustomerSelection(null);setCreateRecoveryTarget(saved.target);}
    setAction(recoveryAction.current!);setReview(false);setSuggested(null);setResult('');workflow?.setUncertain('checkpoint');return true;
  }
  usePendingSelection(scope,['CO-create','CO-accept','DerivedSalesCreate','SalesCommit','SalesPrice'],selectRecovery,'checkpoint-recovery');
  useEffect(()=>{if(!send)return;let active=true;void send('/candidate/checkpoint/capabilities',{method:'GET',cache:'no-store'}).then(r=>r.ok?r.json():null).then(v=>{if(!active || typeof v?.companyId!=='string' || !v.companyId || typeof v?.actorId!=='string' || !v.actorId)return;const identity={companyId:v.companyId,actorId:v.actorId};setScope(identity);try{const saved=listPending(identity).find(x=>['CO-create','CO-accept','DerivedSalesCreate','SalesCommit','SalesPrice'].includes(x.operation));if(saved)selectRecovery(saved);}catch{workflow?.setUncertain('checkpoint');setResult('اطلاعات بازیابی قابل خواندن نیست.');}}).catch(()=>{});return ()=>{active=false;};},[send]);
  useEffect(()=>{
    if(!scope)return;
    const synchronize=()=>{
      if(pendingRef.current)return;
      const saved=durableAccept.current ?? durableCreate.current ?? durableDerive.current ?? durableCommit.current ?? durablePrice.current;
      if(!saved)return;
      try{if(listPending(scope).some(x=>x.recordId===saved.recordId))return;}
      catch{return;}
      durableAccept.current=null;durableCreate.current=null;durableDerive.current=null;durableCommit.current=null;durablePrice.current=null;
      recoveryRequest.current=null;recoveryAction.current=null;uncertainRef.current=false;setUncertain(false);setResult('');
    };
    window.addEventListener('storage',synchronize);window.addEventListener('hamgam-pending-changed',synchronize);
    return ()=>{window.removeEventListener('storage',synchronize);window.removeEventListener('hamgam-pending-changed',synchronize);};
  },[scope]);
  useEffect(()=>{if(directDraft && !uncertainRef.current && !pendingRef.current) setValues(current=>({...current,sales:directDraft.id,version:directDraft.version,customer:'',fulfillment:'',sourceLine:''}));},[directDraft]);
  useEffect(()=>{if(workflow?.current.fulfillmentId && !uncertainRef.current && !pendingRef.current) setValues(current=>({...current,fulfillment:workflow.current.fulfillmentId!,version:workflow.current.fulfillmentVersion ?? current.version,warehouse:workflow.current.warehouseId ?? current.warehouse,line:workflow.current.lineId ?? current.line,uom:workflow.current.uom ?? current.uom,reservationId:workflow.current.reservationId ?? current.reservationId}));},[workflow?.current.fulfillmentId,workflow?.current.fulfillmentVersion,workflow?.current.warehouseId,workflow?.current.lineId,workflow?.current.uom,workflow?.current.reservationId]);
  const acceptanceId=acceptanceOverride===undefined?workflow?.current.customerId:acceptanceOverride ?? undefined;
  const acceptance=useCustomerOrderAcceptance(send,scope?.companyId,action==='accept'?acceptanceId:undefined,acceptanceRevision);
  const canAccept=acceptance.eligible && acceptedResult?.id!==acceptanceId;
  const derivationId=derivationOverride===undefined?workflow?.current.customerId:derivationOverride ?? undefined;
  const derivation=useCustomerOrderAcceptance(send,scope?.companyId,action==='derive'?derivationId:undefined,derivationRevision,'derive');
  const canDerive=derivation.order?.facts.state==='Accepted' && derivation.order.facts.lines.length>0 &&
    derivation.evidence?.derivation?.exists===false && derivedResult?.sourceOrderId!==derivationId;
  const pricingId=pricingOverride===undefined?workflow?.current.salesId:pricingOverride ?? undefined;
  const pricing=useSalesOrderPricing(send,scope?.companyId,action==='price'?pricingId:undefined,pricingRevision);
  const pricingLine=pricing.order?.facts.lines.find(line=>line.lineId===pricingEdit?.lineId);
  const proposedAmount=pricingEdit?inputMoney(pricingEdit.amount):null;
  const priorPrice=savedMoney(pricingLine?.price);
  const priceChanged=!!pricingEdit && (pricingEdit.clear?!!priorPrice:proposedAmount!==null && !!pricingEdit.currency.trim() &&
    (proposedAmount!==priorPrice?.amount || pricingEdit.currency!==priorPrice?.currency));
  const canPrice=pricing.order?.facts.state==='Draft' && !!pricing.evidence && !!pricingLine && priceChanged;
  const fullyPriced=pricing.order?.facts.state==='Draft' && pricing.order.facts.lines.length>0 &&
    pricing.order.facts.lines.every(line=>savedMoney(line.price)!==null);
  const commitId=commitOverride===undefined?workflow?.current.salesId:commitOverride ?? undefined;
  const commitment=useSalesOrderPricing(send,scope?.companyId,action==='commit'?commitId:undefined,commitRevision);
  const commitChecks=useCommitmentChecks(send,commitment.order);
  const canCommit=commitmentConditions(commitment.order,commitment.evidence,commitChecks).eligible &&
    committedResult?.value.id!==commitId;
  useEffect(()=>{
    const order=commitment.order;const source=order?.facts.source?.id;const number=commitment.evidence?.sourceNumber;
    if(!order || committedResult?.value.id!==order.ref.id || order.facts.state==='Draft')return;
    workflow?.update({salesId:order.ref.id,salesVersion:order.version,salesNumber:{id:order.ref.id,value:order.facts.businessNumber},
      customerId:source,customerVersion:undefined,customerNumber:source && number?{id:source,value:number}:undefined});
  },[commitment.order,commitment.evidence,committedResult]);
  const recoveryContexts={create:['CO-create',customerSelection?.reference.id ?? createRecoveryTarget],accept:['CO-accept',acceptanceId],derive:['DerivedSalesCreate',derivationId],price:['SalesPrice',pricingId],commit:['SalesCommit',commitId]} as const;
  const context=action in recoveryContexts?recoveryContexts[action as keyof typeof recoveryContexts]:undefined;
  const inlinePending=context?matchingPending(pendingRecords,scope,context[0],context[1]):undefined;
  const inlineNumber=inlinePending&&(inlinePending.businessNumber ?? (action==='accept' && acceptance.order?.ref.id===inlinePending.target?acceptance.order.facts.businessNumber:action==='derive' && derivation.order?.ref.id===inlinePending.target?derivation.order.facts.businessNumber:action==='price' && pricing.order?.ref.id===inlinePending.target?pricing.order.facts.businessNumber:action==='commit' && commitment.order?.ref.id===inlinePending.target?commitment.order.facts.businessNumber:undefined) ?? inlinePending.target);
  const localRecovery=!send && uncertain && recoveryAction.current===action;
  function publish(action:CheckpointAction,body:Record<string,unknown>) {
    if(!workflow || typeof body.version!=='string') return;
    if(action==='create' || action==='accept') workflow.update({customerId:String(body.id),customerVersion:body.version,
      customerNumber:typeof body.number==='string'?{id:String(body.id),value:body.number}:undefined});
    if(action==='derive' || action==='price' || action==='commit') workflow.update({salesId:action==='derive'?String(body.id):values.sales,salesVersion:body.version,
      ...(action==='derive' && typeof body.number==='string'?{salesNumber:{id:String(body.id),value:body.number}}:{})});
  }
  // Permit only dependencies whose distinct object and version came from the
  // authenticated workflow. All unclassified or missing evidence stays locked.
  function pendingBlocks(action:CheckpointAction):boolean {
    if(!send)return !!workflow?.uncertain || uncertainRef.current;
    if(!scope)return true;
    const candidates={create:['CO-create',customerSelection?.reference.id ?? ''],accept:['CO-accept',acceptance.order?.ref.id ?? ''],derive:['DerivedSalesCreate',derivation.order?.ref.id ?? ''],price:['SalesPrice',pricing.order?.ref.id ?? ''],commit:['SalesCommit',commitment.order?.ref.id ?? '']} as const;
    if(!(action in candidates))return false; // Dedicated owner workspaces check their own evidence.
    const [operation,target]=candidates[action as keyof typeof candidates];
    const order=action==='price'?pricing.order:action==='commit'?commitment.order:undefined;
    const deps={verifiedTarget:action==='accept'?!!acceptance.order:action==='derive'?!!derivation.order:false,customerOrderId:order?order.facts.source?.id ?? null:undefined};
    try {
      if(!listPending(scope).length)return !!workflow?.uncertain || uncertainRef.current;
      return isOperationBlocked(scope,operation,target,deps);
    } catch{return true;}
  }
  const createAmount=positiveQuantity(createQuantity);
  const createHasItem=!!productSelection || !!createQuantity.trim();
  const validCreate=!!scope && customerSelection?.reference.companyId===scope.companyId &&
    (!createHasItem || (productSelection?.reference.companyId===scope.companyId && !!createAmount && !!createUnit.code));
  const reviewSnapshot=()=>JSON.stringify(action==='create'?[scope,customerSelection,productSelection,createQuantity,createUnit]:
    action==='accept'?[scope,acceptance.order?.ref,acceptance.order?.version]:
    action==='derive'?[scope,derivation.order?.ref,derivation.order?.version]:
    action==='price'?[scope,pricing.order?.ref,pricing.order?.version,pricingEdit]:
    action==='commit'?[scope,commitment.order?.ref,commitment.order?.version,commitChecks]:values);
  function showCommitment(value:CommitmentOutcome,recovered:boolean) {
    setCommittedResult({value,recovered});setCommitOverride(value.id);
    setCommitRevision(current=>current+1);
    workflow?.update({salesId:value.id,salesVersion:recovered?undefined:value.version,salesNumber:{id:value.id,value:value.number},
      customerId:value.sourceOrderId ?? undefined,customerVersion:undefined,fulfillmentId:undefined,fulfillmentVersion:undefined});
    setResult('');setSuggested(null);
  }
  function showAcceptance(value:NonNullable<ReturnType<typeof readAcceptedResult>>) {
    setAcceptedResult(value);
    setAcceptanceOverride(value.id);
    setAcceptanceRevision(current=>current+1);
    setValues(current=>({...current,customer:value.id,version:value.version,key:''}));
    publish('accept',value);
    setResult('');
    setSuggested('derive');
    setDerivationOverride(undefined);setDerivedResult(null);
  }
  function showDerivation(value:DerivedSalesOutcome,source:NonNullable<typeof derivation.order>,currentVersion?:string) {
    setPricingOverride(undefined);setPricingEdit(null);setSavedPrice(null);
    setDerivedResult({...value,source,evidence:derivation.order?.ref.id===source.ref.id?derivation.evidence:undefined});
    setDerivationOverride(source.ref.id);
    setDerivationRevision(current=>current+1);
    setValues(old=>({...old,customer:source.ref.id,sales:value.id,version:currentVersion ?? '',key:'',fulfillment:'',line:'',
      sourceLine:value.lines.length===1?value.lines[0].lineId:''}));
    workflow?.update({customerId:source.ref.id,customerVersion:source.version,customerNumber:{id:source.ref.id,value:source.facts.businessNumber},
      salesId:value.id,salesVersion:currentVersion,salesNumber:{id:value.id,value:value.number},fulfillmentId:undefined,fulfillmentVersion:undefined});
    setResult('');setSuggested(currentVersion?'price':null);
  }
  async function run(action:CheckpointAction) {
    if(action==='depart')return;
    if(!commands?.enabled(action) || pendingRef.current || pendingBlocks(action)) return;
    // A prior independent command stays in the registry; only the selected recovery pointers change.
    durableCreate.current=null;durableAccept.current=null;durableDerive.current=null;durableCommit.current=null;durablePrice.current=null;
    recoveryRequest.current=null;uncertainRef.current=false;setUncertain(false);
    pendingRef.current=true;setPending(true);setResult('');setSuggested(null);
    recoveryAction.current=action==='create' || action==='accept' || action==='derive' || action==='price' || action==='commit'?action:null;
    let request=values;
    try {
      if(action==='create'){
        if(!send || !scope || !validCreate || !customerSelection)return;
        try {
          request={...values,relationship:customerSelection.reference.id,key:crypto.randomUUID(),
            line:createHasItem?crypto.randomUUID():'',product:productSelection?.reference.id ?? '',amount:createAmount ?? '',uom:createUnit.code};
          const lines=createPayload(request).lines.map(line=>({...line,productId:line.productOrSalesLineId}));
          const saved:WorkflowPending={...scope,operation:'CO-create',key:request.key,target:request.relationship,
            submittedAt:new Date().toISOString(),contextIdentity:await createEvidence(request.relationship,lines)};
          durableCreate.current=registerPending(saved);
          workflow?.setUncertain('checkpoint');
        } catch {
          recoveryRequest.current=null;recoveryAction.current=null;
          setResult('ذخیره اطلاعات بازیابی ممکن نیست؛ درخواست ارسال نشد.');return;
        }
      }
      recoveryRequest.current=recoveryAction.current?{...request}:null;
      if(action==='accept'){
        if(!send || !scope || !canAccept || !acceptance.order)return;
        try {
          request={...values,customer:acceptance.order.ref.id,version:acceptance.order.version,key:crypto.randomUUID()};
          recoveryRequest.current=request;
          durableAccept.current=registerPending({...scope,operation:'CO-accept',key:request.key,target:request.customer,
            expectedVersion:request.version,businessNumber:acceptance.order.facts.businessNumber,submittedAt:new Date().toISOString()});
          workflow?.setUncertain('checkpoint');
        } catch {
          recoveryRequest.current=null;recoveryAction.current=null;
          setResult('ذخیره اطلاعات بازیابی ممکن نیست؛ درخواست ارسال نشد.');return;
        }
      }
      if(action==='derive'){
        if(!send || !scope || !canDerive || !derivation.order)return;
        try {
          request={...values,customer:derivation.order.ref.id,version:derivation.order.version,key:crypto.randomUUID()};
          durableDerive.current=registerPending({...scope,operation:'DerivedSalesCreate',key:request.key,target:request.customer,expectedVersion:request.version,
            submittedAt:new Date().toISOString(),contextIdentity:await recoveryFingerprint([request.customer,request.version])});
          recoveryRequest.current=request;
          workflow?.setUncertain('checkpoint');
        } catch {
          recoveryRequest.current=null;recoveryAction.current=null;
          setResult('ذخیره اطلاعات بازیابی ممکن نیست؛ درخواست ارسال نشد.');return;
        }
      }
      if(action==='commit'){
        if(!send || !scope || !canCommit || !commitment.order)return;
        try {
          request={...values,sales:commitment.order.ref.id,version:commitment.order.version,key:crypto.randomUUID()};
          durableCommit.current=registerPending({...scope,operation:'SalesCommit',key:request.key,target:request.sales,expectedVersion:request.version,customerOrderId:commitment.order.facts.source?.id ?? null,businessNumber:commitment.order.facts.businessNumber,
            submittedAt:new Date().toISOString(),contextIdentity:await recoveryFingerprint([request.sales,request.version])});
          recoveryRequest.current=request;
          workflow?.setUncertain('checkpoint');
        } catch {
          recoveryRequest.current=null;recoveryAction.current=null;
          setResult('ذخیره اطلاعات بازیابی ممکن نیست؛ درخواست ارسال نشد.');return;
        }
      }
      if(action==='price'){
        if(!send || !scope || !canPrice || !pricing.order || !pricingLine || !pricingEdit)return;
        const amount=pricingEdit.clear?null:proposedAmount;
        const currency=pricingEdit.clear?null:pricingEdit.currency;
        setSavedPrice(null);
        try {
          request={...values,sales:pricing.order.ref.id,sourceLine:pricingLine.lineId,version:pricing.order.version,key:crypto.randomUUID(),
            price:amount ?? '',currency:currency ?? ''};
          durablePrice.current=registerPending({...scope,operation:'SalesPrice',target:request.sales,key:request.key,expectedVersion:request.version,customerOrderId:pricing.order.facts.source?.id ?? null,businessNumber:pricing.order.facts.businessNumber,
            submittedAt:new Date().toISOString(),contextIdentity:await recoveryFingerprint([request.sales,request.version,request.sourceLine,amount,currency])});
          recoveryRequest.current=request;
          workflow?.setUncertain('checkpoint');
        } catch {
          recoveryRequest.current=null;recoveryAction.current=null;
          setResult('ذخیره اطلاعات بازیابی ممکن نیست؛ درخواست ارسال نشد.');return;
        }
      }
      const outcome=await commands.execute(action,request);
      if(outcome.kind==='success') {
        const body=outcome.body;
        if(action==='derive' && durableDerive.current){
          const saved=durableDerive.current;const source=derivation.order;
          if(!source || !validDerivation(body,saved.target) || !matchesDerivedScope(body.lines,source)){
            uncertainRef.current=true;setUncertain(true);setResult('نتیجهٔ ایجاد سفارش فروش قابل تأیید نیست.');return;
          }
          resolvePending(saved,saved.recordId);clearResolved(saved,saved.recordId);
          durableDerive.current=null;recoveryRequest.current=null;recoveryAction.current=null;workflow?.setUncertain(null);
          showDerivation(body,source,body.version);return;
        }
        if(action==='price' && durablePrice.current){await finishPrice(durablePrice.current);return;}
        if(action==='accept' && durableAccept.current){
          const saved=durableAccept.current;
          const accepted=readAcceptedResult(body,saved.target,saved.actorId);
          if(!accepted || accepted.number!==acceptance.order?.facts.businessNumber){
            markRecoveryNeeded(saved,saved.recordId);
            uncertainRef.current=true;setUncertain(true);workflow?.setUncertain('checkpoint');setResult('نتیجه پذیرش قابل تأیید نیست.');return;
          }
          resolvePending(saved,saved.recordId);clearResolved(saved,saved.recordId);
          durableAccept.current=null;recoveryRequest.current=null;recoveryAction.current=null;workflow?.setUncertain(null);
          showAcceptance(accepted);
          return;
        }
        if(action==='commit' && durableCommit.current){
          const saved=durableCommit.current;
          const committed=readCommitment(body,saved.target,saved.actorId,commitment.order ?? undefined);
          if(!committed){uncertainRef.current=true;setUncertain(true);setResult('نتیجهٔ ثبت تعهد قابل تأیید نیست.');return;}
          resolvePending(saved,saved.recordId);clearResolved(saved,saved.recordId);
          durableCommit.current=null;recoveryRequest.current=null;recoveryAction.current=null;workflow?.setUncertain(null);
          showCommitment(committed,body.replayed===true);return;
        }
        if(typeof body.version!=='string' || !body.version.trim() || (['create','derive','plan'].includes(action) && (typeof body.id!=='string' || !body.id.trim()))) { uncertainRef.current=true;setUncertain(true);workflow?.setUncertain('checkpoint');setResult('نتیجه قابل تأیید نیست؛ بازیابی لازم است.');return; }
        setValues(current=>{
          const next={...current,version:body.version as string,key:''};
          if(action==='create' && typeof body.id==='string') { next.customer=body.id;next.sales='';next.fulfillment='';next.sourceLine=''; }
          if(action==='derive' && typeof body.id==='string') { next.sales=body.id;next.fulfillment='';next.line=''; const lines=body.lines;next.sourceLine=Array.isArray(lines) && lines.length===1 && typeof lines[0]?.lineId==='string'?lines[0].lineId:''; }
          return next;
        });
        publish(action,body);
        if(action==='create' && durableCreate.current){resolvePending(durableCreate.current!,durableCreate.current!.recordId);clearResolved(durableCreate.current!,durableCreate.current!.recordId);durableCreate.current=null;workflow?.setUncertain(null);setAcceptanceOverride(undefined);setAcceptedResult(null);}
        if(action==='derive' && durableDerive.current){resolvePending(durableDerive.current,durableDerive.current.recordId);clearResolved(durableDerive.current,durableDerive.current.recordId);durableDerive.current=null;workflow?.setUncertain(null);}
        recoveryRequest.current=null;recoveryAction.current=null;
        setResult(JSON.stringify(body));setSuggested(suggestedAction[action] ?? null);
      }
      else { if(['UnknownOutcome','TechnicalFailure','AuthenticationRequired','RecoveryUnavailable'].includes(outcome.code) || ((action==='create' && durableCreate.current || action==='accept' && durableAccept.current || action==='derive' && durableDerive.current || action==='commit' && durableCommit.current || action==='price' && durablePrice.current) && (outcome.code==='IdempotencyConflict' || outcome.code==='LegacyRecoveryUnavailable' || outcome.code==='InProgress'))){if(action==='accept' && durableAccept.current)markRecoveryNeeded(durableAccept.current,durableAccept.current.recordId);uncertainRef.current=true;setUncertain(true);workflow?.setUncertain('checkpoint');} else if(action==='create' && durableCreate.current || action==='accept' && durableAccept.current || action==='derive' && durableDerive.current || action==='commit' && durableCommit.current || action==='price' && durablePrice.current){const saved=durableCreate.current ?? durableAccept.current ?? durableDerive.current ?? durableCommit.current ?? durablePrice.current;if(saved){resolvePending(saved,saved.recordId);clearResolved(saved,saved.recordId);}durableCreate.current=null;durableAccept.current=null;durableDerive.current=null;durableCommit.current=null;durablePrice.current=null;workflow?.setUncertain(null);} setResult(`عملیات انجام نشد یا نتیجه قابل تأیید نیست: ${outcome.code}`); }
      if(action==='accept' && outcome.kind==='failure' && ['StaleConflict','BusinessPrecondition','BusinessRuleViolation'].includes(outcome.code)){
        setAcceptanceRevision(current=>current+1);
        if(outcome.code==='StaleConflict')setResult('سفارش پس از بازبینی تغییر کرد. اطلاعات تازه را بازبینی و دوباره تأیید کنید.');
        else setResult('شرایط پذیرش سفارش برقرار نیست. اطلاعات جاری را دوباره بررسی کنید.');
      }
      if(action==='accept' && outcome.kind==='failure' && ['UnknownOutcome','TechnicalFailure','AuthenticationRequired','RecoveryUnavailable','IdempotencyConflict','InProgress'].includes(outcome.code))
        setResult(outcome.code==='AuthenticationRequired'?'برای بازیابی، دوباره با هویت ثبت‌کننده وارد شوید. درخواست اصلی محفوظ است.':'نتیجه پذیرش هنوز قابل تأیید نیست. درخواست اصلی محفوظ است.');
      if(action==='derive' && outcome.kind==='failure' && ['StaleConflict','BusinessPrecondition','DuplicateSource'].includes(outcome.code)){
        setDerivationRevision(current=>current+1);
        if(outcome.code==='StaleConflict')setResult('سفارش مبدأ تغییر کرده است. اطلاعات تازه را بازبینی و دوباره تأیید کنید.');
        if(outcome.code==='DuplicateSource')setResult('برای این مبدأ قبلاً سفارش فروش ایجاد شده است.');
      }
      if(action==='price' && outcome.kind==='failure' && ['StaleConflict','BusinessPrecondition','NotFound'].includes(outcome.code)){
        setPricingRevision(current=>current+1);
        if(outcome.code==='StaleConflict')setResult('سفارش پس از بازبینی تغییر کرد. ورودی شما حفظ شد. قیمت را با اطلاعات تازه بازبینی و دوباره تأیید کنید.');
      }
      if(action==='commit' && outcome.kind==='failure' && ['StaleConflict','BusinessPrecondition','BusinessRuleViolation','NotFound'].includes(outcome.code)){
        setCommitRevision(current=>current+1);
        if(outcome.code==='StaleConflict')setResult('سفارش پس از بازبینی تغییر کرد. اطلاعات و شرایط تازه را بازبینی و دوباره تأیید کنید.');
      }
    } catch { uncertainRef.current=true;setUncertain(true);workflow?.setUncertain('checkpoint');setResult('نتیجه نامشخص است؛ تا بازیابی نتیجه فرمان دیگری ارسال نکنید.'); } finally { pendingRef.current=false;setPending(false); }
  }
  async function finishPrice(saved:StoredWorkflowPending) {
    if(!send || !scope || saved.companyId!==scope.companyId || saved.actorId!==scope.actorId || !saved.expectedVersion)throw Error('Invalid scope');
    const response=await send(`/candidate/checkpoint/sales-orders/${encodeURIComponent(saved.target)}/recover-line-price-key`,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({idempotencyKey:saved.key}),cache:'no-store'});const value=await response.json().catch(()=>null);const original=value?.originalRequest;
    const amount=original?.amount===null?null:typeof original?.amount==='string'?canonicalMoney(original.amount):undefined;
    const currency=original?.currency;
    if(!response.ok || value?.replayed!==true || value.id!==saved.target || value.actorId!==saved.actorId || typeof value.version!=='string' || !value.version ||
      original?.schema!==1 || original.id!==saved.target || original.version!==saved.expectedVersion || typeof original.line!=='string' || !original.line ||
      amount===undefined || (original.amount!==null && amount===null) || (amount===null?currency!==null:typeof currency!=='string' || !currency.trim()) ||
      await recoveryFingerprint([saved.target,saved.expectedVersion,original.line,amount,currency])!==saved.contextIdentity)throw Error('Invalid price outcome');
    const current=await new OrderReadClient(send,scope.companyId).sales(saved.target);
    const currentVersion=current.kind==='success'?current.value.version:undefined;
    resolvePending(saved,saved.recordId);clearResolved(saved,saved.recordId);
    durablePrice.current=null;recoveryRequest.current=null;recoveryAction.current=null;
    uncertainRef.current=false;setUncertain(false);workflow?.setUncertain(null);
    workflow?.update({salesId:saved.target,salesVersion:currentVersion,
      salesNumber:current.kind==='success'?{id:saved.target,value:current.value.facts.businessNumber}:undefined});
    setPricingOverride(saved.target);setPricingEdit(null);setPricingRevision(current=>current+1);
    setAction('price');setSavedPrice({amount,currency});setResult('');
  }
  async function recoverCommand(mode:'lookup'|'retry'|'close'='lookup',selected=inlinePending) {
    if(send){
      if(!scope || !context || !selected || pendingRef.current)return;
      try {
        const saved=matchingPending(listPending(scope),scope,context[0],context[1]);
        if(!saved || saved.recordId!==selected.recordId || saved.key!==selected.key || saved.expectedVersion!==selected.expectedVersion)return;
        bindRecovery(saved);
      }catch{return;}
    }else if(!localRecovery)return;
    if(recoveryAction.current==='price' && durablePrice.current){if(pendingRef.current || !uncertainRef.current)return;pendingRef.current=true;setPending(true);try{await finishPrice(durablePrice.current);}catch{setResult('نتیجه اصلی قیمت قابل تأیید نیست.');}finally{pendingRef.current=false;setPending(false);}return;}
    if(recoveryAction.current==='derive' && durableDerive.current && send && scope) {
      if(pendingRef.current || !uncertainRef.current)return;const saved=durableDerive.current;pendingRef.current=true;setPending(true);
      try{if(saved.companyId!==scope.companyId || saved.actorId!==scope.actorId || !saved.expectedVersion || await recoveryFingerprint([saved.target,saved.expectedVersion])!==saved.contextIdentity)throw Error();
        const response=await send(`/candidate/checkpoint/customer-orders/${encodeURIComponent(saved.target)}/recover-derivation`,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({expectedVersion:saved.expectedVersion,idempotencyKey:saved.key})});const value=await response.json().catch(()=>null);
        if(!response.ok || value?.replayed!==true || typeof value.id!=='string' || !value.id || typeof value.version!=='string' || !value.version || !validDerivation(value,saved.target)){setResult(`بازیابی نتیجه را تأیید نکرد: ${value?.code ?? 'UnknownOutcome'}`);return;}
        const reader=new OrderReadClient(send,scope.companyId);
        const [source,current]=await Promise.all([reader.customer(saved.target),reader.sales(value.id)]);
        if(source.kind!=='success' || source.value.facts.state!=='Accepted' || !matchesDerivedScope(value.lines,source.value)){
          setResult('اقلام سفارش بازیابی‌شده با مبدأ قابل تطبیق نیست.');return;
        }
        const currentVersion=current.kind==='success' && current.value.facts.source?.id===saved.target &&
          current.value.facts.state==='Draft'?current.value.version:undefined;
        resolvePending(saved,saved.recordId);clearResolved(saved,saved.recordId);
        durableDerive.current=null;recoveryRequest.current=null;recoveryAction.current=null;
        uncertainRef.current=false;setUncertain(false);workflow?.setUncertain(null);
        setAction('derive');showDerivation(value,source.value,currentVersion);
      }catch{setResult('بازیابی نتیجه در دسترس نیست.');}finally{pendingRef.current=false;setPending(false);}return;
    }
    if(recoveryAction.current==='commit' && durableCommit.current && send && scope) {
      if(pendingRef.current || !uncertainRef.current)return;const saved=durableCommit.current;pendingRef.current=true;setPending(true);
      try{if(saved.companyId!==scope.companyId || saved.actorId!==scope.actorId || !saved.expectedVersion || await recoveryFingerprint([saved.target,saved.expectedVersion])!==saved.contextIdentity)throw Error();
        const response=await send(`/candidate/checkpoint/sales-orders/${encodeURIComponent(saved.target)}/recover-commit`,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({expectedVersion:saved.expectedVersion,idempotencyKey:saved.key})});const value=await response.json().catch(()=>null);
        const committed=response.ok && value?.replayed===true?readCommitment(value,saved.target,saved.actorId):null;
        if(!committed){setResult('نتیجهٔ بازیابی‌شدهٔ تعهد قابل تأیید نیست.');return;}
        resolvePending(saved,saved.recordId);clearResolved(saved,saved.recordId);
        durableCommit.current=null;recoveryRequest.current=null;recoveryAction.current=null;
        uncertainRef.current=false;setUncertain(false);workflow?.setUncertain(null);
        setAction('commit');showCommitment(committed,true);
      }catch{setResult('بازیابی نتیجه در دسترس نیست.');}finally{pendingRef.current=false;setPending(false);}return;
    }
    if(recoveryAction.current==='accept' && durableAccept.current && send) {
      if(pendingRef.current || !uncertainRef.current)return;const saved=durableAccept.current;pendingRef.current=true;setPending(true);
      try{
        if(!scope || saved.companyId!==scope.companyId || saved.actorId!==scope.actorId || !saved.expectedVersion || !commands?.enabled('accept') || !listPending(scope).some(x=>x.recordId===saved.recordId && x.key===saved.key && x.target===saved.target && x.expectedVersion===saved.expectedVersion))return;
        if(mode==='retry' && !window.confirm(`درخواست اصلی پذیرش سفارش ${inlineNumber} بدون تغییر دوباره ارسال می‌شود و ممکن است پذیرش ثبت شود. ادامه می‌دهید؟`))return;
        if(mode==='close' && !window.confirm(`درخواست اصلی پذیرش سفارش ${inlineNumber} در صورت امکان بدون ثبت عملیات بسته می‌شود. اگر قبلاً پذیرش ثبت شده باشد، همان نتیجه بازیابی می‌شود. ادامه می‌دهید؟`))return;
        const route=mode==='retry'?'accept':mode==='close'?'close-acceptance-key':'recover-acceptance';
        const response=await send(`/candidate/checkpoint/customer-orders/${encodeURIComponent(saved.target)}/${route}`,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({expectedVersion:saved.expectedVersion,idempotencyKey:saved.key})});const value=await response.json().catch(()=>null);
        setRecoveryChecks(previous=>({...previous,[saved.recordId]:new Date().toISOString()}));
        const accepted=response.ok && (mode==='retry' || value?.replayed===true)?readAcceptedResult(value,saved.target,saved.actorId):null;
        const closed=response.status===409 && value?.code==='NotApplied';
        if(!accepted && !closed){
          markRecoveryNeeded(saved,saved.recordId);
          setResult(response.status===401 || response.status===403?'برای بازیابی، با هویت و مجوز ثبت‌کننده وارد شوید. درخواست اصلی محفوظ است.':value?.code==='InProgress'?'درخواست اصلی در حال بررسی است؛ دوباره نتیجه را بخوانید.':value?.code==='RecoveryUnavailable'?'سرویس بازیابی در دسترس نیست. درخواست اصلی محفوظ است.':'نتیجهٔ پذیرش هنوز قابل تأیید نیست. بازیابی را دوباره بررسی کنید.');return;
        }
        resolvePending(saved,saved.recordId);clearResolved(saved,saved.recordId);
        durableAccept.current=null;recoveryRequest.current=null;recoveryAction.current=null;uncertainRef.current=false;setUncertain(false);workflow?.setUncertain(null);
        setAction('accept');
        if(accepted)showAcceptance(accepted);
        else {setAcceptanceOverride(saved.target);setAcceptanceRevision(value=>value+1);setResult('درخواست اصلی بدون ثبت پذیرش بسته شد. برای اقدام جدید، اطلاعات را دوباره بررسی کنید.');}
      }catch{setResult('بازیابی نتیجه در دسترس نیست.');}finally{pendingRef.current=false;setPending(false);}return;
    }
    if(recoveryAction.current==='create' && durableCreate.current && send) {
      if(pendingRef.current || !uncertainRef.current)return;const saved=durableCreate.current;pendingRef.current=true;setPending(true);
      try{const response=await send('/candidate/checkpoint/customer-orders/recover-create-key',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({idempotencyKey:saved.key})});const value=await response.json().catch(()=>null);
        if(!response.ok || value?.replayed!==true || value.actorId!==saved.actorId || value.relationshipId!==saved.target || typeof value.id!=='string' || !value.id || typeof value.number!=='string' || !value.number || typeof value.version!=='string' || !value.version || !Array.isArray(value.lines) || await createEvidence(value.relationshipId,value.lines)!==saved.contextIdentity){setResult('نتیجه ایجاد سفارش تأیید نشد و همچنان نامشخص است. درخواست جدید ثبت نکنید؛ برای بررسی با پشتیبانی تماس بگیرید.');return;}
        resolvePending(durableCreate.current!,durableCreate.current!.recordId);clearResolved(durableCreate.current!,durableCreate.current!.recordId);durableCreate.current=null;recoveryRequest.current=null;recoveryAction.current=null;uncertainRef.current=false;setUncertain(false);workflow?.setUncertain(null);setValues(current=>({...current,customer:value.id,version:value.version,key:'',sales:'',fulfillment:'',sourceLine:''}));publish('create',value);setAcceptanceOverride(undefined);setAcceptedResult(null);setSuggested('accept');setResult('نتیجه اصلی ایجاد سفارش بازیابی شد.');
      }catch{setResult('بازیابی نتیجه در دسترس نیست و نتیجه همچنان نامشخص است. اتصال را بررسی کنید؛ اگر مشکل ادامه داشت با پشتیبانی تماس بگیرید.');}finally{pendingRef.current=false;setPending(false);}return;
    }
    const action=recoveryAction.current; const recover=action==='create'?commands?.recoverCreate?.bind(commands):action==='accept'?commands?.recoverAccept?.bind(commands):action==='derive'?commands?.recoverDerive?.bind(commands):action==='commit'?commands?.recoverCommit?.bind(commands):undefined;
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
          return next;
        });
        if(action) publish(action,outcome.body); recoveryRequest.current=null;recoveryAction.current=null;uncertainRef.current=false;setUncertain(false);workflow?.setUncertain(null);setResult(JSON.stringify(outcome.body));
      } else setResult(`بازیابی نتیجه را تأیید نکرد: ${outcome.kind==='failure'?outcome.code:'UnknownOutcome'}`);
    } catch { setResult('نتیجه بازیابی نامشخص است.'); }
    finally { pendingRef.current=false;setPending(false); }
  }
  function chooseAction(next:CheckpointAction, departureId?:string) {
    setAction(next);setReview(false);setSuggested(null);
    if(next==='depart' && next!==action){setDepartureStart(previous=>({entry:previous.entry+1,id:departureId ?? workflow?.current.fulfillmentId}));setResult('');}
    if(next==='deliver' && next!==action){setDeliveryStart(previous=>({entry:previous.entry+1,id:departureId ?? workflow?.current.fulfillmentId}));setResult('');}
    if(next==='destination' && next!==action){setDestinationEntry(count=>count+1);setResult('');}
    if(next!==action)setResult('');
    if(next==='plan' && next!==action){
      setPlanningStart(previous=>({id:action==='commit'?committedResult?.value.id ?? commitment.order?.ref.id:workflow?.current.salesId,entry:previous.entry+1}));
      setResult('');
    }
    if(next==='accept' && next!==action)setAcceptanceRevision(current=>current+1);
    if(next==='derive' && next!==action)setDerivationRevision(current=>current+1);
    if(next==='price' && next!==action)setPricingRevision(current=>current+1);
    if(next==='commit' && next!==action){
      setCommitRevision(current=>current+1);
      if(action==='price' && pricing.order){
        setCommitOverride(pricing.order.ref.id);setCommittedResult(null);
      }
    }

  }
  const actionLabel=actions.find(([id])=>id===action)![1];
  const createDisabled=pending || review;
  const canReview=commands?.enabled(action) && !pending && !pendingBlocks(action) &&
    (action!=='create' || validCreate) && (action!=='accept' || canAccept) && (action!=='derive' || canDerive) &&
    (action!=='price' || canPrice) && (action!=='commit' || canCommit);
  const reviewLabel=action==='price'?'ثبت قیمت':action==='derive'?'ایجاد سفارش فروش':actionLabel;
  const current=workflow?.current;
  const currentCustomerNumber=action==='accept'?acceptance.order?.facts.businessNumber ??
    (current?.customerNumber?.id===acceptanceId?current?.customerNumber?.value:undefined):
    current?.customerNumber?.id===current?.customerId?current?.customerNumber?.value:undefined;
  const currentSalesNumber=current?.salesNumber?.id===current?.salesId?current?.salesNumber?.value:undefined;
  return <section aria-label="فرمان‌های مسیر سفارش تا تحویل" className="journey-workspace"><h2>مسیر سفارش تا تحویل</h2>
    <p className="journey-intro">یک اقدام را انتخاب کنید. اطلاعات واردشده هنگام جابه‌جایی میان اقدامات حفظ می‌شود؛ هر ثبت نیاز به تأیید جداگانه دارد.</p>
    {action!=='destination' && action!=='depart' && action!=='deliver' && <div className="journey-context" aria-label="مراجع انتخاب‌شده" hidden={action==='create' || action==='derive' || action==='price' || action==='commit'}><strong>مراجع جاری</strong>
      <span>سفارش مشتری: {currentCustomerNumber?<bdi>{currentCustomerNumber}</bdi>:action==='accept' && acceptanceId?'در انتظار خواندن':current?.customerId && action!=='accept' ? <bdi>{current.customerId}</bdi> : 'انتخاب نشده'}</span>
      {action!=='accept' && <><span>سفارش فروش: {current?.salesId ? <bdi>{currentSalesNumber ?? current.salesId}</bdi> : 'انتخاب نشده'}</span>
      <span>اجرا: {current?.fulfillmentId ? <bdi>{current.fulfillmentId}</bdi> : 'انتخاب نشده'}</span><span>سند تحویل: {current?.documentId ? <bdi>{current.documentId}</bdi> : 'ثبت نشده یا انتخاب نشده'}</span></>}
    </div>}
    <div className="journey-action-picker"><label htmlFor="journey-action">انتخاب اقدام</label><select id="journey-action" value={action} disabled={pending} onChange={e=>chooseAction(e.target.value as CheckpointAction)}>{actions.map(([id,label])=><option key={id} value={id}>{label}</option>)}</select>{actionHelp[action] && <p>{actionHelp[action]}</p>}</div>
    <div className="journey-form">{action!=='destination' && action!=='depart' && action!=='deliver' && <h3>{actionLabel}</h3>}
    {send && scope && <FulfillmentDestination key={'destination:'+scope.companyId+':'+scope.actorId}
      send={send} scope={scope} active={action==='destination'} entry={destinationEntry} initialId={workflow?.current.fulfillmentId}
      allowed={!!commands?.enabled('destination')} disabled={pending}
      onRecover={()=>{setAction('destination');setReview(false);setResult('');setSuggested(null);workflow?.navigateToJourney?.();}}
      onDeparture={view=>chooseAction('depart',view.reference.id)}/>}
    {send && scope && <PhysicalDeparture key={'departure:'+scope.companyId+':'+scope.actorId}
      send={send} scope={scope} active={action==='depart'} entry={departureStart.entry} initialId={departureStart.id ?? workflow?.current.fulfillmentId}
      allowed={!!commands?.enabled('depart')} disabled={pending}
      onRecover={()=>{chooseAction('depart');workflow?.navigateToJourney?.();}}
      onDestination={commands?.enabled('destination')?view=>{
        workflow?.update({fulfillmentId:view.reference.id,fulfillmentVersion:view.version,warehouseId:view.warehouseId});
        chooseAction('destination');
      }:undefined}
      onDelivery={view=>chooseAction('deliver',view.reference.id)}/>}
    {send && scope && <SuccessfulDelivery key={'delivery:'+scope.companyId+':'+scope.actorId}
      send={send} scope={scope} active={journeyVisible && action==='deliver'} entry={deliveryStart.entry} initialId={deliveryStart.id}
      allowed={!!commands?.enabled('deliver')} disabled={pending} onDocument={onOpenDocument}
      onProgress={onOpenOperations} onContext={view=>workflow?.update({
        fulfillmentId:view.reference.id,fulfillmentVersion:view.version,salesId:view.salesOrder.id,
        salesNumber:{id:view.salesOrder.id,value:view.salesOrderNumber},deliveryId:view.outcome?.delivery.id,documentId:view.outcome?.document.id
      })}
      onRecover={()=>{setAction('deliver');setReview(false);setResult('');setSuggested(null);workflow?.navigateToJourney?.();}}/>}
    {action==='deliver' && (!send || !scope) && <><p role="status">زمینهٔ شرکت برای خواندن تحویل در دسترس نیست.</p>
      <button type="button" disabled>بازبینی ثبت تحویل موفق</button></>}
    {action==='depart' && (!send || !scope) && <><h3>ثبت خروج فیزیکی کالا</h3><p role="status">زمینهٔ شرکت برای خواندن اطلاعات اجرا در دسترس نیست.</p>
      <button type="button" disabled>بازبینی ثبت خروج کالا</button></>}
    {action==='destination' && (!send || !scope) && <><h3>ثبت مقصد تحویل</h3><p role="status">زمینهٔ شرکت برای خواندن اطلاعات اجرا در دسترس نیست.</p>
      <button type="button" disabled>بازبینی مقصد تحویل</button></>}
    {send && scope && <FulfillmentPlanning key={scope.companyId+':'+scope.actorId} send={send} scope={scope} active={action==='plan'}
      initialId={planningStart.id ?? workflow?.current.salesId} entry={planningStart.entry}
      allowed={!!commands?.enabled('plan')} canBrowse={lookupGrants.has('visibility-sales-orders')} disabled={pending}
      onRecover={()=>{setAction('plan');setReview(false);setSuggested(null);workflow?.navigateToJourney?.();}}
      onDestination={commands?.enabled('destination')?()=>chooseAction('destination'):undefined} onOperations={onOpenOperations}/>}
    {action==='plan' && (!send || !scope) && <><p role="status">زمینهٔ شرکت برای برنامه‌ریزی در دسترس نیست.</p>
      <button type="button" disabled>بازبینی برنامه‌ریزی اجرا</button></>}
    {send && scope && <div className="order-create" hidden={action!=='create' || review}>
      <fieldset><legend>اطلاعات مشتری</legend>
        <CustomerOrderReferenceSelector send={send} companyId={scope.companyId} type="CustomerRelationship" value={customerSelection}
          disabled={createDisabled || action!=='create'} onSelect={item=>{setCreateRecoveryTarget(undefined);setCustomerSelection(item);setResult('');}}/>
      </fieldset>
      <fieldset><legend>اقلام سفارش</legend>
        <CustomerOrderReferenceSelector send={send} companyId={scope.companyId} type="Product" value={productSelection}
          disabled={createDisabled || action!=='create'} onSelect={item=>{
            if(item?.reference.id!==productSelection?.reference.id)setCreateUnit({code:'',label:''});
            if(!item)setCreateQuantity('');
            setProductSelection(item);
          }}/>
        <div className="order-create-quantity">
          <label>مقدار<input dir="ltr" inputMode="decimal" maxLength={40} disabled={!productSelection || createDisabled}
            value={createQuantity} onChange={event=>setCreateQuantity(event.target.value)} /></label>
          <UnitReferenceSelector key={productSelection?.reference.id ?? ''} send={send} productId={productSelection?.reference.id ?? ''}
            businessLabel value={createUnit.code} disabled={createDisabled} onSelect={(code,label)=>setCreateUnit({code,label})}/>
        </div>
        {createQuantity.trim() && !createAmount && <p role="status">مقدار معتبر و بزرگ‌تر از صفر وارد کنید.</p>}
      </fieldset>
    </div>}
    {action==='accept' && <div className="acceptance-form">
      <section aria-label="سفارش مورد بررسی"><h4>سفارش مورد بررسی</h4>
        {send && scope && <CustomerAcceptanceSelector send={send} companyId={scope.companyId} canBrowse={lookupGrants.has('visibility-sales-attention')}
          order={acceptance.order} disabled={pending || review} onSelect={ref=>{
            if(ref && (ref.companyId!==scope.companyId || ref.objectType!=='CustomerOrder'))return;
            setAcceptanceOverride(ref?.id ?? null);setAcceptanceRevision(current=>current+1);
            setAcceptedResult(null);setResult('');setSuggested(null);
          }}/>}
        {!scope && <p role="status">زمینهٔ شرکت برای خواندن سفارش در دسترس نیست.</p>}
        {acceptanceId && <button type="button" disabled={pending || review || acceptance.busy}
          onClick={()=>setAcceptanceRevision(current=>current+1)}>خواندن دوبارهٔ سفارش</button>}
        {acceptance.busy && !acceptance.order && <p role="status">در حال خواندن سفارش…</p>}
        {acceptance.error && <p role="alert">{acceptance.error}</p>}
      </section>
      {acceptance.order && !review && <section aria-label="اطلاعات و اقلام سفارش"><h4>اطلاعات و اقلام سفارش</h4>
        <CustomerAcceptanceSummary order={acceptance.order} evidence={acceptance.evidence}/>
      </section>}
      {acceptance.order && <section aria-label="شرایط پذیرش سفارش"><h4>شرایط پذیرش سفارش</h4>
        <CustomerAcceptanceConditions order={acceptance.order} evidence={acceptance.evidence} allowed={!!commands?.enabled('accept')} hasPending={inlinePending?.operation==='CO-accept'}/>
      </section>}
    </div>}
    {action==='derive' && <div className="acceptance-form">
      <section aria-label="سفارش مشتری مبدأ"><h4>سفارش مشتری مبدأ</h4>
        {send && scope && <CustomerAcceptanceSelector mode="derive" send={send} companyId={scope.companyId}
          canBrowse={lookupGrants.has('visibility-sales-attention') && lookupGrants.has('sales-read')}
          order={derivation.order} disabled={pending || review} onSelect={ref=>{
            if(ref && (ref.companyId!==scope.companyId || ref.objectType!=='CustomerOrder'))return;
            setDerivationOverride(ref?.id ?? null);setDerivationRevision(current=>current+1);
            setDerivedResult(null);setResult('');setSuggested(null);
          }}/>}
        {!scope && <p role="status">زمینهٔ شرکت برای خواندن سفارش در دسترس نیست.</p>}
        {derivationId && <button type="button" disabled={pending || review || derivation.busy}
          onClick={()=>setDerivationRevision(current=>current+1)}>خواندن دوبارهٔ سفارش مبدأ</button>}
        {derivation.busy && !derivation.order && <p role="status">در حال خواندن سفارش مبدأ…</p>}
        {derivation.error && <p role="alert">{derivation.error}</p>}
      </section>
      {derivation.order && !review && !derivedResult && <section aria-label="اطلاعات و اقلام سفارش"><h4>اطلاعات و اقلام سفارش</h4>
        <CustomerAcceptanceSummary order={derivation.order} evidence={derivation.evidence}/>
      </section>}
      {derivation.order && <section aria-label="شرایط ایجاد سفارش فروش"><h4>شرایط ایجاد سفارش فروش</h4>
        <DerivationConditions source={derivation.order} evidence={derivation.evidence} allowed={!!commands?.enabled('derive')} onOpenSales={onOpenSales}/>
      </section>}
    </div>}
    {action==='price' && <div className="acceptance-form">
      <section aria-label="سفارش فروش"><h4>سفارش فروش</h4>
        {send && scope && <PricingOrderSelector send={send} companyId={scope.companyId} canBrowse={lookupGrants.has('visibility-sales-orders')}
          order={pricing.order} disabled={pending || review} onSelect={ref=>{
            if(ref && (ref.companyId!==scope.companyId || ref.objectType!=='SalesOrder'))return;
            setPricingOverride(ref?.id ?? null);setPricingRevision(current=>current+1);
            setPricingEdit(null);setSavedPrice(null);setResult('');
          }}/>}
        {!scope && <p role="status">زمینهٔ شرکت برای خواندن سفارش در دسترس نیست.</p>}
        {pricingId && <button type="button" disabled={pending || review || pricing.busy}
          onClick={()=>setPricingRevision(current=>current+1)}>خواندن دوبارهٔ سفارش فروش</button>}
        {pricing.busy && <p role="status">در حال خواندن سفارش فروش…</p>}
        {pricing.error && <p role="alert">{pricing.error}</p>}
        {pricing.order && <PricingContext order={pricing.order} evidence={pricing.evidence}/>}
        {pricing.order && pricing.order.facts.state!=='Draft' && <p role="status">قیمت‌گذاری برای سفارش فروش پیش‌نویس در دسترس است.</p>}
      </section>
      {pricing.order && !review && <section aria-label="اقلام سفارش"><h4>اقلام سفارش</h4>
        <PricingLines order={pricing.order} evidence={pricing.evidence} selected={pricingEdit?.lineId}
          disabled={pending || pendingBlocks('price') || !commands?.enabled('price')} onSelect={line=>{
            const price=savedMoney(line.price);
            setPricingEdit({lineId:line.lineId,amount:price?.amount ?? '',currency:price?.currency ?? '',clear:false});
            setSavedPrice(null);setResult('');
          }}/>
      </section>}
      {pricing.order?.facts.state==='Draft' && pricingEdit && pricingLine && !review && <section aria-label="ویرایش قیمت ردیف"><h4>ویرایش قیمت ردیف</h4>
        <PricingProposal line={pricingLine} evidence={pricing.evidence} amount={proposedAmount} currency={pricingEdit.currency} clear={pricingEdit.clear}/>
        <fieldset disabled={pending || pendingBlocks('price')} className="pricing-editor">
          {priorPrice && <label><input type="checkbox" checked={pricingEdit.clear} onChange={event=>setPricingEdit({...pricingEdit,clear:event.target.checked})}/> پاک کردن قیمت ثبت‌شده</label>}
          {!pricingEdit.clear && <div className="order-create-quantity">
            <label>قیمت واحد<input dir="ltr" inputMode="decimal" value={pricingEdit.amount}
              onChange={event=>setPricingEdit({...pricingEdit,amount:event.target.value})}/></label>
            <label>ارز معامله<input dir="ltr" value={pricingEdit.currency} onChange={event=>setPricingEdit({...pricingEdit,currency:event.target.value})} placeholder="IRR"/></label>
          </div>}
          {!pricingEdit.clear && <p className="hint">کد ارز معامله را وارد کنید. IRR کد ریال ایران است.</p>}
          {!pricingEdit.clear && proposedAmount===null && <p role="status">{pricingEdit.amount.trim()?'قیمت در قالب یا دامنهٔ اعشاری معتبر نیست.':'قیمت واحد را وارد کنید.'}</p>}
          {!pricingEdit.clear && !pricingEdit.currency.trim() && <p role="status">ارز معامله را وارد کنید.</p>}
        </fieldset>
      </section>}
    </div>}
    {action==='commit' && <div className="acceptance-form">
      <section aria-label="سفارش مورد بررسی"><h4>سفارش مورد بررسی</h4>
        {send && scope && <PricingOrderSelector send={send} companyId={scope.companyId} canBrowse={lookupGrants.has('visibility-sales-orders')}
          order={commitment.order} disabled={pending || review} onSelect={ref=>{
            if(ref && (ref.companyId!==scope.companyId || ref.objectType!=='SalesOrder'))return;
            setCommitOverride(ref?.id ?? null);setCommitRevision(current=>current+1);setCommittedResult(null);setResult('');
          }}/>}
        {!scope && <p role="status">زمینهٔ شرکت برای خواندن سفارش در دسترس نیست.</p>}
        {commitId && <button type="button" disabled={pending || review || commitment.busy}
          onClick={()=>setCommitRevision(current=>current+1)}>خواندن دوبارهٔ سفارش و شرایط تعهد</button>}
        {commitment.busy && <p role="status">در حال خواندن سفارش فروش…</p>}
        {commitment.error && <p role="alert">{commitment.error}</p>}
        {commitment.order && <PricingContext order={commitment.order} evidence={commitment.evidence}/>}
      </section>
      {commitment.order && !review && !committedResult && <section aria-label="اقلام و اطلاعات مالی سفارش"><h4>اقلام و اطلاعات مالی سفارش</h4>
        <PricingLines order={commitment.order} evidence={commitment.evidence}/>
      </section>}
      {commitment.order && !committedResult && <section aria-label="شرایط ثبت تعهد فروش"><h4>شرایط ثبت تعهد فروش</h4>
        <CommitmentConditions order={commitment.order} evidence={commitment.evidence} checks={commitChecks} allowed={!!commands?.enabled('commit')}
          onPricing={!pending && !review && commands?.enabled('price')?()=>{
            setPricingOverride(commitment.order!.ref.id);setPricingEdit(null);setSavedPrice(null);chooseAction('price');
          }:undefined}
          onApproval={!pending && !review && onOpenApproval && (lookupGrants.has('workflow-record') || lookupGrants.has('workflow-applicability'))
            ?()=>onOpenApproval(commitment.order!.ref.id):undefined}/>
      </section>}
      {commitment.order?.facts.state==='Draft' && !committedResult && <section aria-label="آثار ثبت تعهد"><h4>آثار ثبت تعهد</h4><CommitmentEffects/></section>}
    </div>}
    {!commands?.enabled(action) && <p role="status">این اقدام در دسترسی فعلی در دسترس نیست.</p>}
    {action!=='plan' && action!=='destination' && action!=='depart' && action!=='deliver' && (!review ? (!acceptedResult || action!=='accept' || acceptedResult.id!==acceptanceId) && (action!=='derive' || !derivedResult) && (action!=='commit' || !committedResult) &&
      <button type="button" className="button" disabled={!canReview} onClick={()=>{setReviewedValues(reviewSnapshot());setReview(true);}}>بازبینی {reviewLabel}</button> : <div className="journey-confirm" role="group" aria-label="بازبینی و تأیید اقدام"><strong>{action==='derive' || action==='commit'?'بازبینی و تأیید':`تأیید ${reviewLabel}`}</strong>
      {action==='create' ? <dl className="order-create-summary">
        <dt>مشتری</dt><dd>{customerSelection?.displayName?.trim() || 'مشتری بدون نام'}</dd>
        {productSelection ? <><dt>کالا</dt><dd>{productSelection.displayName?.trim() || 'کالای بدون نام'}</dd><dt>مقدار</dt><dd>{createAmount}</dd><dt>واحد اندازه‌گیری</dt><dd>{createUnit.label}</dd></>
          : <><dt>اقلام سفارش</dt><dd>بدون کالا</dd></>}
      </dl> : action==='accept' && acceptance.order ? <CustomerAcceptanceSummary order={acceptance.order} evidence={acceptance.evidence}/>
        : action==='derive' && derivation.order ? <DerivationReview source={derivation.order} evidence={derivation.evidence}/>
        : action==='price' && pricing.order && pricingLine && pricingEdit ? <>
          <PricingContext order={pricing.order} evidence={pricing.evidence}/>
          <PricingProposal line={pricingLine} evidence={pricing.evidence} amount={proposedAmount} currency={pricingEdit.currency} clear={pricingEdit.clear}/>
          <p>این تغییر در پیش‌نویس ثبت می‌شود. تعهد فروش مرحله‌ای جداگانه است.</p></>
        : action==='commit' && commitment.order ? <>
          <PricingContext order={commitment.order} evidence={commitment.evidence}/>
          <PricingLines order={commitment.order} evidence={commitment.evidence}/>
        </>
        : <p>پیش از ثبت، مقادیر بالا و مرجع انتخاب‌شده را بررسی کنید.</p>}
      <button type="button" className="button" disabled={!canReview} onClick={()=>{setReview(false);if(reviewedValues!==reviewSnapshot()){setResult('اطلاعات تغییر کرده است؛ لطفاً دوباره بازبینی کنید.');return;}void run(action);}}>تأیید و {reviewLabel}</button> <button type="button" disabled={pending} onClick={()=>setReview(false)}>بازگشت به ویرایش</button></div>)}
    </div>
    {(inlinePending || localRecovery) && <p role="status">نتیجهٔ درخواست پیشین {inlineNumber && <bdi>{inlineNumber}</bdi>} نامشخص است. اقدامات وابسته تا تعیین تکلیف محدود می‌مانند.</p>}
    {((inlinePending?.operation==='CO-create') || (localRecovery && action==='create')) && <button id="checkpoint-recovery" type="button" disabled={pending} onClick={()=>void recoverCommand()}>بازیابی نتیجهٔ ایجاد سفارش مشتری</button>}
    {((inlinePending?.operation==='CO-accept') || (localRecovery && action==='accept')) && <section className="journey-confirm" aria-label="بازیابی پذیرش سفارش مشتری">
      <h4>بازیابی پذیرش سفارش مشتری {inlineNumber && <bdi>{inlineNumber}</bdi>}</h4>
      {inlinePending && <><p>زمان ثبت درخواست اصلی: <BusinessTime value={inlinePending.submittedAt}/></p>{recoveryChecks[inlinePending.recordId] && <p>زمان آخرین بررسی نتیجه (محلی): <BusinessTime value={recoveryChecks[inlinePending.recordId]}/></p>}</>}
      <button id="checkpoint-recovery" type="button" disabled={pending || !commands?.enabled('accept')} onClick={()=>void recoverCommand()}>بررسی دوباره نتیجه</button>
      {inlinePending?.expectedVersion && <><p>تلاش مجدد ممکن است همان پذیرش اولیه را ثبت کند. تعیین تکلیف بدون ثبت فقط در صورت تأیید سرور درخواست را می‌بندد.</p>
        <button type="button" disabled={pending || !commands?.enabled('accept')} onClick={()=>void recoverCommand('retry')}>تلاش مجدد برای ثبت عملیات</button>
        <button type="button" disabled={pending || !commands?.enabled('accept')} onClick={()=>void recoverCommand('close')}>تعیین تکلیف بدون ثبت عملیات</button></>}
    </section>}
    {((inlinePending?.operation==='DerivedSalesCreate') || (localRecovery && action==='derive')) && <button id="checkpoint-recovery" type="button" disabled={pending} onClick={()=>void recoverCommand()}>بازیابی نتیجهٔ ایجاد سفارش فروش</button>}
    {((inlinePending?.operation==='SalesCommit') || (localRecovery && action==='commit')) && <button id="checkpoint-recovery" type="button" disabled={pending} onClick={()=>void recoverCommand()}>بازیابی نتیجهٔ تعهد فروش</button>}
    {((inlinePending?.operation==='SalesPrice') || (localRecovery && action==='price')) && <button id="checkpoint-recovery" type="button" disabled={pending} onClick={()=>void recoverCommand()}>{'\u0628\u0627\u0632\u06cc\u0627\u0628\u06cc \u0642\u06cc\u0645\u062a'}</button>}
    {result && <JourneyResult value={result} showDetails={false}/>}
    {action==='price' && savedPrice && <SavedPriceResult {...savedPrice}/>}
    {action==='commit' && committedResult?.value.id===commitId && committedResult && <>
      <CommitmentResult value={committedResult.value} current={commitment.order} evidence={commitment.evidence} recovered={committedResult.recovered}/>
      {commitment.order?.facts.state==='Committed' && commands?.enabled('plan') && !pending &&
        <div className="journey-next"><button type="button" onClick={()=>chooseAction('plan')}>بررسی برنامه‌ریزی اجرا</button></div>}
    </>}
    {action==='price' && fullyPriced && !pending && !review && !priceChanged && commands?.enabled('commit') &&
      <div className="journey-next"><p>برای همهٔ اقلام قیمت ثبت شده است. شرایط تعهد در مرحلهٔ بعد جداگانه بررسی می‌شود.</p>
        <button type="button" onClick={()=>chooseAction('commit')}>بررسی ثبت تعهد فروش</button></div>}
    {action==='accept' && acceptedResult?.id===acceptanceId && acceptedResult && <CustomerAcceptanceResult value={acceptedResult}/>}
    {action==='derive' && derivedResult?.sourceOrderId===derivationId && derivedResult &&
      <DerivationResult value={derivedResult} source={derivedResult.source} evidence={derivation.evidence ?? derivedResult.evidence}/>}
    {suggested && commands?.enabled(suggested) && <div className="journey-next"><div><strong>ادامهٔ مسیر</strong><p>در صورت نیاز، اطلاعات اقدام بعدی را بررسی کنید. هیچ عملی به‌صورت خودکار ثبت نمی‌شود.</p></div><button type="button" disabled={pending} onClick={()=>chooseAction(suggested)}>{suggested==='derive'?'ایجاد سفارش فروش از این سفارش مشتری':action==='derive' && suggested==='price'?'ادامه به قیمت‌گذاری سفارش فروش':`بررسی ${actions.find(([id])=>id===suggested)?.[1]}`}</button></div>}
    {workflow?.current.documentId && onOpenDocument && <div className="journey-next"><div><strong>سند تحویل مرتبط</strong><p>جزئیات سند ثبت‌شده را مشاهده کنید.</p></div><button type="button" onClick={()=>onOpenDocument(workflow.current.documentId!)}>مشاهده سند تحویل</button></div>}
  </section>;
}
