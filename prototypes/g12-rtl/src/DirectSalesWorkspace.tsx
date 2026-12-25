import {PricingLines,useSalesOrderPricing} from './SalesOrderPricing';
import {useOrderSource} from './useOrderSource';
import {useEffect,useRef,useState} from 'react';
import {hasWorkflowPending,recoveryDecimal,recoveryFingerprint,useWorkflow,type StoredWorkflowPending} from './workflow';
import {getPending,listPending,registerPending,resolvePending,clearResolved} from './PendingOperationRegistryV2';
import {OrderReadClient} from './order-read-client';
import {OrderReferenceSelector} from './OrderReferenceSelector';
import {MasterReferenceSelector} from './MasterReferenceSelector';
import {RelationshipSelector} from './RelationshipSelector';
import {UnitReferenceSelector} from './UnitReferenceSelector';
import './sales-workspace.css';
type Draft={id:string;number:string;version:string;sourceOrderId:string|null;lines:{lineId:string;productId:string;quantity:{amount:string;uom:string}}[]};
type CreationEvidence={relationship:string;lines:{id:string;product:string;amount:string;uom:string;price:string|null;currency:string|null}[]};
type MaintenanceEvidence={id:string;version:string;action:'put'|'remove'|'relationship';relationship:string|null;lineId:string|null;line:{id:string;product:string;amount:string;uom:string;price:string|null;currency:string|null}|null};
async function creationFingerprint(value:CreationEvidence):Promise<string> {
  if(!value || typeof value.relationship!=='string' || !value.relationship || !Array.isArray(value.lines))throw Error('Invalid creation evidence');
  const lines=value.lines.map(x=>{const amount=typeof x.amount==='string'?recoveryDecimal(x.amount):null;const price=x.price===null?null:typeof x.price==='string'?recoveryDecimal(x.price):null;if(!x.id || !x.product || !x.uom || amount===null || (x.price!==null && price===null) || (x.currency!==null && typeof x.currency!=='string'))throw Error('Invalid line evidence');return [x.id,x.product,amount,x.uom,price,x.currency];});
  return recoveryFingerprint([value.relationship,lines]);
}
async function maintenanceFingerprint(value:MaintenanceEvidence):Promise<string> {
  if(!value || !value.id || !value.version || !['put','remove','relationship'].includes(value.action))throw Error('Invalid maintenance evidence');
  if(value.action==='relationship' && (!value.relationship || value.lineId!==null || value.line!==null) || value.action==='remove' && (!value.lineId || value.relationship!==null || value.line!==null) || value.action==='put' && (value.relationship!==null || value.lineId!==null || !value.line))throw Error('Invalid maintenance shape');
  let material:unknown=null;
  if(value.line){const x=value.line;const amount=typeof x.amount==='string'?recoveryDecimal(x.amount):null;const price=x.price===null?null:typeof x.price==='string'?recoveryDecimal(x.price):null;if(!x.id || !x.product || !x.uom || amount===null || (x.price!==null && price===null) || (x.currency!==null && typeof x.currency!=='string'))throw Error('Invalid line evidence');material=[x.id,x.product,amount,x.uom,price,x.currency];}
  return recoveryFingerprint([value.id,value.version,value.action,value.relationship,value.lineId,material]);
}
export function DirectSalesWorkspace({send,onDraft}:{send:(path:string,init:RequestInit)=>Promise<Response>;onDraft:(id:string,version:string)=>void}) {
  const workflow=useWorkflow();
  const [grants,setGrants]=useState<Set<string>>(new Set());const [relationship,setRelationship]=useState('');const [key,setKey]=useState('');const [id,setId]=useState('');const [version,setVersion]=useState('');const [line,setLine]=useState('');const [product,setProduct]=useState('');const [amount,setAmount]=useState('');const [uom,setUom]=useState('');
  const [draft,setDraft]=useState<Draft|null>(null);const [notice,setNotice]=useState('');const [busy,setBusy]=useState(false);const [uncertain,setUncertain]=useState(false);const lock=useRef(false);
  const [scope,setScope]=useState<{companyId:string;actorId:string}|null>(null);const durable=useRef<StoredWorkflowPending|null>(null);
  const captured=useSalesOrderPricing(send,scope?.companyId,grants.has('sales-read')?id:undefined,version.length?version:0);
  const source=useOrderSource(send,scope?.companyId,id);const createBlocked=workflow?.blocks?.('DirectSalesCreate',relationship) ?? !!workflow?.uncertain;const maintainBlocked=workflow?.blocks?.('DirectSalesMaintain',id,{customerOrderId:source}) ?? !!workflow?.uncertain;
  useEffect(()=>{if(workflow?.current.salesId===id && workflow.current.salesVersion && !busy && !uncertain) setVersion(workflow.current.salesVersion);},[workflow?.current.salesId,workflow?.current.salesVersion]);
  useEffect(()=>{let active=true;void (async()=>{try {const r=await send('/candidate/checkpoint/capabilities',{method:'GET',cache:'no-store'});const v=await r.json();if(!active || !r.ok || !Array.isArray(v.actions) || typeof v.companyId!=='string' || !v.companyId || typeof v.actorId!=='string' || !v.actorId)return;setGrants(new Set(v.actions));const identity={companyId:v.companyId,actorId:v.actorId};setScope(identity);const saved=listPending(identity).find(x=>x.operation==='DirectSalesCreate' || x.operation==='DirectSalesMaintain');if(saved){durable.current=saved;if(saved.operation==='DirectSalesCreate')setRelationship(saved.target);else setId(saved.target);setUncertain(true);workflow?.setUncertain('direct');setNotice('نتیجه درخواست پیشین را بازیابی کنید.');}} catch {if(active){setGrants(new Set());if(hasWorkflowPending())workflow?.setUncertain('direct');}}})();return ()=>{active=false;};},[send]);
  useEffect(()=>{if(!scope)return;function select(event:Event){if(lock.current)return;const id=(event as CustomEvent<unknown>).detail;if(typeof id!=='string')return;try{const saved=getPending(scope!,id);if(saved && (saved.operation==='DirectSalesCreate' || saved.operation==='DirectSalesMaintain')){durable.current=saved;if(saved.operation==='DirectSalesCreate')setRelationship(saved.target);else setId(saved.target);setUncertain(true);workflow?.setUncertain('direct');setNotice('درخواست انتخاب شد؛ نتیجه اصلی را بازیابی کنید.');requestAnimationFrame(()=>document.getElementById('direct-recovery')?.focus());}}catch{workflow?.setUncertain('direct');}}window.addEventListener('hamgam-pending-select',select);return ()=>window.removeEventListener('hamgam-pending-select',select);},[scope]);
  async function chooseDraft(orderId:string){
    if(!scope || busy)return;
    setBusy(true);setNotice('');
    try{const result=await new OrderReadClient(send,scope.companyId).sales(orderId);
      if(result.kind!=='success'){setNotice('خواندن سفارش انتخاب‌شده با مجوز فعلی ممکن نیست.');return;}
      if(result.value.facts.source || result.value.facts.state!=='Draft'){setNotice('فقط پیش‌نویس فروش مستقیم را می‌توان در این بخش ویرایش کرد.');return;}
      setId(result.value.ref.id);setVersion(result.value.version);onDraft(result.value.ref.id,result.value.version);workflow?.update({customerId:undefined,customerVersion:undefined,salesId:result.value.ref.id,salesVersion:result.value.version});setNotice('پیش‌نویس مستقیم و نسخه جاری آن انتخاب شد.');
    }catch{setNotice('خواندن سفارش انتخاب‌شده ممکن نیست.');}finally{setBusy(false);}
  }
  async function run(action:'create'|'recover'|'put'|'remove'|'relationship') {
    if(lock.current || ((uncertain || (action==='create'?createBlocked:maintainBlocked)) && action!=='recover')) return;
    if(action==='create'){
      if(!scope || !relationship || !key || key.length>200 || !window.confirm('ایجاد سفارش فروش مستقیم تأیید شود؟'))return;
      lock.current=true;setBusy(true);
      try {
        const lines=line?[{id:line,product,amount,uom,price:null,currency:null}]:[];
        const evidence:CreationEvidence={relationship,lines};const contextIdentity=await creationFingerprint(evidence);
        const saved=registerPending({...scope,operation:'DirectSalesCreate',target:relationship,key,submittedAt:new Date().toISOString(),contextIdentity});durable.current=saved;workflow?.setUncertain('direct');
        const body=JSON.stringify({relationshipId:relationship,idempotencyKey:key,lines:line?[{lineId:line,productId:product,amount,uom,price:null,currency:null}]:[]});
        const response=await send('/candidate/checkpoint/sales-orders/direct',{method:'POST',headers:{'Content-Type':'application/json'},body});const value=await response.json().catch(()=>null);
        if(!response.ok){const code=typeof value?.code==='string'?value.code:'UnknownOutcome';if(['InvalidInput','MissingProductPrice','BusinessPrecondition','Unauthorized'].includes(code)){resolvePending(saved,saved.recordId);clearResolved(saved,saved.recordId);durable.current=null;workflow?.setUncertain(null);setNotice(code==='MissingProductPrice'?'قیمت فروش واحد کالا تنظیم نشده است.':`درخواست انجام نشد: ${code}`);return;}throw Error(code);}
        await recoverCreate(saved);
      }catch{if(durable.current){setUncertain(true);workflow?.setUncertain('direct');setNotice('نتیجه نامشخص است؛ نتیجه اصلی را بازیابی کنید.');}else setNotice('اطلاعات درخواست یا بازیابی معتبر نیست؛ فرمان ارسال نشد.');}finally{lock.current=false;setBusy(false);}return;
    }
    if(action==='recover' && durable.current){lock.current=true;setBusy(true);try{if(durable.current.operation==='DirectSalesCreate')await recoverCreate(durable.current);else await recoverMaintain(durable.current);}catch{setUncertain(true);workflow?.setUncertain('direct');setNotice('نتیجه اصلی قابل تأیید نیست.');}finally{lock.current=false;setBusy(false);}return;}
    if(action==='recover')return;
    if(!scope || !id || !version || !key || key.length>200 || !window.confirm('تغییر پیش‌نویس فروش تأیید شود؟'))return;
    lock.current=true;setBusy(true);
    try {
      const evidence:MaintenanceEvidence={id,version,action,relationship:action==='relationship'?relationship:null,lineId:action==='remove'?line:null,line:action==='put'?{id:line,product,amount,uom,price:null,currency:null}:null};
      const contextIdentity=await maintenanceFingerprint(evidence);const saved=registerPending({...scope,operation:'DirectSalesMaintain',target:id,key,expectedVersion:version,customerOrderId:source,action,submittedAt:new Date().toISOString(),contextIdentity});durable.current=saved;workflow?.setUncertain('direct');
      const body=JSON.stringify({expectedVersion:version,idempotencyKey:key,action,relationshipId:relationship,line:{lineId:line,productId:product,amount,uom,price:null,currency:null}});
      const response=await send(`/candidate/checkpoint/sales-orders/${encodeURIComponent(id)}/direct-maintenance`,{method:'POST',headers:{'Content-Type':'application/json'},body});const value=await response.json().catch(()=>null);
      if(!response.ok){const code=typeof value?.code==='string'?value.code:'UnknownOutcome';if(['InvalidInput','MissingProductPrice','BusinessPrecondition','Unauthorized','StaleConflict','NotFound'].includes(code)){resolvePending(saved,saved.recordId);clearResolved(saved,saved.recordId);durable.current=null;workflow?.setUncertain(null);setNotice(code==='MissingProductPrice'?'قیمت فروش واحد کالا تنظیم نشده است.':`درخواست انجام نشد: ${code}`);return;}throw Error(code);}
      await recoverMaintain(saved);
    }catch{if(durable.current){setUncertain(true);workflow?.setUncertain('direct');setNotice('نتیجه نامشخص است؛ نتیجه اصلی را بازیابی کنید.');}else setNotice('اطلاعات درخواست معتبر نیست؛ فرمان ارسال نشد.');}finally{lock.current=false;setBusy(false);}
  }
  async function recoverCreate(saved:StoredWorkflowPending){
    if(!scope || saved.companyId!==scope.companyId || saved.actorId!==scope.actorId || saved.operation!=='DirectSalesCreate')throw Error('Scope mismatch');
    const r=await send(`/candidate/checkpoint/sales-orders/direct/${encodeURIComponent(saved.target)}/recover-key`,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({idempotencyKey:saved.key})});const value=await r.json().catch(()=>null);const order=value?.order as Draft|undefined;
    if(!r.ok || !order || !order.id || !order.number || !order.version || order.sourceOrderId!==null || !Array.isArray(order.lines) || value.order.replayed!==true || await creationFingerprint(value.originalRequest)!==saved.contextIdentity)throw Error('Outcome mismatch');
    const current=await new OrderReadClient(send,scope.companyId).sales(order.id);const currentVersion=current.kind==='success' && current.value.facts.state==='Draft' && current.value.facts.source==null?current.value.version:undefined;
    resolvePending(saved,saved.recordId);clearResolved(saved,saved.recordId);durable.current=null;setDraft(order);setId(order.id);setVersion(currentVersion ?? '');if(currentVersion)onDraft(order.id,currentVersion);workflow?.update({customerId:undefined,customerVersion:undefined,salesId:order.id,salesVersion:currentVersion});setKey('');setUncertain(false);workflow?.setUncertain(null);setNotice(currentVersion?'نتیجه اصلی ایجاد بازیابی و نسخه جاری خوانده شد.':'نتیجه اصلی ایجاد بازیابی شد؛ نسخه جاری سفارش را پیش از فرمان بعدی دوباره بخوانید.');
  }
  async function recoverMaintain(saved:StoredWorkflowPending){
    if(!scope || saved.companyId!==scope.companyId || saved.actorId!==scope.actorId || saved.operation!=='DirectSalesMaintain')throw Error('Scope mismatch');
    const r=await send(`/candidate/checkpoint/sales-orders/${encodeURIComponent(saved.target)}/recover-direct-maintenance-key`,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({idempotencyKey:saved.key})});const value=await r.json().catch(()=>null);const order=value?.order as Draft|undefined;const original=value?.originalRequest as MaintenanceEvidence|undefined;
    if(!r.ok || !order || order.id!==saved.target || !order.number || !order.version || order.sourceOrderId!==null || !Array.isArray(order.lines) || value.order.replayed!==true || !original || original.version!==saved.expectedVersion || original.action!==saved.action || await maintenanceFingerprint(original)!==saved.contextIdentity)throw Error('Outcome mismatch');
    const current=await new OrderReadClient(send,scope.companyId).sales(order.id);const currentVersion=current.kind==='success' && current.value.facts.state==='Draft' && current.value.facts.source==null?current.value.version:undefined;
    resolvePending(saved,saved.recordId);clearResolved(saved,saved.recordId);durable.current=null;setDraft(order);setId(order.id);setVersion(currentVersion ?? '');if(currentVersion)onDraft(order.id,currentVersion);workflow?.update({customerId:undefined,customerVersion:undefined,salesId:order.id,salesVersion:currentVersion});setKey('');setUncertain(false);workflow?.setUncertain(null);setNotice(currentVersion?'نتیجه اصلی تغییر بازیابی و نسخه جاری خوانده شد.':'نتیجه اصلی تغییر بازیابی شد؛ نسخه جاری سفارش را پیش از فرمان بعدی دوباره بخوانید.');
  }
  if(!grants.has('direct-create') && !grants.has('direct-maintain'))return null;
  return <section dir="rtl" className="sales-workspace direct-sales" aria-label="سفارش فروش مستقیم"><header className="sales-workspace__heading"><div><span className="sales-workspace__eyebrow">پیش‌نویس فروش</span><h2>سفارش فروش مستقیم</h2><p>پیش‌نویس مستقل از سفارش مشتری ایجاد می‌شود؛ ثبت تعهد مرحله‌ای جداگانه است.</p></div></header><fieldset disabled={busy || uncertain}><legend>اطلاعات پیش‌نویس</legend>
    <div className="direct-sales__group"><h3>طرف سفارش و درخواست</h3>{scope && <RelationshipSelector send={send} companyId={scope.companyId} value={relationship} disabled={busy || uncertain} onSelect={setRelationship}/>}<div className="direct-sales__fields">{[['رابطه مشتری',relationship,setRelationship],['کلید درخواست',key,setKey]].map(([label,value,setter])=><label key={label as string}>{label as string}<input dir="ltr" value={value as string} onChange={e=>(setter as (v:string)=>void)(e.target.value)} /></label>)}</div></div>
    <div className="direct-sales__group"><h3>اطلاعات خط</h3><p>قیمت خطوط از اطلاعات پایهٔ کالا دریافت می‌شود. برای ایجاد پیش‌نویس، خط می‌تواند خالی بماند.</p>{scope && <><MasterReferenceSelector send={send} companyId={scope.companyId} type="Product" value={product} disabled={busy || uncertain} onSelect={id=>{if(id!==product)setUom('');setProduct(id);}}/><UnitReferenceSelector send={send} productId={product} value={uom} disabled={busy || uncertain} onSelect={setUom}/></>}<div className="direct-sales__fields">{[['شناسه خط',line,setLine],['شناسه کالا',product,setProduct],['مقدار',amount,setAmount],['واحد',uom,setUom]].map(([label,value,setter])=><label key={label as string}>{label as string}<input dir="ltr" value={value as string} onChange={e=>(setter as (v:string)=>void)(e.target.value)} /></label>)}</div></div>
    {grants.has('direct-create') && <button type="button" disabled={createBlocked} onClick={()=>void run('create')}>ایجاد پیش‌نویس مستقیم</button>}
    {grants.has('direct-maintain') && <details className="direct-sales__maintenance"><summary>ویرایش پیش‌نویس موجود</summary><p>یک پیش‌نویس مستقیم انتخاب کنید. نسخه جاری از خود سفارش خوانده می‌شود.</p>{grants.has('visibility-sales-orders') && <OrderReferenceSelector send={send} type="SalesOrder" onSelect={item=>void chooseDraft(item.objectId)} />}<div className="direct-sales__fields">{[['شناسه سفارش فروش',id,setId],['نسخه سفارش',version,setVersion]].map(([label,value,setter])=><label key={label as string}>{label as string}<input dir="ltr" value={value as string} onChange={e=>(setter as (v:string)=>void)(e.target.value)} /></label>)}</div><div className="direct-sales__actions"><button type="button" disabled={maintainBlocked} onClick={()=>void run('put')}>افزودن یا تغییر خط</button><button type="button" disabled={maintainBlocked} onClick={()=>void run('remove')}>حذف خط</button><button type="button" disabled={maintainBlocked} onClick={()=>void run('relationship')}>تغییر رابطه مشتری</button></div></details>}</fieldset>
    {uncertain && durable.current && <p role="alert">نتیجه درخواست نامشخص است. <bdi>{durable.current.businessNumber ?? durable.current.target}</bdi> <button id="direct-recovery" type="button" disabled={busy} onClick={()=>void run('recover')}>بازیابی نتیجه</button></p>}{notice && <p role="status">{notice}</p>}
    {captured.order && <PricingLines order={captured.order} evidence={captured.evidence}/>}
    {draft && <section><h3>پیش‌نویس مستقیم <bdi>{draft.number}</bdi></h3><p>شناسه: <bdi>{draft.id}</bdi> · نسخه: <bdi>{draft.version}</bdi></p><ul>{draft.lines.map(x=><li key={x.lineId}>خط <bdi>{x.lineId}</bdi> · کالا <bdi>{x.productId}</bdi> · مقدار <bdi>{x.quantity.amount} {x.quantity.uom}</bdi></li>)}</ul></section>}
  </section>;
}
