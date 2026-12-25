import {CustomerAcceptanceSummary,useCustomerOrderAcceptance} from './CustomerOrderAcceptance';
import type {CustomerOrderFacts,OrderView} from './order-read-client';
import {recoveryDecimal} from './workflow';

type Source=NonNullable<ReturnType<typeof useCustomerOrderAcceptance>['order']>;
type Evidence=ReturnType<typeof useCustomerOrderAcceptance>['evidence'];
type DerivedLine={lineId:string;sourceLineId:string;productId:string;quantity:{amount:string;uom:string}};
export type DerivedSalesOutcome={id:string;number:string;version:string;sourceOrderId:string;lines:DerivedLine[]};

export function matchesDerivedScope(lines:DerivedLine[],source:OrderView<CustomerOrderFacts>):boolean {
  const accepted=new Map(source.facts.lines.map(line=>[line.lineId,line]));
  return lines.length===accepted.size && lines.every(line=>{
    const original=accepted.get(line.sourceLineId);
    return !!original && line.productId===original.productId && line.quantity.uom===original.quantity.uom &&
      recoveryDecimal(line.quantity.amount)===recoveryDecimal(original.quantity.amount);
  });
}

export function DerivationConditions({source,evidence,allowed,onOpenSales}:{source:Source;evidence:Evidence;allowed:boolean;onOpenSales?:(id:string)=>void}) {
  const linked=evidence?.derivation;
  return <ul className="acceptance-conditions">
    <li>{source.facts.state==='Accepted'?'سفارش مبدأ پذیرفته شده است.':'سفارش مبدأ باید پذیرفته‌شده باشد.'}</li>
    {!source.facts.lines.length && <li>سفارش مبدأ هیچ قلمی ندارد.</li>}
    <li>{allowed?'مجوز ایجاد سفارش فروش در دسترس است.':'مجوز ایجاد سفارش فروش در دسترس نیست.'}</li>
    {source.facts.state==='Accepted' && <li>{linked?.exists ? <>
      سفارش فروش برای این مبدأ قبلاً ایجاد شده است. {linked.salesOrder && <bdi>{linked.salesOrder.number}</bdi>}
      {linked.salesOrder && onOpenSales && <> <button type="button" onClick={()=>onOpenSales(linked.salesOrder!.id)}>مشاهدهٔ سفارش فروش موجود</button></>}
    </> : linked ? 'برای این مبدأ هنوز سفارش فروش ثبت نشده است.' : evidence?.stale ?
      'نسخهٔ مبدأ تغییر کرده است. سفارش را دوباره بخوانید.' : evidence ?
      'وجود سفارش فروش قبلی قابل بررسی نیست. سفارش را دوباره بخوانید.' : 'در حال بررسی سفارش فروش مرتبط…'}</li>}
  </ul>;
}

export function DerivationReview({source,evidence}:{source:Source;evidence:Evidence}) {
  return <>
    <CustomerAcceptanceSummary order={source} evidence={evidence}/>
    <p>همهٔ اقلام پذیرفته‌شده با پیوند به خطوط مبدأ به یک سفارش فروش پیش‌نویس منتقل می‌شوند. سفارش مشتری در وضعیت پذیرفته‌شده می‌ماند.</p>
    <p>{source.facts.pricing?"قیمت واحد و تخفیف ثبت‌شده در پذیرش بدون تغییر منتقل می‌شود.":"قیمت فروش واحد کالا هنگام ایجاد خط ثبت می‌شود."} تعهد فروش، رزرو و کسر موجودی به‌صورت خودکار انجام نمی‌شوند.</p>
  </>;
}

export function DerivationResult({value,source,evidence}:{value:DerivedSalesOutcome;source:Source;evidence:Evidence}) {
  return <div className="journey-result" role="status">
    <strong>سفارش فروش با موفقیت ایجاد شد.</strong>
    <dl className="order-create-summary">
      <dt>شمارهٔ سفارش فروش</dt><dd><bdi>{value.number}</bdi></dd>
      <dt>وضعیت هنگام ایجاد</dt><dd>پیش‌نویس</dd>
    </dl>
    <h4>سفارش مشتری مبدأ و اقلام انتقال‌یافته</h4>
    <CustomerAcceptanceSummary order={source} evidence={evidence}/>
  </div>;
}
