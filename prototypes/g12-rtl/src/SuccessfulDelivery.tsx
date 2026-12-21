import {useWorkflow} from './workflow';
import {useCallback,useEffect,useRef,useState} from 'react';
import {BusinessQuantity} from './BusinessQuantity';
import {optionalRead} from './CustomerOrderAcceptance';
import {ReferenceLookupError,ReferencePicker,type ReferencePage} from './CustomerOrderReferenceSelector';
import {deliveryCommand,deliveryFingerprint,deliveryMessages,DeliveryReadError,physicallyReady,readDelivery,storedDelivery,validReceiver,
  type DeliveryInput,type DeliveryWorkspace} from './delivery-client';
import {PersianDateTimePicker,useOccurrenceClock} from './PersianDateTimePicker';
import {localDateTimeDraft,validatePickerDraft} from './persian-date-time';
import {BusinessTime} from './BusinessTime';
import {destinationStates,text,type DestinationTransport,type FulfillmentChoice} from './destination-client';
import {clearResolved,isOperationBlocked,listPending,markRecoveryNeeded,registerPending,resolvePending,
  type PendingRecord,type PendingScope} from './PendingOperationRegistryV2';
import {usePendingSelection} from './usePendingSelection';
import {useOrderSource} from './useOrderSource';

const unavailable='در دسترس نیست';
const DeliveryTime=BusinessTime;

function DeliveryContext({view}:{view:DeliveryWorkspace}) {
  return <dl className="order-create-summary">
    <div><dt>شمارهٔ اجرا</dt><dd><bdi>{view.number}</bdi></dd></div>
    <div><dt>سفارش فروش</dt><dd><bdi>{view.salesOrderNumber}</bdi></dd></div>
    {view.hasOrigin && <div><dt>سفارش مشتری مبدأ</dt><dd><bdi>{view.originNumber ?? unavailable}</bdi></dd></div>}
    <div><dt>مشتری</dt><dd>{view.customerName ?? unavailable}</dd></div>
    <div><dt>انبار مبدأ</dt><dd>{view.warehouseName ?? unavailable}</dd></div>
    <div><dt>وضعیت اجرا</dt><dd>{destinationStates[view.state] ?? unavailable}</dd></div>
    <div><dt>وضعیت تحویل موفق</dt><dd>{view.outcome?'ثبت‌شده':'ثبت‌نشده'}</dd></div>
  </dl>;
}

function Destination({view}:{view:DeliveryWorkspace}) {
  return <section className="departure-context"><h4>مقصد تحویل</h4>
    <dl className="order-create-summary">
      <div><dt>وضعیت مقصد</dt><dd>{view.destinationStatus==='Recorded'?'ثبت‌شده':view.destinationStatus==='Missing'?'ثبت‌نشده':unavailable}</dd></div>
      {view.destination && <>
        <div><dt>عنوان مقصد</dt><dd dir="auto">{view.destination.context}</dd></div>
        <div><dt>شهر یا محدوده</dt><dd dir="auto">{view.destination.locality}</dd></div>
        <div><dt>نشانی کامل</dt><dd className="destination-address" dir="auto">{view.destination.fullAddress}</dd></div>
        {view.recordedAt && <div><dt>زمان ثبت مقصد</dt><dd><DeliveryTime value={view.recordedAt}/></dd></div>}
      </>}
    </dl>
    <p>{view.protectedDestination?'مقصد تحویل و انبار مبدأ پس از نخستین خروج فیزیکی محافظت شده‌اند.':'مقصد تحویل و انبار مبدأ پس از نخستین خروج فیزیکی محافظت می‌شوند.'}</p>
  </section>;
}

