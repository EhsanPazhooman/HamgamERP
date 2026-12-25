import {BusinessQuantity} from './BusinessQuantity';
import {canonicalMoney,inputMoney,lineAmount,sumLineAmounts} from './sales-money';
import type {CustomerOrderFacts,OrderView} from './order-read-client';

export type ReviewPricing={lines:{lineId:string;unitPrice:string}[];discount:string};
export type PricingQuote={companyId:string;orderId:string;version:string;currency:'IRR';grossTotal:string|null;lines:{lineId:string;productId:string;productName:string|null;quantity:string;uom:string;unitPrice:string|null;lineAmount:string|null}[]};
export type AcceptedPricing={lines:{lineId:string;unitPrice:string;lineAmount:string}[];grossTotal:string;discount:string;netTotal:string;currency:'IRR'};
export function validQuote(value:unknown,order:OrderView<CustomerOrderFacts>):PricingQuote|null {
  const q=value as PricingQuote|null;
  if(!q || q.companyId!==order.ref.companyId || q.orderId!==order.ref.id || q.version!==order.version || q.currency!=='IRR' || !Array.isArray(q.lines) || q.lines.length!==order.facts.lines.length || new Set(q.lines.map(l=>l.lineId)).size!==q.lines.length)return null;
  for(const l of q.lines){
    const source=order.facts.lines.find(x=>x.lineId===l.lineId);
    if(!source || source.productId!==l.productId || canonicalMoney(source.quantity.amount)!==l.quantity || source.quantity.uom!==l.uom)return null;
    if(l.unitPrice===null){if(l.lineAmount!==null)return null;continue;}
    if(typeof l.unitPrice!=='string' || canonicalMoney(l.unitPrice)!==l.unitPrice || l.unitPrice==='0' || l.unitPrice.startsWith('-') || l.lineAmount!==lineAmount(l.quantity,l.unitPrice))return null;
  }
  const gross=q.lines.length && q.lines.every(l=>l.lineAmount!==null)?sumLineAmounts(q.lines.map(l=>l.lineAmount!)):null;
  return q.grossTotal===gross?q:null;
}
export function reviewedPricing(quote:PricingQuote|null|undefined,enabled:boolean,input:string):ReviewPricing|null {
  if(!quote || quote.grossTotal===null || quote.lines.some(l=>l.unitPrice===null))return null;
  const discount=enabled?inputMoney(input):'0';
  if(discount===null || discount.startsWith('-') || netAmount(quote.grossTotal,discount).startsWith('-'))return null;
  return {lines:quote.lines.map(l=>({lineId:l.lineId,unitPrice:l.unitPrice!})),discount};
}
export const netAmount=(gross:string,discount:string)=>sumLineAmounts([gross,discount==='0'?'0':'-'+discount]);
export function matchesAcceptedPricing(value:unknown,request:ReviewPricing|undefined):boolean {
  if(!request)return true;
  const actual=value as AcceptedPricing|null;
  return !!actual && actual.currency==='IRR' && actual.discount===request.discount && Array.isArray(actual.lines) && actual.lines.length===request.lines.length && request.lines.every(l=>actual.lines.some(a=>a.lineId===l.lineId && a.unitPrice===l.unitPrice)) && typeof actual.grossTotal==='string' && typeof actual.netTotal==='string' && actual.netTotal===netAmount(actual.grossTotal,actual.discount);
}
export function FinancialTotals({gross,discount,net}:{gross:string|null;discount:string|null;net:string|null}){
  const money=(value:string|null)=>value===null?'—':<><BusinessQuantity value={value}/> ریال</>;
  return <dl className="order-create-summary"><dt>مبلغ ناخالص سفارش</dt><dd>{money(gross)}</dd><dt>تخفیف سفارش</dt><dd>{money(discount)}</dd><dt>مبلغ نهایی سفارش</dt><dd>{money(net)}</dd></dl>;
}
export function AcceptanceDiscount({quote,enabled,input,disabled,onToggle,onInput}:{quote:PricingQuote|null|undefined;enabled:boolean;input:string;disabled:boolean;onToggle:(value:boolean)=>void;onInput:(value:string)=>void}){
  const reviewed=reviewedPricing(quote,enabled,input);
  return <>
    <label className="check"><input type="checkbox" checked={enabled} disabled={disabled} onChange={e=>onToggle(e.target.checked)}/> آیا قصد اضافه کردن تخفیف به سفارش موجود را دارید؟</label>
    {enabled && <label>مبلغ تخفیف (ریال)<input dir="ltr" inputMode="decimal" value={input} disabled={disabled} onChange={e=>onInput(e.target.value)}/></label>}
    {!quote && <p role="status">قیمت‌ها قابل بررسی نیستند.</p>}
    {quote?.grossTotal===null && <p role="alert">قیمت معتبر برای همه کالاها لازم است.</p>}
    {enabled && quote?.grossTotal!=null && !reviewed && <p role="alert">مبلغ تخفیف باید نامنفی و حداکثر برابر مبلغ ناخالص باشد.</p>}
    <FinancialTotals gross={quote?.grossTotal??null} discount={reviewed?.discount??null} net={reviewed && quote?.grossTotal!=null?netAmount(quote.grossTotal,reviewed.discount):null}/>
  </>;
}
