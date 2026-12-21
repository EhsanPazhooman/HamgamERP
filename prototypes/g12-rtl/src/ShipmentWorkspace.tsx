import {useExecutionSource} from './useOrderSource';
import {useEffect,useRef,useState} from 'react';
import {PersianDateTimePicker} from './PersianDateTimePicker';
import {validatePickerDraft} from './persian-date-time';
import {BusinessTime} from './BusinessTime';
import {usePendingSelection,useScopedPending,matchingPending} from './usePendingSelection';
import {hasWorkflowPending,recoveryFingerprint,useWorkflow,type WorkflowPending,type StoredWorkflowPending} from './workflow';
import {listPending,registerPending,resolvePending,clearResolved} from './PendingOperationRegistryV2';

type Shipment={id:string;fulfillmentId:string;warehouseId:string;actorId:string;occurredAt:string;movement:string;carrier:string|null;tracking:string|null;route:string|null;version:string};
type Original={FulfillmentId:string;ExpectedVersion:string;Movement:string;Carrier:string|null;Tracking:string|null;Route:string|null;occurredAt:string};
type Scope={companyId:string;actorId:string};

function factInstant(value:string):string|null {const d=new Date(value);return Number.isFinite(d.getTime())?d.toISOString():null;}
function fingerprint(target:string,version:string,movement:string,carrier:string|null,tracking:string|null,route:string|null,time:string) {return recoveryFingerprint([target,version,movement,carrier,tracking,route,time]);}

