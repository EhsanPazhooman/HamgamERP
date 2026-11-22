import {useEffect,useRef,useState} from 'react';
import {useWorkflow} from './workflow';

type Policy={action:string;revision:number;required:boolean;history:{revision:number;previousRequired:boolean;required:boolean;actorId:string;occurredAt:string}[]};
type Send=(path:string,init:RequestInit)=>Promise<Response>;
export function WorkflowPolicy({send}:{send:Send}) {
  const workflow=useWorkflow();
  const [grants,setGrants]=useState<Set<string>>(new Set());const [action,setAction]=useState('SAL-04');const [policy,setPolicy]=useState<Policy|null>(null);
  const [target,setTarget]=useState('');const [applicability,setApplicability]=useState<{state:string;version:string;policyRevision:number}|null>(null);
  const [required,setRequired]=useState(false);const [key,setKey]=useState('');const [notice,setNotice]=useState('');const [busy,setBusy]=useState(false);const [uncertain,setUncertain]=useState(false);
  const pending=useRef<string|null>(null);
  useEffect(()=>{let active=true;void send('/candidate/checkpoint/capabilities',{method:'GET',cache:'no-store'}).then(r=>r.ok?r.json():null).then(v=>{if(active && Array.isArray(v?.actions))setGrants(new Set(v.actions));}).catch(()=>{});return ()=>{active=false;};},[send]);
  async function read(){setBusy(true);try{const r=await send(`/candidate/workflow/policy/${encodeURIComponent(action)}`,{method:'GET',cache:'no-store'});const v=await r.json();if(!r.ok || !v?.value || v.value.action!==action || !Array.isArray(v.value.history))throw Error();setPolicy(v.value);setRequired(v.value.required);setNotice('');}catch{setNotice('خواندن سیاست ممکن نیست.');}finally{setBusy(false);}}
  async function readApplicability(){setBusy(true);setApplicability(null);try{const r=await send(`/candidate/workflow/applicability/${encodeURIComponent(action)}/${encodeURIComponent(target)}`,{method:'GET',cache:'no-store'});const v=await r.json();if(!r.ok || v?.value?.action!==action || v.value.target!==target || !['NotRequired','Unavailable','Missing','Satisfied','Rejected','Revoked','ContextStale'].includes(v.value.state))throw Error();setApplicability(v.value);setNotice('');}catch{setNotice('خواندن وضعیت پیش‌نیاز ممکن نیست.');}finally{setBusy(false);}}
  async function change(recover:boolean){if(busy || (!recover && (uncertain || workflow?.uncertain)))return;const body=recover?pending.current:JSON.stringify({action,expectedRevision:policy?.revision,required,key});if(!body)return;
    if(!recover){if(!policy || !key || !window.confirm('تغییر سیاست برای اقدامات آینده ثبت شود؟'))return;pending.current=body;}setBusy(true);
    try {const r=await send(`/candidate/workflow/policy${recover?'/recover':''}`,{method:'POST',headers:{'Content-Type':'application/json'},body});const v=await r.json();if(r.ok && v?.value && (!recover || v.replayed===true)){setPolicy(v.value);setRequired(v.value.required);setKey('');pending.current=null;setUncertain(false);setNotice('نتیجه سیاست ثبت شد.');}
      else if(v?.code==='StaleConflict' || v?.code==='IdempotencyConflict' || v?.code==='InvalidInput'){if(!recover)pending.current=null;setNotice(`درخواست تأیید نشد: ${v.code}`);}else{setUncertain(true);setNotice('نتیجه نامشخص است؛ نتیجه اصلی را بازیابی کنید.');}}
    catch{setUncertain(true);setNotice('نتیجه نامشخص است؛ نتیجه اصلی را بازیابی کنید.');}finally{setBusy(false);}}
  if(!grants.has('workflow-policy-read') && !grants.has('workflow-policy-manage') && !grants.has('workflow-applicability'))return null;
  return <section dir="rtl" aria-label="سیاست تأیید"><h2>سیاست پیش‌نیاز تأیید</h2><label>عملیات<select disabled={busy || uncertain} value={action} onChange={e=>{setAction(e.target.value);setPolicy(null);setApplicability(null);}}><option value="SAL-04">پذیرش سفارش مشتری</option><option value="SAL-10">تعهد فروش</option><option value="SAL-13">خاتمه تعهد</option><option value="SAL-14">لغو سفارش فروش</option><option value="SAL-15">بستن سفارش فروش</option></select></label>
    {grants.has('workflow-applicability') && <><label>شناسه هدف<input dir="ltr" disabled={busy} value={target} onChange={e=>{setTarget(e.target.value);setApplicability(null);}}/></label><button type="button" disabled={busy || !target} onClick={()=>void readApplicability()}>خواندن وضعیت پیش‌نیاز</button>{applicability && <p>وضعیت: <bdi>{applicability.state}</bdi> · نسخه سیاست {applicability.policyRevision} · نسخه هدف <bdi>{applicability.version}</bdi></p>}</>}
    {grants.has('workflow-policy-read') && <button type="button" disabled={busy || uncertain} onClick={()=>void read()}>خواندن سیاست و تاریخچه</button>}
    {policy && <><p>نسخه {policy.revision} · {policy.required?'تأیید لازم است':'تأیید لازم نیست'}</p><ol>{policy.history.map(h=><li key={h.revision}>نسخه {h.revision}: {h.previousRequired?'لازم':'غیرلازم'} ← {h.required?'لازم':'غیرلازم'} · عامل <bdi>{h.actorId}</bdi> · زمان <bdi>{h.occurredAt}</bdi></li>)}</ol></>}
    {policy && grants.has('workflow-policy-manage') && <fieldset disabled={busy || uncertain}><label><input type="checkbox" checked={required} onChange={e=>setRequired(e.target.checked)}/>تأیید لازم باشد</label><label>کلید درخواست<input dir="ltr" value={key} onChange={e=>setKey(e.target.value)}/></label><button type="button" onClick={()=>void change(false)}>ثبت تغییر</button></fieldset>}
    {uncertain && <button type="button" disabled={busy} onClick={()=>void change(true)}>بازیابی نتیجه تغییر</button>}{notice && <p role="status">{notice}</p>}
  </section>;
}
