import {useEffect,useRef,useState} from 'react';
import {hasWorkflowPending,recoveryDecimal,recoveryFingerprint,useWorkflow,type StoredWorkflowPending} from './workflow';
import {listPending,registerPending,resolvePending,clearResolved} from './PendingOperationRegistryV2';
import {OrderReadClient} from './order-read-client';
type Draft={id:string;number:string;version:string;sourceOrderId:string|null;lines:{lineId:string;productId:string;quantity:{amount:string;uom:string}}[]};
type CreationEvidence={relationship:string;lines:{id:string;product:string;amount:string;uom:string;price:string|null;currency:string|null}[]};
async function creationFingerprint(value:CreationEvidence):Promise<string> {
  if(!value || typeof value.relationship!=='string' || !value.relationship || !Array.isArray(value.lines))throw Error('Invalid creation evidence');
  const lines=value.lines.map(x=>{const amount=typeof x.amount==='string'?recoveryDecimal(x.amount):null;const price=x.price===null?null:typeof x.price==='string'?recoveryDecimal(x.price):null;if(!x.id || !x.product || !x.uom || amount===null || (x.price!==null && price===null) || (x.currency!==null && typeof x.currency!=='string'))throw Error('Invalid line evidence');return [x.id,x.product,amount,x.uom,price,x.currency];});
  return recoveryFingerprint([value.relationship,lines]);
}
export function DirectSalesWorkspace({send,onDraft}:{send:(path:string,init:RequestInit)=>Promise<Response>;onDraft:(id:string,version:string)=>void}) {
  const workflow=useWorkflow();
  const [grants,setGrants]=useState<Set<string>>(new Set());const [relationship,setRelationship]=useState('');const [key,setKey]=useState('');const [id,setId]=useState('');const [version,setVersion]=useState('');const [line,setLine]=useState('');const [product,setProduct]=useState('');const [amount,setAmount]=useState('');const [uom,setUom]=useState('');const [price,setPrice]=useState('');const [currency,setCurrency]=useState('');
  const [draft,setDraft]=useState<Draft|null>(null);const [notice,setNotice]=useState('');const [busy,setBusy]=useState(false);const [uncertain,setUncertain]=useState(false);const request=useRef<{body:string;id:string;create:boolean}|null>(null);const lock=useRef(false);
  const [scope,setScope]=useState<{companyId:string;actorId:string}|null>(null);const durable=useRef<StoredWorkflowPending|null>(null);
  useEffect(()=>{if(workflow?.current.salesId===id && workflow.current.salesVersion && !busy && !uncertain) setVersion(workflow.current.salesVersion);},[workflow?.current.salesId,workflow?.current.salesVersion]);
  useEffect(()=>{let active=true;void (async()=>{try {const r=await send('/candidate/checkpoint/capabilities',{method:'GET',cache:'no-store'});const v=await r.json();if(!active || !r.ok || !Array.isArray(v.actions) || typeof v.companyId!=='string' || !v.companyId || typeof v.actorId!=='string' || !v.actorId)return;setGrants(new Set(v.actions));const identity={companyId:v.companyId,actorId:v.actorId};setScope(identity);const saved=listPending(identity).find(x=>x.operation==='DirectSalesCreate');if(saved){durable.current=saved;setUncertain(true);workflow?.setUncertain('direct');setNotice('نتیجه ایجاد پیشین را بازیابی کنید.');}} catch {if(active){setGrants(new Set());if(hasWorkflowPending())workflow?.setUncertain('direct');}}})();return ()=>{active=false;};},[send]);
  async function run(action:'create'|'recover'|'put'|'remove'|'relationship') {
    if(lock.current || ((uncertain || workflow?.uncertain) && action!=='recover')) return;
    if(action==='create'){
      if(!scope || !relationship || !key || key.length>200 || !window.confirm('ایجاد سفارش فروش مستقیم تأیید شود؟'))return;
      lock.current=true;setBusy(true);
      try {
        const lines=line?[{id:line,product,amount,uom,price:price||null,currency:currency||null}]:[];
        const evidence:CreationEvidence={relationship,lines};const contextIdentity=await creationFingerprint(evidence);
        const saved=registerPending({...scope,operation:'DirectSalesCreate',target:relationship,key,submittedAt:new Date().toISOString(),contextIdentity});durable.current=saved;workflow?.setUncertain('direct');
        const body=JSON.stringify({relationshipId:relationship,idempotencyKey:key,lines:line?[{lineId:line,productId:product,amount,uom,price:price||null,currency:currency||null}]:[]});
        const response=await send('/candidate/checkpoint/sales-orders/direct',{method:'POST',headers:{'Content-Type':'application/json'},body});const value=await response.json().catch(()=>null);
        if(!response.ok){const code=typeof value?.code==='string'?value.code:'UnknownOutcome';if(['InvalidInput','BusinessPrecondition','Unauthorized'].includes(code)){resolvePending(saved,saved.recordId);clearResolved(saved,saved.recordId);durable.current=null;workflow?.setUncertain(null);setNotice(`درخواست انجام نشد: ${code}`);return;}throw Error(code);}
        await recoverCreate(saved);
      }catch{if(durable.current){setUncertain(true);workflow?.setUncertain('direct');setNotice('نتیجه نامشخص است؛ نتیجه اصلی را بازیابی کنید.');}else setNotice('اطلاعات درخواست یا بازیابی معتبر نیست؛ فرمان ارسال نشد.');}finally{lock.current=false;setBusy(false);}return;
    }
    if(action==='recover' && durable.current){lock.current=true;setBusy(true);try{await recoverCreate(durable.current);}catch{setUncertain(true);workflow?.setUncertain('direct');setNotice('نتیجه اصلی قابل تأیید نیست.');}finally{lock.current=false;setBusy(false);}return;}
    const create=action==='recover' && request.current?.create===true;const lineData={lineId:line,productId:product,amount,uom,price:price || null,currency:currency || null};
    const body=action==='recover'?request.current?.body:create?JSON.stringify({relationshipId:relationship,idempotencyKey:key,lines:line?[lineData]:[]}):JSON.stringify({expectedVersion:version,idempotencyKey:key,action,relationshipId:relationship,line:lineData});
    if(!body) return;if(action!=='recover')request.current={body,id,create};lock.current=true;setBusy(true);
    try {const target=action==='recover'?request.current!.id:id;const path=create?`/candidate/checkpoint/sales-orders/direct${action==='recover'?'/recover':''}`:`/candidate/checkpoint/sales-orders/${encodeURIComponent(target)}/${action==='recover'?'recover-direct-maintenance':'direct-maintenance'}`;
      const response=await send(path,{method:'POST',headers:{'Content-Type':'application/json'},body});const value=await response.json().catch(()=>null);
      if(!response.ok || !value) {const code=typeof value?.code==='string'?value.code:'UnknownOutcome';if(code==='UnknownOutcome' || code==='TechnicalFailure'){setUncertain(true);workflow?.setUncertain('direct');}else if(action!=='recover')request.current=null;setNotice(({Unauthorized:'مجوز عملیات وجود ندارد.',BusinessPrecondition:'شرایط سفارش یا اطلاعات مرجع معتبر نیست.',StaleConflict:'نسخه سفارش تغییر کرده است.',IdempotencyConflict:'کلید درخواست قبلاً استفاده شده است.',UnknownOutcome:'نتیجه نامشخص است.'} as Record<string,string>)[code] ?? code);return;}
      if(typeof value.id!=='string' || typeof value.number!=='string' || typeof value.version!=='string' || value.sourceOrderId!=null || !Array.isArray(value.lines) || (action==='recover' && value.replayed!==true)) {setUncertain(true);workflow?.setUncertain('direct');setNotice('نتیجه قابل تأیید نیست.');return;}
      setDraft(value as Draft);setId(value.id);setVersion(value.version);onDraft(value.id,value.version);workflow?.update({customerId:undefined,customerVersion:undefined,salesId:value.id,salesVersion:value.version});setNotice(action==='recover'?'نتیجه اصلی بازیابی شد.':'سفارش ذخیره شد.');setUncertain(false);workflow?.setUncertain(null);request.current=null;setKey('');
    } catch {setUncertain(true);workflow?.setUncertain('direct');setNotice('نتیجه نامشخص است.');} finally {lock.current=false;setBusy(false);}
  }
  async function recoverCreate(saved:StoredWorkflowPending){
    if(!scope || saved.companyId!==scope.companyId || saved.actorId!==scope.actorId || saved.operation!=='DirectSalesCreate')throw Error('Scope mismatch');
    const r=await send(`/candidate/checkpoint/sales-orders/direct/${encodeURIComponent(saved.target)}/recover-key`,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({idempotencyKey:saved.key})});const value=await r.json().catch(()=>null);const order=value?.order as Draft|undefined;
    if(!r.ok || !order || !order.id || !order.number || !order.version || order.sourceOrderId!==null || !Array.isArray(order.lines) || value.order.replayed!==true || await creationFingerprint(value.originalRequest)!==saved.contextIdentity)throw Error('Outcome mismatch');
    const current=await new OrderReadClient(send,scope.companyId).sales(order.id);const currentVersion=current.kind==='success' && current.value.facts.state==='Draft' && current.value.facts.source==null?current.value.version:undefined;
    resolvePending(saved,saved.recordId);clearResolved(saved,saved.recordId);durable.current=null;setDraft(order);setId(order.id);setVersion(currentVersion ?? '');if(currentVersion)onDraft(order.id,currentVersion);workflow?.update({customerId:undefined,customerVersion:undefined,salesId:order.id,salesVersion:currentVersion});setKey('');setUncertain(false);workflow?.setUncertain(null);setNotice(currentVersion?'نتیجه اصلی ایجاد بازیابی و نسخه جاری خوانده شد.':'نتیجه اصلی ایجاد بازیابی شد؛ نسخه جاری سفارش را پیش از فرمان بعدی دوباره بخوانید.');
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
