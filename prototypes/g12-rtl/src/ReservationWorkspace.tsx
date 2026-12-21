import {useExecutionSource} from './useOrderSource';
import {useEffect,useRef,useState} from 'react';
import {hasWorkflowPending,recoveryDecimal,recoveryFingerprint,useWorkflow,type StoredWorkflowPending} from './workflow';
import {listPending,registerPending,resolvePending,clearResolved} from './PendingOperationRegistryV2';
import {usePendingSelection,useScopedPending,matchingPending} from './usePendingSelection';
import {BusinessQuantity} from './BusinessQuantity';
import {BusinessTime} from './BusinessTime';
import {PersianDateTimePicker} from './PersianDateTimePicker';
import {validatePickerDraft} from './persian-date-time';

type Transport=(path:string,init:RequestInit)=>Promise<Response>;
type Pending={path:string;recovery:string;body:string;kind:'reservation'|'policy'};
type Amount={amount:string;uom:string};
type Event={kind:string;departureId:string|null;quantity:Amount;actorId:string;at:string};
type Reservation={id:string;companyId:string;fulfillmentId:string;lineId:string;warehouseId:string;goodId:string;original:Amount;consumed:Amount;released:Amount;remaining:Amount;createdBy:string;createdAt:string;version:string;history:Event[]};
type ReservationEvidence={Action:'create'|'release';Target:string;Line:string|null;Version:string;Warehouse:string|null;amount:string;uom:string;occurredAt:string};
async function reservationFingerprint(x:ReservationEvidence):Promise<string>{const amount=typeof x?.amount==='string'?recoveryDecimal(x.amount):null;const date=new Date(x?.occurredAt);if(!x || !['create','release'].includes(x.Action) || !x.Target || !x.Version || !x.uom || !amount || !Number.isFinite(date.getTime()) || (x.Line!==null && typeof x.Line!=='string') || (x.Warehouse!==null && typeof x.Warehouse!=='string'))throw Error('Invalid reservation evidence');return recoveryFingerprint([x.Action,x.Target,x.Line,x.Version,x.Warehouse,amount,x.uom,date.toISOString()]);}
type Stock={onHand:Amount;activeReserved:Amount;reservable:Amount;reservations:Reservation[]};
type Policy={revision:number;policy:string;history:{revision:number;policy:string;actorId:string;occurredAt:string}[]};
const messages:Record<string,string>={Unauthorized:'مجوز این عملیات را ندارید.',NotFound:'رکورد یافت نشد یا مجوز مشاهده ندارید.',BusinessPrecondition:'شرایط رزرو یا مقدار درخواستی معتبر نیست.',StaleConflict:'نسخه تغییر کرده است؛ اطلاعات را دوباره بخوانید.',IdempotencyConflict:'کلید درخواست برای عملیات دیگری استفاده شده است.',UnknownOutcome:'نتیجه نامشخص است؛ نتیجه را بازیابی کنید.',TechnicalFailure:'سرویس در دسترس نیست.',InvalidInput:'اطلاعات وارد شده معتبر نیست.'};
const quantity=(a:Amount)=><><BusinessQuantity value={a.amount}/> <bdi>{a.uom}</bdi></>;
const policyName=(s:string)=>s==='Required'?'الزامی':s==='Optional'?'اختیاری':s;

