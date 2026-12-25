import {FinancialTotals,validQuote,type PricingQuote,type AcceptedPricing} from './AcceptancePricing';
import {useCallback,useEffect,useState} from 'react';
import {ActionReadiness,type ActionReadinessView} from './ActionReadiness';
import {BusinessQuantity} from './BusinessQuantity';
import {BusinessTime} from './BusinessTime';
import {ReferenceLookupError,ReferencePicker,type ReferencePage} from './CustomerOrderReferenceSelector';
import {OrderReadClient,type CustomerOrderFacts,type OrderReadRef,type OrderReadResult,type OrderView} from './order-read-client';

type Send=(path:string,init:RequestInit)=>Promise<Response>;
type OrderOption={reference:OrderReadRef;displayName:string};
type Approval={state:string;eligible:boolean;prerequisites:{prerequisite:string;state:string}[]};
type DerivationLink={exists:boolean;salesOrder:{id:string;number:string}|null};
type Evidence={
  customerName:string|null;
  relationshipActive:boolean|null;
  products:Map<string,string>;
  readiness:ActionReadinessView|null;
  approval:Approval|null;
  derivation:DerivationLink|null;
  stale:boolean;
  quote:PricingQuote|null;
};
type ReadState={id:string;companyId:string;revision:number;result:OrderReadResult<CustomerOrderFacts>;evidence?:Evidence};
type AcceptedResult={id:string;number:string;version:string;acceptance:{actorId:string;occurredAt:string};pricing?:AcceptedPricing|null};
const stateLabels={Open:'باز',Accepted:'پذیرفته‌شده',Rejected:'ردشده'};
const approvalLabels:Record<string,string>={NotRequired:'پیش‌نیاز تأیید تعریف نشده است',Satisfied:'تأیید برقرار است',
  Missing:'تأیید ثبت نشده است',Rejected:'تأیید رد شده است',Revoked:'تأیید لغو شده است',ContextStale:'تأیید مربوط به اطلاعات قبلی است',Unavailable:'وضعیت تأیید قابل بررسی نیست'};
export const orderReadErrors:Record<string,string>={Unauthorized:'برای خواندن سفارش وارد سامانه شوید.',Forbidden:'مجوز خواندن این سفارش را ندارید.',
  NotFound:'سفارشی با این مرجع یافت نشد.',InvalidInput:'شمارهٔ سفارش را کامل وارد کنید.',TechnicalFailure:'خواندن سفارش در دسترس نیست. دوباره تلاش کنید.'};

export async function optionalRead(send:Send,path:string,signal?:AbortSignal){
  try {
    const response=await send(path,{method:'GET',cache:'no-store',signal});
    return response.ok?await response.json():null;
  } catch {return null;}
}

export async function readProductNames(send:Send,companyId:string,productIds:string[],signal:AbortSignal) {
  const products=new Map<string,string>();
  const ids=[...new Set(productIds)];
  for(let i=0;i<ids.length && !signal.aborted;i+=8){
    await Promise.all(ids.slice(i,i+8).map(async product=>{
      const item=await optionalRead(send,`/candidate/reference/products/${encodeURIComponent(product)}`,signal);
      if(item?.reference?.companyId===companyId && item.reference.objectType==='Product' && item.reference.id===product &&
        typeof item.displayName==='string' && item.displayName.trim())products.set(product,item.displayName);
    }));
  }
  return products;
}

