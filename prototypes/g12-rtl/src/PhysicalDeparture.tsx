import {useCallback,useEffect,useRef,useState} from 'react';
import {BusinessQuantity} from './BusinessQuantity';
import {BusinessTime} from './BusinessTime';
import {PersianDateTimePicker,useOccurrenceClock} from './PersianDateTimePicker';
import {localDateTimeDraft,validatePickerDraft} from './persian-date-time';
import {ReferenceLookupError,ReferencePicker,type ReferencePage} from './CustomerOrderReferenceSelector';
import {optionalRead} from './CustomerOrderAcceptance';
import {useSalesOrderPricing} from './SalesOrderPricing';
import {clearResolved,isOperationBlocked,listPending,markRecoveryNeeded,registerPending,resolvePending,type PendingRecord,type PendingScope} from './PendingOperationRegistryV2';
import {usePendingSelection} from './usePendingSelection';
import {destinationStates,text,type DestinationTransport,type FulfillmentChoice} from './destination-client';
import {positiveQuantity} from './quantity-input';
import {departureCommand,DepartureReadError,departureFingerprint,departureMessages,maxReservationInput,
  quantityText,quantityValue,readDepartureWorkspace,remainingReservationCapacity,reviewDeparture,savedDeparture,
  type DepartureEffect,type DepartureEvidence,type DepartureFact,type DepartureWorkspace} from './departure-client';
import {useWorkflow} from './workflow';

const title='ثبت خروج فیزیکی کالا';
const unavailable='در دسترس نیست';
const Qty=BusinessQuantity;
const Time=BusinessTime;
function Summary({view,customer}:{view:DepartureWorkspace;customer:string}) {
  return <dl className="order-create-summary">
    <div><dt>شمارهٔ اجرا</dt><dd><bdi>{view.number}</bdi></dd></div>
    <div><dt>سفارش فروش</dt><dd><bdi>{view.salesOrderNumber}</bdi></dd></div>
    {view.hasOrigin && <div><dt>سفارش مشتری مبدأ</dt><dd><bdi>{view.originNumber ?? unavailable}</bdi></dd></div>}
    <div><dt>مشتری</dt><dd>{customer}</dd></div>
    <div><dt>انبار مبدأ</dt><dd>{view.warehouseName ?? unavailable}</dd></div>
    <div><dt>وضعیت فعلی اجرا</dt><dd>{destinationStates[view.state]}</dd></div>
    <div><dt>وضعیت مقصد</dt><dd>{view.destinationStatus==='Recorded'?'ثبت‌شده':view.destinationStatus==='Missing'?'ثبت‌نشده':unavailable}</dd></div>
    {view.destination && <>
      <div><dt>عنوان مقصد</dt><dd dir="auto">{view.destination.context}</dd></div>
      <div><dt>شهر یا محدوده</dt><dd dir="auto">{view.destination.locality}</dd></div>
      <div><dt>نشانی کامل</dt><dd className="destination-address" dir="auto">{view.destination.fullAddress}</dd></div>
      {view.recordedAt && <div><dt>زمان ثبت مقصد</dt><dd><Time value={view.recordedAt}/></dd></div>}
    </>}
  </dl>;
}

const definitive:Record<number,string[]>={
  400:['InvalidInput'],403:['Unauthorized'],404:['NotFound'],409:['StaleConflict'],
  422:['DestinationUnavailable','InsufficientStock','ReservationConflict','InvalidFulfillmentState','InvalidOccurrence','OverDeparture','WarehouseMismatch','BusinessPrecondition']
};

