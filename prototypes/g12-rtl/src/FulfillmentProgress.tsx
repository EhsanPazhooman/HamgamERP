import {useOrderSource} from './useOrderSource';
import {BusinessTime} from './BusinessTime';
import {useEffect,useRef,useState} from 'react';
import {recoveryFingerprint,useWorkflow,type StoredWorkflowPending} from './workflow';
import {registerPending,resolvePending,clearResolved} from './PendingOperationRegistryV2';
import {usePendingSelection} from './usePendingSelection';

type SourceLine={lineId:string;productId:string;uom:string;committed:string;delivered:string;terminated:string;remaining:string;openAllocated:string;unallocated:string;currentlyTerminable:string;status:string};
type Readiness={authorized:boolean;blockers:string[];maximum?:string|null};
type HistoryReservation={id:string;lineId:string;goodId:string;warehouseId:string;original:{amount:string;uom:string};remaining:{amount:string;uom:string};createdAt:string;createdBy:string};
type ExecutionLine={lineId:string;salesOrderLineId:string;uom:string;allocated:string;departed:string;undeparted:string;physicalComplete:boolean;reserved:string;consumed:string;released:string;stock:null|{onHand:string;reservable:string;activeReserved:string};departureReadiness:Readiness;departures:{id:string;amount:string;occurredAt:string}[]};
type Fulfillment={id:string;number:string;state:string;version:string;warehouseId:string;cancellation:null|{actorId:string;occurredAt:string;reason:string};deliveryReadiness:Readiness;historicalReservations:HistoryReservation[];shipmentVisible:boolean;shipment:null|{id:string;movement:string;occurredAt:string;actorId:string};delivery:null|{id:string;documentId:string;number:string;occurredAt:string};lines:ExecutionLine[]};
type Progress={salesOrderId:string;status:string;finalization:null|{state:string;actorId:string;occurredAt:string;reason:string|null};finalizationReadiness:{cancel:{canProceed:boolean;blockers:string[]};close:{canProceed:boolean;blockers:string[]}};reservationPolicy:string;lines:SourceLine[];terminationHistory:{id:string;lineId:string;amount:string;uom:string;reason:string;actorId:string;occurredAt:string}[];fulfillments:Fulfillment[]};
const status=(value:string)=>({NotFulfilled:'انجام‌نشده',PartiallyFulfilled:'انجام‌شده جزئی',Fulfilled:'انجام‌شده',Planned:'برنامه‌ریزی‌شده',InProgress:'در حال اجرا',Completed:'تکمیل‌شده',Cancelled:'لغوشده'} as Record<string,string>)[value] ?? value;
const blocker=(value:string)=>({Unauthorized:'مجوز عملیات موجود نیست',NotInProgress:'اجرا در حال انجام نیست',DestinationUnavailable:'مقصد معتبر در دسترس نیست',DepartureIncomplete:'خروج فیزیکی همه خطوط کامل نشده است',AlreadyDelivered:'تحویل قبلاً ثبت شده است',FinalFulfillment:'اجرا نهایی است',FullyDeparted:'خروج خط کامل است',StockUnavailable:'موجودی معتبر در دسترس نیست',NoOnHand:'موجودی فیزیکی صفر است',ReservationRequired:'رزرو فعال لازم است',NoUnreservedCapacity:'ظرفیت موجودی قابل خروج نیست',AlreadyFinal:'سفارش نهایی است',OpenFulfillment:'اجرای باز وجود دارد',DeliveryExists:'تحویل موفق قبلاً ثبت شده است',RemainingCommitment:'تعهد حل‌نشده وجود دارد',ApprovalPrerequisite:'پیش‌نیاز تأیید برقرار نیست',FinalizationStorageUnavailable:'ذخیره‌سازی نهایی‌سازی در دسترس نیست'} as Record<string,string>)[value] ?? value;
export function FulfillmentProgress({send,onDocument,onPlan,onDeparture}:{onDeparture?:(id:string)=>void;onPlan?:(id?:string)=>void;send:(path:string,init:RequestInit)=>Promise<Response>;onDocument:(id:string)=>void}) {
  const workflow=useWorkflow();
  const [id,setId]=useState('');const [progress,setProgress]=useState<Progress|null>(null);const [error,setError]=useState('');const [busy,setBusy]=useState(false);
  const [canPlan,setCanPlan]=useState(false);
  const [canDepart,setCanDepart]=useState(false);
  const [canCancel,setCanCancel]=useState(false);const [cancelId,setCancelId]=useState('');const [cancelVersion,setCancelVersion]=useState('');const [cancelKey,setCancelKey]=useState('');const [cancelReason,setCancelReason]=useState('');const [cancelPending,setCancelPending]=useState(false);const cancellation=useRef<StoredWorkflowPending|null>(null);
  const [result,setResult]=useState('');const lock=useRef(false);const [scope,setScope]=useState<{companyId:string;actorId:string}|null>(null);
  const source=useOrderSource(send,scope?.companyId,progress?.salesOrderId===id?id:undefined);const cancelBlocked=workflow?.blocks?.('FulfillmentCancel',cancelId,{customerOrderId:progress?.fulfillments.some(x=>x.id===cancelId)?source:undefined}) ?? !!workflow?.uncertain;
  usePendingSelection(scope,['FulfillmentCancel'],saved=>{if(lock.current)return false;cancellation.current=saved;setCancelId(saved.target);setCancelVersion(saved.expectedVersion ?? '');setCancelKey(saved.key);setCancelReason('');setCancelPending(true);workflow?.setUncertain('cancel');return true;},'fulfillment-cancel-recovery');
  useEffect(()=>{if(workflow?.current.salesId && !busy){setId(workflow.current.salesId);}},[workflow?.current.salesId,workflow?.current.salesVersion]);
  useEffect(()=>{const salesId=workflow?.current.salesId;setProgress(null);if(!salesId)return;let active=true;const abort=new AbortController();
    void (async()=>{try {const r=await send(`/candidate/checkpoint/sales-orders/${encodeURIComponent(salesId)}/fulfillment-progress`,{method:'GET',cache:'no-store',signal:abort.signal});if(!r.ok)return;const body=await r.json();if(active && body.salesOrderId===salesId && Array.isArray(body.lines) && Array.isArray(body.fulfillments))setProgress(body as Progress);}catch{/* Read permissions and availability remain server-controlled. */}})();return ()=>{active=false;abort.abort();};
  },[send,workflow?.current.salesId,workflow?.current.salesVersion,workflow?.current.fulfillmentId,workflow?.current.fulfillmentVersion,workflow?.current.reservationId,workflow?.current.reservationVersion]);
  useEffect(()=>{
    let active=true;
    void send('/candidate/checkpoint/capabilities',{method:'GET',cache:'no-store'}).then(response=>response.ok?response.json():null).then(value=>{
      if(!active || !Array.isArray(value?.actions) || typeof value.companyId!=='string' || !value.companyId ||
        typeof value.actorId!=='string' || !value.actorId)return;
      setCanPlan(value.actions.includes('plan'));
      setCanDepart(value.actions.includes('depart'));
      setCanCancel(value.actions.includes('fulfillment-cancel'));
      setScope({companyId:value.companyId,actorId:value.actorId});
    }).catch(()=>{if(active){setCanPlan(false);setCanCancel(false);}});
    return ()=>{active=false;};
  },[send]);
  async function cancel(recover:boolean) {
    if(lock.current || !scope || (!recover && (cancelPending || cancelBlocked)))return;
    if(!recover && (!cancelId.trim() || !cancelVersion || !cancelKey || !cancelReason.trim() || !window.confirm('لغو اجرا و آزادسازی رزروهای فعال تأیید شود؟')))return;
    lock.current=true;setBusy(true);
    try {
      let saved=cancellation.current;
      if(!recover){const target=cancelId.trim();const contextIdentity=await recoveryFingerprint([target,cancelVersion,cancelReason]);saved=registerPending({...scope,operation:'FulfillmentCancel',target,key:cancelKey,expectedVersion:cancelVersion,customerOrderId:progress?.fulfillments.some(x=>x.id===target)?source:undefined,contextIdentity,submittedAt:new Date().toISOString()});cancellation.current=saved;workflow?.setUncertain('cancel');}
      if(!saved || saved.companyId!==scope.companyId || saved.actorId!==scope.actorId || !saved.expectedVersion || await recoveryFingerprint([saved.target,saved.expectedVersion,cancelReason])!==saved.contextIdentity){setResult('علت اصلی لغو را برای بازیابی وارد کنید.');return;}
      const body=JSON.stringify({expectedVersion:saved.expectedVersion,idempotencyKey:saved.key,reason:cancelReason});
      const r=await send(`/candidate/checkpoint/fulfillments/${encodeURIComponent(saved.target)}/${recover?'recover-cancel':'cancel'}`,{method:'POST',headers:{'Content-Type':'application/json'},body});const value=await r.json().catch(()=>null);
      if(r.ok && value?.id===saved.target && typeof value.version==='string' && value.version && value.cancellation?.actorId===saved.actorId && value.cancellation.reason===cancelReason && (!recover || value.replayed===true)) {
        // The replay version is historical. Refresh from the owner when the Sales
        // source is known; a failed read must not erase the established outcome.
        let currentVersion:string|undefined=recover?undefined:value.version;
        if(recover && workflow?.current.salesId){try {const source=workflow.current.salesId;const read=await send(`/candidate/checkpoint/sales-orders/${encodeURIComponent(source)}/fulfillment-progress`,{method:'GET',cache:'no-store'});const facts=await read.json();if(read.ok && facts?.salesOrderId===source && Array.isArray(facts.fulfillments)){const current=facts.fulfillments.find((f:Fulfillment)=>f.id===saved!.target);if(current?.state==='Cancelled' && typeof current.version==='string' && current.version){currentVersion=current.version;setProgress(facts as Progress);}}}catch{/* The original outcome remains established; current state is unavailable. */}}
        resolvePending(saved,saved.recordId);clearResolved(saved,saved.recordId);setCancelPending(false);workflow?.setUncertain(null);workflow?.update({fulfillmentId:saved.target,fulfillmentVersion:currentVersion});cancellation.current=null;setResult(recover?(currentVersion?'نتیجه اصلی لغو بازیابی و وضعیت جاری خوانده شد.':'نتیجه اصلی لغو بازیابی شد؛ نسخه جاری اجرا را دوباره بخوانید.'):'اجرا لغو شد.');setCancelKey('');
      } else {const code=typeof value?.code==='string'?value.code:'UnknownOutcome';if(!recover && ['InvalidInput','BusinessPrecondition','Unauthorized','StaleConflict','NotFound','IdempotencyConflict'].includes(code)){resolvePending(saved,saved.recordId);clearResolved(saved,saved.recordId);cancellation.current=null;workflow?.setUncertain(null);setResult(`درخواست انجام نشد: ${code}`);}else {setCancelPending(true);workflow?.setUncertain('cancel');setResult(`نتیجه لغو قابل تأیید نیست: ${code}`);}}
    } catch {setCancelPending(true);workflow?.setUncertain('cancel');setResult('نتیجه لغو نامشخص است.');} finally {lock.current=false;setBusy(false);}
  }
  async function read() {
    if(busy || !id.trim()) return;setBusy(true);setError('');setProgress(null);
    try {const r=await send(`/candidate/checkpoint/sales-orders/${encodeURIComponent(id.trim())}/fulfillment-progress`,{method:'GET',cache:'no-store'});const body=await r.json();
      if(!r.ok) {setError(r.status===403?'مجوز مشاهده همه اطلاعات اجرا را ندارید.':r.status===404?'سفارش متعهد یافت نشد.':'اطلاعات معتبر اجرا در دسترس نیست.');return;}
      if(body.salesOrderId!==id.trim() || !Array.isArray(body.lines) || !Array.isArray(body.fulfillments)) throw new Error('Invalid response');setProgress(body as Progress);
    } catch {setError('اطلاعات معتبر اجرا در دسترس نیست.');} finally {setBusy(false);}
  }
  const currentProgress=progress?.salesOrderId===id.trim()?progress:null;
  return <section className="card" aria-label="پیشرفت اجرای سفارش"><h2>پیشرفت اجرای سفارش فروش</h2><p className="muted">ابتدا سفارش متعهد را از فهرست عملیات انتخاب کنید یا شناسه آن را وارد و پیشرفت را بخوانید.</p><label>شناسه سفارش فروش<input dir="ltr" value={id} onChange={e=>setId(e.target.value)} /></label><button type="button" disabled={busy || !id.trim()} onClick={()=>void read()}>{busy?'در حال خواندن…':'خواندن پیشرفت'}</button>
    {error && <p role="alert">{error}</p>}{currentProgress && progress && <><p>وضعیت تحویل کالا: {status(progress.status)} · سیاست رزرو: {progress.reservationPolicy==='Required'?'الزامی':progress.reservationPolicy==='Optional'?'اختیاری':'نامشخص'}</p><p>این وضعیت راهنماست؛ شرایط در زمان ثبت عملیات دوباره بررسی می‌شوند.</p>
      {progress.finalization && <p>تصمیم نهایی: {progress.finalization.state==='Cancelled'?'لغوشده':'بسته‌شده'} · عامل <bdi>{progress.finalization.actorId}</bdi> · زمان <BusinessTime value={progress.finalization.occurredAt}/>{progress.finalization.reason && <> · علت {progress.finalization.reason}</>}</p>}
      {progress.finalizationReadiness && <><p>موانع لغو: {progress.finalizationReadiness.cancel.blockers.length?progress.finalizationReadiness.cancel.blockers.map(blocker).join('، '):'مانعی در اطلاعات فعلی دیده نشد'}</p><p>موانع بستن: {progress.finalizationReadiness.close.blockers.length?progress.finalizationReadiness.close.blockers.map(blocker).join('، '):'مانعی در اطلاعات فعلی دیده نشد'}</p></>}
      <h3>مقدار هر خط تعهد</h3>{progress.lines.map(line=><article key={line.lineId}><h4>خط <bdi>{line.lineId}</bdi> · کالا <bdi>{line.productId}</bdi></h4><dl className="facts">
        <div><dt>تعهد</dt><dd><bdi>{line.committed} {line.uom}</bdi></dd></div><div><dt>تحویل موفق</dt><dd><bdi>{line.delivered} {line.uom}</bdi></dd></div><div><dt>خاتمه‌یافته</dt><dd><bdi>{line.terminated} {line.uom}</bdi></dd></div><div><dt>باقیمانده قابل اجرا</dt><dd><bdi>{line.remaining} {line.uom}</bdi></dd></div><div><dt>تخصیص باز</dt><dd><bdi>{line.openAllocated} {line.uom}</bdi></dd></div><div><dt>ظرفیت تخصیص‌نیافته</dt><dd><bdi>{line.unallocated} {line.uom}</bdi></dd></div><div><dt>مقدار قابل خاتمه</dt><dd><bdi>{line.currentlyTerminable} {line.uom}</bdi></dd></div></dl><p>وضعیت: {status(line.status)}</p></article>)}
      {progress.terminationHistory?.length>0 && <section><h3>تاریخچه خاتمه</h3><ol>{progress.terminationHistory.map(x=><li key={x.id}>خط <bdi>{x.lineId}</bdi> · مقدار <bdi>{x.amount} {x.uom}</bdi> · علت {x.reason} · عامل <bdi>{x.actorId}</bdi> · زمان <BusinessTime value={x.occurredAt}/></li>)}</ol></section>}
      <h3>اجراهای مستقل</h3>{progress.fulfillments.length===0 && <p>اجرایی ثبت نشده است.</p>}{progress.fulfillments.map(f=><article key={f.id}><h4>{f.number} · {status(f.state)}</h4><p>شناسه: <bdi>{f.id}</bdi> · انبار: <bdi>{f.warehouseId}</bdi> · نسخه: <bdi>{f.version}</bdi></p>
        <button type="button" onClick={()=>workflow?.update({salesId:progress.salesOrderId,fulfillmentId:f.id,fulfillmentVersion:f.version,warehouseId:f.warehouseId,lineId:f.lines.length===1?f.lines[0].lineId:undefined,uom:f.lines.length===1?f.lines[0].uom:undefined})}>انتخاب اجرا برای عملیات</button>
        {onDeparture && canDepart && (f.state==='Planned' || f.state==='InProgress') && f.lines.some(line=>!line.physicalComplete) &&
          <button type="button" onClick={()=>onDeparture(f.id)}>بررسی خروج فیزیکی کالا</button>}
        {f.cancellation && <p>لغو: {f.cancellation.reason} · عامل <bdi>{f.cancellation.actorId}</bdi> · زمان <BusinessTime value={f.cancellation.occurredAt}/></p>}
        {f.lines.map(l=><section key={l.lineId}><h5>خط اجرا <bdi>{l.lineId}</bdi> · خط فروش <bdi>{l.salesOrderLineId}</bdi></h5><dl className="facts"><div><dt>تخصیص</dt><dd><bdi>{l.allocated} {l.uom}</bdi></dd></div><div><dt>خروج فیزیکی</dt><dd><bdi>{l.departed} {l.uom}</bdi></dd></div><div><dt>باقیمانده خروج</dt><dd><bdi>{l.undeparted} {l.uom}</bdi></dd></div><div><dt>رزرو فعال</dt><dd><bdi>{l.reserved} {l.uom}</bdi></dd></div><div><dt>مصرف رزرو</dt><dd><bdi>{l.consumed} {l.uom}</bdi></dd></div><div><dt>آزادشده</dt><dd><bdi>{l.released} {l.uom}</bdi></dd></div></dl>
          <button type="button" onClick={()=>workflow?.update({salesId:progress.salesOrderId,fulfillmentId:f.id,fulfillmentVersion:f.version,warehouseId:f.warehouseId,lineId:l.lineId,uom:l.uom})}>انتخاب خط برای عملیات</button>
          {l.stock && <p>موجودی فیزیکی: <bdi>{l.stock.onHand} {l.uom}</bdi> · قابل رزرو: <bdi>{l.stock.reservable} {l.uom}</bdi> · کل رزرو فعال: <bdi>{l.stock.activeReserved} {l.uom}</bdi></p>}
          <p>موانع خروج: {l.departureReadiness.blockers.length?l.departureReadiness.blockers.map(blocker).join('، '):'مانعی در اطلاعات فعلی دیده نشد'}{l.departureReadiness.maximum!==null && l.departureReadiness.maximum!==undefined && <> · سقف راهنما: <bdi>{l.departureReadiness.maximum} {l.uom}</bdi></>}</p>
          {!l.physicalComplete && f.state!=='Cancelled' && <p>برای تحویل این اجرا، خروج فیزیکی این خط باید کامل شود.</p>}
          {l.departures.length>0 && <ul>{l.departures.map(d=><li key={d.id}>خروج <bdi>{d.id}</bdi> · <bdi>{d.amount} {l.uom}</bdi> · <BusinessTime value={d.occurredAt}/></li>)}</ul>}</section>)}
        <p>موانع تحویل: {f.deliveryReadiness.blockers.length?f.deliveryReadiness.blockers.map(blocker).join('، '):'مانعی در اطلاعات فعلی دیده نشد'}</p>
        {f.historicalReservations.length>0 && <><h5>رزروهای تاریخی خطوط پیشین</h5><ul>{f.historicalReservations.map(r=><li key={r.id}>رزرو <bdi>{r.id}</bdi> · خط <bdi>{r.lineId}</bdi> · کالا <bdi>{r.goodId}</bdi> · انبار <bdi>{r.warehouseId}</bdi> · مقدار اولیه <bdi>{r.original.amount} {r.original.uom}</bdi> · باقیمانده <bdi>{r.remaining.amount} {r.remaining.uom}</bdi> · عامل <bdi>{r.createdBy}</bdi> · زمان <BusinessTime value={r.createdAt}/></li>)}</ul></>}
        {f.shipmentVisible && (f.shipment?<p>ارسال: <bdi>{f.shipment.id}</bdi> · {f.shipment.movement} · عامل <bdi>{f.shipment.actorId}</bdi> · زمان <BusinessTime value={f.shipment.occurredAt}/></p>:<p>ارسالی برای این اجرا ثبت نشده است.</p>)}
        {f.delivery && <p>تحویل موفق: <bdi>{f.delivery.id}</bdi> · سند <bdi>{f.delivery.number}</bdi> <button type="button" onClick={()=>onDocument(f.delivery!.documentId)}>خواندن سند تحویل</button></p>}</article>)}
      </>}
    {canPlan && onPlan && <button type="button" onClick={()=>onPlan(currentProgress?.salesOrderId)}>بررسی برنامه‌ریزی اجرا</button>}
    {result && <p role="status">{result}</p>}
    {canCancel && <details><summary>لغو اجرای برنامه‌ریزی‌شده</summary><fieldset disabled={busy}><legend>اطلاعات لغو</legend>{currentProgress && currentProgress.fulfillments.length>0 && <label>انتخاب اجرا<select disabled={cancelPending} value={currentProgress.fulfillments.some(f=>f.id===cancelId)?cancelId:''} onChange={e=>{const selected=currentProgress.fulfillments.find(f=>f.id===e.target.value);if(selected){setCancelId(selected.id);setCancelVersion(selected.version);}}}><option value="">انتخاب اجرا</option>{currentProgress.fulfillments.map(f=><option key={f.id} value={f.id}>{f.number} · {status(f.state)}</option>)}</select></label>}{[['شناسه اجرا',cancelId,setCancelId],['نسخه اجرا',cancelVersion,setCancelVersion],['کلید درخواست',cancelKey,setCancelKey],['علت',cancelReason,setCancelReason]].map(([label,value,setter])=><label key={label as string}>{label as string}<input value={value as string} disabled={cancelPending && label==='شناسه اجرا'} onChange={e=>(setter as (v:string)=>void)(e.target.value)} /></label>)}<button type="button" disabled={cancelPending || cancelBlocked} onClick={()=>void cancel(false)}>لغو اجرا</button></fieldset></details>}
    {cancelPending && cancellation.current && <p role="alert">نتیجه لغو نامشخص است. <bdi>{cancellation.current.businessNumber ?? cancellation.current.target}</bdi> <button type="button" disabled={busy} onClick={()=>void cancel(true)}>بازیابی نتیجه لغو</button></p>}
  </section>;
}
