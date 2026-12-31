import {useEffect,useState} from 'react';
import {inputMoney} from './sales-money';
import {Money} from './SalesOrderPricing';

type Product = {reference:{id:string;companyId:string};kind:string;uom:string|null;displayName:string|null;code:string;salesUnitPrice:{amount:string;currency:string}|null;version:string|null};
type Send = (path:string,init:RequestInit)=>Promise<Response>;

export function ProductSalesPrices({send,companyId,grants}:{send:Send;companyId:string;grants:readonly string[]}) {
  const [products,setProducts]=useState<Product[]>([]);
  const [cursor,setCursor]=useState<string|null>(null);
  const [after,setAfter]=useState<string|null>(null);
  const [query,setQuery]=useState('');
  const [revision,setRevision]=useState(0);
  const [loading,setLoading]=useState(true);
  const [loadError,setLoadError]=useState('');
  const [selected,setSelected]=useState<Product|null>(null);
  const [creating,setCreating]=useState(false);
  const [name,setName]=useState('');
  const [code,setCode]=useState('');
  const [price,setPrice]=useState('');
  const [unit,setUnit]=useState('');
  const [units,setUnits]=useState<{code:string;label:string}[]>([]);
  const [busy,setBusy]=useState(false);
  const [message,setMessage]=useState('');
  const canCreate=grants.includes('product-create');
  const canMaintain=grants.includes('product-price-maintain');
  const canonical=inputMoney(price);
  const valid=canonical!==null && canonical!=='0' && !canonical.startsWith('-');
  const validDetails=!!name.trim() && !!code.trim();
  const canEditDetails=canMaintain && !!selected?.version;
  const detailsChanged=name.trim()!==(selected?.displayName ?? '') || code.trim()!==selected?.code;
  const search=query.trim();
  const refresh=()=>{setAfter(null);setRevision(n=>n+1);};
  useEffect(()=>{
    const controller=new AbortController();
    const {signal}=controller;
    setLoading(true);setLoadError('');setCursor(null);setProducts([]);
    const timer=window.setTimeout(async()=>{
      try {
        const params=new URLSearchParams({limit:'25'});
        if(after)params.set('cursor',after);
        if(search)params.set('q',search);
        const response=await send(`/candidate/reference/products?${params}`,{method:'GET',cache:'no-store',signal});
        if(!response.ok)throw Error();
        const result=await response.json();
        if(!Array.isArray(result.items) || result.items.some((p:Product)=>p.reference.companyId!==companyId))throw Error();
        if(!signal.aborted){setProducts(result.items);setCursor(result.nextCursor ?? null);}
      }catch{if(!signal.aborted)setLoadError('خواندن اطلاعات کالا در دسترس نیست.');}
      finally{if(!signal.aborted)setLoading(false);}
    },search?200:0);
    return ()=>{window.clearTimeout(timer);controller.abort();};
  },[send,companyId,after,search,revision]);
  useEffect(()=>{
    const controller=new AbortController();
    void send('/candidate/reference/units',{method:'GET',cache:'no-store',signal:controller.signal})
      .then(async response=>{if(!response.ok)throw Error();const data=await response.json();if(!controller.signal.aborted && Array.isArray(data.items))setUnits(data.items);})
      .catch(()=>{if(!controller.signal.aborted)setUnits([]);});
    return ()=>controller.abort();
  },[send,companyId]);
  async function saveUnit() {
    if(!selected?.version || !unit || !canMaintain || busy)return;
    setBusy(true);setMessage('');
    try {
      const response=await send(`/candidate/products/${encodeURIComponent(selected.reference.id)}/uom`,{
        method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({expectedVersion:selected.version,uom:unit})});
      if(!response.ok){setMessage('ثبت واحد انجام نشد. سازگاری سوابق و نسخه کالا را بررسی کنید.');return;}
      const saved:Product=await response.json();
      if(saved.reference.companyId!==companyId)throw Error();
      setSelected(saved);setUnit(saved.uom ?? '');refresh();setMessage('واحد اندازه‌گیری ذخیره شد.');
    }catch{setMessage('نتیجهٔ ثبت مشخص نیست. اطلاعات کالا را دوباره بخوانید.');}finally{setBusy(false);}
  }
  async function saveDetails() {
    if(!selected?.version || !validDetails || !detailsChanged || !canMaintain || busy)return;
    setBusy(true);setMessage('');
    try {
      const response=await send(`/candidate/products/${encodeURIComponent(selected.reference.id)}/details`,{
        method:'POST',headers:{'Content-Type':'application/json'},
        body:JSON.stringify({expectedVersion:selected.version,displayName:name.trim(),code:code.trim()})});
      if(!response.ok){await showSaveError(response,'ثبت مشخصات کالا انجام نشد.');return;}
      const saved:Product=await response.json();
      if(saved.reference.companyId!==companyId || saved.reference.id!==selected.reference.id)throw Error();
      setSelected(saved);setName(saved.displayName ?? '');setCode(saved.code);refresh();setMessage('مشخصات کالا ذخیره شد.');
    }catch{setMessage('نتیجهٔ ثبت مشخص نیست. اطلاعات کالا را دوباره بخوانید.');}finally{setBusy(false);}
  }
  async function showSaveError(response:Response,fallback:string) {
    const error=response.status===409?await response.json().catch(()=>null):null;
    setMessage(error?.code==='DuplicateCode'?'کد کالا تکراری است.':response.status===409?
      'اطلاعات کالا تغییر کرده است. فهرست را دوباره بخوانید.':fallback);
  }
  async function save() {
    if(busy || !valid || (!creating && (!selected?.version || !canMaintain)) || (creating && (!canCreate || !unit || !validDetails)))return;
    setBusy(true);setMessage('');
    try {
      const response=await send(creating?'/candidate/products':`/candidate/products/${encodeURIComponent(selected!.reference.id)}/sales-price`,{
        method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(creating?{displayName:name.trim(),code:code.trim(),salesUnitPrice:canonical,uom:unit}:{expectedVersion:selected!.version,salesUnitPrice:canonical})});
      if(!response.ok){await showSaveError(response,creating?'ثبت کالا انجام نشد.':'ثبت قیمت انجام نشد. قیمت و دسترسی را بررسی کنید.');return;}
      const saved:Product=await response.json();
      if(saved.reference.companyId!==companyId)throw Error();
      setSelected(saved);setCreating(false);setPrice(saved.salesUnitPrice?.amount ?? '');
      if(creating){setName(saved.displayName ?? '');setCode(saved.code);}
      refresh();setMessage(creating?'کالا ایجاد شد.':'قیمت فروش واحد ذخیره شد.');
    }catch{setMessage('نتیجهٔ ثبت مشخص نیست. ابتدا اطلاعات کالا را دوباره بخوانید.');}finally{setBusy(false);}
  }
  const detailFields=<div className="product-details-fields">
    <label>نام کالا<input dir="auto" required maxLength={200} value={name} onChange={e=>setName(e.target.value)} readOnly={!creating && !canEditDetails} disabled={busy}/></label>
    <label>کد کالا<input dir="auto" required maxLength={128} value={code} onChange={e=>setCode(e.target.value)} readOnly={!creating && !canEditDetails} disabled={busy}/></label>
  </div>;
  return <section className="card product-master" dir="rtl" aria-label="اطلاعات پایه کالا">
    <h2>کالاها و قیمت فروش</h2>
    <div className="heading-actions">
      <label>جست‌وجوی نام یا کد کالا<input type="search" dir="auto" maxLength={200} value={query} onChange={e=>{setQuery(e.target.value);setAfter(null);}}/></label>
      <button type="button" className="secondary" disabled={busy} onClick={()=>{setSelected(null);setCreating(false);setMessage('');refresh();}}>خواندن دوباره</button>
      {canCreate && <button type="button" disabled={busy} onClick={()=>{setCreating(true);setSelected(null);setName('');setCode('');setPrice('');setUnit('');setMessage('');}}>ایجاد کالا</button>}
    </div>
    <div className="acceptance-lines"><table><thead><tr><th scope="col">کالا</th><th scope="col">کد کالا</th><th scope="col">واحد اندازه‌گیری</th><th scope="col">قیمت فروش واحد</th><th scope="col">عملیات</th></tr></thead><tbody>
      {products.map(p=><tr key={p.reference.id}><td>{p.displayName || '—'}</td><td className="product-code"><bdi>{p.code}</bdi></td><td>{p.uom?(units.find(u=>u.code===p.uom)?.label ?? p.uom):"تنظیم نشده"}</td><td>{p.salesUnitPrice?<Money {...p.salesUnitPrice}/>:p.kind==='Good'?'تنظیم نشده':'—'}</td><td><button type="button" disabled={busy} onClick={()=>{setSelected(p);setCreating(false);setName(p.displayName ?? '');setCode(p.code);setPrice(p.salesUnitPrice?.amount ?? '');setUnit(p.uom ?? '');setMessage('');}}>{canMaintain && p.version?'مشاهده و ویرایش':'مشاهده'}</button></td></tr>)}
    </tbody></table></div>
    {loadError?<p role="status">{loadError}</p>:loading?<p role="status">در حال خواندن فهرست…</p>:!products.length?<p>کالایی یافت نشد.</p>:null}
    {cursor && <button type="button" disabled={busy} onClick={()=>setAfter(cursor)}>صفحهٔ بعد</button>}
    {(creating || selected) && <>
      <h3>{creating?'ایجاد کالا':selected?.displayName || selected?.code}</h3>
      {!creating && <form onSubmit={e=>{e.preventDefault();void saveDetails();}}>
        {detailFields}
        {canEditDetails && <button type="submit" disabled={busy || !validDetails || !detailsChanged}>ذخیره مشخصات کالا</button>}
      </form>}
      {(creating || selected?.kind==='Good') && <form onSubmit={e=>{e.preventDefault();void save();}}>
        {creating && detailFields}
        <label>واحد اندازه‌گیری<select required value={unit} disabled={busy || (!creating && !canMaintain)}
          onChange={e=>setUnit(e.target.value)}><option value="">انتخاب کنید</option>{units.map(u=><option key={u.code} value={u.code}>{u.label}</option>)}
          {selected?.uom && !units.some(u=>u.code===selected.uom) && <option value={selected.uom}>{selected.uom}</option>}
        </select></label>
        {!creating && selected?.kind==='Good' && canMaintain && unit!==selected.uom && <button type="button" disabled={busy || !unit || !selected.version} onClick={()=>void saveUnit()}>ذخیره واحد اندازه‌گیری</button>}
        <label>قیمت فروش واحد (ریال ایران)<input dir="ltr" inputMode="decimal" value={price} onChange={e=>setPrice(e.target.value)} disabled={busy || (!creating && !canMaintain)} required/></label>
        {(creating || canMaintain) && <>{!valid && <p role="status">قیمت مثبت و معتبر وارد کنید.</p>}{valid && <p><Money amount={canonical} currency="IRR"/></p>}<button type="submit" disabled={busy || !valid || (creating && (!unit || !validDetails)) || (!creating && !selected?.version)}>{creating?'ذخیره':'ذخیره قیمت فروش'}</button></>}
      </form>}
    </>}
    {message && <p role="status">{message}</p>}
  </section>;
}
