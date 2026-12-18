import {BusinessTime} from './BusinessTime';
import {useEffect,useState} from 'react';

type Proposal={lineId:string|null;amount:string|null;uom:string|null;reason:string|null}|null;
type Item={prerequisite:string;state:string;decisionId:string|null;actorId:string|null;occurredAt:string|null};
type Data={action:string;target:string;state:string;contextIdentity:string|null;prerequisites:Item[]};
type Fact={id:string;prerequisite:string;decision:string;current:boolean;actorId:string;occurredAt:string;revocation:null|{actorId:string;occurredAt:string}};
const text:Record<string,string>={NotRequired:'تأیید لازم نیست',Satisfied:'برقرار',Missing:'تأیید ثبت نشده',Rejected:'رد شده',Revoked:'لغو شده',ContextStale:'بافت تغییر کرده',Unavailable:'در دسترس نیست',Unsupported:'پشتیبانی نمی‌شود'};
export function WorkflowBlockers({send,action,target,proposal}:{send:(path:string,init:RequestInit)=>Promise<Response>;action:string;target:string;proposal:Proposal}) {
  const [allowed,setAllowed]=useState(false);const [historyAllowed,setHistoryAllowed]=useState(false);const [busy,setBusy]=useState(false);const [data,setData]=useState<Data|null>(null);const [history,setHistory]=useState<Fact[]>([]);const [error,setError]=useState('');
  const correlation=JSON.stringify({action,target,proposal});
  useEffect(()=>{setData(null);setHistory([]);},[correlation]);
  useEffect(()=>{let active=true;void send('/candidate/checkpoint/capabilities',{method:'GET',cache:'no-store'}).then(r=>r.ok?r.json():null).then(v=>{if(active && Array.isArray(v?.actions)){setAllowed(v.actions.includes('workflow-applicability'));setHistoryAllowed(v.actions.includes('workflow-history'));}}).catch(()=>{});return ()=>{active=false;};},[send]);
  async function read(){setBusy(true);setData(null);setHistory([]);setError('');try{const init={method:'POST',headers:{'Content-Type':'application/json'},cache:'no-store' as RequestCache,body:correlation};const r=await send('/candidate/workflow/applicability',init);const v=await r.json();if(!r.ok || v?.value?.action!==action || v.value.target!==target || !Array.isArray(v.value.prerequisites))throw Error();setData(v.value);if(historyAllowed){const h=await send('/candidate/workflow/history',init);const hv=await h.json();if(h.ok && Array.isArray(hv?.value))setHistory(hv.value);}}catch{setError('بررسی پیش‌نیاز تأیید در دسترس نیست.');}finally{setBusy(false);}}
  if(!allowed)return null;
  return <section aria-label="پیش‌نیاز تأیید عملیات"><button type="button" disabled={busy || !target} onClick={()=>void read()}>بررسی پیش‌نیاز تأیید</button>{data && <><p>وضعیت: {text[data.state] ?? data.state} · بافت <bdi>{data.contextIdentity ?? 'در دسترس نیست'}</bdi></p><ul>{data.prerequisites.map(x=><li key={x.prerequisite}><bdi>{x.prerequisite}</bdi> · {text[x.state] ?? x.state}{x.actorId && <> · عامل <bdi>{x.actorId}</bdi></>}{x.occurredAt && <> · زمان <BusinessTime value={x.occurredAt}/></>}</li>)}</ul><p>این بررسی فقط اطلاع‌رسانی است؛ فرمان هنگام ثبت دوباره بررسی می‌شود.</p></>}{history.length>0 && <ol>{history.map(x=><li key={x.id}><bdi>{x.prerequisite}</bdi> · {x.decision==='Approved'?'تأیید':'رد'} · {x.current?'جاری':'تاریخی'} · <bdi>{x.actorId}</bdi> · <BusinessTime value={x.occurredAt}/>{x.revocation && ' · لغوشده'}</li>)}</ol>}{error && <p role="status">{error}</p>}</section>;
}