async function readEvidence(send:Send,order:OrderView<CustomerOrderFacts>,signal:AbortSignal,mode:'accept'|'derive'):Promise<Evidence>{
  const {companyId,id}=order.ref;
  const orderPath=encodeURIComponent(id);
  const relationship=order.facts.relationship.id;
  const checkAcceptance=mode==='accept' && order.facts.state==='Open';
  const [party,visibility,workflow,link,products,pricing]=await Promise.all([
    optionalRead(send,`/candidate/checkpoint/relationships/${encodeURIComponent(relationship)}/lifecycle`,signal),
    checkAcceptance?optionalRead(send,`/candidate/visibility/customer-orders/${orderPath}/acceptance-readiness`,signal):null,
    checkAcceptance?optionalRead(send,`/candidate/workflow/applicability/SAL-04/${orderPath}`,signal):null,
    mode==='derive' && order.facts.state==='Accepted'?optionalRead(send,`/candidate/customer-orders/${orderPath}/derived-sales-order`,signal):null,
    readProductNames(send,companyId,order.facts.lines.map(line=>line.productId),signal),
    checkAcceptance?optionalRead(send,`/candidate/checkpoint/customer-orders/${orderPath}/pricing`,signal):null
  ]);
  const matchingParty=party?.relationship?.companyId===companyId && party.relationship.id===relationship;
  const view=visibility?.readiness;
  const matchedReadiness=visibility?.companyId===companyId && view?.objectId===id && view.objectType==='CustomerOrder' &&
    view.action==='CustomerOrderAcceptance' && ['Unknown','Unavailable','Blocked','Unauthorized'].includes(view.state) &&
    typeof view.asOf==='string' && Array.isArray(view.blockers) && view.blockers.every((x:ActionReadinessView['blockers'][number])=>typeof x?.code==='string' && typeof x.correction==='string');
  const approval=workflow?.value;
  const matchedApproval=approval?.action==='SAL-04' && approval.target===id && typeof approval.eligible==='boolean' &&
    typeof approval.state==='string' && Array.isArray(approval.prerequisites) &&
    approval.prerequisites.every((x:Approval['prerequisites'][number])=>typeof x?.prerequisite==='string' && typeof x.state==='string');
  const matchedLink=link?.companyId===companyId && link.sourceOrderId===id && typeof link.exists==='boolean' &&
    (link.salesOrder===null || (link.exists && typeof link.salesOrder?.id==='string' && !!link.salesOrder.id &&
      typeof link.salesOrder.number==='string' && !!link.salesOrder.number.trim()));
  return {
    quote:validQuote(pricing,order),products,customerName:matchingParty && typeof party.displayName==='string'?party.displayName.trim() || null:null,
    relationshipActive:matchingParty && ['Active','Inactive'].includes(party.relationship.state) && typeof party.acceptOrder==='boolean'?party.acceptOrder:null,
    readiness:matchedReadiness && visibility.version===order.version?view:null,
    approval:matchedApproval && approval.version===order.version?approval:null,
    derivation:matchedLink && link.version===order.version?link:null,
    stale:!!((matchedReadiness && visibility.version!==order.version) || (matchedApproval && approval.version!==order.version) ||
      (matchedLink && link.version!==order.version))
  };
}

export function useCustomerOrderAcceptance(send:Send|undefined,companyId:string|undefined,id:string|undefined,revision:number,mode:'accept'|'derive'='accept') {
  const [state,setState]=useState<ReadState|null>(null);
  useEffect(()=>{
    if(!send || !companyId || !id)return;
    const controller=new AbortController();
    const key={id,companyId,revision};
    setState(null);
    void (async()=>{
      const result=await new OrderReadClient(send,companyId).customer(id,controller.signal);
      if(controller.signal.aborted)return;
      setState({...key,result});
      if(result.kind==='success'){
        const evidence=await readEvidence(send,result.value,controller.signal,mode);
        if(!controller.signal.aborted)setState({...key,result,evidence});
      }
    })().catch(()=>{
      if(!controller.signal.aborted)setState({...key,result:{kind:'failure',code:'TechnicalFailure'}});
    });
    return ()=>controller.abort();
  },[send,companyId,id,revision,mode]);
  const current=state?.id===id && state?.companyId===companyId && state?.revision===revision?state:null;
  const order=current?.result.kind==='success'?current.result.value:null;
  const evidence=current?.evidence;
  const advisoryBlock=evidence?.readiness && (
    ['Blocked','Unauthorized'].includes(evidence.readiness.state) ||
    evidence.readiness.blockers.some(x=>['CustomerOrderNotOpen','NoCustomerLines','RelationshipUnavailableOrInactive','ProductUnavailable','ApprovalPrerequisite','Unauthorized'].includes(x.code))
  );
  const eligible=!!order && order.facts.state==='Open' && order.facts.lines.length>0 && !!evidence &&
    !evidence.stale && !advisoryBlock && evidence.relationshipActive!==false && evidence.approval?.eligible!==false;
  return {order,evidence,eligible,busy:!!id && (!current || !!order && !evidence),
    error:current?.result.kind==='failure'?orderReadErrors[current.result.code]:''};
}