export function ShipmentWorkspace({send}:{send:(path:string,init:RequestInit)=>Promise<Response>}) {
  const workflow=useWorkflow();
  const [grants,setGrants]=useState<Set<string>>(new Set());const [scope,setScope]=useState<Scope|null>(null);
  const [id,setId]=useState('');const [version,setVersion]=useState('');const [key,setKey]=useState('');const [movement,setMovement]=useState('');const [carrier,setCarrier]=useState('');const [tracking,setTracking]=useState('');const [route,setRoute]=useState('');const [occurredAt,setOccurredAt]=useState('');
  const source=useExecutionSource(send,scope?.companyId,id);const blocked=workflow?.blocks?.('ShipmentRecord',id,{customerOrderId:source}) ?? !!workflow?.uncertain;
  const [shipment,setShipment]=useState<Shipment|null>(null);const [notice,setNotice]=useState('');const [busy,setBusy]=useState(false);const [uncertain,setUncertain]=useState(false);const pending=useRef<StoredWorkflowPending|null>(null);const lock=useRef(false);
  const records=useScopedPending(scope);const selected=matchingPending(records,scope,'ShipmentRecord',id);
  usePendingSelection(scope,['ShipmentRecord'],saved=>{if(lock.current)return false;pending.current=saved;setId(saved.target);setUncertain(true);workflow?.setUncertain('shipment');setNotice('درخواست انتخاب شد؛ نتیجه اصلی را بازیابی کنید.');return true;},'shipment-recovery');
  useEffect(()=>{if(workflow?.current.fulfillmentId && !busy && !uncertain){setId(workflow.current.fulfillmentId);setVersion(workflow.current.fulfillmentVersion ?? '');}},[workflow?.current.fulfillmentId,workflow?.current.fulfillmentVersion]);
  useEffect(()=>{let active=true;void (async()=>{try {
    const r=await send('/candidate/checkpoint/capabilities',{method:'GET',cache:'no-store'});const body=await r.json();
    if(!active || !r.ok || !Array.isArray(body.actions) || typeof body.companyId!=='string' || !body.companyId || typeof body.actorId!=='string' || !body.actorId)return;
    setGrants(new Set(body.actions));setScope({companyId:body.companyId,actorId:body.actorId});
    const saved=listPending({companyId:body.companyId,actorId:body.actorId}).find(x=>x.operation==='ShipmentRecord');
    if(saved?.operation==='ShipmentRecord') {
      pending.current=saved;setId(saved.target);setUncertain(true);workflow?.setUncertain('shipment');setNotice('نتیجه ارسال پیشین را بازیابی کنید.');
    }
  }catch{if(active){if(hasWorkflowPending())workflow?.setUncertain('shipment');setNotice('هویت یا اطلاعات بازیابی قابل تأیید نیست.');}}})();return ()=>{active=false;};},[send]);

  function clearPending(){
    const expected=pending.current;const stored=expected?listPending(expected).find(x=>x.recordId===expected.recordId):null;
    if(!stored || !expected || stored.operation!=='ShipmentRecord' || stored.companyId!==expected.companyId || stored.actorId!==expected.actorId || stored.target!==expected.target || stored.key!==expected.key || stored.contextIdentity!==expected.contextIdentity)throw Error('Pending operation changed');
    resolvePending(stored,stored.recordId);clearResolved(stored,stored.recordId);pending.current=null;setUncertain(false);workflow?.setUncertain(listPending(stored).length?'shipment':null);
  }
  async function run(kind:'read'|'record'|'recover') {
    if(lock.current || ((!!selected || blocked) && kind==='record'))return;
    let saved:StoredWorkflowPending|null=pending.current;let requestBody='';let target=id;
    if(kind==='record') {
      const time=validatePickerDraft(occurredAt,'datetime',{required:true}).value;
      if(!scope || !id || !version || !key || key.length>200 || !movement.trim() || !time){setNotice('شناسه، نسخه، کلید، حرکت و زمان معتبر با منطقه زمانی و حداکثر سه رقم اعشار لازم است.');return;}
      if(!window.confirm('ثبت ارسال واقعی تأیید شود؟'))return;
      lock.current=true;
      try {
        if(workflow?.blocks?.('ShipmentRecord',id,{customerOrderId:source}))throw Error();
        workflow?.setUncertain('shipment');
        const input:WorkflowPending={...scope,operation:'ShipmentRecord',target:id,key,expectedVersion:version,customerOrderId:source,submittedAt:new Date().toISOString(),contextIdentity:await fingerprint(id,version,movement,carrier||null,tracking||null,route||null,time)};
        saved=registerPending(input);pending.current=saved;workflow?.setUncertain('shipment');
      }catch{lock.current=false;try{if(listPending(scope).length===0)workflow?.setUncertain(null);}catch{/* Ambiguous state stays blocked. */}setNotice('ثبت اطلاعات بازیابی ممکن نیست؛ درخواست ارسال نشد.');return;}
      requestBody=JSON.stringify({expectedVersion:version,idempotencyKey:key,movement,carrier:carrier||null,tracking:tracking||null,route:route||null,occurredAt:time});
    } else if(kind==='recover') {
      if(!scope || !selected)return;
      try{saved=matchingPending(listPending(scope),scope,'ShipmentRecord',id) ?? null;}catch{return;}
      if(!saved || saved.recordId!==selected.recordId || saved.key!==selected.key)return;pending.current=saved;
      target=saved.target;requestBody=JSON.stringify({idempotencyKey:saved.key});
    }
    if(!target)return;lock.current=true;setBusy(true);
    try {
      const path=`/candidate/checkpoint/fulfillments/${encodeURIComponent(target)}/${kind==='recover'?'recover-shipment-key':'shipment'}`;
      const response=await send(path,kind==='read'?{method:'GET',cache:'no-store'}:{method:'POST',headers:{'Content-Type':'application/json'},body:requestBody});const value=await response.json().catch(()=>null);
      if(!response.ok || !value || (kind==='recover' && value.replayed!==true)) {
        const code=typeof value?.code==='string'?value.code:'UnknownOutcome';
        if(kind==='record' && ['InvalidInput','StaleConflict','BusinessPrecondition','NotFound','Unauthorized'].includes(code)){clearPending();setNotice(`درخواست انجام نشد: ${code}`);return;}
        if(kind!=='read'){setUncertain(true);workflow?.setUncertain('shipment');}setNotice(`نتیجه در دسترس یا قابل تأیید نیست: ${code}`);return;
      }
      if(value.shipment===null && kind==='read'){setShipment(null);setNotice('ارسالی برای این اجرا ثبت نشده است.');return;}
      const fact=value.shipment as Shipment;
      if(!fact || fact.fulfillmentId!==target || !fact.id || !fact.version)throw Error('Invalid shipment');
      if(kind!=='read') {
        if(!saved || fact.actorId!==saved.actorId || !saved.expectedVersion)throw Error('Actor mismatch');
        const time=factInstant(fact.occurredAt);if(!time || await fingerprint(target,saved.expectedVersion,fact.movement,fact.carrier,fact.tracking,fact.route,time)!==saved.contextIdentity)throw Error('Request mismatch');
        if(kind==='recover') {
          const original=value.originalRequest as Original;const originalTime=original && factInstant(original.occurredAt);
          if(!originalTime || original.FulfillmentId!==target || original.ExpectedVersion!==saved.expectedVersion || await fingerprint(original.FulfillmentId,original.ExpectedVersion,original.Movement,original.Carrier,original.Tracking,original.Route,originalTime)!==saved.contextIdentity)throw Error('Original request mismatch');
        }
      }
      let currentVersion=kind==='read'?fact.version:undefined;
      if(kind!=='read' && grants.has('shipment-read'))try {
        const refresh=await send(`/candidate/checkpoint/fulfillments/${encodeURIComponent(target)}/shipment`,{method:'GET',cache:'no-store'});const latest=await refresh.json();
        if(refresh.ok && latest?.shipment?.id===fact.id && latest.shipment.fulfillmentId===target && typeof latest.shipment.version==='string')currentVersion=latest.shipment.version;
      }catch{/* The original outcome is established; do not use a stale version. */}
      setShipment(fact);
      // A read may help investigate an uncertain operation, but it does not
      // establish its original outcome or unlock a dependent version chain.
      if(kind!=='read' || (!selected)){setVersion(currentVersion ?? '');workflow?.update({fulfillmentId:fact.fulfillmentId,fulfillmentVersion:currentVersion,shipmentId:fact.id});}
      if(kind!=='read'){clearPending();setKey('');}
      setNotice(kind==='recover'?'نتیجه اصلی بازیابی شد.':kind==='record'?'ارسال ثبت شد.':'اطلاعات ارسال دریافت شد.');
      if(kind!=='read' && !currentVersion)setNotice('نتیجه اصلی تأیید شد؛ برای فرمان بعدی نسخه جاری اجرا را دوباره بخوانید.');
    }catch {if(kind!=='read'){setUncertain(true);workflow?.setUncertain('shipment');}setNotice('نتیجه قابل تأیید نیست؛ بازیابی اصلی لازم است.');}
    finally {lock.current=false;setBusy(false);}
  }
  if(!grants.has('shipment-record') && !grants.has('shipment-read'))return null;
  return <section className="card" dir="rtl" aria-label="ارسال اختیاری"><h2>ارسال اختیاری</h2><p>ارسال، تحویل موفق یا خروج کالا نیست و برای تحویل الزامی نیست. برای انتخاب اجرا می‌توانید از فهرست عملیات استفاده کنید.</p>
    {grants.has('shipment-read') && <fieldset disabled={busy || !scope}><legend>خواندن ارسال</legend><label>شناسه اجرای مورد بررسی<input dir="ltr" value={id} onChange={e=>{setId(e.target.value);setVersion('');setKey('');setNotice('');setShipment(null);setUncertain(false);}} /></label><button type="button" disabled={!id} onClick={()=>void run('read')}>مشاهده ارسال</button>{(!!selected || blocked) && <p>خواندن وضعیت، نتیجه نامشخص فرمان را به‌تنهایی تأیید نمی‌کند.</p>}</fieldset>}
    {grants.has('shipment-record') && <details><summary>ثبت ارسال اختیاری</summary><fieldset disabled={busy || !!selected || blocked || !scope}><legend>ثبت ارسال</legend>
    {([['شناسه اجرا',id,setId],['نسخه اجرا',version,setVersion],['کلید درخواست',key,setKey],['شرح حرکت واقعی',movement,setMovement],['حامل (اختیاری)',carrier,setCarrier],['رهگیری (اختیاری)',tracking,setTracking],['مسیر (اختیاری)',route,setRoute]] as const).map(([label,value,setter],index)=><label key={label}>{label}<input dir={index===3 || index===4 || index===6?'auto':'ltr'} value={value} onChange={e=>setter(e.target.value)} /></label>)}
    <PersianDateTimePicker label="زمان وقوع ارسال" value={occurredAt} onChange={setOccurredAt} required/>
    <button type="button" disabled={!validatePickerDraft(occurredAt,'datetime',{required:true}).value} onClick={()=>void run('record')}>ثبت ارسال</button></fieldset></details>}
    {selected && <p role="alert">نتیجه نامشخص است. <bdi>{selected.businessNumber ?? selected.target}</bdi> <button id="shipment-recovery" type="button" disabled={busy} onClick={()=>void run('recover')}>بازیابی نتیجه</button></p>}{notice && <p role="status">{notice}</p>}
    {shipment && <dl className="facts"><div><dt>شناسه ارسال</dt><dd><bdi>{shipment.id}</bdi></dd></div><div><dt>اجرا</dt><dd><bdi>{shipment.fulfillmentId}</bdi></dd></div><div><dt>انبار</dt><dd><bdi>{shipment.warehouseId}</bdi></dd></div><div><dt>حرکت</dt><dd>{shipment.movement}</dd></div><div><dt>حامل</dt><dd>{shipment.carrier ?? 'ثبت نشده'}</dd></div><div><dt>رهگیری</dt><dd>{shipment.tracking ?? 'ثبت نشده'}</dd></div><div><dt>مسیر</dt><dd>{shipment.route ?? 'ثبت نشده'}</dd></div><div><dt>عامل</dt><dd><bdi>{shipment.actorId}</bdi></dd></div><div><dt>زمان وقوع</dt><dd><BusinessTime value={shipment.occurredAt}/></dd></div></dl>}
  </section>;
}
