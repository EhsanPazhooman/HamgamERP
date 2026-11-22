import {useEffect,useRef,useState} from 'react';
import {useWorkflow} from './workflow';
import {WorkflowBlockers} from './WorkflowBlockers';
type Fact={id:string;orderId:string;lineId:string;productId:string;amount:string;uom:string;reason:string;actorId:string;occurredAt:string;version:string};
export function SalesTermination({send}:{send:(path:string,init:RequestInit)=>Promise<Response>}) {
  const workflow=useWorkflow();const [allowed,setAllowed]=useState(false);const [id,setId]=useState('');const [version,setVersion]=useState('');const [line,setLine]=useState('');const [amount,setAmount]=useState('');const [uom,setUom]=useState('');const [reason,setReason]=useState('');const [key,setKey]=useState('');const [busy,setBusy]=useState(false);const [uncertain,setUncertain]=useState(false);const [message,setMessage]=useState('');const [fact,setFact]=useState<Fact|null>(null);const pending=useRef<{id:string;body:string}|null>(null);const lock=useRef(false);
  useEffect(()=>{let active=true;void (async()=>{try {const r=await send('/candidate/checkpoint/capabilities',{method:'GET',cache:'no-store'});const value=await r.json();if(active && r.ok && Array.isArray(value.actions))setAllowed(value.actions.includes('sales-terminate'));}catch{if(active)setAllowed(false);}})();return ()=>{active=false;};},[send]);
  useEffect(()=>{if(workflow?.current.salesId && !busy && !uncertain){setId(workflow.current.salesId);setVersion(workflow.current.salesVersion ?? '');}},[workflow?.current.salesId,workflow?.current.salesVersion]);
  async function run(recover:boolean) {
    if(lock.current || (!recover && (uncertain || workflow?.uncertain)))return;
    const item=recover?pending.current:{id,body:JSON.stringify({lineId:line,expectedVersion:version,idempotencyKey:key,amount,uom,reason})};if(!item?.id)return;
    if(!recover && !window.confirm('خاتمه تعهد به مقدار واردشده تأیید شود؟'))return;if(!recover)pending.current=item;lock.current=true;setBusy(true);
    try {const response=await send(`/candidate/checkpoint/sales-orders/${encodeURIComponent(item.id)}/${recover?'recover-termination':'termination'}`,{method:'POST',headers:{'Content-Type':'application/json'},body:item.body});const value=await response.json().catch(()=>null);const result=value?.fact as Fact|undefined;
      if(!response.ok || !result || result.orderId!==item.id || !result.id || !result.version || (recover && value.replayed!==true)) {const code=typeof value?.code==='string'?value.code:'UnknownOutcome';if(code==='UnknownOutcome' || code==='TechnicalFailure'){setUncertain(true);workflow?.setUncertain('termination');}else if(!recover)pending.current=null;setMessage(({StaleConflict:'نسخه سفارش تغییر کرده است.',BusinessPrecondition:'مقدار قابل خاتمه یا پیش‌شرط معتبر نیست.',IdempotencyConflict:'کلید درخواست ناسازگار است.',Unauthorized:'مجوز خاتمه وجود ندارد.',UnknownOutcome:'نتیجه نامشخص است.'} as Record<string,string>)[code] ?? code);return;}
      setFact(result);setVersion(result.version);workflow?.update({salesId:result.orderId,salesVersion:result.version});workflow?.setUncertain(null);setUncertain(false);pending.current=null;setKey('');setMessage(recover?'نتیجه اصلی بازیابی شد.':'خاتمه تعهد ثبت شد.');
    } catch {setUncertain(true);workflow?.setUncertain('termination');setMessage('نتیجه نامشخص است.');} finally {lock.current=false;setBusy(false);}
  }
  if(!allowed)return null;
  return <section dir="rtl" aria-label="خاتمه تعهد"><h2>خاتمه تعهد</h2><p>خاتمه تحویل یا خروج موجودی نیست و سفارش را خودکار نمی‌بندد.</p><fieldset disabled={busy || uncertain || !!workflow?.uncertain}><legend>درخواست خاتمه</legend>{[['شناسه سفارش فروش',id,setId],['نسخه سفارش',version,setVersion],['شناسه خط',line,setLine],['مقدار',amount,setAmount],['واحد',uom,setUom],['علت',reason,setReason],['کلید درخواست',key,setKey]].map(([label,value,setter])=><label key={label as string}>{label as string}<input value={value as string} onChange={e=>(setter as (v:string)=>void)(e.target.value)} /></label>)}<button type="button" onClick={()=>void run(false)}>ثبت خاتمه</button></fieldset>
    <WorkflowBlockers send={send} action="SAL-13" target={id} proposal={{lineId:line,amount,uom,reason}} />
    {uncertain && <p role="alert">نتیجه نامشخص است. <button type="button" disabled={busy} onClick={()=>void run(true)}>بازیابی نتیجه</button></p>}{message && <p role="status">{message}</p>}{fact && <p>شناسه <bdi>{fact.id}</bdi> · خط <bdi>{fact.lineId}</bdi> · مقدار <bdi>{fact.amount} {fact.uom}</bdi> · علت {fact.reason} · عامل <bdi>{fact.actorId}</bdi> · زمان <bdi>{fact.occurredAt}</bdi></p>}
  </section>;
}
