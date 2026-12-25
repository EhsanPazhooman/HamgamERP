import {FinancialTotals} from './AcceptancePricing';
import {useCallback,useEffect,useState} from 'react';
import {BusinessQuantity} from './BusinessQuantity';
import {optionalRead,orderReadErrors,readProductNames} from './CustomerOrderAcceptance';
import {ReferenceLookupError,ReferencePicker,type ReferencePage} from './CustomerOrderReferenceSelector';
import {OrderReadClient,type OrderReadRef,type OrderReadResult,type OrderView,type SalesOrderFacts} from './order-read-client';
import {lineAmount,savedMoney,sumLineAmounts} from './sales-money';

type Send=(path:string,init:RequestInit)=>Promise<Response>;
type Order=OrderView<SalesOrderFacts>;
type Line=SalesOrderFacts['lines'][number];
export type SalesReadEvidence={customerName:string|null;sourceNumber:string|null;products:Map<string,string>;relationshipActive:boolean|null};
type Evidence=SalesReadEvidence;
type Option={reference:OrderReadRef;displayName:string};
const stages={Draft:'پیش‌نویس',Committed:'متعهدشده',Cancelled:'لغوشده',Closed:'بسته‌شده'};
export const currencyLabel=(currency:string)=>currency==='IRR'?'ریال ایران (IRR)':currency;
const unit=(code:string)=>code==='EA'?'عدد':<bdi>{code}</bdi>;
const productName=(line:Line,evidence?:Evidence)=>evidence?.products.get(line.productId) ?? line.productId;

export function useSalesOrderPricing(send:Send|undefined,companyId:string|undefined,id:string|undefined,revision:number|string) {
  const [state,setState]=useState<{id:string;companyId:string;revision:number|string;result:OrderReadResult<SalesOrderFacts>;evidence?:Evidence}|null>(null);
  useEffect(()=>{
    if(!send || !companyId || !id)return;
    const abort=new AbortController();
    const key={id,companyId,revision};
    const reader=new OrderReadClient(send,companyId);
    void (async()=>{
      const result=await reader.sales(id,abort.signal);
      if(abort.signal.aborted)return;
      setState({...key,result});
      if(result.kind==='failure')return;
      const order=result.value;
      const relationship=order.facts.relationship.id;
      const [party,source,products]=await Promise.all([
        optionalRead(send,`/candidate/checkpoint/relationships/${encodeURIComponent(relationship)}/lifecycle`,abort.signal),
        order.facts.source?reader.customer(order.facts.source.id,abort.signal):null,
        readProductNames(send,companyId,order.facts.lines.map(line=>line.productId),abort.signal)
      ]);
      const matchingParty=party?.relationship?.companyId===companyId && party.relationship.id===relationship;
      if(!abort.signal.aborted)setState({...key,result,evidence:{
        customerName:matchingParty && typeof party.displayName==='string'?party.displayName.trim() || null:null,
        relationshipActive:matchingParty && ['Active','Inactive'].includes(party.relationship.state)?party.relationship.state==='Active':null,
        sourceNumber:source?.kind==='success' && source.value.facts.relationship.id===relationship?source.value.facts.businessNumber:null,
        products
      }});
    })().catch(()=>{
      if(!abort.signal.aborted)setState({...key,result:{kind:'failure',code:'TechnicalFailure'}});
    });
    return ()=>abort.abort();
  },[send,companyId,id,revision]);
  const current=state?.id===id && state?.companyId===companyId && state?.revision===revision?state:null;
  const order=current?.result.kind==='success'?current.result.value:null;
  return {order,evidence:current?.evidence,busy:!!id && !current,error:current?.result.kind==='failure'?orderReadErrors[current.result.code]:''};
}

export function PricingOrderSelector({send,companyId,canBrowse,order,onSelect,disabled,state='Draft'}:{
  send:Send;companyId:string;canBrowse:boolean;order:Order|null;onSelect:(ref:OrderReadRef|null)=>void;disabled:boolean;state?:'Draft'|'Committed';
}) {
  const stage=state.toLowerCase();
  const load=useCallback(async(search:string,cursor:string|null,signal:AbortSignal):Promise<ReferencePage<Option>>=>{
    if(search){
      const result=await new OrderReadClient(send,companyId).salesByNumber(search,signal);
      if(result.kind==='failure'){
        if(result.code==='NotFound')return {items:[],nextCursor:null};
        throw new ReferenceLookupError(orderReadErrors[result.code]);
      }
      if(result.value.facts.state!==state)throw new ReferenceLookupError(state==='Draft'
        ?'ثبت تعهد برای سفارش فروش پیش‌نویس در دسترس است.':'برنامه‌ریزی به سفارش فروش متعهدشده نیاز دارد.');
      return {items:[{reference:result.value.ref,displayName:result.value.facts.businessNumber}],nextCursor:null};
    }
    if(!canBrowse)return {items:[],nextCursor:null};
    const params=new URLSearchParams({state:stage,limit:'25'});
    if(cursor)params.set('cursor',cursor);
    const response=await send(`/candidate/visibility/sales-orders?${params}`,{method:'GET',cache:'no-store',signal});
    if(response.status===401 || response.status===403)throw new ReferenceLookupError('مجوز مرور سفارش‌های فروش را ندارید.');
    if(!response.ok)throw Error();
    const data=await response.json();
    if(!Array.isArray(data?.items) || data.items.length>25 || typeof data.hasMore!=='boolean' || (data.hasMore && (typeof data.nextCursor!=='string' || !data.nextCursor)) ||
      data.items.some((x:{objectId?:string;objectType?:string;stage?:string;businessNumber?:string})=>x?.objectType!=='SalesOrder' ||
        x.stage!==stage || typeof x.objectId!=='string' || !x.objectId || typeof x.businessNumber!=='string' || !x.businessNumber.trim()))throw Error();
    return {nextCursor:data.hasMore?data.nextCursor:null,items:data.items.map((row:{objectId:string;businessNumber:string})=>({
      reference:{companyId,objectType:'SalesOrder',id:row.objectId},displayName:row.businessNumber
    }))};
  },[canBrowse,companyId,send,stage,state]);
  return <ReferencePicker label="سفارش فروش" searchLabel="جست‌وجو با شمارهٔ کامل سفارش فروش" placeholder="شمارهٔ کامل، مانند SO-000001"
    help={canBrowse?`شمارهٔ کامل را وارد کنید یا ${state==='Draft'?'پیش‌نویس‌ها':'سفارش‌های متعهدشده'} را صفحه‌به‌صفحه مرور کنید.`:'برای یافتن سفارش فروش، شمارهٔ کامل آن را وارد کنید.'}
    noResults="سفارشی با این شماره یافت نشد." fallback="شماره در دسترس نیست" load={load}
    value={order?{reference:order.ref,displayName:order.facts.businessNumber}:null}
    disabled={disabled} onSelect={item=>onSelect(item?.reference ?? null)}/>;
}

