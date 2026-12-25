import {useEffect,useState} from 'react';

type Customer = {reference:{id:string;companyId:string};name:string|null;code:string;type:'Person'|'Company';phone:string|null;address:string|null;nationalIdentifier:string|null;version:string;state:string};
type Form = {name:string;code:string;type:''|'Person'|'Company';phone:string;address:string;nationalIdentifier:string};
const empty:Form = {name:'',code:'',type:'',phone:'',address:'',nationalIdentifier:''};
const digits=(value:string)=>value.replace(/[\u06f0-\u06f9\u0660-\u0669]/g,c=>String(c.charCodeAt(0)-(c.charCodeAt(0)>=0x6f0?0x6f0:0x660)));
const typeLabel=(type:Customer['type'])=>type==='Person'?'شخص':'شرکت';
export function CustomerMaster({send,companyId,grants}:{send:(path:string,init:RequestInit)=>Promise<Response>;companyId:string;grants:readonly string[]}) {
  const [customers,setCustomers]=useState<Customer[]>([]);
  const [query,setQuery]=useState('');
  const [page,setPage]=useState(1);
  const [total,setTotal]=useState(0);
  const [revision,setRevision]=useState(0);
  const [selected,setSelected]=useState<Customer|null>(null);
  const [mode,setMode]=useState<'create'|'view'|'edit'|null>(null);
  const [form,setForm]=useState<Form>(empty);
  const [busy,setBusy]=useState(false);
  const [loading,setLoading]=useState(false);
  const [message,setMessage]=useState('');
  const canCreate=grants.includes('customer-master-create');
  const canEdit=grants.includes('customer-master-maintain');
  const canDelete=grants.includes('customer-master-delete');
  const validId=!form.nationalIdentifier || (form.type==='Person'?/^\d{10}$/:/^\d{11}$/).test(form.nationalIdentifier);
  const valid=!!form.name.trim() && !!form.code.trim() && !!form.type && validId;
  useEffect(()=>{
    const controller=new AbortController();setLoading(true);setCustomers([]);
    const timer=window.setTimeout(async()=>{
      try {
        const params=new URLSearchParams({q:query.trim(),page:String(page)});
        const response=await send(`/candidate/customers?${params}`,{method:'GET',cache:'no-store',signal:controller.signal});
        if(!response.ok)throw Error();
        const data=await response.json();
        if(!Array.isArray(data.items) || data.items.some((c:Customer)=>c.reference.companyId!==companyId))throw Error();
        if(!controller.signal.aborted){setCustomers(data.items);setTotal(data.total);}
      }catch{if(!controller.signal.aborted)setMessage('خواندن اطلاعات مشتریان انجام نشد.');}
      finally{if(!controller.signal.aborted)setLoading(false);}
    },query?200:0);
    return ()=>{clearTimeout(timer);controller.abort();};
  },[send,companyId,query,page,revision]);
  const refresh=()=>{setPage(1);setRevision(n=>n+1);};
  function open(customer:Customer, nextMode:'view'|'edit') {
    setSelected(customer);setMode(nextMode);setForm({name:customer.name??'',code:customer.code,type:customer.type,phone:customer.phone??'',address:customer.address??'',nationalIdentifier:customer.nationalIdentifier??''});
  }
  async function detail(customer:Customer,nextMode:'view'|'edit') {
    setBusy(true);setMessage('');
    try {
      const response=await send(`/candidate/customers/${encodeURIComponent(customer.reference.id)}`,{method:'GET',cache:'no-store'});
      if(!response.ok)throw Error();
      const data:Customer=await response.json();
      if(data.reference.companyId!==companyId || data.reference.id!==customer.reference.id)throw Error();
      open(data,nextMode);
    }catch{setMessage('اطلاعات مشتری در دسترس نیست.');}finally{setBusy(false);}
  }
  async function save(){
    if(busy || !valid || (mode==='create'?!canCreate:!canEdit || !selected))return;
    setBusy(true);setMessage('');
    try {
      const response=await send(mode==='create'?'/candidate/customers':`/candidate/customers/${encodeURIComponent(selected!.reference.id)}`,{
        method:mode==='create'?'POST':'PUT',headers:{'Content-Type':'application/json'},body:JSON.stringify({...form,expectedVersion:selected?.version})});
      if(!response.ok){const error=await response.json().catch(()=>null);setMessage(error?.code==='DuplicateCode'?'کد مشتری تکراری است.':response.status===409?'اطلاعات مشتری تغییر کرده است. دوباره بخوانید.':'ذخیره اطلاعات انجام نشد.');return;}
      const saved:Customer=await response.json();if(saved.reference.companyId!==companyId)throw Error();
      open(saved,'view');refresh();setMessage('اطلاعات مشتری ذخیره شد.');
    }catch{setMessage('نتیجه ذخیره مشخص نیست. فهرست را دوباره بخوانید.');}finally{setBusy(false);}
  }
  async function remove(customer:Customer){
    if(busy || !canDelete || !window.confirm(`آیا از حذف (غیرفعال‌سازی) مشتری «${customer.name??customer.code}» مطمئن هستید؟`))return;
    setBusy(true);setMessage('');
    try {
      const response=await send(`/candidate/checkpoint/relationships/${encodeURIComponent(customer.reference.id)}/lifecycle`,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({expectedVersion:customer.version,idempotencyKey:crypto.randomUUID(),target:'Inactive'})});
      if(!response.ok)throw Error();
      setMode(null);setSelected(null);refresh();setMessage('مشتری غیرفعال شد.');
    }catch{refresh();setMessage('نتیجه حذف را در فهرست بررسی کنید.');}finally{setBusy(false);}
  }
  const change=(key:keyof Form,value:string)=>setForm(current=>({...current,[key]:value}));
  const readOnly=mode==='view' || busy;
  return <section className="card" dir="rtl" aria-label="اطلاعات مشتریان">
    <h2>فهرست مشتریان</h2>
    <div className="heading-actions"><label>جست‌وجوی نام یا کد مشتری<input type="search" value={query} maxLength={128} onChange={e=>{setQuery(e.target.value);setPage(1);}}/></label>
      {canCreate && <button type="button" disabled={busy} onClick={()=>{setSelected(null);setForm(empty);setMode('create');setMessage('');}}>ایجاد مشتری</button>}
      <button type="button" className="secondary" disabled={busy} onClick={refresh}>به‌روزرسانی</button></div>
    <div className="acceptance-lines"><table><thead><tr><th>نام مشتری</th><th>کد مشتری</th><th>نوع مشتری</th><th>شماره تماس</th><th>عملیات</th></tr></thead><tbody>
      {customers.map(c=><tr key={c.reference.id}><td>{c.name||'—'}</td><td><bdi>{c.code}</bdi></td><td>{typeLabel(c.type)}</td><td><bdi>{c.phone||'—'}</bdi></td><td><div className="heading-actions"><button type="button" className="secondary" disabled={busy} onClick={()=>void detail(c,'view')}>مشاهده</button>{canEdit && <button type="button" disabled={busy} onClick={()=>void detail(c,'edit')}>ویرایش</button>}{canDelete && <button type="button" className="secondary" disabled={busy} onClick={()=>void remove(c)}>حذف</button>}</div></td></tr>)}
    </tbody></table></div>
    {loading?<p role="status">در حال خواندن…</p>:!customers.length?<p>مشتری یافت نشد.</p>:null}
    <div className="heading-actions"><button type="button" className="secondary" disabled={loading||page===1} onClick={()=>setPage(n=>n-1)}>صفحهٔ قبل</button><span>صفحه {page} از {Math.max(1,Math.ceil(total/25))}</span><button type="button" className="secondary" disabled={loading||page*25>=total} onClick={()=>setPage(n=>n+1)}>صفحهٔ بعد</button></div>
    {mode && <form onSubmit={e=>{e.preventDefault();void save();}}>
      <h3>{mode==='create'?'ایجاد مشتری':mode==='edit'?'ویرایش مشتری':'جزئیات مشتری'}</h3>
      <label>نام مشتری<input required maxLength={200} value={form.name} readOnly={readOnly} onChange={e=>change('name',e.target.value)}/></label>
      <label>کد مشتری<input required maxLength={128} value={form.code} readOnly={readOnly} onChange={e=>change('code',e.target.value)}/></label>
      <label>نوع مشتری<select required value={form.type} disabled={mode!=='create'||busy} onChange={e=>change('type',e.target.value)}><option value="">انتخاب کنید</option><option value="Person">شخص</option><option value="Company">شرکت</option></select></label>
      <label>شماره تماس<input type="tel" dir="ltr" maxLength={50} value={form.phone} readOnly={readOnly} onChange={e=>change('phone',digits(e.target.value))}/></label>
      <label>{form.type==='Company'?'شناسه ملی':'کد ملی'}<input dir="ltr" inputMode="numeric" maxLength={form.type==='Company'?11:10} value={form.nationalIdentifier} readOnly={readOnly} onChange={e=>change('nationalIdentifier',digits(e.target.value))}/></label>
      {!validId && <p role="alert">{form.type==='Company'?'شناسه ملی باید ۱۱ رقم باشد.':'کد ملی باید ۱۰ رقم باشد.'}</p>}
      <label>نشانی<textarea rows={4} maxLength={2000} value={form.address} readOnly={readOnly} onChange={e=>change('address',e.target.value)}/></label>
      <div className="heading-actions">{mode!=='view' && <button type="submit" disabled={busy||!valid}>ذخیره</button>}{mode==='view' && canEdit && <button type="button" disabled={busy} onClick={()=>setMode('edit')}>ویرایش</button>}<button type="button" className="secondary" disabled={busy} onClick={()=>{setMode(null);setSelected(null);}}>بستن</button></div>
    </form>}
    {message && <p role="status">{message}</p>}
  </section>;
}
