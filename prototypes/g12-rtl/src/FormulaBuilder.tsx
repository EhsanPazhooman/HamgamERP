import {useEffect,useId,useState,type ReactNode} from 'react';
import {BundleReferenceSelector,displayUnit,type BundleTransport} from './BundleItems';
import {CustomerOrderReferenceSelector} from './CustomerOrderReferenceSelector';
import {formulaDigits as digits,formulaReply as reply,FormulaRequestError} from './formula-request';
import './formula-builder.css';

type Header={id:string;code:string;name:string;description:string|null;active:boolean;version:string};
type Binding={kind:'Product'|'Bundle';id:string};
type Target={binding:Binding;label:string;code:string|null;uom:string|null};
type Variable={identifier:string;label:string;unitLabel:string|null;defaultValue:string|null};
type Expression={identifier:string;label:string;expression:string;binding:Binding|null};
type Program={variables:Variable[];formulas:Expression[]};
type Detail={set:Header;program:Program;targets:Target[]};
type Draft={code:string;name:string;description:string;variables:(Variable & {key:string})[];
  formulas:(Expression & {key:string;target:Target|null;kind:Binding['kind']|''})[]};
type Page={items:Header[];nextCursor:string|null};
type Preview={results:{identifier:string;label:string;value:string}[];
  items:{identifier:string;target:Target;quantity:string}[]};

const base='/candidate/formula-sets';
const tabs=['متغیرها','فرمول‌ها','خروجی‌ها','آزمایش'];
const post=(body:object,method='POST'):RequestInit=>({
  method,headers:{'Content-Type':'application/json'},body:JSON.stringify(body)
});

function newDraft(detail?:Detail):Draft {
  return {
    code:detail?.set.code ?? '',name:detail?.set.name ?? '',description:detail?.set.description ?? '',
    variables:detail?.program.variables.map(variable=>({...variable,key:crypto.randomUUID()})) ?? [],
    formulas:detail?.program.formulas.map(formula=>({
      ...formula,key:crypto.randomUUID(),kind:formula.binding?.kind ?? '',
      target:detail.targets.find(x=>x.binding.kind===formula.binding?.kind && x.binding.id===formula.binding.id) ?? null
    })) ?? []
  };
}

