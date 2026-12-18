import {useEffect,useState} from 'react';
import {ActionReadiness,type ActionReadinessView} from './ActionReadiness';
import {BusinessQuantity} from './BusinessQuantity';
import {BusinessTime} from './BusinessTime';
import {optionalRead} from './CustomerOrderAcceptance';
import {Money,type SalesReadEvidence} from './SalesOrderPricing';
import type {OrderView,SalesOrderFacts} from './order-read-client';
import {canonicalMoney,lineAmount,savedMoney,sumLineAmounts} from './sales-money';

type Send=(path:string,init:RequestInit)=>Promise<Response>;
type Order=OrderView<SalesOrderFacts>;
type Approval={state:string;eligible:boolean;prerequisites:{prerequisite:string;state:string}[]};
type Checks={order:Order;readiness:ActionReadinessView|null;approval:Approval|null;stale:boolean};
type Fact=NonNullable<SalesOrderFacts['commitment']>;
type Snapshot={actorId:string;occurredAt:string;party:{kind:'Company'|'Person';id:string};lines:Fact['lines']};
export type CommitmentOutcome={id:string;number:string;version:string;sourceOrderId:string|null;commitment:Snapshot};
const approvalLabels:Record<string,string>={NotRequired:'پیش‌نیاز تأیید تعریف نشده است.',Satisfied:'پیش‌نیاز تأیید برقرار است.',
  Missing:'تأیید ثبت نشده است.',Rejected:'تأیید رد شده است.',Revoked:'تأیید لغو شده است.',ContextStale:'تأیید مربوط به اطلاعات قبلی است.',Unavailable:'وضعیت تأیید قابل بررسی نیست.'};
const states={Draft:'پیش‌نویس',Committed:'متعهدشده',Cancelled:'لغوشده',Closed:'بسته‌شده'};

export function useCommitmentChecks(send:Send|undefined,order:Order|null){
  const [checks,setChecks]=useState<Checks|null>(null);
  useEffect(()=>{
    if(!send || order?.facts.state!=='Draft')return;
    const abort=new AbortController();
    const target=encodeURIComponent(order.ref.id);
    void Promise.all([
      optionalRead(send,`/candidate/visibility/sales-orders/${target}/commitment-readiness`,abort.signal),
      optionalRead(send,`/candidate/workflow/applicability/SAL-10/${target}`,abort.signal)
    ]).then(([data,workflow])=>{
      if(abort.signal.aborted)return;
      const readiness=data?.readiness;
      const validReadiness=data?.companyId===order.ref.companyId && readiness?.objectType==='SalesOrder' && readiness.objectId===order.ref.id &&
        readiness.action==='SalesCommitment' && ['Unknown','Unavailable','Blocked','Unauthorized','Ready'].includes(readiness.state) &&
        typeof readiness.asOf==='string' && Array.isArray(readiness.blockers) &&
        readiness.blockers.every((x:ActionReadinessView['blockers'][number])=>typeof x?.code==='string' && typeof x.correction==='string');
      const approval=workflow?.value;
      const validApproval=approval?.action==='SAL-10' && approval?.target===order.ref.id && typeof approval.eligible==='boolean' &&
        typeof approval.state==='string' && Array.isArray(approval.prerequisites) &&
        approval.prerequisites.every((x:Approval['prerequisites'][number])=>typeof x?.prerequisite==='string' && typeof x.state==='string');
      setChecks({order,
        readiness:validReadiness && data.version===order.version?readiness:null,
        approval:validApproval && approval.version===order.version?approval:null,
        stale:!!((validReadiness && data.version!==order.version) || (validApproval && approval.version!==order.version))
      });
    });
    return ()=>abort.abort();
  },[send,order]);
  return checks?.order===order?checks:null;
}

export function commitmentConditions(order:Order|null,evidence:SalesReadEvidence|undefined,checks:Checks|null) {
  const lines=order?.facts.lines ?? [];
  const missing=lines.some(line=>!savedMoney(line.price));
  const mixed=new Set(lines.flatMap(line=>{const price=savedMoney(line.price);return price?[price.currency]:[];})).size>1;
  const readiness=checks?.readiness;
  const blocked=readiness && (['Unauthorized','Blocked'].includes(readiness.state) ||
    readiness.blockers.some(item=>!['AdditionalValidationRequired','OwnerEvidenceUnavailable','ApprovalEvidenceUnavailable'].includes(item.code)));
  return {missing,mixed,eligible:order?.facts.state==='Draft' && lines.length>0 && !missing && !mixed &&
    !!evidence && evidence.relationshipActive!==false && !!checks && !checks.stale && !blocked && checks.approval?.eligible!==false};
}

