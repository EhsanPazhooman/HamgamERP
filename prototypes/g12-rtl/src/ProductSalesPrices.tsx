import {useEffect,useState} from 'react';
import {inputMoney} from './sales-money';
import {Money} from './SalesOrderPricing';

type Product = {reference:{id:string;companyId:string};kind:string;uom:string|null;displayName:string|null;salesUnitPrice:{amount:string;currency:string}|null;version:string|null};
type Send = (path:string,init:RequestInit)=>Promise<Response>;

export function ProductSalesPrices({send,companyId,grants}:{send:Send;companyId:string;grants:readonly string[]}) {
  const [products,setProducts]=useState<Product[]>([]);
  const [cursor,setCursor]=useState<string|null>(null);
  const [selected,setSelected]=useState<Product|null>(null);
  const [creating,setCreating]=useState(false);
  const [name,setName]=useState('');
  const [price,setPrice]=useState('');
  const [unit,setUnit]=useState('');
  const [units,setUnits]=useState<{code:string;label:string}[]>([]);
  const [busy,setBusy]=useState(false);
  const [message,setMessage]=useState('');
  const canCreate=grants.includes('product-create');
  const canMaintain=grants.includes('product-price-maintain');
  const canonical=inputMoney(price);
  const valid=canonical!==null && canonical!=='0' && !canonical.startsWith('-');
  async function load(after:string|null=null) {
    setBusy(true);setMessage('');
    try {
      const response=await send(`/candidate/reference/products?limit=25${after?`&cursor=${encodeURIComponent(after)}`:''}`,{method:'GET',cache:'no-store'});
      if(!response.ok)throw Error();
      const result=await response.json();
      if(!Array.isArray(result.items) || result.items.some((p:Product)=>p.reference.companyId!==companyId))throw Error();
      setProducts(result.items);setCursor(result.nextCursor ?? null);
    }catch{setMessage('خواندن اطلاعات کالا در دسترس نیست.');}finally{setBusy(false);}
  }
  useEffect(()=>{void load();},[send,companyId]);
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
      setSelected(saved);setUnit(saved.uom ?? '');await load();setMessage('واحد اندازه‌گیری ذخیره شد.');
    }catch{setMessage('نتیجهٔ ثبت مشخص نیست. اطلاعات کالا را دوباره بخوانید.');}finally{setBusy(false);}
  }
  async function save() {
    if(busy || !valid || (!creating && (!selected?.version || !canMaintain)) || (creating && (!canCreate || !unit)))return;
    setBusy(true);setMessage('');
    try {
      const response=await send(creating?'/candidate/products':`/candidate/products/${encodeURIComponent(selected!.reference.id)}/sales-price`,{
        method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(creating?{displayName:name.trim(),salesUnitPrice:canonical,uom:unit}:{expectedVersion:selected!.version,salesUnitPrice:canonical})});
      if(response.status===409){setMessage('اطلاعات کالا تغییر کرده است. فهرست را دوباره بخوانید.');return;}
      if(!response.ok){setMessage('ثبت قیمت انجام نشد. قیمت و دسترسی را بررسی کنید.');return;}
      const saved:Product=await response.json();
      if(saved.reference.companyId!==companyId)throw Error();
      setSelected(saved);setCreating(false);setPrice(saved.salesUnitPrice?.amount ?? '');
      await load();setMessage('قیمت فروش واحد ذخیره شد.');
    }catch{setMessage('نتیجهٔ ثبت مشخص نیست. ابتدا اطلاعات کالا را دوباره بخوانید.');}finally{setBusy(false);}
  }
  return <section className="card" dir="rtl" aria-label="اطلاعات پایه کالا">
    <h2>کالاها و قیمت فروش</h2>
    <button type="button" className="secondary" disabled={busy} onClick={()=>{setSelected(null);setCreating(false);void load();}}>خواندن دوباره</button>
    {canCreate && <button type="button" disabled={busy} onClick={()=>{setCreating(true);setSelected(null);setName('');setPrice('');setUnit('');}}>ایجاد کالا</button>}
    <div className="acceptance-lines"><table><thead><tr><th>کالا</th><th>واحد اندازه‌گیری</th><th>قیمت فروش واحد</th><th>عملیات</th></tr></thead><tbody>
      {products.map(p=><tr key={p.reference.id}><td>{p.displayName || p.reference.id}</td><td>{p.uom?(units.find(u=>u.code===p.uom)?.label ?? p.uom):"تنظیم نشده"}</td><td>{p.salesUnitPrice?<Money {...p.salesUnitPrice}/>:p.kind==='Good'?'تنظیم نشده':'—'}</td><td><button type="button" disabled={busy} onClick={()=>{setSelected(p);setCreating(false);setPrice(p.salesUnitPrice?.amount ?? '');setUnit(p.uom ?? '');}}>{canMaintain && p.kind==='Good'?'مشاهده و ویرایش':'مشاهده'}</button></td></tr>)}
    </tbody></table></div>
    {cursor && <button type="button" disabled={busy} onClick={()=>void load(cursor)}>صفحهٔ بعد</button>}
    {(creating || selected) && <form onSubmit={e=>{e.preventDefault();void save();}}>
      <h3>{creating?'ایجاد کالا':selected?.displayName || selected?.reference.id}</h3>
      {creating && <label>نام کالا<input value={name} onChange={e=>setName(e.target.value)} maxLength={200} disabled={busy}/></label>}
      {(creating || selected?.kind==='Good') && <label>واحد اندازه‌گیری<select required value={unit} disabled={busy || (!creating && !canMaintain)}
        onChange={e=>setUnit(e.target.value)}><option value="">انتخاب کنید</option>{units.map(u=><option key={u.code} value={u.code}>{u.label}</option>)}
        {selected?.uom && !units.some(u=>u.code===selected.uom) && <option value={selected.uom}>{selected.uom}</option>}
      </select></label>}
      {!creating && selected?.kind==='Good' && canMaintain && unit!==selected.uom && <button type="button" disabled={busy || !unit || !selected.version} onClick={()=>void saveUnit()}>ذخیره واحد اندازه‌گیری</button>}
      {(creating || selected?.kind==='Good') && <label>قیمت فروش واحد (ریال ایران)<input dir="ltr" inputMode="decimal" value={price} onChange={e=>setPrice(e.target.value)} disabled={busy || (!creating && !canMaintain)} required/></label>}
      {(creating || selected?.kind==='Good' && canMaintain) && <>{!valid && <p role="status">قیمت مثبت و معتبر وارد کنید.</p>}{valid && <p><Money amount={canonical} currency="IRR"/></p>}<button type="submit" disabled={busy || !valid || (creating && !unit) || (!creating && !selected?.version)}>ذخیره</button></>}
    </form>}
    {message && <p role="status">{message}</p>}
  </section>;
}
