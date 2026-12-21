import {useCallback,useEffect,useRef,useState} from 'react';
import {BusinessQuantity} from './BusinessQuantity';
import {BusinessTime} from './BusinessTime';
import {optionalRead} from './CustomerOrderAcceptance';
import {ReferenceLookupError,ReferencePicker,type ReferencePage} from './CustomerOrderReferenceSelector';
import {useSalesOrderPricing} from './SalesOrderPricing';
import {clearResolved,isOperationBlocked,listPending,registerPending,resolvePending,type PendingRecord,type PendingScope} from './PendingOperationRegistryV2';
import {usePendingSelection,matchingPending} from './usePendingSelection';
import {useWorkflow} from './workflow';
import {choicePath,DestinationReadError,destinationCommand,destinationFingerprint,destinationStates,emptyDestination,readDestination,text,validDestination,
  type Destination,type DestinationOutcome,type DestinationTransport,type DestinationWorkspace,type FulfillmentChoice} from './destination-client';

const unavailable='در دسترس نیست';
const effects='ثبت مقصد بر رزرو، موجودی فیزیکی، ظرفیت تخصیص و ثبت تحویل اثری ندارد.';
const stale='نسخهٔ اجرا تغییر کرده است. اطلاعات تازه را بررسی و مقصد را دوباره بازبینی کنید.';
const fieldLabels={context:'عنوان یا مشخصات مقصد',locality:'شهر یا محدودهٔ مقصد',fullAddress:'نشانی کامل مقصد'};
const fields=Object.keys(fieldLabels) as (keyof Destination)[];
function DestinationAddress({value}:{value:Destination}){
  return <dl className="order-create-summary">{fields.map(field=><div key={field}>
    <dt>{fieldLabels[field]}</dt><dd className="destination-address" dir="auto">{value[field]}</dd>
  </div>)}</dl>;
}

