import {useEffect,useRef,useState} from 'react';

type SourceLine={lineId:string;productId:string;uom:string;committed:string;delivered:string;terminated:string;remaining:string;openAllocated:string;unallocated:string;status:string};
type Readiness={authorized:boolean;blockers:string[];maximum?:string|null};
type HistoryReservation={id:string;lineId:string;goodId:string;warehouseId:string;original:{amount:string;uom:string};remaining:{amount:string;uom:string};createdAt:string;createdBy:string};
type ExecutionLine={lineId:string;salesOrderLineId:string;uom:string;allocated:string;departed:string;undeparted:string;physicalComplete:boolean;reserved:string;consumed:string;released:string;stock:null|{onHand:string;reservable:string;activeReserved:string};departureReadiness:Readiness;departures:{id:string;amount:string;occurredAt:string}[]};
type Fulfillment={id:string;number:string;state:string;version:string;warehouseId:string;deliveryReadiness:Readiness;historicalReservations:HistoryReservation[];shipmentVisible:boolean;shipment:null|{id:string;movement:string;occurredAt:string;actorId:string};delivery:null|{id:string;documentId:string;number:string;occurredAt:string};lines:ExecutionLine[]};
type Progress={salesOrderId:string;status:string;reservationPolicy:string;lines:SourceLine[];fulfillments:Fulfillment[]};
const status=(value:string)=>({NotFulfilled:'انجام‌نشده',PartiallyFulfilled:'انجام‌شده جزئی',Fulfilled:'انجام‌شده',Planned:'برنامه‌ریزی‌شده',InProgress:'در حال اجرا',Completed:'تکمیل‌شده',Cancelled:'لغوشده'} as Record<string,string>)[value] ?? value;
const blocker=(value:string)=>({Unauthorized:'مجوز عملیات موجود نیست',NotInProgress:'اجرا در حال انجام نیست',DestinationUnavailable:'مقصد معتبر در دسترس نیست',DepartureIncomplete:'خروج فیزیکی همه خطوط کامل نشده است',AlreadyDelivered:'تحویل قبلاً ثبت شده است',FinalFulfillment:'اجرا نهایی است',FullyDeparted:'خروج خط کامل است',StockUnavailable:'موجودی معتبر در دسترس نیست',NoOnHand:'موجودی فیزیکی صفر است',ReservationRequired:'رزرو فعال لازم است',NoUnreservedCapacity:'ظرفیت موجودی قابل خروج نیست'} as Record<string,string>)[value] ?? value;
export function FulfillmentProgress({send,onDocument}:{send:(path:string,init:RequestInit)=>Promise<Response>;onDocument:(id:string)=>void}) {
  const [id,setId]=useState('');const [progress,setProgress]=useState<Progress|null>(null);const [error,setError]=useState('');const [busy,setBusy]=useState(false);
  const [canPlan,setCanPlan]=useState(false); const [version,setVersion]=useState(''); const [warehouse,setWarehouse]=useState(''); const [key,setKey]=useState('');
  const [lineId,setLineId]=useState(''); const [sourceId,setSourceId]=useState(''); const [amount,setAmount]=useState(''); const [uom,setUom]=useState('');
  const [lines,setLines]=useState<{lineId:string;productOrSalesLineId:string;amount:string;uom:string}[]>([]); const [pending,setPending]=useState(false); const [result,setResult]=useState(''); const request=useRef<string|null>(null); const lock=useRef(false);
  useEffect(()=>{let active=true;void (async()=>{try {const r=await send('/candidate/checkpoint/capabilities',{method:'GET',cache:'no-store'});const v=await r.json();if(active && r.ok && Array.isArray(v.actions)) setCanPlan(v.actions.includes('plan'));} catch {if(active) setCanPlan(false);}})();return ()=>{active=false;};},[send]);
  async function plan(recover:boolean) {
    if(lock.current || (!recover && pending)) return;
    const body=recover?request.current:JSON.stringify({salesOrderId:id.trim(),expectedVersion:version,warehouseId:warehouse,requestKey:key,lines});
    if(!body) return; if(!recover) request.current=body;lock.current=true;setBusy(true);
    try {const r=await send(recover?'/candidate/checkpoint/fulfillments/recover-create':'/candidate/checkpoint/fulfillments',{method:'POST',headers:{'Content-Type':'application/json'},body});const value=await r.json().catch(()=>null);
      const sent=JSON.parse(body) as {salesOrderId:string;warehouseId:string;lines:{lineId:string;productOrSalesLineId:string;amount:string;uom:string}[]};
      const normalized=(v:string)=>{if(!/^\d+(\.\d+)?$/.test(v)) return null;const [a,b='']=v.split('.');return `${a.replace(/^0+(?=\d)/,'')}.${b.replace(/0+$/,'')}`;};
      const valid=r.ok && value && typeof value.id==='string' && value.id && typeof value.version==='string' && value.version && value.salesOrderId===sent.salesOrderId && value.warehouseId===sent.warehouseId && Array.isArray(value.lines) && value.lines.length===sent.lines.length && sent.lines.every(x=>value.lines.some((y:{lineId?:string;salesOrderLineId?:string;quantity?:{amount?:string;uom?:string}})=>y.lineId===x.lineId && y.salesOrderLineId===x.productOrSalesLineId && y.quantity?.uom===x.uom && typeof y.quantity.amount==='string' && normalized(x.amount)!==null && normalized(x.amount)===normalized(y.quantity.amount)));
      if(valid) {setPending(false);request.current=null;setResult(`اجرا ثبت شد: ${value.id} · نسخه ${value.version}${recover?' (بازیابی نتیجه اصلی)':''}`);setKey('');}
      else if(r.ok) {setPending(true);setResult('نتیجه قابل تأیید نیست؛ نتیجه اصلی را بازیابی کنید.');}
      else {const code=typeof value?.code==='string'?value.code:'UnknownOutcome';if(code==='UnknownOutcome' || code==='TechnicalFailure') setPending(true);else if(!recover) request.current=null;setResult(code==='BusinessPrecondition'?'ظرفیت یا شرایط برنامه‌ریزی معتبر نیست.':code==='StaleConflict'?'نسخه سفارش تغییر کرده است.':`نتیجه: ${code}`);}
    } catch {setPending(true);setResult('نتیجه نامشخص است؛ نتیجه اصلی را بازیابی کنید.');} finally {lock.current=false;setBusy(false);}
  }
  async function read() {
    if(busy || !id.trim()) return;setBusy(true);setError('');setProgress(null);
    try {const r=await send(`/candidate/checkpoint/sales-orders/${encodeURIComponent(id.trim())}/fulfillment-progress`,{method:'GET',cache:'no-store'});const body=await r.json();
      if(!r.ok) {setError(r.status===403?'مجوز مشاهده همه اطلاعات اجرا را ندارید.':r.status===404?'سفارش متعهد یافت نشد.':'اطلاعات معتبر اجرا در دسترس نیست.');return;}
      if(body.salesOrderId!==id.trim() || !Array.isArray(body.lines) || !Array.isArray(body.fulfillments)) throw new Error('Invalid response');setProgress(body as Progress);
    } catch {setError('اطلاعات معتبر اجرا در دسترس نیست.');} finally {setBusy(false);}
  }
  return <section aria-label="پیشرفت اجرای سفارش"><h2>پیشرفت اجرای سفارش فروش</h2><label>شناسه سفارش فروش<input dir="ltr" value={id} onChange={e=>setId(e.target.value)} /></label><button type="button" disabled={busy} onClick={()=>void read()}>خواندن پیشرفت</button>
    {error && <p role="alert">{error}</p>}{progress && <><p>وضعیت تحویل کالا: {status(progress.status)} · سیاست رزرو: {progress.reservationPolicy==='Required'?'الزامی':'اختیاری'}</p><p>این وضعیت راهنماست؛ شرایط در زمان ثبت عملیات دوباره بررسی می‌شوند.</p>
      <h3>مقدار هر خط تعهد</h3>{progress.lines.map(line=><article key={line.lineId}><h4>خط <bdi>{line.lineId}</bdi> · کالا <bdi>{line.productId}</bdi></h4><dl className="facts">
        <div><dt>تعهد</dt><dd><bdi>{line.committed} {line.uom}</bdi></dd></div><div><dt>تحویل موفق</dt><dd><bdi>{line.delivered} {line.uom}</bdi></dd></div><div><dt>خاتمه‌یافته</dt><dd><bdi>{line.terminated} {line.uom}</bdi></dd></div><div><dt>باقیمانده قابل اجرا</dt><dd><bdi>{line.remaining} {line.uom}</bdi></dd></div><div><dt>تخصیص باز</dt><dd><bdi>{line.openAllocated} {line.uom}</bdi></dd></div><div><dt>ظرفیت تخصیص‌نیافته</dt><dd><bdi>{line.unallocated} {line.uom}</bdi></dd></div></dl><p>وضعیت: {status(line.status)}</p></article>)}
      <h3>اجراهای مستقل</h3>{progress.fulfillments.length===0 && <p>اجرایی ثبت نشده است.</p>}{progress.fulfillments.map(f=><article key={f.id}><h4>{f.number} · {status(f.state)}</h4><p>شناسه: <bdi>{f.id}</bdi> · انبار: <bdi>{f.warehouseId}</bdi> · نسخه: <bdi>{f.version}</bdi></p>
        {f.lines.map(l=><section key={l.lineId}><h5>خط اجرا <bdi>{l.lineId}</bdi> · خط فروش <bdi>{l.salesOrderLineId}</bdi></h5><dl className="facts"><div><dt>تخصیص</dt><dd><bdi>{l.allocated} {l.uom}</bdi></dd></div><div><dt>خروج فیزیکی</dt><dd><bdi>{l.departed} {l.uom}</bdi></dd></div><div><dt>باقیمانده خروج</dt><dd><bdi>{l.undeparted} {l.uom}</bdi></dd></div><div><dt>رزرو فعال</dt><dd><bdi>{l.reserved} {l.uom}</bdi></dd></div><div><dt>مصرف رزرو</dt><dd><bdi>{l.consumed} {l.uom}</bdi></dd></div><div><dt>آزادشده</dt><dd><bdi>{l.released} {l.uom}</bdi></dd></div></dl>
          {l.stock && <p>موجودی فیزیکی: <bdi>{l.stock.onHand} {l.uom}</bdi> · قابل رزرو: <bdi>{l.stock.reservable} {l.uom}</bdi> · کل رزرو فعال: <bdi>{l.stock.activeReserved} {l.uom}</bdi></p>}
          <p>موانع خروج: {l.departureReadiness.blockers.length?l.departureReadiness.blockers.map(blocker).join('، '):'مانعی در اطلاعات فعلی دیده نشد'}{l.departureReadiness.maximum!==null && l.departureReadiness.maximum!==undefined && <> · سقف راهنما: <bdi>{l.departureReadiness.maximum} {l.uom}</bdi></>}</p>
          {!l.physicalComplete && f.state!=='Cancelled' && <p>برای تحویل این اجرا، خروج فیزیکی این خط باید کامل شود.</p>}
          {l.departures.length>0 && <ul>{l.departures.map(d=><li key={d.id}>خروج <bdi>{d.id}</bdi> · <bdi>{d.amount} {l.uom}</bdi> · <bdi>{d.occurredAt}</bdi></li>)}</ul>}</section>)}
        <p>موانع تحویل: {f.deliveryReadiness.blockers.length?f.deliveryReadiness.blockers.map(blocker).join('، '):'مانعی در اطلاعات فعلی دیده نشد'}</p>
        {f.historicalReservations.length>0 && <><h5>رزروهای تاریخی خطوط پیشین</h5><ul>{f.historicalReservations.map(r=><li key={r.id}>رزرو <bdi>{r.id}</bdi> · خط <bdi>{r.lineId}</bdi> · کالا <bdi>{r.goodId}</bdi> · انبار <bdi>{r.warehouseId}</bdi> · مقدار اولیه <bdi>{r.original.amount} {r.original.uom}</bdi> · باقیمانده <bdi>{r.remaining.amount} {r.remaining.uom}</bdi> · عامل <bdi>{r.createdBy}</bdi> · زمان <bdi>{r.createdAt}</bdi></li>)}</ul></>}
        {f.shipmentVisible && (f.shipment?<p>ارسال: <bdi>{f.shipment.id}</bdi> · {f.shipment.movement} · عامل <bdi>{f.shipment.actorId}</bdi> · زمان <bdi>{f.shipment.occurredAt}</bdi></p>:<p>ارسالی برای این اجرا ثبت نشده است.</p>)}
        {f.delivery && <p>تحویل موفق: <bdi>{f.delivery.id}</bdi> · سند <bdi>{f.delivery.number}</bdi> <button type="button" onClick={()=>onDocument(f.delivery!.documentId)}>خواندن سند تحویل</button></p>}</article>)}
      </>}
    {canPlan && <fieldset disabled={busy || pending}><legend>برنامه‌ریزی اجرای چندخطی</legend>
      {[['نسخه سفارش فروش',version,setVersion],['انبار',warehouse,setWarehouse],['کلید درخواست',key,setKey],['شناسه خط اجرا',lineId,setLineId],['شناسه خط فروش',sourceId,setSourceId],['مقدار',amount,setAmount],['واحد',uom,setUom]].map(([label,value,setter])=><label key={label as string}>{label as string}<input dir="ltr" value={value as string} onChange={e=>(setter as (v:string)=>void)(e.target.value)} /></label>)}
      <button type="button" disabled={!lineId || !sourceId || !amount || !uom || lines.some(x=>x.lineId===lineId || x.productOrSalesLineId===sourceId)} onClick={()=>{setLines([...lines,{lineId,productOrSalesLineId:sourceId,amount,uom}]);setLineId('');setSourceId('');setAmount('');}}>افزودن خط</button>
      <ul>{lines.map((line,index)=><li key={line.lineId}><bdi>{line.lineId} · {line.productOrSalesLineId} · {line.amount} {line.uom}</bdi> <button type="button" onClick={()=>setLines(lines.filter((_,i)=>i!==index))}>حذف</button></li>)}</ul>
      <button type="button" disabled={!id || !version || !warehouse || !key || lines.length===0} onClick={()=>void plan(false)}>ثبت برنامه اجرا</button>
    </fieldset>}
    {pending && <p role="alert">نتیجه برنامه‌ریزی نامشخص است. <button type="button" disabled={busy} onClick={()=>void plan(true)}>بازیابی نتیجه</button></p>}{result && <p role="status">{result}</p>}
  </section>;
}