export function PricingContext({order,evidence}:{order:Order;evidence?:Evidence}) {
  return <dl className="order-create-summary">
    <dt>شمارهٔ سفارش فروش</dt><dd><bdi>{order.facts.businessNumber}</bdi></dd>
    <dt>مشتری</dt><dd>{evidence?evidence.customerName ?? 'نام مشتری در دسترس نیست':'در حال خواندن نام مشتری…'}</dd>
    {order.facts.source && <><dt>سفارش مشتری مبدأ</dt><dd>{evidence?<bdi>{evidence.sourceNumber ?? 'شماره در دسترس نیست'}</bdi>:'در حال خواندن شماره…'}</dd></>}
    <dt>وضعیت سفارش</dt><dd>{stages[order.facts.state]}</dd>
  </dl>;
}

export function Money({amount,currency}:{amount:string;currency:string}) {
  return <><BusinessQuantity value={amount}/> <bdi>{currencyLabel(currency)}</bdi></>;
}

export function PricingLines({order,evidence}:{
  order:Order;evidence?:Evidence;
}) {
  const lines=order.facts.lines.map(line=>({line,price:savedMoney(line.price)}));
  const priced=lines.flatMap(({line,price})=>price?[{line,price}]:[]);
  const currencies=new Set(priced.map(({price})=>price.currency));
  const subtotal=currencies.size===1 && priced.length===lines.length
    ?(order.facts.orderTotal?.currency===priced[0]?.price.currency ? order.facts.orderTotal.amount : sumLineAmounts(priced.map(({line,price})=>lineAmount(line.quantity.amount,price.amount)))):null;
  return <>
    <p>{priced.length.toLocaleString('fa-IR')} ردیف قیمت‌گذاری شده · {(lines.length-priced.length).toLocaleString('fa-IR')} ردیف بدون قیمت</p>
    {lines.length===0?<p>این سفارش هیچ قلمی ندارد.</p>:<div className="acceptance-lines"><table>
      <thead><tr><th scope="col">ردیف و کالا</th><th scope="col">مقدار</th><th scope="col">قیمت واحد ثبت‌شده</th><th scope="col">مبلغ ردیف (محاسبه‌شده)</th></tr></thead>
      <tbody>{lines.map(({line,price},index)=><tr key={line.lineId}>
        <th scope="row">{(index+1).toLocaleString('fa-IR')} · {productName(line,evidence)}</th>
        <td><BusinessQuantity value={line.quantity.amount}/> {unit(line.quantity.uom)}</td>
        <td>{price?<Money {...price}/>:line.price?'قیمت قابل بررسی نیست':'بدون قیمت'}</td>
        <td>{price?<Money amount={line.lineAmount?.currency===price.currency?line.lineAmount.amount:lineAmount(line.quantity.amount,price.amount)} currency={price.currency}/>: '—'}</td>
      </tr>)}</tbody>
    </table></div>}
    {order.facts.grossTotal && order.facts.discount && order.facts.netTotal ? <FinancialTotals gross={order.facts.grossTotal.amount} discount={order.facts.discount.amount} net={order.facts.netTotal.amount}/>:subtotal!==null && <p>مبلغ کل محاسبه‌شدهٔ سفارش <Money amount={subtotal} currency={priced[0].price.currency}/></p>}
    {currencies.size>1 && <p>ردیف‌ها ارزهای متفاوتی دارند. شرط ارز واحد هنگام ثبت تعهد فروش بررسی می‌شود.</p>}
  </>;
}

export function SavedPriceResult({amount,currency}:{amount:string|null;currency:string|null}) {
  return <div className="journey-result" role="status">{amount!==null && currency!==null?
    <><strong>نتیجهٔ ثبت قبلی قیمت بازیابی شد.</strong><p>قیمت واحد ثبت‌شده <Money amount={amount} currency={currency}/></p></>:
    <strong>نتیجهٔ پاک کردن قبلی قیمت بازیابی شد.</strong>}</div>;
}