export function FormulaBuilder({send,companyId,grants}:{send:BundleTransport;companyId:string;grants:readonly string[]}) {
  const [query,setQuery]=useState('');
  const [page,setPage]=useState<Page|null>(null);
  const [cursors,setCursors]=useState<(string|null)[]>([null]);
  const [revision,refresh]=useState(0);
  const [listError,setListError]=useState('');
  const [detail,setDetail]=useState<Detail|null>(null);
  const [mode,setMode]=useState<'create'|'edit'|'read'|null>(null);
  const [busy,setBusy]=useState(false);
  const [message,setMessage]=useState('');
  const [error,setError]=useState('');
  const canCreate=grants.includes('product-create');
  const canEdit=grants.includes('product-price-maintain');
  const cursor=cursors.at(-1);

  useEffect(()=>{
    const request=new AbortController();
    const timer=window.setTimeout(async()=>{
      try{
        const params=new URLSearchParams({q:query.trim()});
        if(cursor)params.set('cursor',cursor);
        const result=await reply<Page>(await send(base+'?'+params,{method:'GET',signal:request.signal,cache:'no-store'}));
        if(!request.signal.aborted){setPage(result);setListError('');}
      }catch{if(!request.signal.aborted)setListError('خواندن فهرست در دسترس نیست.');}
    },query?220:0);
    return ()=>{window.clearTimeout(timer);request.abort();};
  },[send,query,cursor,revision]);

  async function read(id:string) {
    const selected=await reply<Detail>(await send(base+'/'+encodeURIComponent(id),{method:'GET',cache:'no-store'}));
    if(selected.set.id!==id)throw Error('خواندن مجموعه در دسترس نیست.');
    setDetail(selected);
    setMode('read');
  }

  async function open(id:string) {
    setBusy(true);setMessage('');setError('');
    try{await read(id);}
    catch(fault){setError(fault instanceof FormulaRequestError?fault.message:'خواندن مجموعه در دسترس نیست.');}
    finally{setBusy(false);}
  }

  async function save(draft?:{code:string;name:string;description:string;program:Program}) {
    const selected=detail?.set;
    if(busy || (selected?!canEdit:!canCreate))return;
    if(!draft && (!selected?.active || !window.confirm('مجموعه فرمول غیرفعال شود؟')))return;
    const path=selected?base+'/'+encodeURIComponent(selected.id):base;
    const config=draft?post({...draft,expectedVersion:selected?.version},selected?'PUT':'POST'):post({expectedVersion:selected?.version});
    setBusy(true);setMessage('');setError('');
    try{
      const result=await reply<{id:string}>(await send(path+(draft?'':'/deactivate'),config));
      setMode(null);setDetail(null);setCursors([null]);refresh(x=>x+1);
      setMessage(draft?'مجموعه فرمول ذخیره شد.':'مجموعه فرمول غیرفعال شد.');
      try{await read(result.id);}
      catch{setError('برای مشاهدهٔ تغییر، مجموعه را از فهرست باز کنید.');}
    }catch(fault){setError(fault instanceof FormulaRequestError?fault.message:'نتیجهٔ ثبت مشخص نیست. فهرست را دوباره بخوانید.');}
    finally{setBusy(false);}
  }

  const writing=mode==='edit' || mode==='create';
  return <section className="card bundle-workspace formula-builder" dir="rtl" aria-label="فرمول‌ساز">
    <div className="bundle-toolbar">
      <label>جست‌وجوی نام یا کد مجموعه<input type="search" value={query} maxLength={200} onChange={e=>{
        setPage(null);setListError('');setCursors([null]);setQuery(e.target.value);
      }}/></label>
      <button type="button" disabled={busy} onClick={()=>{setPage(null);setListError('');refresh(x=>x+1);}}>خواندن دوباره</button>
      {canCreate && <button type="button" className="button" disabled={busy || writing} onClick={()=>{
        setDetail(null);setError('');setMessage('');setMode('create');
      }}>ایجاد مجموعه فرمول</button>}
    </div>
    {listError?<p role="alert">{listError}</p>:!page?<p role="status">در حال خواندن فهرست…</p>:
      page.items.length===0?<p>مجموعه‌ای یافت نشد.</p>:
      <div className="bundle-table"><table aria-label="فهرست مجموعه‌های فرمول">
        <thead><tr><th scope="col">کد</th><th scope="col">نام</th><th scope="col">وضعیت</th><th scope="col">عملیات</th></tr></thead>
        <tbody>{page.items.map(item=><tr key={item.id}>
          <td><bdi>{item.code}</bdi></td><td>{item.name}</td><td>{item.active?'فعال':'غیرفعال'}</td>
          <td><button type="button" disabled={busy || writing} aria-label={'مشاهده '+item.name} onClick={()=>void open(item.id)}>مشاهده</button></td>
        </tr>)}</tbody>
      </table></div>}
    {(cursors.length>1 || page?.nextCursor) && <div className="bundle-toolbar">
      <button type="button" disabled={cursors.length===1} onClick={()=>{setPage(null);setCursors(cursors.slice(0,-1));}}>صفحهٔ قبل</button>
      <button type="button" disabled={!page?.nextCursor} onClick={()=>{
        if(page?.nextCursor){setPage(null);setCursors([...cursors,page.nextCursor]);}
      }}>صفحهٔ بعد</button>
    </div>}
    {mode && <FormulaEditor key={mode+':'+(detail?.set.version ?? 'new')} send={send} companyId={companyId} detail={detail ?? undefined}
      editing={writing} busy={busy} onSave={draft=>void save(draft)} actions={<>
        {writing && <button type="button" disabled={busy} onClick={()=>{setError('');setMode(detail?'read':null);}}>انصراف</button>}
        {mode==='read' && detail && <>
          {canEdit && <button type="button" disabled={busy} onClick={()=>{setMessage('');setError('');setMode('edit');}}>ویرایش</button>}
          {canEdit && detail.set.active && <button type="button" disabled={busy} onClick={()=>void save()}>غیرفعال کردن</button>}
          <button type="button" disabled={busy} onClick={()=>void open(detail.set.id)}>به‌روزرسانی جزئیات</button>
        </>}
      </>}/>}
    {error && <p role="alert">{error}</p>}
    {message && <p role="status">{message}</p>}
  </section>;
}