export function CustomerAcceptanceSelector({send,companyId,canBrowse,order,onSelect,disabled,mode='accept'}:{
  send:Send;companyId:string;canBrowse:boolean;order:OrderView<CustomerOrderFacts>|null;
  onSelect:(ref:OrderReadRef|null)=>void;disabled:boolean;mode?:'accept'|'derive';
}) {
  const load=useCallback(async(search:string,cursor:string|null,signal:AbortSignal):Promise<ReferencePage<OrderOption>>=>{
    if(search){
      const number=search.replace(/[۰-۹٠-٩]/g,d=>String(d.charCodeAt(0)%16));
      const found=await new OrderReadClient(send,companyId).customerByNumber(number,signal);
      if(found.kind==='success'){
        if(mode==='derive' && found.value.facts.state!=='Accepted')throw new ReferenceLookupError('سفارش مبدأ باید پذیرفته‌شده باشد.');
        return {items:[{reference:found.value.ref,displayName:found.value.facts.businessNumber}],nextCursor:null};
      }
      if(found.code==='NotFound')return {items:[],nextCursor:null};
      throw new ReferenceLookupError(orderReadErrors[found.code]);
    }
    if(!canBrowse)return {items:[],nextCursor:null};
    const params=new URLSearchParams({kind:mode==='derive'?'accepted':'undecided',limit:'25'});
    if(cursor)params.set('cursor',cursor);
    const response=await send(`/candidate/visibility/sales-attention?${params}`,{method:'GET',cache:'no-store',signal});
    if(response.status===401 || response.status===403)throw new ReferenceLookupError('مجوز مرور این فهرست را ندارید.');
    if(!response.ok)throw Error();
    const data=await response.json();
    if(!Array.isArray(data?.items) || data.items.length>25 || typeof data.hasMore!=='boolean' ||
      data.items.some((x:{objectType:string;objectId:string;businessNumber:string;stage:string})=>x?.objectType!=='CustomerOrder' ||
        typeof x.objectId!=='string' || !x.objectId || typeof x.businessNumber!=='string' || !x.businessNumber.trim() || x.stage!==(mode==='derive'?'Accepted':'Open')))throw Error();
    return {nextCursor:data.hasMore?data.nextCursor:null,items:data.items.map((row:{objectId:string;businessNumber:string})=>({
      reference:{companyId,objectType:'CustomerOrder',id:row.objectId},displayName:row.businessNumber
    }))};
  },[canBrowse,companyId,send,mode]);
  return <ReferencePicker label="سفارش مشتری" searchLabel="جست‌وجو با شمارهٔ کامل سفارش" placeholder="شمارهٔ کامل، مانند CO-000001"
    help={canBrowse?(mode==='derive'?'شمارهٔ کامل را وارد کنید یا سفارش‌های پذیرفته‌شدهٔ فهرست پیگیری را مرور کنید.':'شمارهٔ کامل را وارد کنید یا سفارش‌های باز را صفحه‌به‌صفحه مرور کنید.'):'برای یافتن سفارش، شمارهٔ کامل آن را وارد کنید.'}
    noResults="سفارشی با این شماره یافت نشد." fallback="شماره در دسترس نیست" load={load}
    value={order?{reference:order.ref,displayName:order.facts.businessNumber}:null}
    disabled={disabled} onSelect={item=>onSelect(item?.reference ?? null)}/>;
}

export function CustomerAcceptanceSummary({order,evidence}:{order:OrderView<CustomerOrderFacts>;evidence?:Evidence}){
  const prices=evidence?.quote?.lines ?? order.facts.pricing?.lines;
  const showPricing=order.facts.state==='Open' || !!order.facts.pricing;
  return <>
    <dl className="order-create-summary">
      <dt>شمارهٔ سفارش</dt><dd><bdi>{order.facts.businessNumber}</bdi></dd>
      <dt>مشتری</dt><dd>{evidence?evidence.customerName ?? 'نام مشتری در دسترس نیست':'در حال خواندن نام مشتری…'}</dd>
      <dt>وضعیت سفارش</dt><dd>{stateLabels[order.facts.state]}</dd>
      <dt>توضیحات</dt><dd className="order-notes">{order.facts.notes ?? "—"}</dd>
    </dl>
    {order.facts.lines.length===0?<p>سفارش هیچ قلمی ندارد.</p>:<div className="acceptance-lines"><table>
      <thead><tr><th scope="col">کالا</th><th scope="col">مقدار</th><th scope="col">واحد اندازه‌گیری</th>{showPricing && <><th>قیمت فروش واحد (ریال)</th><th>مبلغ ردیف (ریال)</th></>}</tr></thead>
      <tbody>{order.facts.lines.map(line=><tr key={line.lineId}>
        <td>{evidence?evidence.quote?.lines.find(l=>l.lineId===line.lineId)?.productName ?? evidence.products.get(line.productId) ?? 'نام کالا در دسترس نیست':'در حال خواندن نام کالا…'}</td>
        <td><BusinessQuantity value={line.quantity.amount}/></td>
        <td>{line.quantity.uom==='EA'?'عدد':<bdi>{line.quantity.uom}</bdi>}</td>
        {showPricing && <><td><bdi>{prices?.find(p=>p.lineId===line.lineId)?.unitPrice ?? '—'}</bdi></td><td><bdi>{prices?.find(p=>p.lineId===line.lineId)?.lineAmount ?? '—'}</bdi></td></>}
      </tr>)}</tbody>
    </table></div>}
    {order.facts.pricing && <FinancialTotals gross={order.facts.pricing.grossTotal} discount={order.facts.pricing.discount} net={order.facts.pricing.netTotal}/>}
  </>;
}