export function CommitmentConditions({order,evidence,checks,allowed,onPricing,onApproval}:{
  order:Order;evidence?:SalesReadEvidence;checks:Checks|null;allowed:boolean;onPricing?:()=>void;onApproval?:()=>void;
}) {
  const {missing,mixed}=commitmentConditions(order,evidence,checks);
  const approval=checks?.approval;
  return <>
    <ul className="acceptance-conditions">
      <li>{order.facts.state==='Draft'?'سفارش در وضعیت پیش‌نویس است.':'ثبت تعهد فقط برای پیش‌نویس امکان‌پذیر است.'}</li>
      <li>{order.facts.lines.length?'سفارش دارای اقلام است. اعتبار کالا، مقدار و واحد هنگام ثبت دوباره بررسی می‌شود.':'سفارش فروش هیچ قلمی ندارد.'}</li>
      {missing && <li>برای همهٔ اقلام قیمت و ارز معتبر ثبت نشده است.</li>}
      {mixed && <li>ثبت تعهد به یک ارز مشترک برای همهٔ اقلام نیاز دارد.</li>}
      <li>{evidence?.relationshipActive===true?'رابطهٔ مشتری فعال است.':evidence?.relationshipActive===false?'رابطهٔ مشتری غیرفعال است.':
        evidence?'فعال بودن رابطهٔ مشتری قابل بررسی نیست.':'در حال بررسی رابطهٔ مشتری…'}</li>
      <li>{allowed?'مجوز اقدام ثبت تعهد در دسترس است.':'مجوز اقدام ثبت تعهد در دسترس نیست.'}</li>
    </ul>
    {order.facts.state==='Draft' && <>
      {checks?.readiness?<ActionReadiness value={checks.readiness}/>:<p>{checks?'بررسی آمادگی تعهد در دسترس نیست.':'در حال خواندن آمادگی تعهد…'}</p>}
      <div className="acceptance-approval"><h5>پیش‌نیازهای تأیید</h5>
        <p>{approval?approvalLabels[approval.state] ?? 'وضعیت تأیید قابل بررسی نیست.':checks?'وضعیت پیش‌نیازهای تأیید در دسترس نیست.':'در حال خواندن پیش‌نیازهای تأیید…'}</p>
        {!!approval?.prerequisites.length && <ul>{approval.prerequisites.map(item=><li key={item.prerequisite}>
          <bdi>{item.prerequisite}</bdi> · {approvalLabels[item.state] ?? 'قابل بررسی نیست'}
        </li>)}</ul>}
        {approval?.eligible===false && onApproval && <button type="button" onClick={onApproval}>رفتن به بررسی تأییدها</button>}
      </div>
      {(missing || mixed) && onPricing && <button type="button" onClick={onPricing}>رفتن به قیمت‌گذاری این سفارش</button>}
      {checks?.stale && <p role="alert">نسخهٔ سفارش هنگام بررسی تغییر کرد. سفارش و شرایط آن را دوباره بخوانید.</p>}
      {!checks?.readiness && <p className="hint">اعتبارسنجی نهایی شرایط در زمان ثبت تعهد انجام می‌شود.</p>}
    </>}
  </>;
}

export function CommitmentEffects(){
  return <ul className="acceptance-conditions">
    <li>تمام اقلام پیش‌نویس با هم به تعهد مؤثر فروش تبدیل می‌شوند و وضعیت سفارش به «متعهدشده» تغییر می‌کند.</li>
    <li>اطلاعات مشتری، کالا، مقدار، واحد، قیمت و ارز در سابقهٔ تعهد ثبت می‌شوند. ویرایش عادی اطلاعات ثبت‌شدهٔ تعهد ممکن نیست.</li>
    <li>سفارش می‌تواند مبنای برنامه‌ریزی اجرا باشد. ایجاد اجرا، رزرو، کسر موجودی، ارسال، تحویل و صدور سند تحویل اقدام‌های جداگانه‌اند.</li>
  </ul>;
}

