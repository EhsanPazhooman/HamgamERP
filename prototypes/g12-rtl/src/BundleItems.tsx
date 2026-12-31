import {useCallback,useState,type Dispatch,type SetStateAction} from 'react';
import {CustomerOrderReferenceSelector,ReferencePicker,type OrderCreateReference,type ReferencePage} from './CustomerOrderReferenceSelector';
import {positiveQuantity} from './quantity-input';
import './product-bundles.css';

export type BundleTransport=(path:string,init:RequestInit)=>Promise<Response>;
export type BundleSnapshot={groupId:string;code:string;name:string};
export type ItemDraft={id:string;product:OrderCreateReference|null;quantity:string};
export type OrderBundleDraft={bundle:BundleSnapshot;lines:ItemDraft[]};
export type BundleComponent={product:OrderCreateReference;quantity:string};
export type BundleChoice={reference:{id:string};displayName:string;code:string};
export type BundleSelection={choice:BundleChoice|null;quantity:string};
export const newItem=():ItemDraft=>({id:crypto.randomUUID(),product:null,quantity:''});
export const hasItem=(line:ItemDraft)=>!!line.product || !!line.quantity.trim();
export const displayUnit=(uom?:string|null)=>uom==='EA'?'عدد':uom || '—';

export function ItemEditor({label,send,companyId,items,onChange,disabled,master=false}:{
  label:string;send:BundleTransport;companyId:string;items:ItemDraft[];onChange:Dispatch<SetStateAction<ItemDraft[]>>;
  disabled?:boolean;master?:boolean;
}) {
  function edit(id:string, change:Partial<ItemDraft>) {
    onChange(lines=>lines.map(line=>line.id===id?{...line,...change}:line));
  }
  return <>
    {items.length>0 && <div className="bundle-table"><table aria-label={label}>
      <thead><tr><th scope="col">کالا</th><th scope="col">مقدار</th><th scope="col">واحد اندازه‌گیری</th><th scope="col">عملیات</th></tr></thead>
      <tbody>{items.map(line=><tr key={line.id}>
        <td><CustomerOrderReferenceSelector send={send} companyId={companyId} type="Product" value={line.product}
          includeServices={master} disabled={disabled} onSelect={product=>edit(line.id,{product})}/></td>
        <td><input aria-label="مقدار" dir="ltr" inputMode="decimal" maxLength={40} disabled={!line.product || (!master && !line.product.uom) || disabled}
          value={line.quantity} onChange={event=>edit(line.id,{quantity:event.target.value})}
          aria-invalid={!!line.quantity.trim() && !positiveQuantity(line.quantity)}/>
          {line.quantity.trim() && !positiveQuantity(line.quantity) && <small role="status">مقدار معتبر و بزرگ‌تر از صفر وارد کنید.</small>}
        </td>
        <td><span aria-label="واحد اندازه‌گیری">{displayUnit(line.product?.uom)}</span>
          {line.product?.kind==='Service' && !master ? <small role="status">فقط کالا در سفارش مشتری قابل ثبت است.</small> :
            line.product && !line.product.uom && !master && <small role="status">واحد کالا در اطلاعات پایه تنظیم نشده است.</small>}</td>
        <td><button type="button" disabled={disabled} onClick={()=>onChange(lines=>lines.filter(item=>item.id!==line.id))}>حذف قلم</button></td>
      </tr>)}</tbody>
    </table></div>}
    <button type="button" disabled={disabled} onClick={()=>onChange(lines=>[...lines,newItem()])}>افزودن قلم</button>
  </>;
}

export function BundleCard({bundle,children}:{bundle:Pick<BundleSnapshot,'name'|'code'>;children:React.ReactNode}) {
  return <details className="bundle-card" open>
    <summary><strong>{bundle.name}</strong> <bdi>{bundle.code}</bdi></summary>
    <div className="bundle-card-content">{children}</div>
  </details>;
}

export type ReviewItem={id:string;name:string;amount:string;uom?:string|null;bundle?:BundleSnapshot|null};
export function ItemReviewTable({label,items}:{label:string;items:readonly ReviewItem[]}) {
  return <div className="bundle-table"><table aria-label={label}>
    <thead><tr><th scope="col">کالا</th><th scope="col">مقدار</th><th scope="col">واحد اندازه‌گیری</th></tr></thead>
    <tbody>{items.map(item=><tr key={item.id}><td><bdi>{item.name}</bdi></td><td><bdi>{item.amount}</bdi></td><td>{displayUnit(item.uom)}</td></tr>)}</tbody>
  </table></div>;
}

