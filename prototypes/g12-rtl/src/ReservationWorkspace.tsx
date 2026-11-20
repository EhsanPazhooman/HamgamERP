import {useRef,useState} from 'react';

type Transport=(path:string,init:RequestInit)=>Promise<Response>;
type Pending={path:string;recovery:string;body:string};
const messages:Record<string,string>={Unauthorized:'مجوز این عملیات را ندارید.',NotFound:'رکورد یافت نشد.',BusinessPrecondition:'شرایط رزرو یا مقدار درخواستی معتبر نیست.',StaleConflict:'نسخه تغییر کرده است؛ اطلاعات را دوباره بخوانید.',IdempotencyConflict:'کلید درخواست برای عملیات دیگری استفاده شده است.',UnknownOutcome:'نتیجه نامشخص است؛ نتیجه را بازیابی کنید.',TechnicalFailure:'سرویس در دسترس نیست.',InvalidInput:'اطلاعات وارد شده معتبر نیست.'};

export function ReservationWorkspace({send}:{send:Transport}) {
  const [fulfillment,setFulfillment]=useState(''); const [line,setLine]=useState(''); const [warehouse,setWarehouse]=useState('');
  const [good,setGood]=useState('');
  const [id,setId]=useState(''); const [version,setVersion]=useState(''); const [amount,setAmount]=useState(''); const [uom,setUom]=useState('');
  const [key,setKey]=useState(''); const [occurredAt,setOccurredAt]=useState(''); const [revision,setRevision]=useState('0'); const [policy,setPolicy]=useState('Optional');
  const [busy,setBusy]=useState(false); const [uncertain,setUncertain]=useState(false); const [output,setOutput]=useState(''); const pending=useRef<Pending|null>(null); const lock=useRef(false);
  async function call(path:string,init:RequestInit) {
    const response=await send(path,init); const body=await response.json().catch(()=>null) as Record<string,unknown>|null;
    if(!response.ok || !body) throw new Error(typeof body?.code==='string'?body.code:response.status===403?'Unauthorized':'UnknownOutcome');
    return body;
  }
  async function read(path:string) {
    if(lock.current) return; lock.current=true;setBusy(true);
    try { const value=await call(path,{method:'GET',cache:'no-store'});
      if(typeof value.version==='string') setVersion(value.version);
      const currentPolicy=value.policy as {revision?:unknown;policy?:unknown}|undefined;
      if(currentPolicy && typeof currentPolicy.revision==='number') setRevision(String(currentPolicy.revision));
      if(currentPolicy && (currentPolicy.policy==='Optional' || currentPolicy.policy==='Required')) setPolicy(currentPolicy.policy);
      setOutput(JSON.stringify(value,null,2)); }
    catch(e) { const code=e instanceof Error?e.message:'TechnicalFailure';setOutput(messages[code] ?? code); }
    finally { lock.current=false;setBusy(false); }
  }
  async function execute(item:Pending,recover=false) {
    if(lock.current || (!recover && uncertain)) return; lock.current=true;setBusy(true); if(!recover) pending.current=item;
    try {
      const value=await call(recover?item.recovery:item.path,{method:'POST',headers:{'Content-Type':'application/json'},body:item.body});
      if(recover && value.replayed!==true) throw new Error('UnknownOutcome');
      const reservation=value.reservation as {id?:unknown;version?:unknown}|undefined;
      if(reservation && typeof reservation.id==='string' && typeof reservation.version==='string') { setId(reservation.id);setVersion(reservation.version); }
      const resultPolicy=value.policy as {revision?:unknown}|undefined;
      if(resultPolicy && typeof resultPolicy.revision==='number') setRevision(String(resultPolicy.revision));
      setOutput(JSON.stringify(value,null,2));setUncertain(false);pending.current=null;setKey('');
    } catch(e) {
      const code=e instanceof Error?e.message:'UnknownOutcome';
      if(code==='UnknownOutcome' || code==='TechnicalFailure') setUncertain(true); else if(!recover) pending.current=null;
      setOutput(messages[code] ?? code);
    } finally { lock.current=false;setBusy(false); }
  }
  function submit(action:'create'|'release'|'policy') {
    const common={expectedVersion:version,idempotencyKey:key,lineId:line,warehouseId:warehouse,amount,uom,occurredAt};
    const base='/candidate/checkpoint';
    const item=action==='create'?{path:`${base}/fulfillments/${encodeURIComponent(fulfillment)}/reservations`,recovery:`${base}/fulfillments/${encodeURIComponent(fulfillment)}/recover-reservation`,body:JSON.stringify(common)}:
      action==='release'?{path:`${base}/reservations/${encodeURIComponent(id)}/release`,recovery:`${base}/reservations/${encodeURIComponent(id)}/recover-release`,body:JSON.stringify(common)}:
      {path:`${base}/reservation-policy`,recovery:`${base}/reservation-policy/recover`,body:JSON.stringify({idempotencyKey:key,expectedRevision:Number(revision),policy,occurredAt})};
    if(action!=='create' && !window.confirm(action==='release'?'آزادسازی مقدار رزرو تأیید شود؟':'تغییر سیاست رزرو تأیید شود؟')) return;
    void execute(item);
  }
  const disabled=busy || uncertain;
  return <section dir="rtl" aria-label="رزرو موجودی"><h2>رزرو موجودی</h2>
    <p>رزرو موجودی فیزیکی را کاهش نمی‌دهد. برای بازیابی، کلید و اطلاعات درخواست اصلی حفظ می‌شود.</p>
    <fieldset disabled={disabled}><legend>اطلاعات رزرو</legend>
      {[['شناسه اجرا',fulfillment,setFulfillment],['شناسه خط اجرا',line,setLine],['شناسه انبار',warehouse,setWarehouse],['شناسه رزرو',id,setId],['نسخه اجرا یا رزرو',version,setVersion],['مقدار',amount,setAmount],['واحد',uom,setUom],['کلید درخواست',key,setKey],['زمان وقوع ISO 8601',occurredAt,setOccurredAt]].map(([label,value,setter])=><label key={label as string}>{label as string}<input dir="ltr" value={value as string} onChange={e=>(setter as (v:string)=>void)(e.target.value)} /></label>)}
      <button type="button" onClick={()=>submit('create')}>ایجاد رزرو</button> <button type="button" onClick={()=>submit('release')}>آزادسازی جزئی یا کامل</button>
      <button type="button" onClick={()=>void read(`/candidate/checkpoint/reservations/${encodeURIComponent(id)}`)}>مشاهده مقدار فعال و تاریخچه</button>
      <label>شناسه کالا<input dir="ltr" value={good} onChange={e=>setGood(e.target.value)} /></label>
      <button type="button" onClick={()=>void read(`/candidate/checkpoint/warehouses/${encodeURIComponent(warehouse)}/goods/${encodeURIComponent(good)}/reservations`)}>مشاهده موجودی و رزروها</button>
    </fieldset>
    <fieldset disabled={disabled}><legend>سیاست رزرو</legend><label>نسخه سیاست<input dir="ltr" value={revision} onChange={e=>setRevision(e.target.value)} /></label>
      <label>سیاست<select value={policy} onChange={e=>setPolicy(e.target.value)}><option value="Optional">اختیاری</option><option value="Required">الزامی</option></select></label>
      <button type="button" onClick={()=>void read('/candidate/checkpoint/reservation-policy')}>مشاهده سیاست و تاریخچه</button> <button type="button" onClick={()=>submit('policy')}>ثبت سیاست</button>
    </fieldset>
    {uncertain && <div role="alert">نتیجه درخواست نامشخص است. <button type="button" disabled={busy || !pending.current} onClick={()=>pending.current && void execute(pending.current,true)}>بازیابی نتیجه</button></div>}
    {output && <pre role="status" dir="auto">{output}</pre>}
  </section>;
}
