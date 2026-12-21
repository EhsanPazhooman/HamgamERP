import {useCallback,useEffect,useState} from 'react';
import {BusinessQuantity} from './BusinessQuantity';
import {BusinessTime} from './BusinessTime';
import {optionalRead} from './CustomerOrderAcceptance';
import {ReferenceLookupError,ReferencePicker,type ReferencePage} from './CustomerOrderReferenceSelector';
import {readDelivery,type DeliveryWorkspace} from './delivery-client';
import type {DeliveryDocumentFacts,DeliveryDocumentResult,OrderReadRef} from './order-read-client';
import {latinDigits} from './sales-money';

type Send=(path:string,init:RequestInit)=>Promise<Response>;
type Choice={reference:OrderReadRef;displayName:string};
export type DocumentTarget={id:string;choice?:Choice}|{number:string};
type Shipment={movement:string;occurredAt:string;carrier?:string|null;tracking?:string|null;route?:string|null};
const unavailable='در دسترس نیست';
const messages:Record<string,string>={Unauthorized:'دسترسی به سند تحویل مجاز نیست.',Forbidden:'دسترسی به سند تحویل مجاز نیست.',NotFound:'سند تحویل موردنظر یافت نشد.',InvalidInput:'شماره سند تحویل معتبر نیست.',TechnicalFailure:'خواندن اطلاعات سند با مشکل مواجه شد. دوباره تلاش کنید.'};
const decode=(value:string)=>JSON.parse(new TextDecoder().decode(Uint8Array.from(atob(value),c=>c.charCodeAt(0))));

function historicalDestination(value:string):{context:string;locality:string;fullAddress:string}|null {
  try {
    const stored=decode(value);
    if(stored.schema!==1)return null;
    const context=decode(stored.context),address=decode(stored.address);
    if(context.Schema!==1 || address.Schema!==1 || ![context.Context,address.Locality,address.FullAddress].every(x=>typeof x==='string' && x.trim()))return null;
    return {context:context.Context,locality:address.Locality,fullAddress:address.FullAddress};
  } catch{return null;}
}

export function DeliveryDocumentWorkspace({send,companyId,target,onTarget,read,readNumber,typedLookup,onSales,onProgress}:{
  send?:Send;companyId?:string;target:DocumentTarget|null;onTarget:(target:DocumentTarget|null)=>void;
  read:(id:string,signal?:AbortSignal)=>Promise<DeliveryDocumentResult>;
  readNumber?:(number:string,signal?:AbortSignal)=>Promise<DeliveryDocumentResult>;typedLookup:boolean;
  onSales?:(id:string)=>void;onProgress?:(id:string)=>void;
}) {
  const [number,setNumber]=useState('');
  const [revision,setRevision]=useState(0);
  const [result,setResult]=useState<{target:DocumentTarget;revision:number;companyId?:string;result:DeliveryDocumentResult}>();
  const current=result?.target===target && result.revision===revision && result.companyId===companyId?result.result:undefined;
  const document=current?.kind==='success'?current.value:undefined;
  const load=useCallback(async(search:string,cursor:string|null,signal:AbortSignal):Promise<ReferencePage<Choice>>=>{
    if(!send || !companyId)throw Error('Document selection unavailable');
    const params=new URLSearchParams({limit:'25'});
    if(search)params.set('q',latinDigits(search));if(cursor)params.set('cursor',cursor);
    const response=await send('/candidate/delivery-documents?'+params,{method:'GET',cache:'no-store',signal});
    if(response.status===401 || response.status===403)throw new ReferenceLookupError(messages.Unauthorized);
    if(response.status===400)throw new ReferenceLookupError(messages.InvalidInput);
    if(!response.ok)throw Error('Document selection unavailable');
    const page=await response.json();
    if(!Array.isArray(page?.items) || page.items.some((x:Choice)=>x?.reference?.companyId!==companyId || x.reference.objectType!=='DeliveryDocument' || !x.reference.id || typeof x.displayName!=='string' || !x.displayName.trim()) ||
      (page.nextCursor!==null && typeof page.nextCursor!=='string'))throw Error('Invalid document selection');
    return page;
  },[send,companyId]);
  useEffect(()=>{
    if(!target)return;
    const abort=new AbortController();
    const finish=(value:DeliveryDocumentResult)=>{
      if(abort.signal.aborted)return;
      if(value.kind==='success' && ((companyId && value.value.document.companyId!==companyId) || ('id' in target?value.value.document.id!==target.id:value.value.businessNumber!==latinDigits(target.number.trim()))))value={kind:'failure',code:'TechnicalFailure'};
      setResult({target,revision,companyId,result:value});
    };
    void ('id' in target?read(target.id,abort.signal):readNumber?readNumber(target.number,abort.signal):Promise.resolve<DeliveryDocumentResult>({kind:'failure',code:'TechnicalFailure'})).then(finish).catch(()=>finish({kind:'failure',code:'TechnicalFailure'}));
    return ()=>abort.abort();
  },[target,revision,companyId,read,readNumber]);
  const choice=document?{reference:document.document,displayName:document.businessNumber}:target && 'id' in target?target.choice ?? null:null;
  return <section className="card primary physical-departure document-workspace" dir="rtl" aria-label="مشاهده سند تحویل">
    <h2>مشاهده سند تحویل</h2>
    {send && companyId && <ReferencePicker label="انتخاب سند تحویل" searchLabel="شماره سند تحویل" placeholder="DOC-000001" fallback={unavailable} noResults="سند تحویل مطابق جست‌وجو یافت نشد." load={load} value={choice} onSelect={item=>onTarget(item?{id:item.reference.id,choice:item}:null)}/>}
    {typedLookup && readNumber && <form onSubmit={event=>{event.preventDefault();onTarget({number:number.trim()});}}><label>شماره سند تحویل<input dir="ltr" value={number} maxLength={100} onChange={event=>{setNumber(event.target.value);onTarget(null);}}/></label><button type="submit">جست‌وجوی سند تحویل</button></form>}
    {target && <div className="heading-actions">{!choice && <button type="button" onClick={()=>onTarget(null)}>پاک کردن</button>}<button type="button" onClick={()=>setRevision(value=>value+1)}>خواندن دوباره سند تحویل</button></div>}
    {!target && <p>برای مشاهده اطلاعات، یک سند تحویل انتخاب کنید.</p>}
    {target && !current && <p role="status">در حال خواندن اطلاعات سند تحویل…</p>}
    {current?.kind==='failure' && <p role="alert">{messages[current.code]}</p>}
    {document && <DeliveryDocumentDetail key={document.document.id} document={document} send={send} onSales={onSales} onProgress={onProgress}/>}
  </section>;
}

