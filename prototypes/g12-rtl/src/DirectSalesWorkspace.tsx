import {useEffect,useRef,useState} from 'react';
import {useWorkflow} from './workflow';
type Draft={id:string;number:string;version:string;sourceOrderId:string|null;lines:{lineId:string;productId:string;quantity:{amount:string;uom:string}}[]};
export function DirectSalesWorkspace({send,onDraft}:{send:(path:string,init:RequestInit)=>Promise<Response>;onDraft:(id:string,version:string)=>void}) {
  const workflow=useWorkflow();
  const [grants,setGrants]=useState<Set<string>>(new Set());const [relationship,setRelationship]=useState('');const [key,setKey]=useState('');const [id,setId]=useState('');const [version,setVersion]=useState('');const [line,setLine]=useState('');const [product,setProduct]=useState('');const [amount,setAmount]=useState('');const [uom,setUom]=useState('');const [price,setPrice]=useState('');const [currency,setCurrency]=useState('');
  const [draft,setDraft]=useState<Draft|null>(null);const [notice,setNotice]=useState('');const [busy,setBusy]=useState(false);const [uncertain,setUncertain]=useState(false);const request=useRef<{body:string;id:string;create:boolean}|null>(null);const lock=useRef(false);
  useEffect(()=>{let active=true;void (async()=>{try {const r=await send('/candidate/checkpoint/capabilities',{method:'GET',cache:'no-store'});const v=await r.json();if(active && r.ok && Array.isArray(v.actions))setGrants(new Set(v.actions));} catch {if(active)setGrants(new Set());}})();return ()=>{active=false;};},[send]);
  async function run(action:'create'|'recover'|'put'|'remove'|'relationship') {
    if(lock.current || ((uncertain || workflow?.uncertain) && action!=='recover')) return;
    const create=action==='recover'?request.current?.create===true:action==='create';const lineData={lineId:line,productId:product,amount,uom,price:price || null,currency:currency || null};
    const body=action==='recover'?request.current?.body:create?JSON.stringify({relationshipId:relationship,idempotencyKey:key,lines:line?[lineData]:[]}):JSON.stringify({expectedVersion:version,idempotencyKey:key,action,relationshipId:relationship,line:lineData});
    if(!body) return;if(action!=='recover')request.current={body,id,create};lock.current=true;setBusy(true);
    try {const target=action==='recover'?request.current!.id:id;const path=create?`/candidate/checkpoint/sales-orders/direct${action==='recover'?'/recover':''}`:`/candidate/checkpoint/sales-orders/${encodeURIComponent(target)}/${action==='recover'?'recover-direct-maintenance':'direct-maintenance'}`;
      const response=await send(path,{method:'POST',headers:{'Content-Type':'application/json'},body});const value=await response.json().catch(()=>null);
      if(!response.ok || !value) {const code=typeof value?.code==='string'?value.code:'UnknownOutcome';if(code==='UnknownOutcome' || code==='TechnicalFailure'){setUncertain(true);workflow?.setUncertain('direct');}else if(action!=='recover')request.current=null;setNotice(({Unauthorized:'مجوز عملیات وجود ندارد.',BusinessPrecondition:'شرایط سفارش یا اطلاعات مرجع معتبر نیست.',StaleConflict:'نسخه سفارش تغییر کرده است.',IdempotencyConflict:'کلید درخواست قبلاً استفاده شده است.',UnknownOutcome:'نتیجه نامشخص است.'} as Record<string,string>)[code] ?? code);return;}
      if(typeof value.id!=='string' || typeof value.number!=='string' || typeof value.version!=='string' || value.sourceOrderId!=null || !Array.isArray(value.lines) || (action==='recover' && value.replayed!==true)) {setUncertain(true);workflow?.setUncertain('direct');setNotice('نتیجه قابل تأیید نیست.');return;}
      setDraft(value as Draft);setId(value.id);setVersion(value.version);onDraft(value.id,value.version);workflow?.update({salesId:value.id,salesVersion:value.version});setNotice(action==='recover'?'نتیجه اصلی بازیابی شد.':'سفارش ذخیره شد.');setUncertain(false);workflow?.setUncertain(null);request.current=null;setKey('');
    } catch {setUncertain(true);workflow?.setUncertain('direct');setNotice('نتیجه نامشخص است.');} finally {lock.current=false;setBusy(false);}
  }
  if(!grants.has('direct-create') && !grants.has('direct-maintain'))return null;
  return <section dir="rtl" aria-label="سفارش فروش مستقیم"><h2>سفارش فروش مستقیم</h2><p>این مسیر سفارش مشتری مصنوعی ایجاد نمی‌کند. تعهد باید جداگانه ثبت شود.</p><fieldset disabled={busy || uncertain || !!workflow?.uncertain}><legend>اطلاعات پیش‌نویس</legend>
    {[['رابطه مشتری',relationship,setRelationship],['کلید درخواست ایجاد',key,setKey],['شناسه سفارش فروش',id,setId],['نسخه سفارش',version,setVersion],['شناسه خط',line,setLine],['شناسه کالا',product,setProduct],['مقدار',amount,setAmount],['واحد',uom,setUom],['قیمت اختیاری',price,setPrice],['ارز',currency,setCurrency]].map(([label,value,setter])=><label key={label as string}>{label as string}<input dir="ltr" value={value as string} onChange={e=>(setter as (v:string)=>void)(e.target.value)} /></label>)}
    {grants.has('direct-create') && <button type="button" onClick={()=>void run('create')}>ایجاد پیش‌نویس مستقیم</button>}
    {grants.has('direct-maintain') && <><button type="button" onClick={()=>void run('put')}>افزودن یا تغییر خط</button><button type="button" onClick={()=>void run('remove')}>حذف خط</button><button type="button" onClick={()=>void run('relationship')}>تغییر رابطه مشتری</button></>}</fieldset>
    {uncertain && <p role="alert">نتیجه درخواست نامشخص است. <button type="button" disabled={busy} onClick={()=>void run('recover')}>بازیابی نتیجه</button></p>}{notice && <p role="status">{notice}</p>}
    {draft && <section><h3>پیش‌نویس مستقیم <bdi>{draft.number}</bdi></h3><p>شناسه: <bdi>{draft.id}</bdi> · نسخه: <bdi>{draft.version}</bdi></p><ul>{draft.lines.map(x=><li key={x.lineId}>خط <bdi>{x.lineId}</bdi> · کالا <bdi>{x.productId}</bdi> · مقدار <bdi>{x.quantity.amount} {x.quantity.uom}</bdi></li>)}</ul></section>}
  </section>;
}
