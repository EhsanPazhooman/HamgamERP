import {BusinessTime} from './BusinessTime';
import {useCallback,useEffect,useRef,useState} from 'react';
import {BusinessQuantity} from './BusinessQuantity';
import {optionalRead} from './CustomerOrderAcceptance';
import {ReferenceLookupError,ReferencePicker,type ReferencePage} from './CustomerOrderReferenceSelector';
import type {OrderView,SalesOrderFacts} from './order-read-client';
import {clearResolved,isOperationBlocked,listPending,registerPending,resolvePending,type PendingRecord,type PendingScope} from './PendingOperationRegistryV2';
import {planFingerprint,type PlanEvidence} from './planRecoveryEvidence';
import {positiveQuantity} from './quantity-input';
import {canonicalMoney,sumLineAmounts} from './sales-money';
import {PricingContext,PricingOrderSelector,useSalesOrderPricing} from './SalesOrderPricing';
import {usePendingSelection} from './usePendingSelection';
import {useWorkflow} from './workflow';

type Send=(path:string,init:RequestInit)=>Promise<Response>;
type Order=OrderView<SalesOrderFacts>;
type Warehouse={reference:{id:string;companyId:string;objectType:'Warehouse'};displayName:string|null};
type Amount={amount:string;uom:string};
type Allocation={lineId:string;salesOrderLineId:string;quantity:Amount};
type Plan={id:string;number:string;version:string;warehouseId:string;salesOrderId:string;lines:Allocation[]};
type CurrentPlan=Omit<Plan,'salesOrderId'> & {state:string;destinationReady:boolean|null};
const metrics=['committed','delivered','terminated','remaining','openAllocated','unallocated'] as const;
type Capacity=Record<typeof metrics[number],string> & {lineId:string;productId:string;uom:string};
type Progress={companyId:string;salesOrderId:string;salesVersion:string;lines:Capacity[];fulfillments:unknown[]};
type Evidence={state:'ready';value:Progress;lines:Map<string,Capacity>} | {state:'stale'|'unavailable'|'inconsistent'};
type Proposal={lineId:string;amount:string;uom:string;capacity:string};
const metricLabels=['مقدار تعهدشده','تحویل موفق','خاتمه‌یافته','باقی‌ماندهٔ قابل اجرا','تخصیص باز اجرا','ظرفیت قابل تخصیص'];
const planStates:Record<string,string>={Planned:'برنامه‌ریزی‌شده',InProgress:'در حال اجرا',Completed:'تکمیل‌شده',Cancelled:'لغوشده'};
const missing='در دسترس نیست';
const componentPath='/candidate/checkpoint';
const jsonHeaders={'Content-Type':'application/json'};
const enough=(capacity:string,amount:string)=>!sumLineAmounts([capacity,'-'+amount]).startsWith('-');
const decimal=(value:unknown)=>typeof value==='string' && !value.startsWith('-')?canonicalMoney(value):null;
const text=(value:unknown):value is string=>typeof value==='string' && !!value.trim();
const warehousePath=(id:string)=>'/candidate/reference/warehouses/'+encodeURIComponent(id);
function quantity(amount:string|null,uom:string) {
  return amount===null?missing:<><BusinessQuantity value={amount}/> <bdi>{uom}</bdi></>;
}
function isWarehouse(item:Warehouse,companyId:string) {
  return item?.reference?.companyId===companyId && item.reference.objectType==='Warehouse' && text(item.reference.id) &&
    (item.displayName===null || text(item.displayName));
}
function WarehousePicker({send,scope,value,disabled,onSelect}:{
  send:Send;scope:PendingScope;value:Warehouse|null;disabled:boolean;onSelect:(item:Warehouse|null)=>void;
}) {
  const load=useCallback(async(search:string,cursor:string|null,signal:AbortSignal):Promise<ReferencePage<Warehouse>>=>{
    const params=new URLSearchParams({limit:'25'});
    if(search)params.set('q',search);
    if(cursor)params.set('cursor',cursor);
    const response=await send('/candidate/reference/warehouses?'+params,{method:'GET',cache:'no-store',signal});
    if(response.status===401 || response.status===403)throw new ReferenceLookupError('مجوز خواندن فهرست انبارها را ندارید.');
    if(!response.ok)throw Error();
    const page=await response.json();
    if(!Array.isArray(page?.items) || page.items.length>25 || !page.items.every((item:Warehouse)=>isWarehouse(item,scope.companyId)))throw Error();
    return page;
  },[send,scope.companyId]);
  return <ReferencePicker label="انبار" searchLabel="جست‌وجوی نام انبار" placeholder="نام انبار"
    fallback="انبار بدون نام ثبت‌شده" noResults="انباری با این نام پیدا نشد." load={load} value={value} disabled={disabled} onSelect={onSelect}/>;
}

