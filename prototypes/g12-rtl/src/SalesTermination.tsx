import {useOrderSource} from './useOrderSource';
import {BusinessTime} from './BusinessTime';
import {useEffect,useRef,useState} from 'react';
import {useWorkflow} from './workflow';
import {WorkflowBlockers} from './WorkflowBlockers';
import {useSalesRecovery} from './useSalesRecovery';
import {recoveryDecimal} from './workflow';
type Fact={id:string;orderId:string;lineId:string;productId:string;amount:string;uom:string;reason:string;actorId:string;occurredAt:string;version:string};
export function SalesTermination({send}:{send:(path:string,init:RequestInit)=>Promise<Response>}) {
  const workflow=useWorkflow();const [allowed,setAllowed]=useState(false);const [id,setId]=useState('');const [version,setVersion]=useState('');const [line,setLine]=useState('');const [amount,setAmount]=useState('');const [uom,setUom]=useState('');const [reason,setReason]=useState('');const [key,setKey]=useState('');const [busy,setBusy]=useState(false);const [uncertain,setUncertain]=useState(false);const [message,setMessage]=useState('');const [fact,setFact]=useState<Fact|null>(null);const lock=useRef(false);const recovery=useSalesRecovery(send,['SAL-13'],id,saved=>{if(lock.current)return false;setId(saved.target);setVersion(saved.expectedVersion ?? '');setKey(saved.key);setMessage('');return true;},'sales-termination-recovery');
  const source=useOrderSource(send,recovery.scope?.companyId,id);const blocked=workflow?.blocks?.('SAL-13',id,{customerOrderId:source}) ?? !!workflow?.uncertain;
  useEffect(()=>{let active=true;void (async()=>{try {const r=await send('/candidate/checkpoint/capabilities',{method:'GET',cache:'no-store'});const value=await r.json();if(active && r.ok && Array.isArray(value.actions))setAllowed(value.actions.includes('sales-terminate'));}catch{if(active)setAllowed(false);}})();return ()=>{active=false;};},[send]);
  useEffect(()=>{if(workflow?.current.salesId && !busy && !uncertain){setId(workflow.current.salesId);setVersion(workflow.current.salesVersion ?? '');}},[workflow?.current.salesId,workflow?.current.salesVersion]);
  async function run(recover:boolean) {
    if(lock.current || (recover?!recovery.activate():!!recovery.pending || blocked))return;
    const target=recover?recovery.pending?.target:id;const originalVersion=recover?recovery.pending?.expectedVersion:version;const requestKey=recover?recovery.pending?.key:key;if(!target || !originalVersion || !requestKey)return;
    if(!recover && !window.confirm('خاتمه تعهد به مقدار واردشده تأیید شود؟'))return;lock.current=true;setBusy(true);
    try {const normalized=recoveryDecimal(amount);if(!recover && (!normalized || !await recovery.begin('SAL-13',target,requestKey,originalVersion,[line,normalized,uom,reason],{customerOrderId:source}))){setMessage('اطلاعات بازیابی یا مقدار معتبر نیست؛ درخواست ارسال نشد.');return;}
      const body=recover?JSON.stringify({idempotencyKey:requestKey}):JSON.stringify({lineId:line,expectedVersion:originalVersion,idempotencyKey:requestKey,amount,uom,reason});
      const response=await send(`/candidate/checkpoint/sales-orders/${encodeURIComponent(target)}/${recover?'recover-termination-key':'termination'}`,{method:'POST',headers:{'Content-Type':'application/json'},body});const value=await response.json().catch(()=>null);const result=value?.fact as Fact|undefined;
      if(!response.ok || !result || !result.id || !result.version || (recover && value.replayed!==true) || !await recovery.matches(result,recover?value.originalVersion:originalVersion,[result.lineId,recoveryDecimal(result.amount),result.uom,result.reason])) {const code=typeof value?.code==='string'?value.code:'UnknownOutcome';if(!recover && ['InvalidInput','StaleConflict','BusinessPrecondition','NotFound'].includes(code)){recovery.clear();setUncertain(false);}else{setUncertain(true);workflow?.setUncertain('sales-recovery');}setMessage(`نتیجه: ${code}`);return;}
      recovery.clear();setFact(result);setVersion(result.version);workflow?.update({salesId:result.orderId,salesVersion:result.version});setUncertain(false);setKey('');setMessage(recover?'نتیجه اصلی بازیابی شد.':'خاتمه تعهد ثبت شد.');
    } catch {setUncertain(true);workflow?.setUncertain('termination');setMessage('نتیجه نامشخص است.');} finally {lock.current=false;setBusy(false);}
  }
  if(!allowed)return null;
  return <section dir="rtl" aria-label="خاتمه تعهد"><h2>خاتمه تعهد</h2><p>خاتمه تحویل یا خروج موجودی نیست و سفارش را خودکار نمی‌بندد.</p><fieldset disabled={busy || uncertain || blocked}><legend>درخواست خاتمه</legend>{[['شناسه سفارش فروش',id,setId],['نسخه سفارش',version,setVersion],['شناسه خط',line,setLine],['مقدار',amount,setAmount],['واحد',uom,setUom],['علت',reason,setReason],['کلید درخواست',key,setKey]].map(([label,value,setter])=><label key={label as string}>{label as string}<input value={value as string} onChange={e=>(setter as (v:string)=>void)(e.target.value)} /></label>)}<button type="button" onClick={()=>void run(false)}>ثبت خاتمه</button></fieldset>
    <WorkflowBlockers send={send} action="SAL-13" target={id} proposal={{lineId:line,amount,uom,reason}} />
    {recovery.pending && <p role="alert">نتیجه درخواست سفارش <bdi>{recovery.pending.businessNumber ?? recovery.pending.target}</bdi> نامشخص است. زمان ثبت درخواست اصلی: <BusinessTime value={recovery.pending.submittedAt}/> <button id="sales-termination-recovery" type="button" disabled={busy} onClick={()=>void run(true)}>بازیابی نتیجه</button></p>}{message && <p role="status">{message}</p>}{fact && <p>شناسه <bdi>{fact.id}</bdi> · خط <bdi>{fact.lineId}</bdi> · مقدار <bdi>{fact.amount} {fact.uom}</bdi> · علت {fact.reason} · عامل <bdi>{fact.actorId}</bdi> · زمان <BusinessTime value={fact.occurredAt}/></p>}
  </section>;
}
