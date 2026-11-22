import {useEffect,useRef,useState} from 'react';
import {useWorkflow} from './workflow';

type Send=(path:string,init:RequestInit)=>Promise<Response>;
type View={action:string;target:string;version:string;state:string;contextIdentity:string|null;context:unknown};
type Fact={id:string;sequence:number;decision:string;contextIdentity:string;actorId:string;occurredAt:string;revocation:null|{actorId:string;occurredAt:string}};
type Pending={path:string;body:string};
const states:Record<string,string>={NotRequired:'تأیید لازم نیست',Satisfied:'تأیید برقرار است',Missing:'تصمیم تأیید ثبت نشده است',Rejected:'درخواست رد شده است',Revoked:'تصمیم لغو شده است',ContextStale:'بافت تغییر کرده است',Unavailable:'بافت در دسترس نیست'};
export function WorkflowDecisions({send}:{send:Send}) {
  const workflow=useWorkflow();const [grants,setGrants]=useState<Set<string>>(new Set());
  const [action,setAction]=useState('SAL-04');const [target,setTarget]=useState('');const [view,setView]=useState<View|null>(null);const [history,setHistory]=useState<Fact[]>([]);
  const [key,setKey]=useState('');const [busy,setBusy]=useState(false);const [uncertain,setUncertain]=useState(false);const [message,setMessage]=useState('');const pending=useRef<Pending|null>(null);
  useEffect(()=>{let active=true;void send('/candidate/checkpoint/capabilities',{method:'GET',cache:'no-store'}).then(r=>r.ok?r.json():null).then(v=>{if(active && Array.isArray(v?.actions))setGrants(new Set(v.actions));}).catch(()=>{});return ()=>{active=false;};},[send]);
  async function read(){setBusy(true);setView(null);try{const r=await send(`/candidate/workflow/applicability/${encodeURIComponent(action)}/${encodeURIComponent(target)}`,{method:'GET',cache:'no-store'});const v=await r.json();if(!r.ok || v?.value?.action!==action || v.value.target!==target || !(v.value.state in states))throw Error();setView(v.value);setMessage('');}catch{setMessage('خواندن وضعیت تأیید ممکن نیست.');}finally{setBusy(false);}}
  async function readHistory(){setBusy(true);try{const r=await send(`/candidate/workflow/history/${encodeURIComponent(action)}/${encodeURIComponent(target)}`,{method:'GET',cache:'no-store'});const v=await r.json();if(!r.ok || !Array.isArray(v?.value))throw Error();setHistory(v.value);}catch{setMessage('خواندن تاریخچه ممکن نیست.');}finally{setBusy(false);}}
  async function run(item:Pending,recover=false){if(busy || (!recover && (uncertain || workflow?.uncertain)))return;if(!recover){if(!key || !window.confirm('ثبت این تصمیم تأیید شود؟'))return;pending.current=item;}setBusy(true);
    try{const r=await send(item.path+(recover?'/recover':''),{method:'POST',headers:{'Content-Type':'application/json'},body:item.body});const v=await r.json().catch(()=>null);
      if(r.ok && v?.value && (!recover || v.replayed===true)){pending.current=null;setUncertain(false);workflow?.setUncertain(null);setKey('');setView(null);setMessage(recover?'نتیجه اصلی بازیابی شد.':'تصمیم ثبت شد.');}
      else if(!recover && ['InvalidInput','StaleConflict','IdempotencyConflict','BusinessPrecondition','NotFound'].includes(v?.code)){pending.current=null;setMessage(`درخواست پذیرفته نشد: ${v.code}`);}
      else{setUncertain(true);workflow?.setUncertain('workflow-decision');setMessage('نتیجه نامشخص است؛ ابتدا نتیجه اصلی را بازیابی کنید.');}}
    catch{setUncertain(true);workflow?.setUncertain('workflow-decision');setMessage('نتیجه نامشخص است؛ ابتدا نتیجه اصلی را بازیابی کنید.');}finally{setBusy(false);}}
  if(!grants.has('workflow-applicability') && !grants.has('workflow-history') && !grants.has('workflow-record') && !grants.has('workflow-revoke'))return null;
  return <section dir="rtl" aria-label="تصمیم‌های تأیید"><h2>تصمیم‌های تأیید</h2><label>عملیات<select disabled={busy || uncertain} value={action} onChange={e=>{setAction(e.target.value);setView(null);setHistory([]);}}><option value="SAL-04">پذیرش سفارش مشتری</option><option value="SAL-10">تعهد فروش</option></select></label><label>شناسه هدف<input dir="ltr" disabled={busy || uncertain} value={target} onChange={e=>{setTarget(e.target.value);setView(null);setHistory([]);}}/></label>
    {grants.has('workflow-applicability') && <button type="button" disabled={busy || !target} onClick={()=>void read()}>خواندن بافت و وضعیت</button>}{grants.has('workflow-history') && <button type="button" disabled={busy || !target} onClick={()=>void readHistory()}>خواندن تاریخچه</button>}
    {view && <><p>{states[view.state]} · نسخه <bdi>{view.version}</bdi></p>{view.contextIdentity && <><p>شناسه بافت: <bdi>{view.contextIdentity}</bdi></p><pre dir="auto">{JSON.stringify(view.context,null,2)}</pre></>}</>}
    {(grants.has('workflow-record') || grants.has('workflow-revoke')) && <label>کلید درخواست<input dir="ltr" disabled={busy || uncertain} value={key} onChange={e=>setKey(e.target.value)}/></label>}
    {grants.has('workflow-record') && view?.contextIdentity && !['NotRequired','Unavailable'].includes(view.state) && <><button type="button" disabled={busy || uncertain} onClick={()=>void run({path:'/candidate/workflow/decisions',body:JSON.stringify({action,target,expectedVersion:view.version,contextIdentity:view.contextIdentity,decision:'Approved',key})})}>تأیید</button><button type="button" disabled={busy || uncertain} onClick={()=>void run({path:'/candidate/workflow/decisions',body:JSON.stringify({action,target,expectedVersion:view.version,contextIdentity:view.contextIdentity,decision:'Rejected',key})})}>رد تأیید</button></>}
    <ol>{history.map(h=><li key={h.id}>{h.decision==='Approved'?'تأیید':'رد'} · <bdi>{h.id}</bdi> · عامل <bdi>{h.actorId}</bdi> · زمان <bdi>{h.occurredAt}</bdi> · بافت <bdi>{h.contextIdentity}</bdi>{h.revocation ? <> · لغوشده توسط <bdi>{h.revocation.actorId}</bdi> در <bdi>{h.revocation.occurredAt}</bdi></> : grants.has('workflow-revoke') && <button type="button" disabled={busy || uncertain} onClick={()=>void run({path:'/candidate/workflow/revocations',body:JSON.stringify({decisionId:h.id,key})})}>لغو تصمیم</button>}</li>)}</ol>
    {uncertain && pending.current && <button type="button" disabled={busy} onClick={()=>void run(pending.current!,true)}>بازیابی نتیجه</button>}{message && <p role="status">{message}</p>}
  </section>;
}