export function FulfillmentDestination({send,scope,active,entry,initialId,allowed,disabled,onRecover,onDeparture}:{
  send:DestinationTransport;scope:PendingScope;active:boolean;entry:number;initialId?:string;allowed:boolean;disabled:boolean;
  onRecover:()=>void;onDeparture:(view:DestinationWorkspace)=>void;
}){
  const workflow=useWorkflow();
  const workflowRef=useRef(workflow);
  workflowRef.current=workflow;
  const [selection,setSelection]=useState<{entry:number;id?:string;option?:FulfillmentChoice}>();
  const [pending,setPending]=useState<PendingRecord|null>(null);
  const id=pending?.target ?? (selection?.entry===entry?selection.id:initialId);
  const [revision,setRevision]=useState(0);
  const [read,setRead]=useState<{id:string;revision:number;view?:DestinationWorkspace;error?:string}>();
  const [draft,setDraft]=useState<{id:string;value:Destination}>();
  const [labels,setLabels]=useState<{view:DestinationWorkspace;warehouse:string|null;units:Map<string,Map<string,string>>}>();
  const [review,setReview]=useState<{view:DestinationWorkspace;value:Destination;retry:boolean}|null>(null);
  const [result,setResult]=useState<{id:string;outcome:DestinationOutcome}|null>(null);
  const [retryMode,setRetryMode]=useState(false);
  const [canRetry,setCanRetry]=useState(false);
  const [message,setMessage]=useState('');
  const [busy,setBusy]=useState(false);
  const [showValidation,setShowValidation]=useState(false);
  const lock=useRef(false);
  const confirmation=useRef<HTMLButtonElement>(null);
  const outcomeInput=useRef<Destination|null>(null);

  const current=read?.id===id && read?.revision===revision?read:undefined;
  const view=current?.view;
  const {order,evidence}=useSalesOrderPricing(send,scope.companyId,active?view?.salesOrderId:undefined,revision);
  const orderNumber=order?.facts.businessNumber ?? unavailable;
  const customerName=evidence?.customerName ?? unavailable;
  const warehouse=labels?.view===view?labels?.warehouse ?? unavailable:unavailable;
  const value=draft?.id===id?draft?.value ?? emptyDestination:retryMode?emptyDestination:view?.destination ?? emptyDestination;
  const eligible=allowed && view?.canEdit===true && view.state==='Planned' && view.destinationStatus!=='Unavailable';
  const locked=busy || disabled || !!pending || !!review;
  const canEdit=eligible && !locked && !!id && !(workflow?.blocks?.('FulfillmentDestination',id,{customerOrderId:order?order.facts.source?.id ?? null:undefined}) ?? isOperationBlocked(scope,'FulfillmentDestination',id,{customerOrderId:order?order.facts.source?.id ?? null:undefined}));
  const canPropose=retryMode?allowed && !!pending && !!view && !disabled && !busy && !review:canEdit;
  const selectionValue=view?{reference:view.reference,displayName:view.number}:selection?.option?.reference.id===id?selection?.option ?? null:null;
  const salesLines=order?.facts.commitment?.lines ?? order?.facts.lines ?? [];
  const linesById=new Map(salesLines.map(line=>[line.lineId,line]));

  usePendingSelection(scope,['FulfillmentDestination'],saved=>{
    if(lock.current)return false;
    if(saved.recordId!==pending?.recordId)outcomeInput.current=null;
    setPending(saved);setReview(null);setResult(null);setMessage('');setCanRetry(false);setRetryMode(false);
    workflow?.setUncertain('destination');onRecover();return true;
  },'destination-recovery');
  useEffect(()=>{
    if(!active)return;
    try {const saved=listPending(scope).find(item=>item.operation==='FulfillmentDestination');if(saved)setPending(previous=>previous ?? saved);}
    catch {setMessage('اطلاعات درخواست معلق قابل خواندن نیست.');}
  },[active,scope.companyId,scope.actorId]);
  useEffect(()=>{
    if(!active || !id)return;
    const request=new AbortController();
    void readDestination(send,scope.companyId,id,request.signal).then(view=>{
      if(!request.signal.aborted)setRead({id,revision,view});
    }).catch(error=>{
      if(!request.signal.aborted)setRead({id,revision,error:error instanceof DestinationReadError?error.message:'خواندن اطلاعات اجرا در دسترس نیست.'});
    });
    return ()=>request.abort();
  },[active,id,revision,scope.companyId,send]);
  useEffect(()=>{
    if(!active || !view)return;
    const request=new AbortController();
    const allocations=new Set(view.lines.map(line=>line.salesOrderLineId));
    const products=new Set((order?.facts.commitment?.lines ?? order?.facts.lines ?? [])
      .filter(line=>allocations.has(line.lineId)).map(line=>line.productId));
    const warehouseRead=optionalRead(send,'/candidate/reference/warehouses/'+encodeURIComponent(view.warehouseId),request.signal);
    const unitsRead=Promise.all([...products].map(async product=>{
      const read=await optionalRead(send,'/candidate/reference/units?'+new URLSearchParams({productId:product}),request.signal);
      const units=new Map<string,string>();
      if(Array.isArray(read?.items))for(const item of read.items)if(text(item?.code) && text(item.label))units.set(item.code,item.label);
      return [product,units] as const;
    }));
    void Promise.all([warehouseRead,unitsRead]).then(([found,units])=>{
      if(!request.signal.aborted)setLabels({view,warehouse:found?.reference?.companyId===scope.companyId &&
        found.reference.id===view.warehouseId && found.reference.objectType==='Warehouse' && text(found.displayName)?found.displayName:null,units:new Map(units)});
    });
    return ()=>request.abort();
  },[active,view,order,scope.companyId,send]);
  useEffect(()=>{if(!active)setReview(null);},[active]);
  useEffect(()=>{if(review)confirmation.current?.focus();},[review]);
  useEffect(()=>{
    const workflow=workflowRef.current;
    if(!active || !view || !workflow)return;
    const current=workflow.current;
    const fulfillmentChanged=current.fulfillmentId!==view.reference.id;
    const single=view.lines.length===1?view.lines[0]:undefined;
    const source=order?.facts.source;
    const sourceNumber=evidence?.sourceNumber ?? (current.customerNumber?.id===source?.id?current.customerNumber?.value:undefined);
    const salesNumber=order?.facts.businessNumber ?? (current.salesNumber?.id===view.salesOrderId?current.salesNumber.value:undefined);
    const customerId=order?source?.id:current.salesId===view.salesOrderId?current.customerId:undefined;
    const salesVersion=order?.version ?? (current.salesId===view.salesOrderId?current.salesVersion:undefined);
    if(!fulfillmentChanged && current.fulfillmentVersion===view.version && current.warehouseId===view.warehouseId &&
      current.lineId===single?.id && current.uom===single?.uom && current.salesId===view.salesOrderId &&
      current.salesVersion===salesVersion && current.salesNumber?.value===salesNumber &&
      current.customerId===customerId && current.customerNumber?.value===sourceNumber)return;
    workflow.update({fulfillmentId:view.reference.id,fulfillmentVersion:view.version,warehouseId:view.warehouseId,
      lineId:single?.id,uom:single?.uom,salesId:view.salesOrderId,salesVersion,
      salesNumber:salesNumber?{id:view.salesOrderId,value:salesNumber}:undefined,
      customerId,customerVersion:current.customerId===customerId?current.customerVersion:undefined,
      customerNumber:customerId && sourceNumber?{id:customerId,value:sourceNumber}:undefined,
      ...(fulfillmentChanged?{reservationId:undefined,reservationVersion:undefined,departureId:undefined,
        shipmentId:undefined,deliveryId:undefined,documentId:undefined}:{})});
  },[active,view,order,evidence?.sourceNumber]);

  const load=useCallback(async(search:string,cursor:string|null,signal:AbortSignal):Promise<ReferencePage<FulfillmentChoice>>=>{
    const params=new URLSearchParams({limit:'25'});
    if(search)params.set('q',search);
    if(cursor)params.set('cursor',cursor);
    const response=await send(choicePath+'?'+params,{method:'GET',cache:'no-store',signal});
    if(response.status===401 || response.status===403)throw new ReferenceLookupError('مجوز مرور اجراها در دسترس نیست.');
    if(!response.ok)throw Error();
    const page=await response.json();
    if(!Array.isArray(page?.items) || page.items.some((item:FulfillmentChoice)=>item?.reference?.companyId!==scope.companyId ||
      item.reference.objectType!=='Fulfillment' || !text(item.displayName)))throw Error();
    return page;
  },[scope.companyId,send]);

  function refresh(){setReview(null);setRevision(count=>count+1);}
  function finish(saved:PendingRecord){
    if(listPending(scope).some(item=>item.recordId===saved.recordId)){
      resolvePending(scope,saved.recordId);clearResolved(scope,saved.recordId);
    }
    setSelection({entry,id:saved.target});
    setPending(null);setRetryMode(false);setCanRetry(false);workflow?.setUncertain(null);outcomeInput.current=null;
    refresh();
  }
  async function sendDestination(saved:PendingRecord,input?:Destination,retry=false){
    const response=await destinationCommand(send,saved,input);
    if(response.kind==='success'){
      if(view?.reference.id===saved.target && view.number!==response.outcome.number)throw Error();
      setResult({id:saved.target,outcome:response.outcome});
      setDraft(undefined);setMessage('');finish(saved);return;
    }
    const {status,code}=response;
    if(input && status===409 && code==='StaleConflict'){finish(saved);setMessage(stale);return;}
    if(input && !retry && ((status===400 && code==='InvalidInput') || (status===422 && code==='BusinessPrecondition') ||
      (status===403 && code==='Unauthorized') || (status===404 && code==='NotFound'))){
      finish(saved);
      setMessage(status===400?'مقادیر مقصد معتبر نیستند.':status===403?'مجوز ثبت مقصد تأیید نشد.':
        status===404?'اجرای انتخاب‌شده یافت نشد.':'ثبت مقصد با وضعیت فعلی اجرا مجاز نیست.');return;
    }
    if(status===409 && code==='InProgress'){setMessage('درخواست در حال بررسی است. پس از پایان، نتیجه را دوباره بخوانید.');return;}
    if(status===401 || status===403){setMessage('پیش از ادامه، دسترسی خود را با همان حساب بررسی کنید. درخواست معلق حفظ شد.');return;}
    if(!input && status===503 && code==='UnknownOutcome'){
      setCanRetry(true);setMessage('ثبت مقصد هنوز تأیید نشده است. می‌توانید همان درخواست را دوباره بازبینی کنید.');return;
    }
    if(status===409 && code==='IdempotencyConflict'){setMessage('اطلاعات با درخواست اصلی هم‌خوانی ندارد. درخواست معلق حفظ شد.');return;}
    setMessage('نتیجهٔ ثبت مقصد قابل تأیید نیست. درخواست معلق حفظ شد.');
  }
  async function recover(){
    if(!pending || lock.current)return;
    lock.current=true;setBusy(true);setCanRetry(false);setRetryMode(false);setReview(null);
    try{await sendDestination(pending);}catch{setMessage('خواندن نتیجه در دسترس نیست. درخواست معلق حفظ شد.');}
    finally{lock.current=false;setBusy(false);}
  }
  async function openReview(){
    if(!view || !canPropose || lock.current)return;
    setShowValidation(true);setMessage('');
    if(!validDestination(value))return;
    if(retryMode && pending && await destinationFingerprint(pending.target,pending.expectedVersion!,value)!==pending.contextIdentity){
      setMessage('برای ارسال دوباره، هر سه بخش مقصد باید عیناً با درخواست قبلی یکسان باشند.');return;
    }
    setReview({view,value,retry:retryMode});
  }
  async function confirm(){
    if(!review || review.view!==view || review.value!==value || lock.current || !allowed)return;
    lock.current=true;setBusy(true);setMessage('');
    let saved=review.retry?pending ?? undefined:undefined;
    try{
      if(!review.retry){
        const fresh=await readDestination(send,scope.companyId,review.view.reference.id);
        if(fresh.version!==review.view.version || !fresh.canEdit){refresh();setMessage(stale);return;}
        if((workflow?.blocks?.('FulfillmentDestination',fresh.reference.id,{customerOrderId:order?order.facts.source?.id ?? null:undefined}) ?? isOperationBlocked(scope,'FulfillmentDestination',fresh.reference.id,{customerOrderId:order?order.facts.source?.id ?? null:undefined})))throw Error();
        saved=registerPending({...scope,operation:'FulfillmentDestination',target:fresh.reference.id,key:crypto.randomUUID(),customerOrderId:order?order.facts.source?.id ?? null:undefined,businessNumber:fresh.number,
          expectedVersion:fresh.version,submittedAt:new Date().toISOString(),contextIdentity:await destinationFingerprint(fresh.reference.id,fresh.version,review.value)});
        outcomeInput.current=review.value;setPending(saved);workflow?.setUncertain('destination');
      }
      if(!saved || await destinationFingerprint(saved.target,saved.expectedVersion!,review.value)!==saved.contextIdentity)throw Error();
      setReview(null);setRetryMode(false);setCanRetry(false);
      await sendDestination(saved,review.value,review.retry);
    }catch{setReview(null);setMessage(saved?'نتیجهٔ ثبت مقصد مشخص نیست. ابتدا نتیجهٔ همان درخواست را بازیابی کنید.':'آماده‌سازی درخواست کامل نشد. اطلاعات اجرا را دوباره بررسی کنید.');}
    finally{lock.current=false;setBusy(false);}
  }
  function departure(){
    if(!view || !view.canReviewDeparture || locked)return;
    onDeparture(view);
  }
  const editing=view?.destinationStatus==='Recorded';
  const heading=editing && eligible?'ویرایش مقصد تحویل':'ثبت مقصد تحویل';
  const summary=view && <dl className="order-create-summary">
    <div><dt>شمارهٔ اجرا</dt><dd><bdi>{view.number}</bdi></dd></div>
    <div><dt>سفارش فروش</dt><dd><bdi>{orderNumber}</bdi></dd></div>
    {order?.facts.source && <div><dt>سفارش مشتری مبدأ</dt><dd><bdi>{evidence?.sourceNumber ?? unavailable}</bdi></dd></div>}
    <div><dt>مشتری</dt><dd>{customerName}</dd></div><div><dt>انبار مبدأ</dt><dd>{warehouse}</dd></div>
    <div><dt>وضعیت اجرا</dt><dd>{destinationStates[view.state]}</dd></div>
    <div><dt>وضعیت مقصد</dt><dd>{editing?'ثبت‌شده':view.destinationStatus==='Missing'?'ثبت نشده':unavailable}</dd></div>
  </dl>;

  return <div dir="rtl" hidden={!active} className="acceptance-form fulfillment-destination">
    <h3>{heading}</h3>
    <ReferencePicker label="اجرا" searchLabel="جست‌وجو با شمارهٔ اجرا" placeholder="مانند FUL-000001" fallback="شماره در دسترس نیست"
      noResults="اجرای قابل انتخابی با این شماره یافت نشد." load={load} value={selectionValue} disabled={busy || disabled || !!review || retryMode}
      onSelect={option=>{
        if(option?.reference.id!==pending?.target){
          const selected=matchingPending(listPending(scope),scope,'FulfillmentDestination',option?.reference.id);
          setPending(selected ?? null);setCanRetry(false);setRetryMode(false);outcomeInput.current=null;
        }
        if(!option && workflow?.current.fulfillmentId===id)workflow?.update({fulfillmentId:undefined,fulfillmentVersion:undefined,
          warehouseId:undefined,lineId:undefined,uom:undefined,reservationId:undefined,reservationVersion:undefined,departureId:undefined,
          shipmentId:undefined,deliveryId:undefined,documentId:undefined});
        setSelection({entry,id:option?.reference.id,option:option ?? undefined});setDraft(undefined);setResult(null);setMessage('');setShowValidation(false);refresh();
      }}/>
    {id && <button type="button" disabled={busy || !!review || disabled && !pending} onClick={refresh}>خواندن دوبارهٔ اجرا و شرایط ثبت</button>}
    {id && !current && <p role="status">در حال خواندن جزئیات اجرا…</p>}
    {current?.error && <p role="alert">{current.error}</p>}
    {view && !review && <>
      {summary}
      <div className="acceptance-lines"><table><caption>اقلام اجرا</caption><thead><tr>
        <th scope="col">ردیف</th><th scope="col">کالا</th><th scope="col">مقدار برنامه‌ریزی‌شده</th><th scope="col">واحد اندازه‌گیری</th>
      </tr></thead><tbody>{view.lines.map((line,index)=>{
        const product=linesById.get(line.salesOrderLineId)?.productId;
        const unit=product && labels?.view===view?labels?.units.get(product)?.get(line.uom):undefined;
        return <tr key={line.id}><th scope="row">{(index+1).toLocaleString('fa-IR')}</th>
          <td>{product?evidence?.products.get(product) ?? unavailable:unavailable}</td>
          <td><BusinessQuantity value={line.amount}/></td><td>{unit ?? (line.uom==='EA'?'عدد':<bdi>{line.uom}</bdi>)}</td></tr>;
      })}</tbody></table></div>
      {view.destination && <section><h4>مقصد فعلی</h4><DestinationAddress value={view.destination}/>
        {view.recordedAt && <p>زمان ثبت <BusinessTime value={view.recordedAt}/></p>}</section>}
      <section><h4>شرایط و اثر ثبت</h4>
        <p>پیش از نخستین خروج فیزیکی، مقصد تحویل باید ثبت شده باشد. پس از نخستین خروج، مقصد محافظت می‌شود.</p>
        <p>{eligible?'وضعیت فعلی اجرا اجازهٔ بازبینی مقصد را می‌دهد. نسخه، مجوز و سابقهٔ خروج هنگام ثبت بررسی می‌شوند.':
          view.state==='InProgress' || view.state==='Completed'?'ویرایش مقصد برای این وضعیت اجرا در دسترس نیست.':
          'ثبت مقصد با شرایط فعلی در دسترس نیست.'}</p>
        <p>{effects}</p>
      </section>
    </>}
    {view && (eligible && !pending || retryMode) && !review && <fieldset className="destination-fields" disabled={!canPropose}>
      <legend>{retryMode?'جزئیات همان درخواست قبلی':'اطلاعات مقصد تحویل'}</legend>
      {retryMode && <p>برای ارسال دوباره، مقادیر درخواست اولیه را عیناً وارد کنید.</p>}
      {fields.map(field=>{
        const change=(next:string)=>{setDraft({id:id!,value:{...value,[field]:next}});setReview(null);};
        return <label key={field}>{fieldLabels[field]}
          {field==='fullAddress'?<textarea rows={3} required value={value[field]} onChange={event=>change(event.target.value)} placeholder="خیابان، کوچه، پلاک و واحد"/>:
            <input required value={value[field]} onChange={event=>change(event.target.value)} placeholder={field==='context'?'مثلاً دفتر مرکزی مشتری':'مثلاً تهران، محدودهٔ ونک'}/>}
        </label>;
      })}
      {showValidation && !validDestination(value) && <p role="alert">هر سه بخش مقصد لازم است. متن باید خوانا و بدون نویسهٔ کنترلی نامعتبر باشد.</p>}
      <button type="button" className="button" onClick={()=>void openReview()}>{retryMode?'بازبینی ارسال دوباره':'بازبینی مقصد تحویل'}</button>
    </fieldset>}
    {review && <section className="journey-confirm" aria-label="بازبینی مقصد تحویل">
      <h4>بازبینی مقصد تحویل</h4>{summary}
      {view?.destination && <><h5>مقصد فعلی</h5><DestinationAddress value={view.destination}/></>}
      <h5>مقصد پیشنهادی</h5><DestinationAddress value={review.value}/>
      <p>{effects}</p>
      <button ref={confirmation} type="button" className="button" disabled={busy} onClick={()=>void confirm()}>
        {review.retry?'تأیید ارسال دوبارهٔ همان درخواست':editing?'تأیید و ذخیرهٔ ویرایش مقصد':'تأیید و ثبت مقصد'}
      </button>{' '}<button type="button" disabled={busy} onClick={()=>setReview(null)}>بازگشت به ویرایش</button>
    </section>}
    {pending && !busy && <div>
      <p>تا روشن‌شدن نتیجه، ثبت درخواست تازه برای اجرای <bdi>{pending.businessNumber ?? view?.number ?? pending.target}</bdi> متوقف است.</p>
      <button id="destination-recovery" type="button" onClick={()=>void recover()}>بازیابی نتیجهٔ ثبت مقصد</button>
      {canRetry && allowed && !review && !retryMode && <> {' '}<button type="button" onClick={()=>{
        setRetryMode(true);setDraft({id:pending.target,value:outcomeInput.current ?? emptyDestination});setShowValidation(false);
      }}>بازبینی ارسال دوبارهٔ همان درخواست</button></>}
    </div>}
    {busy && <p role="status">در حال بررسی درخواست مقصد…</p>}
    {message && <p role="alert">{message}</p>}
    {result?.id===id && result && <section className="journey-result" role="status">
      <strong>مقصد تحویل با موفقیت ثبت شد.</strong>
      <p>اجرا <bdi>{result.outcome.number}</bdi> · وضعیت جاری {view?destinationStates[view.state]:unavailable}</p>
      <p>زمان ثبت <BusinessTime value={result.outcome.recordedAt}/></p>
      <DestinationAddress value={result.outcome.destination}/>
      {view && view.version!==result.outcome.version && <p>در بالا، مقصد فعلی اجرا جداگانه نمایش داده شده است.</p>}
    </section>}
    {view?.canReviewDeparture && !locked && !retryMode && <button type="button" onClick={departure}>بررسی خروج فیزیکی کالا</button>}
  </div>;
}
