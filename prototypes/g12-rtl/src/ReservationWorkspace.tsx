import {useEffect,useRef,useState} from 'react';
import {useWorkflow} from './workflow';

type Transport=(path:string,init:RequestInit)=>Promise<Response>;
type Pending={path:string;recovery:string;body:string;kind:'reservation'|'policy'};
type Amount={amount:string;uom:string};
type Event={kind:string;departureId:string|null;quantity:Amount;actorId:string;at:string};
type Reservation={id:string;fulfillmentId:string;lineId:string;warehouseId:string;goodId:string;original:Amount;consumed:Amount;released:Amount;remaining:Amount;createdBy:string;createdAt:string;version:string;history:Event[]};
type Stock={onHand:Amount;activeReserved:Amount;reservable:Amount;reservations:Reservation[]};
type Policy={revision:number;policy:string;history:{revision:number;policy:string;actorId:string;occurredAt:string}[]};
const messages:Record<string,string>={Unauthorized:'مجوز این عملیات را ندارید.',NotFound:'رکورد یافت نشد یا مجوز مشاهده ندارید.',BusinessPrecondition:'شرایط رزرو یا مقدار درخواستی معتبر نیست.',StaleConflict:'نسخه تغییر کرده است؛ اطلاعات را دوباره بخوانید.',IdempotencyConflict:'کلید درخواست برای عملیات دیگری استفاده شده است.',UnknownOutcome:'نتیجه نامشخص است؛ نتیجه را بازیابی کنید.',TechnicalFailure:'سرویس در دسترس نیست.',InvalidInput:'اطلاعات وارد شده معتبر نیست.'};
const quantity=(a:Amount)=>`${a.amount} ${a.uom}`;
const policyName=(s:string)=>s==='Required'?'الزامی':s==='Optional'?'اختیاری':s;

function ReservationDetails({value}:{value:Reservation}) {
  return <article><h3>رزرو <bdi>{value.id}</bdi></h3><p>اجرا: <bdi>{value.fulfillmentId}</bdi> · خط: <bdi>{value.lineId}</bdi> · کالا: <bdi>{value.goodId}</bdi> · انبار: <bdi>{value.warehouseId}</bdi></p>
    <dl className="facts"><div><dt>رزرو اولیه</dt><dd><bdi>{quantity(value.original)}</bdi></dd></div><div><dt>مصرف‌شده</dt><dd><bdi>{quantity(value.consumed)}</bdi></dd></div><div><dt>آزادشده</dt><dd><bdi>{quantity(value.released)}</bdi></dd></div><div><dt>باقیمانده فعال</dt><dd><bdi>{quantity(value.remaining)}</bdi></dd></div></dl>
    <p>ثبت‌کننده: <bdi>{value.createdBy}</bdi> · زمان: <bdi>{value.createdAt}</bdi> · نسخه: <bdi>{value.version}</bdi></p>
    <h4>تاریخچه تغییر مقدار</h4>{value.history.length===0?<p>هنوز مصرف یا آزادسازی ثبت نشده است.</p>:<ol>{value.history.map((event,index)=><li key={index}>{event.kind==='Consumed'?'مصرف':'آزادسازی'}: <bdi>{quantity(event.quantity)}</bdi> · عامل: <bdi>{event.actorId}</bdi> · زمان: <bdi>{event.at}</bdi>{event.departureId && <> · خروج: <bdi>{event.departureId}</bdi></>}</li>)}</ol>}
  </article>;
}