export function readCommitment(value:Record<string,unknown>,target:string,actor:string,reviewed?:Order):CommitmentOutcome|null {
  const snapshot=value.commitment as Snapshot|undefined;
  if(value.id!==target || typeof value.number!=='string' || !value.number.trim() || typeof value.version!=='string' || !value.version.trim() ||
    (value.sourceOrderId!=null && (typeof value.sourceOrderId!=='string' || !value.sourceOrderId.trim())) ||
    !snapshot || snapshot.actorId!==actor || typeof snapshot.occurredAt!=='string' || !Number.isFinite(Date.parse(snapshot.occurredAt)) ||
    !snapshot.party || !['Person','Company'].includes(snapshot.party.kind) || typeof snapshot.party.id!=='string' || !snapshot.party.id ||
    !Array.isArray(snapshot.lines) || !snapshot.lines.length)return null;
  const source=value.sourceOrderId as string|null|undefined;
  const lines=snapshot.lines;
  if(lines.some(line=>!line || typeof line.lineId!=='string' || !line.lineId || typeof line.productId!=='string' || !line.productId ||
    !['Good','Service'].includes(line.productKind) || (source?typeof line.sourceLineId!=='string' || !line.sourceLineId:line.sourceLineId!=null) ||
    typeof line.quantity?.amount!=='string' || !/^\d+(?:\.\d+)?$/.test(line.quantity.amount) || !/[1-9]/.test(line.quantity.amount) ||
    typeof line.quantity.uom!=='string' || !line.quantity.uom || !savedMoney(line.price)) ||
    new Set(lines.map(line=>line.lineId)).size!==lines.length ||
    (source && new Set(lines.map(line=>line.sourceLineId)).size!==lines.length) ||
    new Set(lines.map(line=>line.price.currency)).size!==1)return null;
  if(reviewed){
    const draft=new Map(reviewed.facts.lines.map(line=>[line.lineId,line]));
    if(reviewed.facts.businessNumber!==value.number || (reviewed.facts.source?.id ?? null)!==(source ?? null) || draft.size!==lines.length ||
      lines.some(line=>{
        const previous=draft.get(line.lineId);
        return !previous || (previous.sourceLineId ?? null)!==(line.sourceLineId ?? null) || previous.productId!==line.productId ||
          previous.quantity.uom!==line.quantity.uom || canonicalMoney(previous.quantity.amount)!==canonicalMoney(line.quantity.amount) ||
          previous.price?.currency!==line.price.currency || savedMoney(previous.price)?.amount!==savedMoney(line.price)?.amount;
      }))return null;
  }
  return {id:target,number:value.number,version:value.version,sourceOrderId:source ?? null,commitment:snapshot};
}

export function CommitmentResult({value,current,evidence,recovered}:{value:CommitmentOutcome;current:Order|null;evidence?:SalesReadEvidence;recovered:boolean}) {
  const snapshot=value.commitment;
  return <div className="journey-result" role="status">
    <strong>تعهد فروش با موفقیت ثبت شد.</strong>
    <dl className="order-create-summary">
      <dt>شمارهٔ سفارش فروش</dt><dd><bdi>{value.number}</bdi></dd>
      {value.sourceOrderId && <><dt>سفارش مشتری مبدأ</dt><dd>{current?.facts.source?.id===value.sourceOrderId && evidence?.sourceNumber?
        <bdi>{evidence.sourceNumber}</bdi>:'شمارهٔ مبدأ در دسترس نیست'}</dd></>}
      <dt>وضعیت هنگام ثبت</dt><dd>متعهدشده</dd>
      {recovered && <><dt>وضعیت جاری سفارش</dt><dd>{current?states[current.facts.state]:'در دسترس نیست'}</dd></>}
      <dt>مشتری در اطلاعات جاری</dt><dd>{evidence?.customerName ?? 'نام جاری در دسترس نیست'}</dd>
      <dt>طرف ثبت‌شده در تعهد</dt><dd>{snapshot.party.kind==='Company'?'شرکت':'شخص'} · <bdi>{snapshot.party.id}</bdi></dd>
      <dt>ثبت‌کنندهٔ تعهد</dt><dd><bdi>{snapshot.actorId}</bdi></dd>
      <dt>زمان ثبت</dt><dd><BusinessTime value={snapshot.occurredAt}/></dd>
    </dl>
    <h4>اقلام ثبت‌شده در سابقهٔ تعهد</h4>
    <p>سابقهٔ تعهد شناسه و نوع کالا را ثبت می‌کند. نام‌های نمایش‌داده‌شده از اطلاعات جاری خوانده شده‌اند.</p>
    <div className="acceptance-lines"><table>
      <thead><tr><th scope="col">ردیف و کالا</th><th scope="col">مقدار و واحد</th><th scope="col">قیمت واحد ثبت‌شده</th><th scope="col">مبلغ ردیف (محاسبه‌شده)</th></tr></thead>
      <tbody>{snapshot.lines.map((line,index)=><tr key={line.lineId}>
        <th scope="row">{(index+1).toLocaleString('fa-IR')} · {line.productKind==='Good'?'کالا':'خدمت'} <bdi>{line.productId}</bdi>
          {evidence?.products.has(line.productId) && <small> · نام جاری {evidence.products.get(line.productId)}</small>}</th>
        <td><BusinessQuantity value={line.quantity.amount}/> {line.quantity.uom==='EA'?'عدد':<bdi>{line.quantity.uom}</bdi>}</td>
        <td><Money {...line.price}/></td>
        <td><Money amount={lineAmount(line.quantity.amount,line.price.amount)} currency={line.price.currency}/></td>
      </tr>)}</tbody>
    </table></div>
    <p>مبلغ کل محاسبه‌شدهٔ تعهد <Money amount={sumLineAmounts(snapshot.lines.map(line=>lineAmount(line.quantity.amount,line.price.amount)))} currency={snapshot.lines[0].price.currency}/></p>
  </div>;
}
