import {useEffect,useRef,useState} from 'react';
import {recoveryFingerprint,useWorkflow,type StoredWorkflowPending} from './workflow';
import {listPending,registerPending,resolvePending,clearResolved,isOperationBlocked,type PendingScope} from './PendingOperationRegistryV2';
import {usePendingSelection,useScopedPending,matchingPending} from './usePendingSelection';
import {BusinessTime} from './BusinessTime';
import {OrderReadClient} from './order-read-client';
export function CustomerRejection({send}:{send:(path:string,init:RequestInit)=>Promise<Response>}) {
  const workflow=useWorkflow();const [scope,setScope]=useState<PendingScope|null>(null);
  const [allowed,setAllowed]=useState(false);const [id,setId]=useState('');const [version,setVersion]=useState('');const [key,setKey]=useState('');const [reason,setReason]=useState('');const [busy,setBusy]=useState(false);const [uncertain,setUncertain]=useState(false);const [message,setMessage]=useState('');
  const pending=useRef<StoredWorkflowPending|null>(null);const locked=useRef(false);
  const [verified,setVerified]=useState<{company:string;id:string;version:string}>();
  useEffect(()=>{if(!scope || !id.trim())return;const abort=new AbortController();void new OrderReadClient(send,scope.companyId).customer(id.trim(),abort.signal).then(result=>{if(!abort.signal.aborted && result.kind==='success')setVerified({company:scope.companyId,id:result.value.ref.id,version:result.value.version});}).catch(()=>{});return ()=>abort.abort();},[send,scope,id]);
  const records=useScopedPending(scope);const selected=matchingPending(records,scope,'CO-reject',id.trim());
  const deps={verifiedTarget:verified?.company===scope?.companyId && verified?.id===id.trim() && verified?.version===version};
  const blocked=workflow?.blocks?.('CO-reject',id.trim(),deps) ?? (!scope || isOperationBlocked(scope,'CO-reject',id.trim(),deps));
  function changeTarget(value:string){if(value.trim()!==id.trim()){pending.current=null;setUncertain(false);setReason('');setKey('');setVersion('');setMessage('');}setId(value);}
  function select(saved:StoredWorkflowPending){if(locked.current)return false;pending.current=saved;setId(saved.target);setVersion(saved.expectedVersion ?? '');setKey(saved.key);setReason('');setUncertain(true);workflow?.setUncertain('rejection');setMessage('درخواست رد را بازیابی کنید.');return true;}
  usePendingSelection(scope,['CO-reject'],select,'customer-rejection-recovery');
  useEffect(()=>{let active=true;void (async()=>{try {const response=await send('/candidate/checkpoint/capabilities',{method:'GET',cache:'no-store'});const data=await response.json();if(!active || !response.ok || !Array.isArray(data.actions) || typeof data.companyId!=='string' || !data.companyId || typeof data.actorId!=='string' || !data.actorId)return;const identity={companyId:data.companyId,actorId:data.actorId};setScope(identity);setAllowed(data.actions.includes('reject'));const saved=listPending(identity).find(x=>x.operation==='CO-reject');if(saved)select(saved);}catch {if(active)setAllowed(false);}})();return ()=>{active=false;};},[send]);
  async function run(recover:boolean) {
    if(locked.current || !scope || (!recover && (selected || blocked)))return;
    if(!recover && (!id.trim() || !version || !key || key.length>200 || !window.confirm('رد سفارش مشتری تأیید شود؟')))return;
    locked.current=true;setBusy(true);
    try {
      let saved=recover?matchingPending(listPending(scope),scope,'CO-reject',id.trim()):pending.current;const originalReason=reason || null;
      if(recover){if(!saved || saved.recordId!==selected?.recordId)return;pending.current=saved;}
      if(!recover){saved=registerPending({...scope,operation:'CO-reject',target:id.trim(),key,expectedVersion:version,contextIdentity:await recoveryFingerprint([id.trim(),version,originalReason]),submittedAt:new Date().toISOString()});pending.current=saved;workflow?.setUncertain('rejection');}
      if(!saved || saved.companyId!==scope.companyId || saved.actorId!==scope.actorId || !saved.expectedVersion || await recoveryFingerprint([saved.target,saved.expectedVersion,originalReason])!==saved.contextIdentity){setMessage('علت اصلی را دقیق وارد کنید.');return;}
      const response=await send(`/candidate/checkpoint/customer-orders/${encodeURIComponent(saved.target)}/${recover?'recover-rejection':'reject'}`,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({expectedVersion:saved.expectedVersion,idempotencyKey:saved.key,reason:originalReason})});const data=await response.json().catch(()=>null);
      if(!response.ok || data?.id!==saved.target || typeof data.version!=='string' || !data.version || data.rejection?.actorId!==saved.actorId || (data.rejection.reason ?? null)!==originalReason || (recover && data.replayed!==true)) {
        const code=typeof data?.code==='string'?data.code:'UnknownOutcome';if(!recover && ['InvalidInput','Unauthorized','NotFound','BusinessPrecondition','StaleConflict'].includes(code)){resolvePending(saved,saved.recordId);clearResolved(saved,saved.recordId);pending.current=null;workflow?.setUncertain(listPending(scope).length?'registry':null);}else{setUncertain(true);workflow?.setUncertain('rejection');}setMessage(`نتیجه قابل تأیید نیست: ${code}`);return;
      }
      let currentVersion:string|undefined;try{const current=await new OrderReadClient(send,scope.companyId).customer(saved.target);if(current.kind==='success' && current.value.facts.state==='Rejected')currentVersion=current.value.version;}catch{/* Preserve established original outcome. */}
      resolvePending(saved,saved.recordId);clearResolved(saved,saved.recordId);pending.current=null;setVersion(currentVersion ?? '');setKey('');setUncertain(false);workflow?.update({customerId:saved.target,customerVersion:currentVersion});workflow?.setUncertain(listPending(scope).length?'registry':null);setMessage(currentVersion?'نتیجه رد و نسخه جاری خوانده شد.':'نتیجه رد تأیید شد؛ نسخه جاری را بخوانید.');
    }catch {if(pending.current){setUncertain(true);workflow?.setUncertain('rejection');setMessage('\u0646\u062a\u06cc\u062c\u0647 \u0646\u0627\u0645\u0634\u062e\u0635 \u0627\u0633\u062a.');}else setMessage('\u062b\u0628\u062a \u0627\u0637\u0644\u0627\u0639\u0627\u062a \u0628\u0627\u0632\u06cc\u0627\u0628\u06cc \u0645\u0645\u06a9\u0646 \u0646\u06cc\u0633\u062a.');}finally{locked.current=false;setBusy(false);}
  }
  if(!allowed)return null;
  return <section dir="rtl" aria-label="رد سفارش مشتری"><h2>رد سفارش مشتری</h2><fieldset disabled={busy}><legend>تصمیم نهایی</legend><label>شناسه سفارش<input dir="ltr" value={id} onChange={e=>changeTarget(e.target.value)} /></label><label>نسخه<input dir="ltr" value={version} onChange={e=>setVersion(e.target.value)} /></label><label>کلید درخواست<input dir="ltr" value={key} onChange={e=>setKey(e.target.value)} /></label><label>علت اختیاری<input value={reason} onChange={e=>setReason(e.target.value)} /></label><button type="button" disabled={blocked || !!selected} onClick={()=>void run(false)}>ثبت رد</button></fieldset>{selected && <div role="alert"><p>نتیجه درخواست رد سفارش <bdi>{selected.businessNumber ?? selected.target}</bdi> نامشخص است.</p><p>زمان ثبت درخواست اصلی: <BusinessTime value={selected.submittedAt}/></p><label>علت اصلی (در صورت وجود)<input value={reason} onChange={e=>setReason(e.target.value)} /></label><button id="customer-rejection-recovery" type="button" disabled={busy} onClick={()=>void run(true)}>بازیابی نتیجه</button></div>}{message && <p role="status">{message}</p>}</section>;
}