export function ReservationWorkspace({send}:{send:Transport}) {
  const workflow=useWorkflow();
  const [permissions,setPermissions]=useState<Set<string>>(new Set());
  const [fulfillment,setFulfillment]=useState(''); const [line,setLine]=useState(''); const [warehouse,setWarehouse]=useState(''); const [good,setGood]=useState('');
  const [id,setId]=useState(''); const [version,setVersion]=useState(''); const [fulfillmentVersion,setFulfillmentVersion]=useState(''); const [amount,setAmount]=useState(''); const [uom,setUom]=useState('');
  const [key,setKey]=useState(''); const [occurredAt,setOccurredAt]=useState(''); const [revision,setRevision]=useState('0'); const [policy,setPolicy]=useState('Optional');
  const [busy,setBusy]=useState(false); const [uncertain,setUncertain]=useState(false); const [message,setMessage]=useState('');
  const [reservation,setReservation]=useState<Reservation|null>(null); const [stock,setStock]=useState<Stock|null>(null); const [policyView,setPolicyView]=useState<Policy|null>(null);
  const pending=useRef<Pending|null>(null); const lock=useRef(false);
  useEffect(()=>{const current=workflow?.current;if(current?.fulfillmentId && !uncertain && !busy) {setFulfillment(current.fulfillmentId);setLine(current.lineId ?? '');setWarehouse(current.warehouseId ?? '');setUom(current.uom ?? '');setFulfillmentVersion(current.fulfillmentVersion ?? '');}},[workflow?.current.fulfillmentId,workflow?.current.fulfillmentVersion,workflow?.current.warehouseId,workflow?.current.lineId,workflow?.current.uom]);
  useEffect(()=>{let active=true; void (async()=>{try {const r=await send('/candidate/checkpoint/capabilities',{method:'GET',cache:'no-store'}); const body=await r.json(); if(active && r.ok && Array.isArray(body.actions) && body.actions.every((x:unknown)=>typeof x==='string')) setPermissions(new Set(body.actions));} catch { if(active) setPermissions(new Set()); }})(); return ()=>{active=false;};},[send]);
  async function call(path:string,init:RequestInit) {
    const response=await send(path,init); const body=await response.json().catch(()=>null) as Record<string,unknown>|null;
    if(!response.ok || !body) throw new Error(typeof body?.code==='string'?body.code:response.status===403?'Unauthorized':'UnknownOutcome');
    return body;
  }
  function showReservation(value:Reservation) { if(!value || typeof value.id!=='string' || typeof value.version!=='string' || !value.original || !value.consumed || !value.released || !value.remaining || !Array.isArray(value.history)) throw new Error('UnknownOutcome'); setReservation(value);setId(value.id);setVersion(value.version);setUom(value.remaining.uom); }
  function showPolicy(value:Policy) { if(!value || !Number.isSafeInteger(value.revision) || !Array.isArray(value.history)) throw new Error('UnknownOutcome');setPolicyView(value);setRevision(String(value.revision));if(value.policy==='Optional' || value.policy==='Required') setPolicy(value.policy); }
  async function read(path:string,kind:'reservation'|'stock'|'policy') {
    if(lock.current) return;lock.current=true;setBusy(true);
    try {const value=await call(path,{method:'GET',cache:'no-store'});if(kind==='reservation') showReservation(value as unknown as Reservation); else if(kind==='policy') showPolicy(value.policy as Policy); else {const result=value as unknown as Stock;if(!result.onHand || !result.reservable || !Array.isArray(result.reservations)) throw new Error('TechnicalFailure');setStock(result);}setMessage('اطلاعات به‌روز دریافت شد.');}
    catch(e) {const code=e instanceof Error?e.message:'TechnicalFailure';setMessage(messages[code] ?? code);} finally {lock.current=false;setBusy(false);}
  }
  async function execute(item:Pending,recover=false) {
    if(lock.current || (!recover && (uncertain || workflow?.uncertain))) return;lock.current=true;setBusy(true);if(!recover) pending.current=item;
    try {const value=await call(recover?item.recovery:item.path,{method:'POST',headers:{'Content-Type':'application/json'},body:item.body});
      if(recover && value.replayed!==true) throw new Error('UnknownOutcome');
      if(item.kind==='reservation') {const fact=value.reservation as Reservation;showReservation(fact);workflow?.update({reservationId:fact.id,reservationVersion:fact.version});} else showPolicy(value.policy as Policy);
      setMessage(value.replayed===true?'نتیجه اصلی درخواست بازیابی شد.':'عملیات ثبت شد.');setUncertain(false);workflow?.setUncertain(null);pending.current=null;setKey('');
    } catch(e) {const code=e instanceof Error?e.message:'UnknownOutcome';if(code==='UnknownOutcome' || code==='TechnicalFailure') {setUncertain(true);workflow?.setUncertain('reservation');} else if(!recover) pending.current=null;setMessage(messages[code] ?? code);}
    finally {lock.current=false;setBusy(false);}
  }
  function submit(action:'create'|'release'|'policy') {
    const common={expectedVersion:action==='create'?fulfillmentVersion:version,idempotencyKey:key,lineId:line,warehouseId:warehouse,amount,uom,occurredAt}; const base='/candidate/checkpoint';
    const item:Pending=action==='create'?{path:`${base}/fulfillments/${encodeURIComponent(fulfillment)}/reservations`,recovery:`${base}/fulfillments/${encodeURIComponent(fulfillment)}/recover-reservation`,body:JSON.stringify(common),kind:'reservation'}:
      action==='release'?{path:`${base}/reservations/${encodeURIComponent(id)}/release`,recovery:`${base}/reservations/${encodeURIComponent(id)}/recover-release`,body:JSON.stringify(common),kind:'reservation'}:
      {path:`${base}/reservation-policy`,recovery:`${base}/reservation-policy/recover`,body:JSON.stringify({idempotencyKey:key,expectedRevision:Number(revision),policy,occurredAt}),kind:'policy'};
    if(action!=='create' && !window.confirm(action==='release'?'آزادسازی مقدار رزرو تأیید شود؟':'تغییر سیاست رزرو تأیید شود؟')) return;void execute(item);
  }
  const disabled=busy || uncertain || !!workflow?.uncertain; const canRead=permissions.has('reservation-read'); const canPolicy=permissions.has('reservation-policy');
  return <section dir="rtl" aria-label="رزرو موجودی"><h2>رزرو موجودی</h2><p>رزرو موجودی فیزیکی را کاهش نمی‌دهد. مقدارها عین مقادیر ثبت‌شده نمایش داده می‌شوند.</p>
    <fieldset disabled={disabled}><legend>اطلاعات رزرو</legend>
      {[['شناسه اجرا',fulfillment,setFulfillment],['شناسه خط اجرا',line,setLine],['شناسه انبار',warehouse,setWarehouse],['شناسه رزرو',id,setId],['نسخه اجرا',fulfillmentVersion,setFulfillmentVersion],['نسخه رزرو',version,setVersion],['مقدار',amount,setAmount],['واحد',uom,setUom],['کلید درخواست',key,setKey],['زمان وقوع ISO 8601',occurredAt,setOccurredAt]].map(([label,value,setter])=><label key={label as string}>{label as string}<input dir="ltr" value={value as string} onChange={e=>(setter as (v:string)=>void)(e.target.value)} /></label>)}
      {permissions.has('reservation-create') && <button type="button" onClick={()=>submit('create')}>ایجاد رزرو</button>}
      {permissions.has('reservation-release') && <><button type="button" onClick={()=>submit('release')}>آزادسازی مقدار واردشده</button>{reservation && <button type="button" onClick={()=>setAmount(reservation.remaining.amount)}>انتخاب کل باقیمانده</button>}</>}
      {canRead && <><button type="button" onClick={()=>void read(`/candidate/checkpoint/reservations/${encodeURIComponent(id)}`,'reservation')}>مشاهده رزرو</button><label>شناسه کالا<input dir="ltr" value={good} onChange={e=>setGood(e.target.value)} /></label><button type="button" onClick={()=>void read(`/candidate/checkpoint/warehouses/${encodeURIComponent(warehouse)}/goods/${encodeURIComponent(good)}/reservations`,'stock')}>مشاهده موجودی و رزروها</button></>}
    </fieldset>
    {(canRead || canPolicy) && <fieldset disabled={disabled}><legend>سیاست رزرو</legend><button type="button" onClick={()=>void read('/candidate/checkpoint/reservation-policy','policy')}>مشاهده سیاست و تاریخچه</button>
      {canPolicy && <><label>نسخه سیاست<input dir="ltr" value={revision} onChange={e=>setRevision(e.target.value)} /></label><label>سیاست<select value={policy} onChange={e=>setPolicy(e.target.value)}><option value="Optional">اختیاری</option><option value="Required">الزامی</option></select></label><button type="button" onClick={()=>submit('policy')}>ثبت سیاست</button></>}
    </fieldset>}
    {uncertain && <div role="alert">نتیجه درخواست نامشخص است. <button type="button" disabled={busy || !pending.current} onClick={()=>pending.current && void execute(pending.current,true)}>بازیابی نتیجه</button></div>}
    {message && <p role="status">{message}</p>}
    {reservation && <ReservationDetails value={reservation} />}
    {stock && <section><h3>موجودی انبار</h3><dl className="facts"><div><dt>موجودی فیزیکی</dt><dd><bdi>{quantity(stock.onHand)}</bdi></dd></div><div><dt>رزرو فعال</dt><dd><bdi>{quantity(stock.activeReserved)}</bdi></dd></div><div><dt>قابل رزرو</dt><dd><bdi>{quantity(stock.reservable)}</bdi></dd></div></dl>{stock.reservations.map(x=><ReservationDetails key={x.id} value={x} />)}</section>}
    {policyView && <section><h3>سیاست کنونی: {policyName(policyView.policy)}</h3><p>نسخه: <bdi>{policyView.revision}</bdi></p><h4>تاریخچه سیاست</h4>{policyView.history.length===0?<p>سیاست پیش‌فرض اختیاری است.</p>:<ol>{policyView.history.map(event=><li key={event.revision}>نسخه {event.revision}: {policyName(event.policy)} · عامل: <bdi>{event.actorId}</bdi> · زمان: <bdi>{event.occurredAt}</bdi></li>)}</ol>}</section>}
  </section>;
}