async function readCapacity(send:Send,order:Order,signal?:AbortSignal):Promise<Evidence> {
  const progress:Progress|null=await optionalRead(send,componentPath+'/sales-orders/'+encodeURIComponent(order.ref.id)+'/fulfillment-progress',signal);
  if(!progress)return {state:'unavailable'};
  if(progress.companyId!==order.ref.companyId || progress.salesOrderId!==order.ref.id || !text(progress.salesVersion))return {state:'inconsistent'};
  if(progress.salesVersion!==order.version)return {state:'stale'};
  const goods=order.facts.commitment?.lines.filter(line=>line.productKind==='Good') ?? [];
  if(!Array.isArray(progress.lines) || progress.lines.length!==goods.length || !Array.isArray(progress.fulfillments))return {state:'inconsistent'};
  const lines=new Map<string,Capacity>();
  const source=new Map(goods.map(line=>[line.lineId,line]));
  for(const entry of progress.lines){
    const line=source.get(entry?.lineId);
    if(!line || lines.has(line.lineId) || entry.productId!==line.productId || entry.uom!==line.quantity.uom)return {state:'inconsistent'};
    const [committed,delivered,terminated,remaining,openAllocated,unallocated]=metrics.map(metric=>decimal(entry[metric]));
    if(committed===null || delivered===null || terminated===null || remaining===null || openAllocated===null || unallocated===null ||
      committed!==decimal(line.quantity.amount) || sumLineAmounts([delivered,terminated,remaining])!==committed ||
      sumLineAmounts([openAllocated,unallocated])!==remaining)return {state:'inconsistent'};
    lines.set(line.lineId,{...entry,committed,delivered,terminated,remaining,openAllocated,unallocated});
  }
  return {state:'ready',value:progress,lines};
}

function originalPlan(value:Plan,request:PlanEvidence):Plan {
  if(!text(value?.id) || !text(value.number) || !text(value.version) || value.salesOrderId!==request.source ||
    value.warehouseId!==request.warehouse || !Array.isArray(value.lines) || value.lines.length!==request.lines.length ||
    !request.lines.every(line=>value.lines.some(saved=>saved?.lineId===line.id && saved.salesOrderLineId===line.source &&
      saved.quantity?.uom===line.uom && decimal(saved.quantity?.amount)===decimal(line.amount))))throw Error('Unconfirmed planning outcome');
  return value;
}

function currentPlan(values:unknown[],id:string):CurrentPlan|null {
  const plan=values.find(value=>(value as CurrentPlan|null)?.id===id) as (Omit<CurrentPlan,'lines'> & {
    lines:{lineId:string;salesOrderLineId:string;uom:string;allocated:string}[];
  })|undefined;
  if(!plan || !text(plan.number) || !text(plan.version) || !text(plan.warehouseId) || !Object.hasOwn(planStates,plan.state) ||
    !Array.isArray(plan.lines) || !plan.lines.length ||
    !plan.lines.every(line=>text(line?.lineId) && text(line.salesOrderLineId) && text(line.uom) && decimal(line.allocated)!==null))return null;
  return {...plan,lines:plan.lines.map(line=>({lineId:line.lineId,salesOrderLineId:line.salesOrderLineId,
    quantity:{amount:decimal(line.allocated)!,uom:line.uom}}))};
}