function DeliveryDocumentDetail({document:d,send,onSales,onProgress}:{document:DeliveryDocumentFacts;send?:Send;onSales?:(id:string)=>void;onProgress?:(id:string)=>void}) {
  const [context,setContext]=useState<DeliveryWorkspace>();
  const [shipment,setShipment]=useState<Shipment>();
  const [units,setUnits]=useState(new Map<string,string>());
  useEffect(()=>{
    if(!send)return;
    const controller=new AbortController();const signal=controller.signal;
    void readDelivery(send,d.document.companyId,d.fulfillment.id,signal).then(view=>{
      if(signal.aborted || view.outcome?.document.id!==d.document.id || view.outcome.delivery.id!==d.delivery.id || view.outcome.documentNumber!==d.businessNumber || view.salesOrder.id!==d.salesOrderId)return;
      setContext(view);
    }).catch(()=>{});
    void optionalRead(send,`/candidate/checkpoint/fulfillments/${encodeURIComponent(d.fulfillment.id)}/shipment`,signal).then(response=>{
      const actual=response?.shipment;
      if(!signal.aborted && actual?.fulfillmentId===d.fulfillment.id && actual.id && actual.movement && actual.occurredAt)setShipment(actual);
    });
    const products=new Set(d.lines.filter(x=>x.quantity.uom!=='EA' && x.productId).map(x=>x.productId!));
    void Promise.all([...products].map(async product=>{
      const response=await optionalRead(send,'/candidate/reference/units?'+new URLSearchParams({productId:product}),signal);
      return Array.isArray(response?.items)?response.items.flatMap((x:{code:string;label:string})=>typeof x.code==='string' && typeof x.label==='string'?[[product+'\0'+x.code,x.label] as const]:[]):[];
    })).then(found=>{if(!signal.aborted)setUnits(new Map(found.flat()));});
    return ()=>controller.abort();
  },[d,send]);
  const destination=historicalDestination(d.destinationSnapshotBase64);
  const unit=(product:string|undefined,uom:string)=>uom==='EA'?'عدد':units.get(product+'\0'+uom) ?? uom;
  const product=(line:DeliveryDocumentFacts['lines'][number])=>context?.lines.find(x=>x.id===line.fulfillmentLineId && x.productId===line.productId)?.productName ?? unavailable;
  const reference=(value:string|undefined|null)=><bdi dir="ltr">{value ?? unavailable}</bdi>;
  const facts=(label:string,value:React.ReactNode)=><div><dt>{label}</dt><dd>{value}</dd></div>;
  return <div aria-label="نتیجهٔ سند تحویل">
    <section className="departure-context"><h3>مشخصات سند تحویل</h3><dl className="order-create-summary">
      {facts('شماره سند تحویل',reference(d.businessNumber))}{facts('شماره اجرا',reference(context?.number))}{facts('شماره سفارش فروش',reference(d.salesOrderNumber))}
      {d.customerOrderId && facts('شماره سفارش مشتری مبدأ',reference(d.customerOrderNumber))}{facts('مشتری',context?.customerName ?? unavailable)}{facts('انبار مبدأ',context?.warehouseName ?? unavailable)}
      {facts('وضعیت تحویل موفق','ثبت‌شده')}{facts('نام دریافت‌کننده کالا',d.receiver)}{facts('تاریخ و ساعت وقوع تحویل',<BusinessTime value={d.occurredAt}/>)}{facts('ثبت‌کننده',reference(d.actorId))}
    </dl>{context && <p className="muted">نام‌های مشتری، انبار و کالا برای نمایش مرجع ثبت‌شده از اطلاعات مرجع مجاز خوانده شده‌اند.</p>}</section>
    <section className="departure-context"><h3>مقصد تحویل</h3>{destination?<dl className="order-create-summary">{facts('عنوان مقصد',destination.context)}{facts('شهر یا محدوده مقصد',destination.locality)}{facts('نشانی کامل مقصد',<span className="destination-address">{destination.fullAddress}</span>)}</dl>:<p>{unavailable}</p>}<p>اطلاعات مقصد، مربوط به زمان ثبت عملیات تحویل است.</p></section>
    <div className="acceptance-lines"><table><caption>اقلام تحویل‌شده</caption><thead><tr>{['ردیف','نام کالا','مقدار تحویل‌شده','واحد اندازه‌گیری'].map(label=><th key={label} scope="col">{label}</th>)}</tr></thead><tbody>{d.lines.map((line,index)=><tr key={line.fulfillmentLineId}><th scope="row"><BusinessQuantity value={String(index+1)}/></th><td dir="auto">{product(line)}</td><td><BusinessQuantity value={line.quantity.amount}/></td><td>{unit(line.productId,line.quantity.uom)}</td></tr>)}</tbody></table></div>
    <section className="departure-context"><h3>ردیابی سفارش تا سند تحویل</h3><ol className="document-trace">
      {d.customerOrderId && <li><strong>سفارش مشتری</strong> {reference(d.customerOrderNumber)} {d.customerAcceptance && <BusinessTime value={d.customerAcceptance.occurredAt}/>}</li>}
      <li><strong>سفارش فروش</strong> {reference(d.salesOrderNumber)} {d.customerOrderId===null && '— سفارش مستقیم'} {d.commitment && <BusinessTime value={d.commitment.occurredAt}/>}</li>
      <li><strong>اجرای سفارش</strong> {reference(context?.number)}</li>
      <li><strong>خروج فیزیکی کالا</strong>{d.departures?<ul>{d.departures.map(departure=><li key={departure.id}><BusinessQuantity value={departure.quantity.amount}/> {unit(d.lines.find(x=>x.fulfillmentLineId===departure.lineId)?.productId,departure.quantity.uom)} · <BusinessTime value={departure.occurredAt}/></li>)}</ul>:<p>{unavailable}</p>}</li>
      {shipment && <li><strong>ارسال</strong> {shipment.movement} {shipment.carrier} {shipment.route} {shipment.tracking && reference(shipment.tracking)} <BusinessTime value={shipment.occurredAt}/></li>}
      <li><strong>تحویل موفق</strong> {d.receiver} · <BusinessTime value={d.occurredAt}/></li><li><strong>سند تحویل</strong> {reference(d.businessNumber)}</li>
    </ol>{d.salesOrderId && onSales && <button type="button" onClick={()=>onSales(d.salesOrderId!)}>مشاهده سفارش فروش</button>}{d.salesOrderId && onProgress && <button type="button" onClick={()=>onProgress(d.salesOrderId!)}>مشاهده عملیات و پیشرفت اجرا</button>}</section>
    <p className="journey-result">این سند بر اساس تحویل موفق ثبت شده است و امکان ویرایش یا حذف مستقل آن وجود ندارد.</p>
  </div>;
}