export function CustomerAcceptanceConditions({order,evidence,allowed,hasPending=false}:{order:OrderView<CustomerOrderFacts>;evidence?:Evidence;allowed:boolean;hasPending?:boolean}){
  const approval=evidence?.approval;
  return <>
    <ul className="acceptance-conditions">
      <li>{order.facts.state==='Open'?'سفارش در وضعیت باز است.':'پذیرش فقط برای سفارش باز امکان‌پذیر است.'}</li>
      <li>{order.facts.lines.length?'سفارش دارای اقلام است. اعتبار کامل اقلام هنگام ثبت بررسی می‌شود.':'برای پذیرش، سفارش باید دست‌کم یک قلم داشته باشد.'}</li>
      <li>{evidence?.relationshipActive===true?'رابطهٔ مشتری فعال است.':evidence?.relationshipActive===false?'رابطهٔ مشتری برای پذیرش فعال نیست.':
        evidence?'وضعیت فعال بودن رابطهٔ مشتری قابل بررسی نیست.':'در حال بررسی رابطهٔ مشتری…'}</li>
      <li>{allowed?'مجوز اقدام پذیرش در دسترس است.':'مجوز اقدام پذیرش در دسترس نیست.'}</li>
      {hasPending && <li>درخواست پذیرش این سفارش نیازمند بازیابی است.</li>}
    </ul>
    {order.facts.state==='Open' && <>
      {evidence?.readiness?<ActionReadiness value={evidence.readiness}/>:<p>{evidence?'بررسی آمادگی پذیرش در دسترس نیست.':'در حال خواندن آمادگی پذیرش…'}</p>}
      <div className="acceptance-approval"><h5>پیش‌نیازهای تأیید</h5>
        <p>{approval?approvalLabels[approval.state] ?? 'وضعیت تأیید قابل بررسی نیست.':evidence?'وضعیت پیش‌نیازهای تأیید در دسترس نیست.':'در حال خواندن پیش‌نیازهای تأیید…'}</p>
        {!!approval?.prerequisites.length && <ul>{approval.prerequisites.map(item=><li key={item.prerequisite}>
          <bdi>{item.prerequisite}</bdi> · {approvalLabels[item.state] ?? 'قابل بررسی نیست'}
        </li>)}</ul>}
      </div>
      {evidence?.stale && <p role="alert">اطلاعات سفارش هنگام بررسی تغییر کرد. سفارش را دوباره بخوانید.</p>}
    </>}
  </>;
}

export function readAcceptedResult(value:Record<string,unknown>,target:string,actor:string):AcceptedResult|null {
  const acceptance=value.acceptance as AcceptedResult['acceptance']|undefined;
  if(value.id!==target || typeof value.number!=='string' || !value.number.trim() || typeof value.version!=='string' || !value.version.trim() ||
    acceptance?.actorId!==actor || typeof acceptance.occurredAt!=='string' || !Number.isFinite(Date.parse(acceptance.occurredAt)))return null;
  return {id:target,number:value.number,version:value.version,acceptance,pricing:value.pricing as AcceptedPricing|null|undefined};
}

export function CustomerAcceptanceResult({value}:{value:AcceptedResult}){
  return <div className="journey-result" role="status">
    <strong>پذیرش سفارش ثبت شد.</strong>
    <dl className="order-create-summary">
      <dt>شمارهٔ سفارش</dt><dd><bdi>{value.number}</bdi></dd>
      <dt>وضعیت سفارش</dt><dd>پذیرفته‌شده</dd>
      <dt>ثبت‌کنندهٔ پذیرش</dt><dd><bdi>{value.acceptance.actorId}</bdi></dd>
      <dt>زمان پذیرش</dt><dd><BusinessTime value={value.acceptance.occurredAt}/></dd>
    </dl>
    {value.pricing && <FinancialTotals gross={value.pricing.grossTotal} discount={value.pricing.discount} net={value.pricing.netTotal}/>}
  </div>;
}