export function FulfillmentPlanning({send,scope,active,initialId,entry,canBrowse,allowed,disabled,onRecover,onDestination,onOperations}:{
  send:Send;scope:PendingScope;active:boolean;initialId?:string;entry:number;canBrowse:boolean;allowed:boolean;disabled:boolean;
  onRecover:()=>void;onDestination?:()=>void;onOperations?:()=>void;
}) {
  const workflow=useWorkflow();
  const [selection,setSelection]=useState<{entry:number;id:string|null}>();
  const [pending,setPending]=useState<PendingRecord|null>(null);
  const id=pending?.target ?? (selection?.entry===entry?selection.id ?? undefined:initialId);
  const [revision,setRevision]=useState(0);
  const {order,evidence:names,busy:orderBusy,error:orderError}=useSalesOrderPricing(send,scope.companyId,active?id:undefined,revision);
  const [read,setRead]=useState<{order:Order;evidence:Evidence}|null>(null);
  const [warehouse,setWarehouse]=useState<Warehouse|null>(null);
  const [inputs,setInputs]=useState<{id:string;amounts:Map<string,string>}|null>(null);
  const [stock,setStock]=useState<{order:Order;warehouse:Warehouse;items:Map<string,{onHand:string;reserved:string;uom:string}|null>}|null>(null);
  const [review,setReview]=useState<{order:Order;warehouse:Warehouse;lines:Proposal[]}|null>(null);
  const [result,setResult]=useState<Plan|null>(null);
  const [warehouseName,setWarehouseName]=useState<Warehouse|null>(null);
  const [message,setMessage]=useState('');
  const [busy,setBusy]=useState(false);
  const [unresolved,setUnresolved]=useState(false);
  const [recoveryReview,setRecoveryReview]=useState<'close'|PlanEvidence|null>(null);
  const lock=useRef(false);
  const confirmation=useRef<HTMLButtonElement>(null);
  useEffect(()=>{if(!active)setReview(null);},[active]);
  useEffect(()=>{if(review)confirmation.current?.focus();},[review]);
  usePendingSelection(scope,['FulfillmentPlan'],saved=>{
    if(lock.current)return false;
    setUnresolved(false);setRecoveryReview(null);
    setPending(saved);setSelection({entry,id:saved.target});setReview(null);setResult(null);setMessage('');
    workflow?.setUncertain('plan');onRecover();return true;
  },'fulfillment-plan-recovery');
  useEffect(()=>{
    if(!active)return;
    try {const saved=listPending(scope).find(item=>item.operation==='FulfillmentPlan');if(saved)setPending(current=>current ?? saved);}
    catch {setMessage('اطلاعات بازیابی قابل خواندن نیست.');}
  },[active,scope.companyId,scope.actorId]);
  useEffect(()=>{
    if(!order?.facts.commitment)return;
    const abort=new AbortController();
    void readCapacity(send,order,abort.signal).then(evidence=>{if(!abort.signal.aborted)setRead({order,evidence});});
    return ()=>abort.abort();
  },[order,send]);
  useEffect(()=>{
    if(!order?.facts.commitment || !warehouse)return;
    const abort=new AbortController();
    const goods=new Set(order.facts.commitment.lines.filter(line=>line.productKind==='Good').map(line=>line.productId));
    void Promise.all([...goods].map(async product=>{
      const path=componentPath+'/warehouses/'+encodeURIComponent(warehouse.reference.id)+'/goods/'+encodeURIComponent(product)+'/reservations';
      const value=await optionalRead(send,path,abort.signal);
      const onHand=decimal(value?.onHand?.amount), reserved=decimal(value?.activeReserved?.amount);
      const uom=value?.onHand?.uom;
      return [product,onHand!==null && reserved!==null && text(uom) && value.activeReserved.uom===uom?{onHand,reserved,uom}:null] as const;
    })).then(items=>{if(!abort.signal.aborted)setStock({order,warehouse,items:new Map(items)});});
    return ()=>abort.abort();
  },[order,send,warehouse]);

  const capacity=read?.order===order?read?.evidence:undefined;
  const lines=order?.facts.commitment?.lines ?? [];
  const activeInputs=inputs?.id===id?inputs?.amounts:undefined;
  const warehouseValid=!!warehouse && isWarehouse(warehouse,scope.companyId);
  const canPlan=order?.facts.state==='Committed' && !!order.facts.commitment;
  const blocked=!!id && (workflow?.blocks?.('FulfillmentPlan',id,{customerOrderId:order?order.facts.source?.id ?? null:undefined}) ?? isOperationBlocked(scope,'FulfillmentPlan',id,{customerOrderId:order?order.facts.source?.id ?? null:undefined}));
  const locked=disabled || busy || !!pending || !!review;
  const proposals:Proposal[]=[];
  const errors=new Map<string,string>();
  for(const [lineId,input] of activeInputs ?? []){
    const amount=positiveQuantity(input);
    const line=lines.find(item=>item.lineId===lineId);
    const limit=capacity?.state==='ready'?capacity.lines.get(lineId):null;
    if(line?.productKind!=='Good')errors.set(lineId,'این ردیف کالای تعهدشدهٔ سفارش جاری نیست.');
    else if(!amount)errors.set(lineId,'مقدار مثبت و معتبر وارد کنید.');
    else if(!limit)errors.set(lineId,'ظرفیت این ردیف قابل بررسی نیست.');
    else if(!enough(limit.unallocated,amount))errors.set(lineId,'مقدار از ظرفیت قابل تخصیص بیشتر است.');
    else proposals.push({lineId,amount,uom:limit.uom,capacity:limit.unallocated});
  }
  const ready=!!canPlan && !!id && capacity?.state==='ready' && warehouseValid && allowed && !blocked &&
    !disabled && !busy && !pending && !!proposals.length && !errors.size;
  const actual=result && capacity?.state==='ready'?currentPlan(capacity.value.fulfillments,result.id):null;
  const actualWarehouse=actual?.warehouseId ?? result?.warehouseId;
  useEffect(()=>{
    if(!actualWarehouse)return;
    const abort=new AbortController();
    void optionalRead(send,warehousePath(actualWarehouse),abort.signal).then(value=>{
      if(!abort.signal.aborted && isWarehouse(value,scope.companyId) && value.reference.id===actualWarehouse)setWarehouseName(value);
    });
    return ()=>abort.abort();
  },[actualWarehouse,scope.companyId,send,result]);
  useEffect(()=>{
    if(!result || !order || order.ref.id!==result.salesOrderId)return;
    const source=order.facts.source?.id;
    const only=actual?.lines.length===1?actual.lines[0]:undefined;
    workflow?.update({salesId:order.ref.id,salesVersion:order.version,salesNumber:{id:order.ref.id,value:order.facts.businessNumber},
      customerId:source,customerVersion:undefined,customerNumber:source && names?.sourceNumber?{id:source,value:names.sourceNumber}:undefined,
      fulfillmentId:result.id,fulfillmentVersion:actual?.version,warehouseId:actual?.warehouseId,lineId:only?.lineId,uom:only?.quantity.uom,
      reservationId:undefined,reservationVersion:undefined,departureId:undefined,shipmentId:undefined,deliveryId:undefined,documentId:undefined});
  },[result,order,names?.sourceNumber,capacity]);

  const refresh=()=>{setReview(null);setRevision(value=>value+1);};
  function updateLine(lineId:string,value:string|null){
    if(!id)return;
    const amounts=new Map(activeInputs);
    if(value===null)amounts.delete(lineId);else amounts.set(lineId,value);
    setInputs({id,amounts});
  }
  function finish(saved:PendingRecord,plan?:Plan){
    if(listPending(scope).some(item=>item.recordId===saved.recordId)){
      resolvePending(saved,saved.recordId);
      clearResolved(saved,saved.recordId);
    }
    setSelection({entry,id:saved.target});
    setPending(null);workflow?.setUncertain(null);setReview(null);
    setUnresolved(false);setRecoveryReview(null);
    if(plan){
      setResult(plan);setInputs(null);setMessage('');
    }
    refresh();
  }
  function showRecoveryStatus(status:number,code:unknown){
    if(status===409 && code==='InProgress'){
      setMessage('درخواست در حال بررسی است. پس از پایان پردازش، نتیجه را دوباره بخوانید.');
    }else if(status===503 && code==='UnknownOutcome'){
      setUnresolved(true);
      setMessage('ثبت برنامه هنوز تأیید نشده است. می‌توانید درخواست قبلی را بدون ایجاد برنامه ببندید و ظرفیت جاری را دوباره بررسی کنید.');
    }else if(status===401 || status===403){
      setMessage('برای بررسی نتیجه با همان حساب و مجوز برنامه‌ریزی وارد شوید.');
    }else if(status===409 && code==='CorrelationConflict'){
      setMessage('اطلاعات درخواست با نتیجهٔ ثبت‌شده هم‌خوانی ندارد. درخواست معلق حفظ شد.');
    }else{
      setMessage('بررسی نتیجه در حال حاضر در دسترس نیست. درخواست معلق حفظ شد.');
    }
  }
  function finishNotApplied(saved:PendingRecord){
    finish(saved);
    setMessage('برنامه‌ای با درخواست قبلی ثبت نشد و آن درخواست بسته شد. ظرفیت جاری را بررسی کنید و در صورت نیاز برنامه را دوباره تأیید کنید.');
  }
  async function recover(closeUnused=false){
    if(lock.current || !pending || pending.companyId!==scope.companyId || pending.actorId!==scope.actorId)return;
    lock.current=true;setBusy(true);setRecoveryReview(null);setUnresolved(false);
    try{
      const endpoint=closeUnused?'close-unused-fulfillment-key':'recover-fulfillment-key';
      const response=await send(componentPath+'/sales-orders/'+encodeURIComponent(pending.target)+'/'+endpoint,
        {method:'POST',headers:jsonHeaders,body:JSON.stringify({idempotencyKey:pending.key}),cache:'no-store'});
      const value=await response.json().catch(()=>null);
      if(!response.ok){showRecoveryStatus(response.status,value?.code);return;}
      if(value?.code==='NotApplied'){
        if(value.plan!==undefined || value.originalRequest!==undefined || value.replayed!==undefined)throw Error();
        finishNotApplied(pending);return;
      }
      const original=value?.originalRequest as PlanEvidence|undefined;
      if(value.replayed!==true || original?.source!==pending.target || original.version!==pending.expectedVersion ||
        await planFingerprint(original)!==pending.contextIdentity)throw Error();
      finish(pending,originalPlan(value.plan,original));
    }catch{setMessage('نتیجهٔ درخواست هنوز تأیید نشده است. بازیابی را دوباره بررسی کنید.');}
    finally{lock.current=false;setBusy(false);}
  }
  async function submit(saved:PendingRecord,original:PlanEvidence,retry=false){
    const response=await send(componentPath+'/fulfillments',{method:'POST',headers:jsonHeaders,body:JSON.stringify({
      salesOrderId:original.source,expectedVersion:original.version,warehouseId:original.warehouse,requestKey:saved.key,
      lines:original.lines.map(line=>({lineId:line.id,productOrSalesLineId:line.source,amount:line.amount,uom:line.uom}))
    })});
    const value=await response.json();
    if(response.ok){finish(saved,originalPlan(value,original));return;}
    if(response.status===409 && value?.code==='NotApplied'){
      finishNotApplied(saved);return;
    }
    const knownRejection=(response.status===409 && value?.code==='StaleConflict') ||
      (response.status===422 && value?.code==='BusinessPrecondition') || (response.status===400 && value?.code==='InvalidInput') ||
      (response.status===403 && value?.code==='Unauthorized') || (response.status===404 && value?.code==='NotFound');
    if(knownRejection){
      if(retry){
        setUnresolved(true);
        setMessage('ارسال دوباره پذیرفته نشد. برای بازبینی ظرفیت جاری، ابتدا درخواست پیشین را ببندید.');
      }else{
        finish(saved);
        setMessage(value.code==='Unauthorized'?'مجوز ایجاد برنامه اجرا تأیید نشد.':
          'ثبت انجام نشد. شرایط و ظرفیت جاری را بررسی کنید و برنامه را دوباره بازبینی کنید.');
      }
      return;
    }
    if(response.status===409 && value?.code==='InProgress'){showRecoveryStatus(response.status,value.code);return;}
    throw Error();
  }
  async function openRetry(){
    if(lock.current || !pending?.planRequest || !allowed)return;
    try{
      const original=JSON.parse(pending.planRequest) as PlanEvidence;
      if(original.source!==pending.target || original.version!==pending.expectedVersion ||
        await planFingerprint(original)!==pending.contextIdentity)throw Error();
      setRecoveryReview(original);
    }catch{setMessage('جزئیات درخواست برای ارسال دوباره قابل تأیید نیست. می‌توانید درخواست قبلی را ببندید.');}
  }
  async function retry(){
    if(lock.current || !pending || !recoveryReview || recoveryReview==='close' || !allowed ||
      pending.companyId!==scope.companyId || pending.actorId!==scope.actorId)return;
    lock.current=true;setBusy(true);setUnresolved(false);setRecoveryReview(null);
    try{await submit(pending,recoveryReview,true);}
    catch{setMessage('نتیجهٔ ثبت نامشخص است. ابتدا نتیجهٔ همان درخواست را بازیابی کنید.');}
    finally{lock.current=false;setBusy(false);}
  }
  async function confirm(){
    if(lock.current || !review || !ready || review.order!==order || review.warehouse!==warehouse)return;
    lock.current=true;setBusy(true);setMessage('');
    let saved:PendingRecord|undefined;
    try{
      const current=await readCapacity(send,review.order);
      if(current.state!=='ready' || review.lines.some(line=>current.lines.get(line.lineId)?.unallocated!==line.capacity)){
        setMessage('ظرفیت یا نسخهٔ سفارش تغییر کرده یا در دسترس نیست. اطلاعات جاری را دوباره بازبینی کنید.');refresh();return;
      }
      if((workflow?.blocks?.('FulfillmentPlan',review.order.ref.id,{customerOrderId:review.order.facts.source?.id ?? null}) ?? isOperationBlocked(scope,'FulfillmentPlan',review.order.ref.id,{customerOrderId:review.order.facts.source?.id ?? null})))throw Error();
      const original:PlanEvidence={source:review.order.ref.id,version:review.order.version,warehouse:review.warehouse.reference.id,
        lines:review.lines.map(line=>({id:crypto.randomUUID(),source:line.lineId,amount:line.amount,uom:line.uom})),
        destinationContext:null,destinationAddress:null};
      const key=crypto.randomUUID();
      saved=registerPending({...scope,operation:'FulfillmentPlan',target:original.source,key,expectedVersion:original.version,customerOrderId:review.order.facts.source?.id ?? null,businessNumber:review.order.facts.businessNumber,
        submittedAt:new Date().toISOString(),contextIdentity:await planFingerprint(original),planRequest:JSON.stringify(original)});
      setPending(saved);workflow?.setUncertain('plan');setReview(null);
      await submit(saved,original);
    }catch{
      setReview(null);
      setMessage(saved?'نتیجهٔ ثبت نامشخص است. ابتدا نتیجهٔ همان درخواست را بازیابی کنید.':'آماده‌سازی درخواست کامل نشد. دوباره بازبینی کنید.');
    }finally{lock.current=false;setBusy(false);}
  }

  const product=(lineId:string)=>{const index=lines.findIndex(line=>line.lineId===lineId);return index<0?missing:
    `ردیف ${(index+1).toLocaleString('fa-IR')} · ${names?.products.get(lines[index].productId) ?? (names?'نام کالا در دسترس نیست':'در حال خواندن نام…')}`;};
  const stockItems=stock?.order===order && stock?.warehouse===warehouse?stock?.items:undefined;
  const shownWarehouse=warehouseName?.reference.id===actualWarehouse?warehouseName:warehouse?.reference.id===actualWarehouse?warehouse:null;
  return <div hidden={!active} className="acceptance-form fulfillment-planning" dir="rtl">
    <section aria-label="سفارش مورد بررسی برای برنامه‌ریزی"><h4>سفارش مورد بررسی</h4>
      <PricingOrderSelector send={send} companyId={scope.companyId} canBrowse={canBrowse} state="Committed" order={order} disabled={locked}
        onSelect={ref=>{setSelection({entry,id:ref?.id ?? null});setInputs(null);setResult(null);setMessage('');refresh();}}/>
      {id && <button type="button" disabled={locked || orderBusy} onClick={refresh}>خواندن دوبارهٔ سفارش و ظرفیت</button>}
      {orderBusy && <p role="status">در حال خواندن سفارش فروش…</p>}
      {orderError && <p role="alert">{orderError}</p>}
      {order && <PricingContext order={order} evidence={names}/>}
    </section>
    <section><h4>اقلام تعهد فروش و ظرفیت قابل تخصیص</h4>
      {order?.facts.commitment && capacity?.state!=='ready' && <p role={capacity?'alert':'status'}>{
        capacity?.state==='stale'?'نسخهٔ ظرفیت با نسخهٔ سفارش هم‌خوانی ندارد. دوباره بخوانید.':
        capacity?.state==='inconsistent'?'داده‌های ظرفیت با اقلام تعهد سازگار نیست.':
        capacity?.state==='unavailable'?'اطلاعات معتبر ظرفیت در دسترس نیست.':'در حال خواندن ظرفیت تخصیص…'}</p>}
      {lines.length>0 && <div className="acceptance-lines"><table><thead><tr><th scope="col">ردیف و کالا</th>
        {metricLabels.map(label=><th key={label} scope="col">{label}</th>)}
      </tr></thead><tbody>{lines.map(line=>{
        const row=capacity?.state==='ready'?capacity.lines.get(line.lineId):null;
        return <tr key={line.lineId}><th scope="row">{product(line.lineId)}</th><td>{quantity(line.quantity.amount,line.quantity.uom)}</td>
          {line.productKind==='Service'?<td colSpan={5}>خدمت · خارج از برنامه‌ریزی اجرای فیزیکی</td>:
            metrics.slice(1).map(metric=><td key={metric}>{quantity(row?.[metric] ?? null,line.quantity.uom)}</td>)}</tr>;
      })}</tbody></table></div>}
    </section>
    <section><h4>اطلاعات برنامه اجرا</h4>
      <WarehousePicker send={send} scope={scope} value={warehouse} disabled={locked} onSelect={setWarehouse}/>
      {lines.filter(line=>line.productKind==='Good').map(line=>{
        const limit=capacity?.state==='ready'?capacity.lines.get(line.lineId):null;
        const input=activeInputs?.get(line.lineId);
        const selected=input!==undefined;
        const eligible=canPlan && !!limit && limit.unallocated!=='0';
        const stockRow=stockItems?.get(line.productId);
        const amount=positiveQuantity(input ?? '');
        return <fieldset key={line.lineId} disabled={locked}><legend>{product(line.lineId)}</legend>
          <label><input type="checkbox" checked={selected} disabled={!eligible && !selected}
            onChange={event=>updateLine(line.lineId,event.target.checked?'':null)}/> انتخاب برای برنامه اجرا</label>
          {selected && <div className="order-create-quantity"><label>مقدار برنامه‌ریزی‌شده
            <input dir="ltr" inputMode="decimal" maxLength={40} value={input} onChange={event=>updateLine(line.lineId,event.target.value)}/>
          </label><span>واحد تعهد <bdi>{line.quantity.uom}</bdi></span></div>}
          <button type="button" disabled={!eligible} onClick={()=>limit && updateLine(line.lineId,limit.unallocated)}>تخصیص تمام مقدار قابل تخصیص</button>
          {errors.has(line.lineId) && <p role="status">{errors.get(line.lineId)}</p>}
          {warehouse && <p>{stockRow?<>موجودی فیزیکی {quantity(stockRow.onHand,stockRow.uom)} · رزرو فعال {quantity(stockRow.reserved,stockRow.uom)}</>:
            stockItems?'اطلاعات موجودی و رزرو این کالا در دسترس نیست.':'در حال خواندن موجودی و رزرو انبار…'}</p>}
          {stockRow && stockRow.uom===line.quantity.uom && amount && !enough(stockRow.onHand,amount) && <p>موجودی فیزیکی کمتر از مقدار پیشنهادی است. این کمبود مانع برنامه‌ریزی نیست.</p>}
        </fieldset>;
      })}
    </section>
    <section><h4>شرایط و نتیجه برنامه‌ریزی</h4>
      <ul className="acceptance-conditions">
        <li>{canPlan?'تعهد مؤثر فروش برای این سفارش ثبت شده است.':'برای برنامه‌ریزی، سفارش دارای تعهد مؤثر را انتخاب کنید.'}</li>
        <li>{warehouseValid?'انبار شرکت جاری انتخاب شده است.':'یک انبار از فهرست مجاز شرکت انتخاب کنید.'}</li>
        <li>{allowed?'مجوز اقدام برنامه‌ریزی در دسترس است.':'مجوز اقدام برنامه‌ریزی در دسترس نیست.'}</li>
        <li>{proposals.length && !errors.size?'مقادیر ردیف‌های کالای انتخاب‌شده در محدودهٔ ظرفیت خوانده‌شده‌اند.':'مقدار معتبر و ظرفیت کافی برای هر ردیف کالای انتخاب‌شده لازم است.'}</li>
        {blocked && !pending && <li>برای ادامه، نتیجهٔ درخواست معلق را بررسی کنید.</li>}
      </ul>
      <p>با ایجاد برنامه در وضعیت «برنامه‌ریزی‌شده»، مقدار انتخابی از ظرفیت قابل تخصیص کم می‌شود و باقی‌ماندهٔ قابل اجرای تعهد ثابت می‌ماند.</p>
      <p>رزرو، کسر موجودی، خروج کالا، ارسال، تحویل موفق و صدور سند تحویل در مراحل جداگانه ثبت می‌شوند. مقصد باید پیش از اولین خروج فیزیکی مشخص شود.</p>
    </section>
    <section><h4>بازبینی و تأیید</h4>
      {review && <div className="journey-confirm" role="group" aria-label="بازبینی برنامه‌ریزی اجرا">
        <PricingContext order={review.order} evidence={names}/>
        <p>انبار {review.warehouse.displayName ?? missing} · وضعیت مورد انتظار برنامه‌ریزی‌شده</p>
        <ul>{review.lines.map(line=><li key={line.lineId}><strong>{product(line.lineId)}</strong> · مقدار پیشنهادی {quantity(line.amount,line.uom)} ·
          ظرفیت جاری {quantity(line.capacity,line.uom)} · پیش‌نمایش ظرفیت پس از ایجاد {quantity(sumLineAmounts([line.capacity,'-'+line.amount]),line.uom)}</li>)}</ul>
        <button ref={confirmation} type="button" className="button" disabled={!ready} onClick={()=>void confirm()}>تأیید و ایجاد برنامه اجرا</button>{' '}
        <button type="button" disabled={busy} onClick={()=>setReview(null)}>بازگشت به ویرایش</button>
      </div>}
      {!review && <button type="button" className="button" disabled={!ready} onClick={()=>order && warehouse && setReview({order,warehouse,lines:proposals})}>بازبینی برنامه‌ریزی اجرا</button>}
      {busy && <p role="status">در حال بررسی درخواست…</p>}
      {pending && !busy && <div>
      <p>هدف درخواست اصلی: <bdi>{pending.businessNumber ?? order?.facts.businessNumber ?? pending.target}</bdi> · زمان ثبت درخواست اصلی: <BusinessTime value={pending.submittedAt}/></p>
        <p>تا روشن‌شدن نتیجهٔ درخواست قبلی، ثبت برنامهٔ تازه برای این سفارش متوقف است.</p>
        <button id="fulfillment-plan-recovery" type="button" onClick={()=>void recover()}>بازیابی نتیجهٔ برنامه‌ریزی اجرا</button>
        {unresolved && allowed && !recoveryReview && <>
          {' '}<button type="button" onClick={()=>setRecoveryReview('close')}>بستن درخواست قبلی و بررسی ظرفیت جاری</button>
          {pending.planRequest && <> {' '}<button type="button" onClick={()=>void openRetry()}>بازبینی ارسال دوبارهٔ همان درخواست</button></>}
        </>}
        {recoveryReview && <div className="journey-confirm" role="group" aria-label="تأیید ادامهٔ برنامه‌ریزی">
          {recoveryReview==='close'?<>
            <p>اگر برنامه قبلاً ثبت شده باشد، همان نتیجه بازیابی می‌شود. در غیر این صورت، درخواست قبلی بسته می‌شود تا بعداً قابل اجرا نباشد.</p>
            <button type="button" onClick={()=>void recover(true)}>تأیید بستن درخواست قبلی</button>
          </>:<>
            <p>ارسال دوباره با همان انبار، ردیف‌ها و مقدار انجام می‌شود. اگر قبلاً ثبت شده باشد، همان نتیجه بازیابی می‌شود.</p>
            <ul>{recoveryReview.lines.map(line=><li key={line.id}>{product(line.source)} · {quantity(decimal(line.amount),line.uom)}</li>)}</ul>
            <button type="button" onClick={()=>void retry()}>تأیید ارسال دوبارهٔ همان درخواست</button>
          </>}
          {' '}<button type="button" onClick={()=>setRecoveryReview(null)}>بازگشت به بررسی نتیجه</button>
        </div>}
      </div>}
      {message && <p role="alert">{message}</p>}
    </section>
    {result && <div className="journey-result" role="status">
      <strong>برنامه اجرا با موفقیت ایجاد شد.</strong>
      <dl className="order-create-summary">
        <dt>شمارهٔ اجرا</dt><dd><bdi>{result.number}</bdi></dd>
        <dt>شمارهٔ سفارش فروش</dt><dd><bdi>{order?.facts.businessNumber ?? missing}</bdi></dd>
        <dt>مشتری</dt><dd>{names?.customerName ?? missing}</dd>
        <dt>انبار {actual?'جاری':'هنگام ایجاد'}</dt><dd>{shownWarehouse?.displayName ?? missing}</dd>
        {actual?.state!=='Planned' && <><dt>وضعیت هنگام ایجاد</dt><dd>برنامه‌ریزی‌شده</dd></>}
        <dt>وضعیت جاری اجرا</dt><dd>{actual?planStates[actual.state]:missing}</dd>
      </dl>
      <h5>{actual?'اقلام برنامهٔ جاری':'اقلام ثبت‌شده هنگام ایجاد'}</h5>
      <ul>{(actual?.lines ?? result.lines).map(line=><li key={line.lineId}>{product(line.salesOrderLineId)} · {quantity(decimal(line.quantity.amount),line.quantity.uom)} ·
        ظرفیت قابل تخصیص جاری {quantity(capacity?.state==='ready'?capacity.lines.get(line.salesOrderLineId)?.unallocated ?? null:null,line.quantity.uom)}</li>)}</ul>
      {actual?.state==='Planned' && onDestination && <button type="button" onClick={onDestination}>بررسی ثبت مقصد</button>}{' '}
      {actual && onOperations && <button type="button" onClick={onOperations}>مشاهدهٔ عملیات و پیشرفت اجرا</button>}
    </div>}
  </div>;
}