function ReservationDetails({value}:{value:Reservation}) {
  return <article><h3>رزرو <bdi>{value.id}</bdi></h3><p>اجرا: <bdi>{value.fulfillmentId}</bdi> · خط: <bdi>{value.lineId}</bdi> · کالا: <bdi>{value.goodId}</bdi> · انبار: <bdi>{value.warehouseId}</bdi></p>
    <dl className="facts"><div><dt>رزرو اولیه</dt><dd>{quantity(value.original)}</dd></div><div><dt>مصرف‌شده</dt><dd>{quantity(value.consumed)}</dd></div><div><dt>آزادشده</dt><dd>{quantity(value.released)}</dd></div><div><dt>باقیمانده فعال</dt><dd>{quantity(value.remaining)}</dd></div></dl>
    <p>ثبت‌کننده: <bdi>{value.createdBy}</bdi> · زمان: <BusinessTime value={value.createdAt}/> · نسخه: <bdi>{value.version}</bdi></p>
    <h4>تاریخچه تغییر مقدار</h4>{value.history.length===0?<p>هنوز مصرف یا آزادسازی ثبت نشده است.</p>:<ol>{value.history.map((event,index)=><li key={index}>{event.kind==='Consumed'?'مصرف':event.kind==='Released'?'آزادسازی':event.kind}: {quantity(event.quantity)} · عامل: <bdi>{event.actorId}</bdi> · زمان: <BusinessTime value={event.at}/>{event.departureId && <> · خروج: <bdi>{event.departureId}</bdi></>}</li>)}</ol>}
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
  const pending=useRef<Pending|null>(null); const lock=useRef(false);const durable=useRef<StoredWorkflowPending|null>(null);const [scope,setScope]=useState<{companyId:string;actorId:string}|null>(null);
  const createSource=useExecutionSource(send,scope?.companyId,fulfillment);const releaseSource=useExecutionSource(send,scope?.companyId,reservation?.id===id && reservation.companyId===scope?.companyId?reservation.fulfillmentId:undefined);
  const policyBlocked=workflow?.blocks?.('ReservationPolicy','company-policy') ?? !!workflow?.uncertain;const createBlocked=workflow?.blocks?.('ReservationCreate',fulfillment,{customerOrderId:createSource}) ?? !!workflow?.uncertain;const releaseBlocked=workflow?.blocks?.('ReservationRelease',id,{customerOrderId:releaseSource}) ?? !!workflow?.uncertain;
  const records=useScopedPending(scope);
  const selectedRecords=[matchingPending(records,scope,'ReservationCreate',fulfillment),matchingPending(records,scope,'ReservationRelease',id),matchingPending(records,scope,'ReservationPolicy','company-policy')].filter((x):x is StoredWorkflowPending=>!!x);
  function selectReservationPending(saved:StoredWorkflowPending){if(lock.current)return false;durable.current=saved;pending.current=null;if(saved.operation==='ReservationCreate')setFulfillment(saved.target);if(saved.operation==='ReservationRelease')setId(saved.target);setUncertain(true);workflow?.setUncertain('reservation');setMessage('');return true;}
  usePendingSelection(scope,['ReservationCreate','ReservationRelease','ReservationPolicy'],selectReservationPending,'reservation-recovery');
  useEffect(()=>{const current=workflow?.current;if(current?.fulfillmentId && !uncertain && !busy) {setFulfillment(current.fulfillmentId);setLine(current.lineId ?? '');setWarehouse(current.warehouseId ?? '');setUom(current.uom ?? '');setFulfillmentVersion(current.fulfillmentVersion ?? '');}},[workflow?.current.fulfillmentId,workflow?.current.fulfillmentVersion,workflow?.current.warehouseId,workflow?.current.lineId,workflow?.current.uom]);
  useEffect(()=>{let active=true; void (async()=>{try {const r=await send('/candidate/checkpoint/capabilities',{method:'GET',cache:'no-store'}); const body=await r.json(); if(active && r.ok && Array.isArray(body.actions) && body.actions.every((x:unknown)=>typeof x==='string') && typeof body.companyId==='string' && body.companyId && typeof body.actorId==='string' && body.actorId){setPermissions(new Set(body.actions));const identity={companyId:body.companyId,actorId:body.actorId};setScope(identity);const saved=listPending(identity).find(x=>x.operation==='ReservationCreate' || x.operation==='ReservationRelease' || x.operation==='ReservationPolicy');if(saved)selectReservationPending(saved);}} catch { if(active){setPermissions(new Set());if(hasWorkflowPending())workflow?.setUncertain('reservation');} }})(); return ()=>{active=false;};},[send]);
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
    if(lock.current || !scope || (!recover && (uncertain || policyBlocked)))return;
    lock.current=true;setBusy(true);
    try {
      const body=JSON.parse(item.body);
      if(!['Optional','Required'].includes(body.policy) || !Number.isSafeInteger(body.expectedRevision) || body.expectedRevision<0 || typeof body.idempotencyKey!=='string' || !body.idempotencyKey || !Number.isFinite(Date.parse(body.occurredAt)))throw Error('InvalidInput');
      const identity=await recoveryFingerprint([body.expectedRevision,body.policy,body.occurredAt]);
      let saved=durable.current;
      if(!recover){saved=registerPending({...scope,operation:'ReservationPolicy',target:'company-policy',key:body.idempotencyKey,expectedRevision:body.expectedRevision,contextIdentity:identity,policyRequest:item.body,submittedAt:new Date().toISOString()});durable.current=saved;workflow?.setUncertain('reservation');}
      if(!saved || saved.operation!=='ReservationPolicy' || saved.companyId!==scope.companyId || saved.actorId!==scope.actorId || saved.key!==body.idempotencyKey || saved.contextIdentity!==identity || saved.expectedRevision!==body.expectedRevision)throw Error('UnknownOutcome');
      const value=await call(recover?item.recovery:item.path,{method:'POST',headers:{'Content-Type':'application/json'},body:item.body});
      const fact=value.policy as Policy;const last=fact?.history?.at(-1);
      if((recover && value.replayed!==true) || fact?.revision!==body.expectedRevision+1 || fact.policy!==body.policy || last?.actorId!==scope.actorId || last.policy!==body.policy || Date.parse(last.occurredAt)!==Date.parse(body.occurredAt))throw Error('UnknownOutcome');
      showPolicy(fact);resolvePending(saved,saved.recordId);clearResolved(saved,saved.recordId);durable.current=null;setUncertain(false);workflow?.setUncertain(null);setKey('');
      setMessage('\u0646\u062a\u06cc\u062c\u0647 \u0633\u06cc\u0627\u0633\u062a \u0631\u0632\u0631\u0648 \u062a\u0623\u06cc\u06cc\u062f \u0634\u062f.');
    } catch(e) {const code=e instanceof Error?e.message:'UnknownOutcome';const saved=durable.current;if(!recover && saved && ['InvalidInput','StaleConflict','Unauthorized'].includes(code)){resolvePending(saved,saved.recordId);clearResolved(saved,saved.recordId);durable.current=null;workflow?.setUncertain(null);}else if(saved){setUncertain(true);workflow?.setUncertain('reservation');}setMessage(messages[code] ?? messages.UnknownOutcome);}
    finally {lock.current=false;setBusy(false);}
  }
  function recoverSelected(selected:StoredWorkflowPending){if(!scope || lock.current)return;const saved=matchingPending(listPending(scope),scope,selected.operation,selected.target);if(!saved || saved.recordId!==selected.recordId || saved.key!==selected.key)return;durable.current=saved;if(saved?.operation==='ReservationPolicy' && saved.policyRequest){const base='/candidate/checkpoint';void execute({kind:'policy',path:base+'/reservation-policy',recovery:base+'/reservation-policy/recover',body:saved.policyRequest},true);}else if(saved)void executeReservation('recover');}
  async function executeReservation(action:'create'|'release'|'recover') {
    if(lock.current || !scope || (action!=='recover' && (uncertain || (action==='create'?createBlocked:releaseBlocked))))return;
    if(action!=='recover' && !window.confirm(action==='create'?'ثبت رزرو تأیید شود؟':'آزادسازی مقدار رزرو تأیید شود؟'))return;
    lock.current=true;setBusy(true);
    try {
      let saved=durable.current;
      if(action!=='recover') {
        const target=action==='create'?fulfillment:id;const expectedVersion=action==='create'?fulfillmentVersion:version;const time=validatePickerDraft(occurredAt,'datetime',{required:true}).value;if(!target || !expectedVersion || !key || key.length>200 || !time)throw Error('InvalidInput');
        const evidence:ReservationEvidence={Action:action,Target:target,Line:line,Version:expectedVersion,Warehouse:warehouse,amount,uom,occurredAt:time};
        saved=registerPending({...scope,operation:action==='create'?'ReservationCreate':'ReservationRelease',target,key,expectedVersion,customerOrderId:action==='create'?createSource:releaseSource,contextIdentity:await reservationFingerprint(evidence),submittedAt:new Date().toISOString()});durable.current=saved;workflow?.setUncertain('reservation');
        const path=action==='create'?`/candidate/checkpoint/fulfillments/${encodeURIComponent(target)}/reservations`:`/candidate/checkpoint/reservations/${encodeURIComponent(target)}/release`;
        const response=await send(path,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({expectedVersion,idempotencyKey:key,lineId:line,warehouseId:warehouse,amount,uom,occurredAt:time})});const result=await response.json().catch(()=>null);
        if(!response.ok){const code=typeof result?.code==='string'?result.code:'UnknownOutcome';if(['InvalidInput','BusinessPrecondition','Unauthorized','StaleConflict','NotFound'].includes(code)){resolvePending(saved,saved.recordId);clearResolved(saved,saved.recordId);durable.current=null;workflow?.setUncertain(null);setMessage(messages[code] ?? code);return;}throw Error(code);}
      }
      if(!saved || saved.companyId!==scope.companyId || saved.actorId!==scope.actorId || !saved.expectedVersion)throw Error('UnknownOutcome');
      const isCreate=saved.operation==='ReservationCreate';if(!isCreate && saved.operation!=='ReservationRelease')throw Error('UnknownOutcome');
      const path=isCreate?`/candidate/checkpoint/fulfillments/${encodeURIComponent(saved.target)}/recover-reservation-key`:`/candidate/checkpoint/reservations/${encodeURIComponent(saved.target)}/recover-release-key`;
      const response=await send(path,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({idempotencyKey:saved.key})});const result=await response.json().catch(()=>null);const original=result?.originalRequest as ReservationEvidence|undefined;const fact=result?.reservation as Reservation|undefined;
      if(!response.ok || result?.replayed!==true || !original || original.Action!==(isCreate?'create':'release') || original.Target!==saved.target || original.Version!==saved.expectedVersion || await reservationFingerprint(original)!==saved.contextIdentity || !fact || !fact.id || fact.companyId!==scope.companyId || (isCreate?fact.fulfillmentId!==saved.target || fact.createdBy!==scope.actorId || fact.lineId!==original.Line || fact.warehouseId!==original.Warehouse || fact.original?.uom!==original.uom || recoveryDecimal(fact.original?.amount ?? '')!==recoveryDecimal(original.amount):fact.id!==saved.target) || !fact.version)throw Error('UnknownOutcome');
      let current:Reservation|null=null;if(permissions.has('reservation-read'))try{const fresh=await send(`/candidate/checkpoint/reservations/${encodeURIComponent(fact.id)}`,{method:'GET',cache:'no-store'});const value=await fresh.json();if(fresh.ok && value?.id===fact.id && value.companyId===scope.companyId && typeof value.version==='string')current=value as Reservation;}catch{/* The original outcome remains authoritative. */}
      showReservation(current ?? fact);if(!current)setVersion('');resolvePending(saved,saved.recordId);clearResolved(saved,saved.recordId);durable.current=null;setUncertain(false);workflow?.update({reservationId:fact.id,reservationVersion:current?.version});workflow?.setUncertain(null);setKey('');setMessage(current?'نتیجه اصلی رزرو بازیابی و وضعیت جاری خوانده شد.':'نتیجه اصلی رزرو بازیابی شد؛ نسخه جاری را دوباره بخوانید.');
    }catch(e){if(durable.current){setUncertain(true);workflow?.setUncertain('reservation');setMessage('نتیجه نامشخص است؛ نتیجه اصلی را بازیابی کنید.');}else setMessage(messages[e instanceof Error?e.message:'InvalidInput'] ?? 'اطلاعات درخواست معتبر نیست.');}finally{lock.current=false;setBusy(false);}
  }
  function submit(action:'create'|'release'|'policy') {
    if(action!=='policy'){void executeReservation(action);return;}
    const time=validatePickerDraft(occurredAt,'datetime',{required:true}).value;
    if(!time){setMessage('تاریخ و ساعت معتبر وارد کنید.');return;}
    const base='/candidate/checkpoint';const item:Pending={path:`${base}/reservation-policy`,recovery:`${base}/reservation-policy/recover`,body:JSON.stringify({idempotencyKey:key,expectedRevision:Number(revision),policy,occurredAt:time}),kind:'policy'};
    if(!window.confirm('تغییر سیاست رزرو تأیید شود؟'))return;void execute(item);
  }
  const disabled=busy; const canRead=permissions.has('reservation-read'); const canPolicy=permissions.has('reservation-policy');
  const validTime=!!validatePickerDraft(occurredAt,'datetime',{required:true}).value;
  return <section className="card" dir="rtl" aria-label="رزرو موجودی"><h2>رزرو موجودی</h2><p>رزرو موجودی فیزیکی را کاهش نمی‌دهد. برای پر کردن اطلاعات اجرا و خط، ابتدا خط مورد نظر را در پیشرفت اجرا انتخاب کنید.</p>
    <fieldset disabled={disabled}><legend>اطلاعات رزرو</legend>
      {[['شناسه اجرا',fulfillment,setFulfillment],['شناسه خط اجرا',line,setLine],['شناسه انبار',warehouse,setWarehouse],['شناسه رزرو',id,setId],['نسخه اجرا',fulfillmentVersion,setFulfillmentVersion],['نسخه رزرو',version,setVersion],['مقدار',amount,setAmount],['واحد',uom,setUom],['کلید درخواست',key,setKey]].map(([label,value,setter])=><label key={label as string}>{label as string}<input dir="ltr" value={value as string} onChange={e=>(setter as (v:string)=>void)(e.target.value)} /></label>)}
      <PersianDateTimePicker label="زمان وقوع رزرو یا تغییر سیاست" value={occurredAt} onChange={setOccurredAt} required/>
      {permissions.has('reservation-create') && <button type="button" disabled={!validTime || uncertain || createBlocked} onClick={()=>submit('create')}>ایجاد رزرو</button>}
      {permissions.has('reservation-release') && <><button type="button" disabled={!validTime || uncertain || releaseBlocked} onClick={()=>submit('release')}>آزادسازی مقدار واردشده</button>{reservation && <button type="button" onClick={()=>setAmount(reservation.remaining.amount)}>انتخاب کل باقیمانده</button>}</>}
      {canRead && <><button type="button" onClick={()=>void read(`/candidate/checkpoint/reservations/${encodeURIComponent(id)}`,'reservation')}>مشاهده رزرو</button><label>شناسه کالا<input dir="ltr" value={good} onChange={e=>setGood(e.target.value)} /></label><button type="button" onClick={()=>void read(`/candidate/checkpoint/warehouses/${encodeURIComponent(warehouse)}/goods/${encodeURIComponent(good)}/reservations`,'stock')}>مشاهده موجودی و رزروها</button></>}
    </fieldset>
    {(canRead || canPolicy) && <details><summary>سیاست رزرو و تاریخچه</summary><fieldset disabled={disabled}><legend>سیاست رزرو</legend><button type="button" onClick={()=>void read('/candidate/checkpoint/reservation-policy','policy')}>مشاهده سیاست و تاریخچه</button>
      {canPolicy && <><label>نسخه سیاست<input dir="ltr" value={revision} onChange={e=>setRevision(e.target.value)} /></label><label>سیاست<select value={policy} onChange={e=>setPolicy(e.target.value)}><option value="Optional">اختیاری</option><option value="Required">الزامی</option></select></label><button type="button" disabled={uncertain || policyBlocked} onClick={()=>submit('policy')}>ثبت سیاست</button></>}
    </fieldset></details>}
    {selectedRecords.map((saved,index)=><div key={saved.recordId} role="alert">نتیجه درخواست {saved.operation==='ReservationPolicy'?'سیاست رزرو':<bdi>{saved.businessNumber ?? saved.target}</bdi>} نامشخص است. زمان ثبت درخواست اصلی: <BusinessTime value={saved.submittedAt}/> <button id={index===0?'reservation-recovery':undefined} type="button" disabled={busy} onClick={()=>recoverSelected(saved)}>بازیابی نتیجه</button></div>)}
    {message && <p role="status">{message}</p>}
    {reservation && <ReservationDetails value={reservation} />}
    {stock && <section><h3>موجودی انبار</h3><dl className="facts"><div><dt>موجودی فیزیکی</dt><dd>{quantity(stock.onHand)}</dd></div><div><dt>رزرو فعال</dt><dd>{quantity(stock.activeReserved)}</dd></div><div><dt>قابل رزرو</dt><dd>{quantity(stock.reservable)}</dd></div></dl>{stock.reservations.length===0 && <p>رزروی برای این کالا و انبار نمایش داده نشده است.</p>}{stock.reservations.map(x=><div key={x.id}><ReservationDetails value={x} />{permissions.has('reservation-release') && x.companyId===scope?.companyId && <button type="button" disabled={disabled} onClick={()=>{showReservation(x);setFulfillment(x.fulfillmentId);setFulfillmentVersion('');setLine(x.lineId);setWarehouse(x.warehouseId);setGood(x.goodId);}}>انتخاب این رزرو برای آزادسازی</button>}</div>)}</section>}
    {policyView && <section><h3>سیاست کنونی: {policyName(policyView.policy)}</h3><p>نسخه: <bdi>{policyView.revision}</bdi></p><h4>تاریخچه سیاست</h4>{policyView.history.length===0?<p>سیاست پیش‌فرض اختیاری است.</p>:<ol>{policyView.history.map(event=><li key={event.revision}>نسخه {event.revision}: {policyName(event.policy)} · عامل: <bdi>{event.actorId}</bdi> · زمان: <BusinessTime value={event.occurredAt}/></li>)}</ol>}</section>}
  </section>;
}
