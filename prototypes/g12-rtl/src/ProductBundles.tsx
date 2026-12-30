import {useEffect,useState} from 'react';
import {ItemEditor,ItemReviewTable,newItem,type BundleComponent,type BundleTransport,type ItemDraft} from './BundleItems';
import {positiveQuantity} from './quantity-input';
import {Money} from './SalesOrderPricing';

type Bundle={id:string;code:string;name:string;description:string|null;active:boolean;version:string};
type Detail={bundle:Bundle;components:BundleComponent[];currentValue:{amount:string;currency:string}|null;missingPrice?:boolean};
type Form={code:string;name:string;description:string;items:ItemDraft[]};
const base='/candidate/product-bundles';
const errors:Record<string,string>={
  DuplicateCode:'این کد پکیج قبلاً در شرکت ثبت شده است.',
  StaleConflict:'پکیج تغییر کرده است. نسخهٔ جاری را بخوانید و دوباره ویرایش کنید.',
  InvalidInput:'کد، نام، کالاها و مقدار هر قلم را بررسی کنید.',
  Forbidden:'دسترسی به این اقدام مجاز نیست.'
};

export function ProductBundles({send,companyId,grants}:{send:BundleTransport;companyId:string;grants:readonly string[]}) {
  const canCreate=grants.includes('product-create');
  const canMaintain=grants.includes('product-price-maintain');
  const [query,setQuery]=useState('');
  const [page,setPage]=useState<{items:Bundle[];nextCursor:string|null}|null>(null);
  const [cursors,setCursors]=useState<(string|null)[]>([null]);
  const [revision,setRevision]=useState(0);
  const [listError,setListError]=useState(false);
  const [detail,setDetail]=useState<Detail|null>(null);
  const [form,setForm]=useState<Form|null>(null);
  const [busy,setBusy]=useState(false);
  const [message,setMessage]=useState('');
  const cursor=cursors.at(-1);
  useEffect(()=>{
    const controller=new AbortController();
    const timer=window.setTimeout(async()=>{
      try {
        const params=new URLSearchParams({q:query.trim()});
        if(cursor)params.set('cursor',cursor);
        const response=await send(base+'?'+params,{method:'GET',cache:'no-store',signal:controller.signal});
        if(!response.ok)throw Error();
        const result=await response.json();
        if(!controller.signal.aborted){setPage(result);setListError(false);}
      } catch {if(!controller.signal.aborted)setListError(true);}
    },query?220:0);
    return ()=>{window.clearTimeout(timer);controller.abort();};
  },[send,query,cursor,revision]);

  async function read(id:string) {
    const response=await send(base+'/'+encodeURIComponent(id),{method:'GET',cache:'no-store'});
    if(!response.ok)throw Error();
    const result:Detail=await response.json();
    if(result.bundle.id!==id || result.components.some(x=>x.product.reference.companyId!==companyId))throw Error();
    setDetail(result);
    setForm(null);
  }
  async function open(id:string) {
    setBusy(true);setMessage('');
    try {await read(id);}
    catch {setMessage('خواندن پکیج در دسترس نیست.');}
    finally {setBusy(false);}
  }
  function create() {
    setDetail(null);setMessage('');
    setForm({code:'',name:'',description:'',items:[newItem()]});
  }
  function edit(selected:Detail) {
    const {code,name,description}=selected.bundle;
    setMessage('');
    setForm({code,name,description:description ?? '',items:selected.components.map(({product,quantity})=>({id:crypto.randomUUID(),product,quantity}))});
  }
  const valid=!!form?.code.trim() && !!form.name.trim() && form.items.length>0 &&
    form.items.every(line=>line.product?.reference.companyId===companyId && !!positiveQuantity(line.quantity));
  async function write(deactivate=false) {
    if(busy || (deactivate ? (!canMaintain || !detail?.bundle.active) : !valid || !form || !(detail?canMaintain:canCreate)))return;
    if(deactivate && !window.confirm('پکیج غیرفعال شود؟'))return;
    setBusy(true);setMessage('');
    const selected=detail?.bundle;
    const path=selected?base+'/'+encodeURIComponent(selected.id):base;
    try {
      const body=deactivate?{expectedVersion:selected?.version}:{
        code:form!.code,name:form!.name,description:form!.description,expectedVersion:selected?.version,
        components:form!.items.map(line=>({productId:line.product!.reference.id,quantity:positiveQuantity(line.quantity)}))
      };
      const response=await send(path+(deactivate?'/deactivate':''),{
        method:selected && !deactivate?'PUT':'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body)
      });
      const result=await response.json();
      if(!response.ok){setMessage(errors[result?.code] ?? 'ثبت پکیج انجام نشد.');return;}
      setForm(null);
      setDetail(null);
      setRevision(value=>value+1);
      try {
        await read(result.id);
        setMessage(deactivate?'پکیج غیرفعال شد.':'پکیج ذخیره شد.');
      } catch {setMessage('تغییر ذخیره شد. برای مشاهده، پکیج را از فهرست باز کنید.');}
    } catch {setMessage('نتیجهٔ ثبت مشخص نیست. فهرست پکیج‌ها را دوباره بخوانید.');}
    finally {setBusy(false);}
  }

  return <section className="card bundle-workspace" dir="rtl" aria-label="پکیج‌های کالا">
    <div className="bundle-toolbar">
      <label>جست‌وجوی نام یا کد پکیج<input type="search" value={query} maxLength={200} onChange={event=>{
        setPage(null);setListError(false);setCursors([null]);setQuery(event.target.value);
      }}/></label>
      <button type="button" disabled={busy} onClick={()=>{setListError(false);setRevision(value=>value+1);}}>خواندن دوباره</button>
      {canCreate && <button className="button" type="button" disabled={busy} onClick={create}>ایجاد پکیج</button>}
    </div>
    {listError ? <p role="alert">خواندن فهرست پکیج‌ها در دسترس نیست.</p> :
      !page ? <p role="status">در حال خواندن فهرست…</p> : !page.items.length ? <p>پکیجی یافت نشد.</p> :
        <div className="bundle-table"><table aria-label="فهرست پکیج‌ها">
          <thead><tr><th scope="col">کد</th><th scope="col">نام</th><th scope="col">وضعیت</th><th scope="col">عملیات</th></tr></thead>
          <tbody>{page.items.map(bundle=><tr key={bundle.id}>
            <td><bdi>{bundle.code}</bdi></td><td>{bundle.name}</td><td>{bundle.active?'فعال':'غیرفعال'}</td>
            <td><button type="button" disabled={busy} aria-label={'مشاهده '+bundle.name} onClick={()=>void open(bundle.id)}>مشاهده</button></td>
          </tr>)}</tbody>
        </table></div>}
    {(cursors.length>1 || page?.nextCursor) && <div className="bundle-toolbar">
      <button type="button" disabled={cursors.length===1} onClick={()=>{setPage(null);setCursors(cursors.slice(0,-1));}}>صفحهٔ قبل</button>
      <button type="button" disabled={!page?.nextCursor} onClick={()=>{const next=page?.nextCursor;if(next){setPage(null);setCursors([...cursors,next]);}}}>صفحهٔ بعد</button>
    </div>}
    {detail && !form && <section className="bundle-workspace" aria-label="جزئیات پکیج">
      <h3>{detail.bundle.name} · <bdi>{detail.bundle.code}</bdi></h3>
      {detail.bundle.description && <p className="order-notes">{detail.bundle.description}</p>}
      <ItemReviewTable label="اقلام پکیج" items={detail.components.map(({product,quantity},index)=>({
        id:String(index),name:product.displayName || product.reference.id,amount:quantity,uom:product.uom
      }))}/>
      <p>ارزش بر اساس قیمت‌های جاری&nbsp; {detail.currentValue?<Money {...detail.currentValue}/>:
        detail.missingPrice?'قیمت یک یا چند قلم تنظیم نشده است.':'مقدار قابل محاسبه نیست.'}</p>
      <div className="bundle-toolbar">
        {canMaintain && <button type="button" disabled={busy} onClick={()=>edit(detail)}>ویرایش پکیج</button>}
        {canMaintain && detail.bundle.active && <button type="button" disabled={busy} onClick={()=>void write(true)}>غیرفعال کردن پکیج</button>}
        <button type="button" disabled={busy} onClick={()=>void open(detail.bundle.id)}>به‌روزرسانی جزئیات</button>
      </div>
    </section>}
    {form && <form className="bundle-workspace" onSubmit={event=>{event.preventDefault();void write();}}>
      <h3>{detail?'ویرایش پکیج':'ایجاد پکیج'}</h3>
      <div className="bundle-fields">
        <label>کد پکیج<input required dir="auto" maxLength={100} value={form.code} disabled={busy}
          onChange={event=>setForm({...form,code:event.target.value})}/></label>
        <label>نام پکیج<input required maxLength={200} value={form.name} disabled={busy}
          onChange={event=>setForm({...form,name:event.target.value})}/></label>
      </div>
      <label>توضیحات (اختیاری)<textarea rows={2} maxLength={2000} value={form.description} disabled={busy}
        onChange={event=>setForm({...form,description:event.target.value})}/></label>
      <ItemEditor label="اقلام پکیج" send={send} companyId={companyId} items={form.items} master disabled={busy}
        onChange={change=>setForm(value=>value?{...value,items:typeof change==='function'?change(value.items):change}:value)}/>
      <div className="bundle-toolbar">
        <button className="button" type="submit" disabled={!valid || busy}>ذخیره پکیج</button>
        <button type="button" disabled={busy} onClick={()=>{setForm(null);setMessage('');}}>انصراف</button>
      </div>
    </form>}
    {message && <p role="status">{message}</p>}
  </section>;
}