function DeliveryLines({view,mode,units}:{view:DeliveryWorkspace;mode:'progress'|'review'|'recorded';units:Map<string,string>}) {
  return <div className="acceptance-lines"><table>
    <caption>{mode==='progress'?'اقلام و پیشرفت خروج فیزیکی':mode==='review'?'مقادیر پیش‌بینی‌شده به تفکیک ردیف':'مقادیر ثبت‌شده به تفکیک ردیف'}</caption>
    <thead><tr>{['ردیف','کالا','واحد',...(mode==='progress'?['برنامه‌ریزی‌شده','خارج‌شده','باقیماندهٔ خروج','آمادگی ردیف']:
      mode==='review'?['مقدار این تحویل','تحویل موفق فعلی','تحویل موفق پس از ثبت','تعهد باقیمانده پس از ثبت']:
        ['مقدار این تحویل','تحویل موفق سفارش فروش','تعهد باقیماندهٔ فعلی'])].map(label=><th key={label} scope="col">{label}</th>)}</tr></thead>
    <tbody>{view.lines.map((line,index)=>{
      const quantities=mode==='progress'?[line.allocated,line.departed,line.undeparted]:
        mode==='review'?[line.allocated,line.fulfilled,line.predictedFulfilled,line.predictedRemaining]:
          [line.delivered,line.fulfilled,line.remainingCommitment];
      return <tr key={line.id}><th scope="row"><BusinessQuantity value={String(index+1)}/></th><td dir="auto">{line.productName ?? unavailable}</td>
        <td>{line.uom==='EA'?'عدد':units.get(line.productId+'\0'+line.uom) ?? unavailable}</td>
        {quantities.map((value,i)=><td key={i}>{value===null?unavailable:<BusinessQuantity value={value}/>}</td>)}
        {mode==='progress' && <td>{physicallyReady(line)?'خروج کامل':'در انتظار تکمیل خروج'}</td>}</tr>;
    })}</tbody>
  </table></div>;
}