function FormulaEditor({send,companyId,detail,editing,busy,onSave,actions}:{
  send:BundleTransport;companyId:string;detail?:Detail;editing:boolean;busy:boolean;actions:ReactNode;
  onSave:(draft:{code:string;name:string;description:string;program:Program})=>void;
}) {
  const [draft,setDraft]=useState(()=>newDraft(detail));
  const [tab,setTab]=useState(0);
  const [inputs,setInputs]=useState<Record<string,string>>({});
  const [preview,setPreview]=useState<Preview|null>(null);
  const [testing,setTesting]=useState(false);
  const [error,setError]=useState('');
  const tabId=useId();
  const disabled=busy || testing;
  const missingBinding=draft.formulas.some(row=>row.kind && !row.binding);
  function change(next:Draft){setDraft(next);setPreview(null);setError('');}
  function variable(index:number,part:Partial<Variable>){
    change({...draft,variables:draft.variables.map((x,i)=>i===index?{...x,...part}:x)});
  }
  function formula(index:number,part:Partial<Draft['formulas'][number]>){
    change({...draft,formulas:draft.formulas.map((x,i)=>i===index?{...x,...part}:x)});
  }
  function move<T>(rows:T[],index:number,step:number){
    const next=[...rows];
    [next[index],next[index+step]]=[next[index+step],next[index]];
    return next;
  }
  function program():Program {
    return {
      variables:draft.variables.map(({identifier,label,unitLabel,defaultValue})=>({
        identifier:identifier.trim(),label,unitLabel:unitLabel?.trim() || null,defaultValue:defaultValue?.trim()?digits(defaultValue):null
      })),
      formulas:draft.formulas.map(({identifier,label,expression,binding})=>({identifier:identifier.trim(),label,expression,binding}))
    };
  }
  async function test(){
    if(disabled || missingBinding)return;
    setTesting(true);setError('');setPreview(null);
    try{
      const values=draft.variables.flatMap(row=>inputs[row.key]?.trim()?[{identifier:row.identifier.trim(),value:digits(inputs[row.key])}]:[]);
      setPreview(await reply<Preview>(await send(base+'/preview',post({program:program(),inputs:values}))));
    }catch(fault){setError(fault instanceof FormulaRequestError?fault.message:'انجام آزمایش در دسترس نیست.');}
    finally{setTesting(false);}
  }
  function rowActions(index:number,count:number,onMove:(step:number)=>void,remove:()=>void) {
    return editing && <div className="formula-row-actions">
      <button type="button" aria-label="انتقال به بالا" disabled={disabled || index===0} onClick={()=>onMove(-1)}>↑</button>
      <button type="button" aria-label="انتقال به پایین" disabled={disabled || index===count-1} onClick={()=>onMove(1)}>↓</button>
      <button type="button" disabled={disabled} onClick={remove}>حذف</button>
    </div>;
  }
  return <section className="formula-editor bundle-workspace" aria-label="جزئیات مجموعه فرمول">
    <h3>{editing?(detail?'ویرایش مجموعه فرمول':'ایجاد مجموعه فرمول'):detail?.set.name}</h3>
    {editing?<><div className="bundle-fields">
      <label>کد مجموعه<input dir="auto" value={draft.code} maxLength={100} disabled={disabled} onChange={e=>change({...draft,code:e.target.value})}/></label>
      <label>نام مجموعه<input value={draft.name} maxLength={200} disabled={disabled} onChange={e=>change({...draft,name:e.target.value})}/></label>
    </div><label>توضیحات (اختیاری)<textarea rows={2} maxLength={2000} value={draft.description} disabled={disabled}
      onChange={e=>change({...draft,description:e.target.value})}/></label></>:<>
      <p><bdi>{detail?.set.code}</bdi> · {detail?.set.active?'فعال':'غیرفعال'}</p>
      {detail?.set.description && <p className="order-notes">{detail.set.description}</p>}
    </>}
    <div className="formula-tabs" role="tablist" aria-label="بخش‌های فرمول‌ساز">
      {tabs.map((name,i)=><button key={name} type="button" id={tabId+'-'+i} role="tab" tabIndex={i===tab?0:-1}
        aria-selected={i===tab} aria-controls={tabId+'-panel-'+i} onClick={()=>setTab(i)} onKeyDown={e=>{
          let next=i;
          if(e.key==='ArrowLeft')next=(i+1)%tabs.length;
          else if(e.key==='ArrowRight')next=(i-1+tabs.length)%tabs.length;
          else if(e.key==='Home')next=0;
          else if(e.key==='End')next=tabs.length-1;
          else return;
          e.preventDefault();
          setTab(next);document.getElementById(tabId+'-'+next)?.focus();
        }}>{name}</button>)}
    </div>
    {tabs.map((name,index)=><div key={name} role="tabpanel" id={tabId+'-panel-'+index} aria-labelledby={tabId+'-'+index} hidden={index!==tab}>
      {index===tab && <div className="formula-panel">
        {tab===0 && <>
          {draft.variables.length===0 && <p>متغیری تعریف نشده است.</p>}
          {draft.variables.map((row,i)=><div key={row.key} className="formula-row">
            {editing?<div className="formula-fields">
              <label>شناسه<input dir="ltr" maxLength={64} value={row.identifier} disabled={disabled} onChange={e=>variable(i,{identifier:e.target.value})}/></label>
              <label>عنوان<input maxLength={200} value={row.label} disabled={disabled} onChange={e=>variable(i,{label:e.target.value})}/></label>
              <label>واحد (اختیاری)<input maxLength={64} value={row.unitLabel ?? ''} disabled={disabled} onChange={e=>variable(i,{unitLabel:e.target.value})}/></label>
              <label>پیش‌فرض (اختیاری)<input dir="ltr" inputMode="decimal" maxLength={64} value={row.defaultValue ?? ''} disabled={disabled} onChange={e=>variable(i,{defaultValue:e.target.value})}/></label>
            </div>:<p>{row.label} · <bdi>{row.identifier}</bdi>{row.unitLabel && ' · '+row.unitLabel}{row.defaultValue!=null && <> · <bdi>{row.defaultValue}</bdi></>}</p>}
            {rowActions(i,draft.variables.length,step=>change({...draft,variables:move(draft.variables,i,step)}),
              ()=>change({...draft,variables:draft.variables.filter(x=>x.key!==row.key)}))}
          </div>)}
          {editing && <button type="button" disabled={disabled || draft.variables.length>=64} onClick={()=>change({...draft,variables:[
            ...draft.variables,{key:crypto.randomUUID(),identifier:'',label:'',unitLabel:null,defaultValue:null}
          ]})}>افزودن متغیر</button>}
        </>}
        {tab===1 && <>
          {editing && <details className="formula-help"><summary>راهنمای توابع و عملگرها</summary>
            <p><code dir="ltr">+ - * / ^ % ( )</code> · عبارت را با اعداد انگلیسی و جداکنندهٔ <code>,</code> بنویسید.</p>
            <dl>
              <dt><code dir="ltr">SUM(a, b), MIN(a, b), MAX(a, b)</code></dt><dd>جمع، کمینه و بیشینهٔ یک یا چند مقدار</dd>
              <dt><code dir="ltr">ABS(a)</code></dt><dd>قدر مطلق</dd>
              <dt><code dir="ltr">ROUND(a, n), ROUNDUP(a, n), ROUNDDOWN(a, n)</code></dt><dd>گرد کردن به نزدیک‌ترین مقدار، دور از صفر و به سمت صفر</dd>
              <dt><code dir="ltr">IF(a &gt; b, a, b)</code></dt><dd>فقط شاخهٔ انتخاب‌شده محاسبه می‌شود. مقایسه‌ها <code dir="ltr">= &lt;&gt; &lt; &lt;= &gt; &gt;=</code></dd>
            </dl>
          </details>}
          {draft.formulas.length===0 && <p>فرمولی تعریف نشده است.</p>}
          {draft.formulas.map((row,i)=>{
            const available=[...draft.variables,...draft.formulas.slice(0,i)].map(x=>x.identifier.trim()).filter(Boolean);
            const expressionId=tabId+'-expression-'+row.key;
            return <div key={row.key} className="formula-row">
              {editing?<><div className="bundle-fields">
                <label>شناسهٔ نتیجه<input dir="ltr" maxLength={64} value={row.identifier} disabled={disabled} onChange={e=>formula(i,{identifier:e.target.value})}/></label>
                <label>عنوان نتیجه<input maxLength={200} value={row.label} disabled={disabled} onChange={e=>formula(i,{label:e.target.value})}/></label>
              </div><label>عبارت<textarea id={expressionId} className="formula-expression" dir="ltr" rows={2} maxLength={1024} value={row.expression}
                placeholder="=IF(width > 0, ROUNDUP(width * 2, 0), 0)" disabled={disabled} onChange={e=>formula(i,{expression:e.target.value})}/></label>
              {available.length>0 && <div className="formula-references"><span>ارجاع‌های قابل استفاده</span>
                {[...new Set(available)].map(name=><button type="button" key={name} disabled={disabled || row.expression.length+name.length>1024}
                  aria-label={'افزودن '+name+' به عبارت'} onClick={()=>{
                    const field=document.getElementById(expressionId) as HTMLTextAreaElement;
                    const start=field.selectionStart;
                    formula(i,{expression:row.expression.slice(0,start)+name+row.expression.slice(field.selectionEnd)});
                    requestAnimationFrame(()=>{field.focus();field.setSelectionRange(start+name.length,start+name.length);});
                  }}><bdi>{name}</bdi></button>)}
              </div>}</>:<p>{row.label} · <bdi>{row.identifier}</bdi> · <code dir="ltr">{row.expression}</code></p>}
              {rowActions(i,draft.formulas.length,step=>change({...draft,formulas:move(draft.formulas,i,step)}),
                ()=>change({...draft,formulas:draft.formulas.filter(x=>x.key!==row.key)}))}
            </div>;
          })}
          {editing && <button type="button" disabled={disabled || draft.formulas.length>=64} onClick={()=>change({...draft,formulas:[
            ...draft.formulas,{key:crypto.randomUUID(),identifier:'',label:'',expression:'',binding:null,kind:'',target:null}
          ]})}>افزودن فرمول</button>}
        </>}
        {tab===2 && <>
          {draft.formulas.length===0 && <p>ابتدا یک فرمول اضافه کنید.</p>}
          {draft.formulas.map((row,i)=><div key={row.key} className="formula-row">
            <strong>{row.label || row.identifier || 'فرمول بدون عنوان'}</strong>
            {editing?<div className="bundle-fields">
              <label>نوع خروجی<select value={row.kind} disabled={disabled} onChange={e=>formula(i,{kind:e.target.value as typeof row.kind,binding:null,target:null})}>
                <option value="">نتیجهٔ میانی</option><option value="Product">کالا</option><option value="Bundle">پکیج</option>
              </select></label>
              {row.kind==='Product' && <CustomerOrderReferenceSelector send={send} companyId={companyId} type="Product" configuredUnitOnly disabled={disabled}
                value={row.binding?{reference:{companyId,objectType:'Product',id:row.binding.id},displayName:row.target?.label ?? row.binding.id,code:row.target?.code ?? undefined}:null}
                onSelect={item=>{
                  const binding:Binding|null=item?{kind:'Product',id:item.reference.id}:null;
                  formula(i,{binding,target:item && binding?{binding,label:item.displayName || 'کالای بدون نام',code:item.code ?? null,uom:item.uom ?? null}:null});
                }}/>}
              {row.kind==='Bundle' && <BundleReferenceSelector master send={send} disabled={disabled}
                value={row.binding?{reference:{id:row.binding.id},displayName:row.target?.label ?? row.binding.id,code:row.target?.code ?? ''}:null}
                onSelect={item=>{
                  const binding:Binding|null=item?{kind:'Bundle',id:item.reference.id}:null;
                  formula(i,{binding,target:item && binding?{binding,label:item.displayName,code:item.code,uom:null}:null});
                }}/>}
            </div>:<span>{row.binding?(row.target?.label ?? row.binding.id):'نتیجهٔ میانی'}</span>}
            {row.binding && !row.target && <small>خروجی انتخاب‌شده در دسترس نیست.</small>}
          </div>)}
        </>}
        {tab===3 && <>
          {draft.variables.length>0 && <div className="formula-fields">
            {draft.variables.map(row=><label key={row.key}>{row.label || row.identifier || 'متغیر بدون عنوان'}{row.unitLabel?' ('+row.unitLabel+')':''}
              <input dir="ltr" inputMode="decimal" maxLength={64} placeholder={row.defaultValue ?? ''} value={inputs[row.key] ?? ''} disabled={disabled}
                onChange={e=>{setInputs({...inputs,[row.key]:e.target.value});setPreview(null);setError('');}}/>
            </label>)}
          </div>}
          {missingBinding && <p>انتخاب کالا یا پکیج را در بخش خروجی‌ها کامل کنید.</p>}
          <button type="button" className="button" disabled={disabled || missingBinding || draft.formulas.length===0}
            onClick={()=>void test()}>{testing?'در حال محاسبه…':'اجرای آزمایش'}</button>
          {error && <p role="alert">{error}</p>}
          {preview && <div className="formula-preview" aria-live="polite">
            <div className="bundle-table"><table aria-label="نتیجهٔ فرمول‌ها">
              <thead><tr><th scope="col">نتیجه</th><th scope="col">مقدار</th></tr></thead>
              <tbody>{preview.results.map(x=><tr key={x.identifier}><td>{x.label} · <bdi>{x.identifier}</bdi></td><td><bdi>{x.value}</bdi></td></tr>)}</tbody>
            </table></div>
            {preview.items.length===0?<p>قلمی پیشنهاد نشد.</p>:<div className="bundle-table"><table aria-label="اقلام پیشنهادی">
              <thead><tr><th scope="col">نوع</th><th scope="col">نام</th><th scope="col">مقدار</th><th scope="col">واحد</th></tr></thead>
              <tbody>{preview.items.map(x=><tr key={x.identifier}><td>{x.target.binding.kind==='Bundle'?'پکیج':'کالا'}</td><td>{x.target.label}</td>
                <td><bdi>{x.quantity}</bdi></td><td>{x.target.binding.kind==='Bundle'?'پکیج':displayUnit(x.target.uom)}</td></tr>)}</tbody>
            </table></div>}
          </div>}
        </>}
      </div>}
    </div>)}
    <div className="bundle-toolbar">
      {editing && <button className="button" type="button" disabled={disabled || missingBinding || !draft.code.trim() || !draft.name.trim() || !draft.formulas.length}
        onClick={()=>onSave({code:draft.code,name:draft.name,description:draft.description,program:program()})}>ذخیره مجموعه</button>}
      {actions}
    </div>
  </section>;
}