export function PhysicalDeparture({send,scope,active,entry,initialId,allowed,disabled,onRecover,onDelivery,onDestination}:{
  send:DestinationTransport;scope:PendingScope;active:boolean;entry:number;initialId?:string;allowed:boolean;disabled:boolean;
  onRecover:()=>void;onDelivery?:(view:DepartureWorkspace)=>void;onDestination?:(view:DepartureWorkspace)=>void;
}) {
  const workflow=useWorkflow();
  const [selection,setSelection]=useState<{entry:number;id?:string;option?:FulfillmentChoice}>();
  const [pending,setPending]=useState<PendingRecord|null>(null);
  const id=pending?.target ?? (selection?.entry===entry?selection.id:initialId);
  const [revision,setRevision]=useState(0);
  const [read,setRead]=useState<{id:string;revision:number;entry:number;view?:DepartureWorkspace;error?:string}>();
  const [lineId,setLineId]=useState('');
  const [amount,setAmount]=useState('');
  const [occurredAt,setOccurredAt]=useState(()=>localDateTimeDraft(new Date()));
  const [reserved,setReserved]=useState<Record<string,string>>({});
  const [labels,setLabels]=useState<{view:DepartureWorkspace;units:Map<string,string>}>();
  const [review,setReview]=useState<{view:DepartureWorkspace;input:DepartureEvidence;effect:DepartureEffect}|null>(null);
  const [result,setResult]=useState<DepartureFact|null>(null);
  const [busy,setBusy]=useState(false);
  const [checking,setChecking]=useState(false);
  const [close,setClose]=useState(false);
  const [message,setMessage]=useState('');
  const [trace,setTrace]=useState<string|null>(null);
  const [reviewErrors,setReviewErrors]=useState<string[]>([]);
  const lock=useRef(false);
  const reviewing=useRef(false);
  const activeRef=useRef(active);
  activeRef.current=active;
  const confirmButton=useRef<HTMLButtonElement>(null);

  const current=read?.id===id && read?.revision===revision && read?.entry===entry?read:undefined;
  const view=current?.view;
  const sales=useSalesOrderPricing(send,scope.companyId,active?view?.salesOrderId:undefined,revision);
  const customer=sales.evidence?.customerName ?? unavailable;
  const eligibleLines=view?.lines.filter(x=>x.eligible) ?? [];
  const line=eligibleLines.find(x=>x.id===lineId) ?? (eligibleLines.length===1?eligibleLines[0]:undefined);
  const unit=(product:string,code:string)=>code==='EA'?'عدد':labels?.view===view?labels?.units.get(product+'\0'+code) ?? unavailable:unavailable;
  const normalized=positiveQuantity(amount);
  const now=useOccurrenceClock();
  const occurrence=validatePickerDraft(occurredAt,'datetime',{required:true,noFuture:true},now).value;
  const mapping=(line?.reservations ?? []).flatMap(x=>{
    const value=positiveQuantity(reserved[x.id] ?? '');
    return value && line?[{id:x.id,amount:value,uom:line.uom}]:[];
  });
  const invalidMapping=!!line && line.reservations.some(x=>{
    const raw=reserved[x.id]?.trim();
    if(!raw)return false;
    const value=positiveQuantity(raw);
    return !value || quantityValue(value)>quantityValue(x.remaining);
  });
  const withinLimit=!!line?.maximum && !!normalized && quantityValue(normalized)<=quantityValue(line.maximum);
  const validReservation=!!line && !!normalized && !invalidMapping &&
    remainingReservationCapacity(line,normalized,mapping.reduce((sum,x)=>sum+quantityValue(x.amount),0n),view?.policy==='Required');
  const locked=busy || checking || disabled || !!pending || !!review;
  const canEdit=allowed && !locked && !!view && view.blockers.length===0 && !!id && !(workflow?.blocks?.('StockDeparture',id,{customerOrderId:sales.order?sales.order.facts.source?.id ?? null:undefined}) ?? isOperationBlocked(scope,'StockDeparture',id,{customerOrderId:sales.order?sales.order.facts.source?.id ?? null:undefined}));
  const canReview=canEdit && !!line && withinLimit && validReservation && !!occurrence;

  const load=useCallback(async(search:string,cursor:string|null,signal:AbortSignal):Promise<ReferencePage<FulfillmentChoice>>=>{
    const params=new URLSearchParams({limit:'25'});
    if(search)params.set('q',search);
    if(cursor)params.set('cursor',cursor);
    const response=await send('/candidate/checkpoint/departure-fulfillments?'+params,{method:'GET',cache:'no-store',signal});
    if(response.status===401 || response.status===403)throw new ReferenceLookupError(departureMessages.Unauthorized);
    if(!response.ok)throw Error();
    const page=await response.json();
    if(!Array.isArray(page?.items) || page.items.some((x:FulfillmentChoice)=>x?.reference?.companyId!==scope.companyId ||
      x.reference.objectType!=='Fulfillment' || !text(x.reference.id) || !text(x.displayName)))throw Error();
    return page;
  },[scope.companyId,send]);

  function clearDraft(){
    setLineId('');setAmount('');setReserved({});setOccurredAt(localDateTimeDraft(new Date()));setReview(null);setReviewErrors([]);
  }
  function refresh(){clearDraft();setRevision(x=>x+1);}
  function choose(option:FulfillmentChoice|null) {
    setSelection({entry,id:option?.reference.id,option:option ?? undefined});
    if(!option && workflow?.current.fulfillmentId===id)
      workflow?.update({fulfillmentId:undefined,fulfillmentVersion:undefined,warehouseId:undefined,lineId:undefined,uom:undefined,
        reservationId:undefined,reservationVersion:undefined,departureId:undefined,shipmentId:undefined,deliveryId:undefined,documentId:undefined});
    setResult(null);setMessage('');setTrace(null);refresh();
  }

  usePendingSelection(scope,['StockDeparture'],saved=>{
    if(lock.current || reviewing.current)return false;
    setPending(saved);setClose(false);setReview(null);setReviewErrors([]);setMessage('');setTrace(null);setResult(null);onRecover();return true;
  },'departure-recovery');
  useEffect(()=>{
    if(!active)return;
    const loadPending=()=>{
      try{setPending(listPending(scope).find(x=>x.operation==='StockDeparture') ?? null);}
      catch{setMessage('اطلاعات درخواست معلق قابل خواندن نیست.');}
    };
    loadPending();
    window.addEventListener('hamgam-pending-changed',loadPending);
    window.addEventListener('storage',loadPending);
    return ()=>{
      window.removeEventListener('hamgam-pending-changed',loadPending);
      window.removeEventListener('storage',loadPending);
    };
  },[active,scope]);
  useEffect(()=>{
    if(!active || !id)return;
    const controller=new AbortController();
    void readDepartureWorkspace(send,scope.companyId,id,controller.signal).then(view=>{
      if(!controller.signal.aborted)setRead({id,revision,entry,view});
    }).catch(error=>{
      if(!controller.signal.aborted)setRead({id,revision,entry,error:error instanceof DepartureReadError?error.message:'خواندن وضعیت اجرا و موجودی در دسترس نیست.'});
    });
    return ()=>controller.abort();
  },[active,id,revision,entry,scope.companyId,send]);
  useEffect(()=>{
    if(!active || !view)return;
    const controller=new AbortController();
    const products=new Set(view.lines.filter(x=>x.uom!=='EA').map(x=>x.productId));
    void Promise.all([...products].map(async product=>{
      const found=await optionalRead(send,'/candidate/reference/units?'+new URLSearchParams({productId:product}),controller.signal);
      return Array.isArray(found?.items)?found.items.flatMap((x:{code:string;label:string})=>text(x?.code) && text(x.label)?
        [[product+'\0'+x.code,x.label] as const]:[]):[];
    })).then(units=>{if(!controller.signal.aborted)setLabels({view,units:new Map(units.flat())});});
    return ()=>controller.abort();
  },[active,view,send]);
  useEffect(()=>{
    if(!active){setReview(null);setClose(false);}
    if(review)confirmButton.current?.focus();
  },[active,review]);
  useEffect(()=>{clearDraft();setMessage('');setTrace(null);setResult(null);},[entry]);
  useEffect(()=>{
    if(!active || !view || !workflow || pending || result?.fulfillmentId!==view.reference.id)return;
    const salesChanged=workflow.current.salesId!==view.salesOrderId;
    workflow.update({fulfillmentId:view.reference.id,fulfillmentVersion:view.version,warehouseId:view.warehouseId,
      lineId:result.lineId,uom:result.quantity.uom,departureId:result.id,reservationId:undefined,reservationVersion:undefined,
      salesId:view.salesOrderId,salesNumber:{id:view.salesOrderId,value:view.salesOrderNumber},
      ...(salesChanged?{salesVersion:undefined,customerId:undefined,customerVersion:undefined,customerNumber:undefined}:{})});
  },[active,view,result,pending]);

  async function openReview(){
    const occurrence=validatePickerDraft(occurredAt,'datetime',{required:true,noFuture:true}).value;
    if(!view || !line || !canReview || !normalized || !occurrence || reviewing.current)return;
    const input={fulfillment:view.reference.id,line:line.id,version:view.version,warehouse:view.warehouseId,
      amount:normalized,uom:line.uom,occurrence,mapping};
    reviewing.current=true;setChecking(true);setReviewErrors([]);setMessage('');setTrace(null);
    try{
      const answer=await reviewDeparture(send,input);
      if(!activeRef.current)return;
      if(answer.effect)setReview({view,input,effect:answer.effect});
      else setReviewErrors(answer.blockers?.map(x=>x.message) ?? []);
    }catch(error){setMessage(error instanceof DepartureReadError?error.message:'بازبینی خروج قابل تأیید نیست. دوباره تلاش کنید.');}
    finally{reviewing.current=false;setChecking(false);}
  }
  function finish(saved:PendingRecord) {
    if(listPending(scope).some(x=>x.recordId===saved.recordId)){
      resolvePending(scope,saved.recordId);clearResolved(scope,saved.recordId);
    }
    setSelection({entry,id:saved.target});
    setPending(listPending(scope).find(x=>x.operation==='StockDeparture') ?? null);
    setClose(false);refresh();
  }
  async function process(saved:PendingRecord,mode:'submit'|'read'|'close',input?:DepartureEvidence,retry=false) {
    const response=await departureCommand(send,saved,mode,input);
    if(response.kind==='success'){
      finish(saved);setResult(response.fact);setMessage('');setTrace(null);return;
    }
    if(response.kind==='closed'){
      finish(saved);setMessage('درخواست قبلی بسته شد. برای ثبت خروج، شرایط فعلی را دوباره بازبینی کنید.');return;
    }
    setTrace(response.trace);
    if(mode==='submit' && !retry && definitive[response.status]?.includes(response.code))finish(saved);
    else if(mode==='submit')markRecoveryNeeded(scope,saved.recordId);
    setMessage(departureMessages[response.code] ?? departureMessages.UnknownOutcome);
  }
  async function confirm(){
    if(!review || review.view!==view || !allowed || disabled || lock.current || !active)return;
    const input=review.input;
    if(Date.parse(input.occurrence)>Date.now()){setReview(null);setReviewErrors([departureMessages.InvalidOccurrence]);return;}
    lock.current=true;setBusy(true);setMessage('');setTrace(null);
    let saved:PendingRecord|undefined;
    try{
      const submit=async()=>{
        const contextIdentity=await departureFingerprint(input);
        if(!activeRef.current || (workflow?.blocks?.('StockDeparture',input.fulfillment,{customerOrderId:sales.order?sales.order.facts.source?.id ?? null:undefined}) ?? isOperationBlocked(scope,'StockDeparture',input.fulfillment,{customerOrderId:sales.order?sales.order.facts.source?.id ?? null:undefined})))throw Error('Departure blocked');
        saved=registerPending({...scope,operation:'StockDeparture',key:crypto.randomUUID(),target:input.fulfillment,customerOrderId:sales.order?sales.order.facts.source?.id ?? null:undefined,businessNumber:review.view.number,
          expectedVersion:input.version,contextIdentity,submittedAt:new Date().toISOString(),departureRequest:JSON.stringify(input)});
        setPending(saved);setReview(null);setResult(null);
        await process(saved,'submit',input);
      };
      if(navigator.locks)await navigator.locks.request(JSON.stringify(['hamgam',scope.companyId,scope.actorId,'StockDeparture']),submit);
      else await submit();
    }catch{setMessage(saved?departureMessages.UnknownOutcome:'آماده‌سازی درخواست کامل نشد. اجرا و درخواست‌های معلق را بررسی کنید.');}
    finally{lock.current=false;setBusy(false);}
  }
  async function recover(mode:'read'|'close'|'retry'){
    if(!pending || lock.current || !allowed)return;
    lock.current=true;setBusy(true);setClose(false);setMessage('');setTrace(null);
    try{
      const input=mode==='retry'?await savedDeparture(pending):undefined;
      if(mode==='retry' && !input)throw Error('Missing original departure');
      await process(pending,mode==='retry'?'submit':mode,input ?? undefined,true);
    }catch{setMessage('نتیجهٔ درخواست قابل تأیید نیست. درخواست معلق حفظ شد.');}
    finally{lock.current=false;setBusy(false);}
  }

  const knownSelection=read?.id===id && read?.entry===entry?read.view:undefined;
  const selectionValue=knownSelection?{reference:knownSelection.reference,displayName:knownSelection.number}:
    selection?.option?.reference.id===id?selection?.option ?? null:null;
  const resultLine=result && view?.reference.id===result.fulfillmentId?view.lines.find(x=>x.id===result.lineId):undefined;
  const canContinue=!!view && view.state==='InProgress' && view.lines.every(x=>x.remaining==='0') && !!view.destination && !locked;
  return <div dir="rtl" hidden={!active} className="acceptance-form physical-departure">
    <h3>{title}</h3>
    <ReferencePicker label="اجرا" searchLabel="جست‌وجو با شمارهٔ اجرا" placeholder="مانند FUL-000001" fallback="شماره در دسترس نیست"
      noResults="اجرای قابل انتخابی با این شماره یافت نشد." load={load} value={selectionValue} disabled={locked} onSelect={choose}/>
    {id && !selectionValue && <button type="button" disabled={locked} onClick={()=>choose(null)}>پاک کردن اجرا</button>}
    {id && <button type="button" disabled={busy || checking || !!review} onClick={refresh}>خواندن دوبارهٔ اجرا و موجودی</button>}
    {id && !current && <p role="status">در حال خواندن جزئیات اجرا و موجودی…</p>}
    {current?.error && <p role="alert">{current.error}</p>}
    {message && <p role="status">{message} {trace && /^[a-z0-9-]{8,64}$/i.test(trace) && <>کد پیگیری <bdi>{trace}</bdi></>}</p>}
    {pending && <section className="journey-confirm" aria-label="درخواست خروج معلق">
      <p>هدف درخواست اصلی: <bdi>{pending.businessNumber ?? view?.number ?? pending.target}</bdi> · زمان ثبت درخواست اصلی: <BusinessTime value={pending.submittedAt}/></p>
      <p>تا تعیین نتیجهٔ درخواست اصلی، ثبت خروج جدید متوقف است.</p>
      <button id="departure-recovery" type="button" disabled={busy || !allowed} onClick={()=>void recover('read')}>بازیابی نتیجهٔ خروج کالا</button>
      {pending.departureRequest && <button type="button" disabled={busy || !allowed || close} onClick={()=>void recover('retry')}>ارسال دوبارهٔ همان درخواست</button>}
      {close?<div><p>اگر خروج قبلاً ثبت شده باشد، همان نتیجه بازیابی می‌شود. در غیر این صورت این درخواست برای همیشه بسته می‌شود.</p>
        <button type="button" disabled={busy || !allowed} onClick={()=>void recover('close')}>تأیید تعیین تکلیف درخواست</button>
        <button type="button" onClick={()=>setClose(false)}>انصراف</button></div>:
        <button type="button" disabled={busy || !allowed} onClick={()=>setClose(true)}>بررسی بستن درخواست</button>}
    </section>}
    {result && <section className="journey-result" role="status">
      <strong>خروج فیزیکی کالا با موفقیت ثبت شد.</strong>
      <dl className="order-create-summary">
        <dt>اجرای مرتبط</dt><dd><bdi>{view?.number ?? unavailable}</bdi></dd>
        <dt>سفارش فروش</dt><dd><bdi>{view?.salesOrderNumber ?? unavailable}</bdi></dd>
        <dt>کالا</dt><dd>{resultLine?.productName ?? unavailable}</dd>
        <dt>مقدار ثبت‌شده</dt><dd><Qty value={result.quantity.amount}/> {result.quantity.uom==='EA'?'عدد':resultLine?unit(resultLine.productId,result.quantity.uom):unavailable}</dd>
        <dt>انبار مبدأ</dt><dd>{view?.warehouseName ?? unavailable}</dd>
        <dt>زمان وقوع ثبت‌شده</dt><dd><Time value={result.occurredAt}/></dd>
        {result.reservations.length>0 && <><dt>مقدار مصرف ثبت‌شدهٔ رزرو</dt>
          <dd><Qty value={quantityText(result.reservations.reduce((sum,x)=>sum+quantityValue(x.amount),0n))}/></dd></>}
        {resultLine && <><dt>باقیماندهٔ فعلی ردیف</dt><dd><Qty value={resultLine.remaining}/></dd>
          <dt>موجودی فیزیکی فعلی ردیف</dt><dd><Qty value={resultLine.onHand}/></dd></>}
      </dl>
    </section>}
    {view && <Summary view={view} customer={customer}/>}
    {view && !review && <>
      {view.state==='InProgress' || view.state==='Completed'?
        <p>پس از اولین خروج، مقصد تحویل و انبار مبدأ این اجرا محفوظ هستند.</p>:
        <p>پیش از اولین خروج، ثبت مقصد معتبر تحویل الزامی است.</p>}
      {view.destinationStatus!=='Recorded' && onDestination && <button type="button" disabled={locked} onClick={()=>onDestination(view)}>رفتن به ثبت مقصد تحویل</button>}
      {view.blockers.length>0 && <ul aria-label="موانع خروج">{view.blockers.map(x=><li key={x.code}>{x.message}</li>)}</ul>}
      <div className="acceptance-lines"><table><caption>اقلام و پیشرفت خروج</caption><thead><tr>
        <th scope="col">ردیف</th><th scope="col">کالا</th><th scope="col">برنامه‌ریزی‌شده</th><th scope="col">خارج‌شده</th>
        <th scope="col">باقیمانده</th><th scope="col">واحد</th><th scope="col">شرایط خروج</th>
      </tr></thead><tbody>{view.lines.map((x,index)=><tr key={x.id}>
        <th scope="row">{(index+1).toLocaleString('fa-IR')}</th><td>{x.productName ?? unavailable}</td>
        <td><Qty value={x.allocated}/></td><td><Qty value={x.departed}/></td><td><Qty value={x.remaining}/></td>
        <td>{unit(x.productId,x.uom)}</td><td>{x.eligible?
          <button type="button" disabled={locked} aria-pressed={line?.id===x.id} onClick={()=>{
            setLineId(x.id);setAmount('');setReserved({});setReviewErrors([]);
          }}>انتخاب ردیف {(index+1).toLocaleString('fa-IR')}</button>:
          x.remaining==='0'?'خروج کامل':x.maximum===null?'اطلاعات موجودی در دسترس نیست':'فعلاً مجاز نیست'}</td>
      </tr>)}</tbody></table></div>
      {canContinue && onDelivery && <button type="button" onClick={()=>onDelivery(view)}>بررسی ثبت تحویل موفق</button>}
      {line && <fieldset className="destination-fields" disabled={!canEdit}><legend>مقدار و زمان خروج</legend>
        <dl className="order-create-summary">
          <dt>کالای انتخاب‌شده</dt><dd>{line.productName ?? unavailable}</dd>
          <dt>واحد اندازه‌گیری</dt><dd>{unit(line.productId,line.uom)}</dd>
          <dt>موجودی فیزیکی انبار مبدأ</dt><dd><Qty value={line.onHand}/></dd>
          <dt>رزرو فعال سایر ردیف‌ها و اجراها</dt><dd><Qty value={line.otherReserved}/></dd>
          <dt>سیاست رزرو</dt><dd>{view.policy==='Required'?'رزرو برای خروج الزامی است':'رزرو اختیاری است'}</dd>
          <dt>باقیماندهٔ ردیف</dt><dd><Qty value={line.remaining}/></dd>
          <dt>حداکثر مقدار مجاز با مصرف رزروهای مرتبط</dt><dd><Qty value={line.maximum}/></dd>
        </dl>
        <label>مقدار خروج<input dir="ltr" inputMode="decimal" maxLength={40} value={amount} onChange={e=>{setAmount(e.target.value);setReviewErrors([]);}}/></label>
        <button type="button" onClick={()=>{setAmount(line.maximum ?? '');setReserved(maxReservationInput(line));setReviewErrors([]);}}>خروج تمام مقدار مجاز</button>
        <PersianDateTimePicker label="تاریخ و ساعت وقوع" value={occurredAt} onChange={value=>{setOccurredAt(value);setReviewErrors([]);}} required noFuture now={now}/>
        {line.reservations.length>0 && <fieldset><legend>مصرف رزروهای همین ردیف</legend>{line.reservations.map((x,index)=><div key={x.id}>
          <div>رزرو {(index+1).toLocaleString('fa-IR')}، <Time value={x.createdAt}/>، باقیمانده <Qty value={x.remaining}/></div>
          <label>مقدار مصرف رزرو {(index+1).toLocaleString('fa-IR')}<input dir="ltr" inputMode="decimal" maxLength={40}
            value={reserved[x.id] ?? ''} onChange={e=>{setReserved({...reserved,[x.id]:e.target.value});setReviewErrors([]);}}/></label>
        </div>)}</fieldset>}
        {amount.trim() && !normalized && <p role="alert">مقدار خروج باید عددی معتبر و بزرگ‌تر از صفر باشد.</p>}
        {normalized && !withinLimit && <p role="alert">{quantityValue(normalized)>quantityValue(line.remaining)?
          departureMessages.OverDeparture:'مقدار خروج از حداکثر مجاز فعلی بیشتر است.'}</p>}
        {invalidMapping && <p role="alert">برای رزرو، مقدار معتبر تا سقف باقیمانده وارد کنید یا فیلد را خالی بگذارید.</p>}
        {normalized && withinLimit && !invalidMapping && !validReservation && <p role="alert">مقدار مصرف رزرو را با مقدار خروج و سیاست رزرو هماهنگ کنید.</p>}
      </fieldset>}
      {view.history.length>0 && <div className="acceptance-lines"><table><caption>سوابق ثبت‌شدهٔ خروج</caption><thead>
        <tr><th scope="col">کالا</th><th scope="col">مقدار خروج</th><th scope="col">مصرف رزرو</th><th scope="col">زمان وقوع</th></tr>
      </thead><tbody>{view.history.map(x=>{
        const item=view.lines.find(l=>l.id===x.lineId);
        return <tr key={x.id}><td>{item?.productName ?? unavailable}</td>
          <td><Qty value={x.amount}/> {item && unit(item.productId,item.uom)}</td>
          <td><Qty value={x.reserved}/></td><td><Time value={x.occurredAt}/></td></tr>;
      })}</tbody></table></div>}
    </>}
    {reviewErrors.length>0 && <ul aria-label="موانع بازبینی">{reviewErrors.map((error,index)=><li key={index}>{error}</li>)}</ul>}
    {!review && <button className="button" type="button" disabled={!canReview} onClick={()=>void openReview()}>بازبینی ثبت خروج کالا</button>}
    {review && <section className="journey-confirm" aria-label="بازبینی ثبت خروج کالا">
      <h4>پیش‌نمایش آثار ثبت خروج</h4>
      <dl className="order-create-summary">
        <dt>کالا</dt><dd>{view?.lines.find(x=>x.id===review.input.line)?.productName ?? unavailable}</dd>
        <dt>مقدار خروج</dt><dd><Qty value={review.input.amount}/> {line && unit(line.productId,line.uom)}</dd>
        <dt>زمان وقوع</dt><dd><Time value={review.input.occurrence}/></dd>
        {line && line.reservations.length>0 && <>
          <dt>مقدار با مصرف رزرو</dt><dd><Qty value={review.effect.reserved}/></dd>
          <dt>مقدار بدون مصرف رزرو</dt><dd><Qty value={review.effect.unreserved}/></dd>
          {review.input.mapping.map(x=><div key={x.id}><dt>مصرف رزرو {(line.reservations.findIndex(r=>r.id===x.id)+1).toLocaleString('fa-IR')}</dt>
            <dd><Qty value={x.amount}/></dd></div>)}
        </>}
        <dt>باقیماندهٔ پیش‌بینی‌شدهٔ ردیف</dt><dd><Qty value={review.effect.expectedRemaining}/></dd>
        <dt>موجودی فیزیکی پیش‌بینی‌شده</dt><dd><Qty value={review.effect.expectedOnHand}/></dd>
        <dt>وضعیت پیش‌بینی‌شدهٔ اجرا</dt><dd>{destinationStates[review.effect.expectedState]}</dd>
      </dl>
      {review.effect.firstDeparture && <p>اولین خروج، اجرا را وارد وضعیت «در حال اجرا» می‌کند و مقصد تحویل و انبار مبدأ را تثبیت می‌کند.</p>}
      <p>ثبت ارسال و تحویل موفق اقدام‌های جداگانه هستند.</p>
      <button type="button" onClick={()=>setReview(null)} disabled={busy}>بازگشت به ویرایش</button>
      <button ref={confirmButton} className="button" type="button" onClick={()=>void confirm()} disabled={busy || disabled || !!pending || !allowed}>تأیید و ثبت خروج کالا</button>
    </section>}
  </div>;
}