export function SuccessfulDelivery({send,scope,active,entry,initialId,allowed,disabled,onRecover,onDocument,onProgress,onContext}:{
  send:DestinationTransport;scope:PendingScope;active:boolean;entry:number;initialId?:string;allowed:boolean;disabled:boolean;
  onRecover:()=>void;onDocument?:(id:string)=>void;onProgress?:(salesOrderId:string)=>void;onContext?:(view:DeliveryWorkspace)=>void;
}) {
  const workflow=useWorkflow();
  const [selection,setSelection]=useState<{entry:number;option:FulfillmentChoice|null;id?:string}>();
  const [pending,setPending]=useState<PendingRecord|null>(null);
  const [closing,setClosing]=useState(false);
  const [,refreshRegistry]=useState(0);
  const id=pending?.target ?? (selection?.entry===entry?selection.id:initialId);
  const [revision,setRevision]=useState(0);
  const [read,setRead]=useState<{id:string;entry:number;revision:number;view?:DeliveryWorkspace;error?:string}>();
  const [receiver,setReceiver]=useState('');
  const [localTime,setLocalTime]=useState(()=>localDateTimeDraft(new Date()));
  const [review,setReview]=useState<{base:DeliveryWorkspace;view:DeliveryWorkspace;input:DeliveryInput}|null>(null);
  const [busy,setBusy]=useState(false);
  const [message,setMessage]=useState('');
  const [unitLabels,setUnitLabels]=useState(new Map<string,string>());
  const gate=useRef(false);
  const reviewRead=useRef<AbortController|null>(null);
  const activeRef=useRef(active);
  activeRef.current=active;
  const confirmButton=useRef<HTMLButtonElement>(null);
  const reviewButton=useRef<HTMLButtonElement>(null);
  const returnFocus=useRef(false);
  const current=read?.id===id && read?.entry===entry && read?.revision===revision?read:undefined;
  const view=current?.view;
  const now=useOccurrenceClock();
  const occurrence=validatePickerDraft(localTime,'datetime',{required:true,noFuture:true},now).value;
  const receiverOk=validReceiver(receiver);
  const source=useOrderSource(send,scope.companyId,view?.salesOrder.id);
  const pendingBlock=!!id && (workflow?.blocks?.('SuccessfulDelivery',id,{customerOrderId:source}) ?? isOperationBlocked(scope,'SuccessfulDelivery',id,{customerOrderId:source}));
  const canEdit=!!view && !view.outcome && !view.blockers.length && allowed && !disabled && !pendingBlock && !pending && !busy;
  const confirmContext=useRef({review,allowed,disabled,id});
  confirmContext.current={review,allowed,disabled,id};

  const load=useCallback(async(search:string,cursor:string|null,signal:AbortSignal):Promise<ReferencePage<FulfillmentChoice>>=>{
    const query=new URLSearchParams({limit:'25'});
    if(search)query.set('q',search);
    if(cursor)query.set('cursor',cursor);
    const response=await send('/candidate/checkpoint/delivery-fulfillments?'+query,{method:'GET',cache:'no-store',signal});
    if(response.status===401 || response.status===403)throw new ReferenceLookupError(deliveryMessages.Unauthorized);
    if(!response.ok)throw Error('Missing fulfillment choices');
    const page=await response.json();
    if(!Array.isArray(page?.items) || page.items.some((x:FulfillmentChoice)=>x?.reference?.companyId!==scope.companyId ||
      x.reference.objectType!=='Fulfillment' || !text(x.reference.id) || !text(x.displayName)))throw Error('Invalid fulfillment choices');
    return page;
  },[send,scope.companyId]);

  function refresh(){setReview(null);setRevision(x=>x+1);}
  function choose(option:FulfillmentChoice|null){
    setSelection({entry,option,id:option?.reference.id});setReceiver('');setLocalTime(localDateTimeDraft(new Date()));
    setMessage('');refresh();
  }
  usePendingSelection(scope,['SuccessfulDelivery'],saved=>{
    if(gate.current)return false;
    setPending(saved);setMessage('');setReview(null);setClosing(false);onRecover();return true;
  },'delivery-recovery');
  useEffect(()=>{
    if(!active)return;
    const synchronize=()=>{
      refreshRegistry(x=>x+1);
      try {
        const records=listPending(scope).filter(x=>x.operation==='SuccessfulDelivery');
        setPending(old=>records.find(x=>x.recordId===old?.recordId) ?? records[0] ?? null);
      }
      catch {setMessage('اطلاعات بازیابی قابل خواندن نیست.');}
    };
    synchronize();
    window.addEventListener('hamgam-pending-changed',synchronize);window.addEventListener('storage',synchronize);
    return ()=>{window.removeEventListener('hamgam-pending-changed',synchronize);window.removeEventListener('storage',synchronize);};
  },[scope,active]);
  useEffect(()=>{
    if(!active || !id)return;
    setRead(undefined);
    const controller=new AbortController();
    void readDelivery(send,scope.companyId,id,controller.signal).then(view=>{
      if(!controller.signal.aborted)setRead({id,entry,revision,view});
    }).catch(error=>{
      if(!controller.signal.aborted)setRead({id,entry,revision,error:error instanceof DeliveryReadError?error.message:'خواندن اطلاعات تحویل در دسترس نیست.'});
    });
    return ()=>controller.abort();
  },[send,scope.companyId,id,entry,revision,active]);
  useEffect(()=>{
    if(!active || !view)return;
    const controller=new AbortController();
    const products=new Set(view.lines.filter(x=>x.uom!=='EA').map(x=>x.productId));
    void Promise.all([...products].map(async product=>{
      const response=await optionalRead(send,'/candidate/reference/units?'+new URLSearchParams({productId:product}),controller.signal);
      return Array.isArray(response?.items)?response.items.flatMap((x:{code:string;label:string})=>
        text(x?.code) && text(x.label)?[[product+'\0'+x.code,x.label] as const]:[]):[];
    })).then(found=>{if(!controller.signal.aborted)setUnitLabels(new Map(found.flat()));});
    return ()=>controller.abort();
  },[view,send,active]);
  useEffect(()=>{
    if(!active || pending || disabled || !allowed){reviewRead.current?.abort();setReview(null);}
    setClosing(false);
  },[active,pending,disabled,allowed]);
  useEffect(()=>{
    setReview(null);setReceiver('');setLocalTime(localDateTimeDraft(new Date()));setMessage('');
    return ()=>reviewRead.current?.abort();
  },[entry]);
  useEffect(()=>{
    if(review)confirmButton.current?.focus();
    else if(returnFocus.current){returnFocus.current=false;reviewButton.current?.focus();}
  },[review]);

  async function openReview(){
    const occurrence=validatePickerDraft(localTime,'datetime',{required:true,noFuture:true}).value;
    if(!canEdit || !view || !id || !receiverOk || !occurrence || gate.current)return;
    gate.current=true;setBusy(true);setMessage('');
    const input={expectedVersion:view.version,receiver:receiver.trim(),occurredAt:occurrence};
    const controller=new AbortController();
    reviewRead.current=controller;
    try {
      const snapshot=await readDelivery(send,scope.companyId,id,controller.signal,input);
      if(controller.signal.aborted)return;
      if(snapshot.prediction && !snapshot.blockers.length)setReview({base:view,view:snapshot,input});
      else {setMessage(snapshot.blockers.map(x=>deliveryMessages[x] ?? x).join(' '));refresh();}
    }catch(error){
      if(controller.signal.aborted)return;
      setMessage(error instanceof DeliveryReadError?error.message:'بازبینی تحویل در دسترس نیست.');
      if(error instanceof DeliveryReadError && error.code==='StaleConflict')refresh();
    }finally{reviewRead.current=null;gate.current=false;setBusy(false);}
  }

  async function process(saved:PendingRecord,input?:DeliveryInput,first=false,close=false){
    const result=await deliveryCommand(send,saved,input,close);
    if(result.kind!=='failure' || (first && result.definite)){
      if(listPending(scope).some(x=>x.recordId===saved.recordId)){
        resolvePending(scope,saved.recordId);clearResolved(scope,saved.recordId);
      }
      setSelection({entry,id:saved.target,option:null});
      setMessage(result.kind==='success'?'ثبت تحویل تأیید شد. برای دیدن جزئیات، اطلاعات اجرا را بخوانید.':
        result.kind==='closed'?'درخواست قبلی بدون ثبت تحویل بسته شد.':deliveryMessages[result.code] ?? deliveryMessages.InvalidInput);
      refresh();
      return;
    }
    if(input && listPending(scope).some(x=>x.recordId===saved.recordId))markRecoveryNeeded(scope,saved.recordId);
    setMessage(deliveryMessages.UnknownOutcome);
  }
  async function confirm(){
    if(!review || review.base!==view || !id || !canEdit || !active || gate.current)return;
    const frozen=review;
    if(Date.parse(frozen.input.occurredAt)>Date.now()){setReview(null);setMessage(deliveryMessages.InvalidOccurrence);return;}
    gate.current=true;setBusy(true);setMessage('');
    const input=frozen.input;
    let saved:PendingRecord|undefined;
    try{
      const submit=async()=>{
        const identity=await deliveryFingerprint(id,input);
        const latest=confirmContext.current;
        if(!activeRef.current || !latest.allowed || latest.disabled || latest.id!==id || latest.review!==frozen ||
          (workflow?.blocks?.('SuccessfulDelivery',id,{customerOrderId:source}) ?? isOperationBlocked(scope,'SuccessfulDelivery',id,{customerOrderId:source})))throw Error('Delivery blocked');
        saved=registerPending({...scope,operation:'SuccessfulDelivery',key:crypto.randomUUID(),target:id,expectedVersion:input.expectedVersion,customerOrderId:source,businessNumber:view.number,
          contextIdentity:identity,submittedAt:new Date().toISOString(),deliveryRequest:JSON.stringify(input)});
        setPending(saved);setReview(null);
        await process(saved,input,true);
      };
      if(navigator.locks)await navigator.locks.request(JSON.stringify(['hamgam',scope.companyId,scope.actorId,'SuccessfulDelivery']),submit);
      else await submit();
    }catch{setMessage(saved?deliveryMessages.UnknownOutcome:'آماده‌سازی درخواست کامل نشد. وضعیت درخواست‌های معلق را بررسی کنید.');}
    finally{gate.current=false;setBusy(false);}
  }
  async function recover(mode:'read'|'retry'|'close'){
    if(!pending || !allowed || busy || gate.current)return;
    gate.current=true;setBusy(true);setMessage('');setClosing(false);
    try {
      const input=mode==='retry'?await storedDelivery(pending):undefined;
      if(mode==='retry' && !input)throw Error('Missing original delivery');
      await process(pending,input ?? undefined,false,mode==='close');
    }catch{setMessage(deliveryMessages.UnknownOutcome);}
    finally{gate.current=false;setBusy(false);}
  }
  const known=read?.id===id && read?.entry===entry?read.view:undefined;
  const choice=known?{reference:known.reference,displayName:known.number}:selection?.option?.reference.id===id?selection?.option ?? null:null;
  const locked=busy || !!pending || !!review;
  const outcome=view?.outcome;
  return <div dir="rtl" hidden={!active} className="acceptance-form physical-departure">
    <h3>ثبت تحویل موفق</h3>
    <ReferencePicker label="اجرای مورد بررسی" searchLabel="جست‌وجو با شمارهٔ اجرا" placeholder="مانند FUL-000001"
      fallback={unavailable} noResults="اجرای قابل انتخابی یافت نشد." load={load} value={choice} disabled={locked} onSelect={choose}/>
    {id && !choice && <button type="button" disabled={locked} onClick={()=>choose(null)}>پاک کردن</button>}
    {id && <button type="button" disabled={busy || !!review} onClick={refresh}>خواندن دوباره اجرا و شرایط تحویل</button>}
    {id && !current && <p role="status">در حال خواندن اطلاعات اجرا و تحویل…</p>}
    {current?.error && <p role="alert">{current.error}</p>}
    {message && !outcome && <p role="status">{message}</p>}
    {pending && <section className="journey-confirm">
      <p>هدف درخواست اصلی: <bdi>{pending.businessNumber ?? view?.number ?? pending.target}</bdi> · زمان ثبت درخواست اصلی: <BusinessTime value={pending.submittedAt}/></p>
      <p>تا تعیین نتیجهٔ درخواست اصلی، ثبت تحویل جدید متوقف است.</p>
      <button id="delivery-recovery" type="button" disabled={busy || !allowed || closing} onClick={()=>void recover('read')}>بازیابی نتیجه ثبت تحویل موفق</button>
      {pending.deliveryRequest && <button type="button" disabled={busy || !allowed || closing} onClick={()=>void recover('retry')}>ارسال دوبارهٔ همان درخواست</button>}
      {closing?<div>
        <p>اگر تحویل قبلاً ثبت شده باشد، همان نتیجه بازیابی می‌شود. در غیر این صورت این درخواست برای همیشه بسته می‌شود.</p>
        <button type="button" disabled={busy || !allowed} onClick={()=>void recover('close')}>تأیید تعیین تکلیف درخواست تحویل</button>
        <button type="button" onClick={()=>setClosing(false)}>انصراف</button>
      </div>:<button type="button" disabled={busy || !allowed} onClick={()=>setClosing(true)}>بررسی بستن درخواست تحویل</button>}
    </section>}
    {view && !review && <>
      {!outcome && <DeliveryContext view={view}/>}<Destination view={view}/>
      <DeliveryLines view={view} mode="progress" units={unitLabels}/>
      {outcome?<section className="journey-result" aria-label="نتیجهٔ ثبت تحویل موفق">
        <h4>تحویل موفق ثبت شد.</h4>
        <DeliveryContext view={view}/>
        <dl className="order-create-summary">
          <div><dt>نام دریافت‌کننده کالا</dt><dd dir="auto">{outcome.receiver}</dd></div>
          <div><dt>زمان وقوع تحویل</dt><dd><DeliveryTime value={outcome.occurredAt}/></dd></div>
          <div><dt>شمارهٔ سند تحویل</dt><dd><bdi>{outcome.documentNumber}</bdi></dd></div>
          <div><dt>عامل ثبت</dt><dd><bdi>{outcome.actorId}</bdi></dd></div>
        </dl>
        <DeliveryLines view={view} mode="recorded" units={unitLabels}/>
        {onDocument && <button type="button" onClick={()=>onDocument(outcome.document.id)}>مشاهده سند تحویل</button>}
        {onProgress && <button type="button" onClick={()=>{onContext?.(view);onProgress(view.salesOrder.id);}}>مشاهده عملیات و پیشرفت اجرا</button>}
      </section>:<>
        <section><h4>شرایط ثبت تحویل موفق</h4>
          <ul>{['NotInProgress','DepartureIncomplete','DestinationUnavailable','AlreadyDelivered','Unauthorized'].map((code,index)=>
            <li key={code}>{view.blockers.includes(code)?deliveryMessages[code]:
              ['اجرا در حال انجام است.','خروج فیزیکی همهٔ ردیف‌ها کامل است.','مقصد معتبر ثبت شده است.','تحویل موفق قبلی وجود ندارد.','مجوز ثبت تحویل برقرار است.'][index]}</li>)}
            {view.blockers.filter(x=>x==='FinalSalesOrder').map(x=><li key={x}>{deliveryMessages[x]}</li>)}
            <li>{receiverOk && occurrence?'اطلاعات تحویل برای بازبینی آماده است.':'نام دریافت‌کننده و زمان وقوع معتبر لازم است.'}</li>
            <li>{pendingBlock?'یک درخواست حل‌نشده مانع ثبت است.':'درخواست حل‌نشده‌ای مانع ثبت نیست.'}</li>
          </ul><p>ثبت جداگانهٔ ارسال اختیاری است.</p>
        </section>
        <fieldset disabled={locked || disabled || !allowed}><legend>اطلاعات تحویل</legend>
          <label>نام دریافت‌کننده کالا<input value={receiver} maxLength={200} aria-required="true"
            aria-describedby="delivery-receiver-hint" aria-invalid={!receiverOk} onChange={event=>setReceiver(event.target.value)}/></label>
          <small id="delivery-receiver-hint">{receiverOk?'نام فردی که کالا را دریافت کرده است.':deliveryMessages.InvalidReceiver}</small>
          <PersianDateTimePicker label="تاریخ و ساعت وقوع تحویل" value={localTime} onChange={setLocalTime} required noFuture now={now}/>
        </fieldset>
        <button ref={reviewButton} type="button" disabled={!canEdit || !receiverOk || !occurrence} onClick={()=>void openReview()}>بازبینی ثبت تحویل موفق</button>
      </>}
    </>}
    {review && <section className="journey-confirm" aria-labelledby="delivery-review-heading">
      <h4 id="delivery-review-heading">پیش‌نمایش آثار ثبت تحویل موفق</h4>
      <DeliveryContext view={review.view}/><Destination view={review.view}/>
      <dl className="order-create-summary">
        <div><dt>نام دریافت‌کننده کالا</dt><dd dir="auto">{review.input.receiver}</dd></div>
        <div><dt>زمان وقوع تحویل</dt><dd><DeliveryTime value={review.input.occurredAt}/></dd></div>
        <div><dt>وضعیت پیش‌بینی‌شدهٔ اجرا</dt><dd>{destinationStates.Completed}</dd></div>
      </dl>
      <DeliveryLines view={review.view} mode="review" units={unitLabels}/>
      <p>با تأیید، یک سند تحویل مرتبط ایجاد می‌شود. ثبت تحویل موفق موجودی فیزیکی را دوباره کاهش نمی‌دهد.</p>
      <button type="button" disabled={busy} onClick={()=>{returnFocus.current=true;setReview(null);}}>بازگشت به ویرایش</button>
      <button ref={confirmButton} type="button" disabled={!canEdit || review.base!==view} onClick={()=>void confirm()}>تأیید و ثبت تحویل موفق</button>
    </section>}
  </div>;
}