export function GroupedItemReview({items}:{items:readonly ReviewItem[]}) {
  const bundles=new Map<string,{bundle:BundleSnapshot;items:ReviewItem[]}>();
  const independent:ReviewItem[]=[];
  for(const item of items) {
    if(!item.bundle){independent.push(item);continue;}
    const existing=bundles.get(item.bundle.groupId);
    if(existing)existing.items.push(item);
    else bundles.set(item.bundle.groupId,{bundle:item.bundle,items:[item]});
  }
  return <>
    {bundles.size>0 && <section aria-label="پکیج‌های انتخاب‌شده" className="bundle-order-section">
      <h4>پکیج‌های انتخاب‌شده</h4>
      {[...bundles.values()].map(group=><BundleCard key={group.bundle.groupId} bundle={group.bundle}>
        <ItemReviewTable label={group.bundle.name} items={group.items}/>
      </BundleCard>)}
    </section>}
    {independent.length>0 && <section className="bundle-order-section">
      <h4>اقلام مستقل</h4><ItemReviewTable label="اقلام سفارش برای بازبینی" items={independent}/>
    </section>}
  </>;
}

// Use decimal strings so the multiplied quantity is exact and can be replayed.
function multiplyQuantity(left:string,right:string):string|null {
  const [a,af='']=left.split('.');
  const [b,bf='']=right.split('.');
  const places=af.length+bf.length;
  const digits=(BigInt(a+af)*BigInt(b+bf)).toString().padStart(places+1,'0');
  return positiveQuantity(places?digits.slice(0,-places)+'.'+digits.slice(-places):digits);
}

export function BundleReferenceSelector({send,value,onSelect,disabled,master=false}:{
  send:BundleTransport;value:BundleChoice|null;onSelect:(item:BundleChoice|null)=>void;disabled?:boolean;master?:boolean;
}) {
  const load=useCallback(async(q:string,cursor:string|null,signal:AbortSignal):Promise<ReferencePage<BundleChoice>>=>{
    const params=new URLSearchParams({q});
    if(cursor)params.set('cursor',cursor);
    if(master)params.set('activeOnly','true');
    const response=await send((master?'/candidate/product-bundles':'/candidate/reference/product-bundles')+'?'+params,
      {method:'GET',cache:'no-store',signal});
    if(!response.ok)throw Error();
    const page=await response.json();
    return master?{...page,items:page.items.map((item:{id:string;name:string;code:string;active:boolean})=>{
      if(item.active!==true)throw Error();
      return {reference:{id:item.id},displayName:item.name,code:item.code};
    })}:page;
  },[master,send]);
  return <ReferencePicker label="پکیج" searchLabel="جست‌وجوی پکیج بر اساس نام یا کد" placeholder="نام یا کد پکیج"
    fallback="پکیج" noResults="پکیج فعالی پیدا نشد." value={value} load={load} disabled={disabled} onSelect={onSelect}/>;
}

export function OrderBundlePicker({send,companyId,selection,onSelection,onAdd,onBusy,disabled}:{
  send:BundleTransport;companyId:string;selection:BundleSelection;onSelection:(value:BundleSelection)=>void;
  onAdd:(bundle:OrderBundleDraft)=>void;onBusy:(busy:boolean)=>void;disabled:boolean;
}) {
  const [busy,setBusy]=useState(false);
  const [error,setError]=useState('');
  const quantity=positiveQuantity(selection.quantity);
  async function add() {
    if(!selection.choice || !quantity || busy)return;
    setBusy(true);onBusy(true);setError('');
    try {
      const response=await send(`/candidate/reference/product-bundles/${encodeURIComponent(selection.choice.reference.id)}`,{method:'GET',cache:'no-store'});
      if(!response.ok)throw Error();
      const detail:{id:string;name:string;code:string;components:BundleComponent[]}=await response.json();
      if(detail.id!==selection.choice.reference.id || !detail.name?.trim() || !detail.code?.trim() ||
        !detail.components?.length || detail.components.some(x=>x.product?.reference?.companyId!==companyId || x.product.reference.objectType!=='Product'))throw Error();
      const lines=detail.components.map(({product,quantity:base})=>{
        const baseQuantity=positiveQuantity(base);
        return {id:crypto.randomUUID(),product,quantity:baseQuantity?multiplyQuantity(baseQuantity,quantity):null};
      });
      if(lines.some(line=>line.quantity===null)){setError('مقدار حاصل برای یکی از اقلام قابل ثبت نیست.');return;}
      onAdd({bundle:{groupId:crypto.randomUUID(),code:detail.code,name:detail.name},lines:lines.map(line=>({...line,quantity:line.quantity!}))});
      onSelection({choice:null,quantity:'1'});
    } catch {setError('خواندن پکیج فعال ممکن نیست. دوباره آن را انتخاب کنید.');}
    finally {setBusy(false);onBusy(false);}
  }
  return <div className="bundle-picker">
    <BundleReferenceSelector send={send} value={selection.choice}
      disabled={disabled || busy} onSelect={choice=>{onSelection({...selection,choice});setError('');}}/>
    <label>تعداد پکیج<input dir="ltr" inputMode="decimal" maxLength={40} value={selection.quantity}
      disabled={disabled || busy} onChange={event=>onSelection({...selection,quantity:event.target.value})}/></label>
    <button type="button" disabled={!selection.choice || !quantity || disabled || busy} onClick={()=>void add()}>افزودن پکیج</button>
    {error && <p role="alert">{error}</p>}
  </div>;
}
