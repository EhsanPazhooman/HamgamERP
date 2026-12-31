import {useCallback,useEffect,useRef,useState} from 'react';
import {displayUnit,type BundleComponent,type BundleTransport,type ItemDraft,type OrderBundleDraft} from './BundleItems';
import {ReferencePicker,type ReferencePage} from './CustomerOrderReferenceSelector';
import {formulaDigits,formulaReply,FormulaRequestError} from './formula-request';
import {positiveQuantity} from './quantity-input';
import './formula-builder.css';

type Choice={reference:{id:string};displayName:string;code:string};
type Definition={id:string;version:string;variables:{identifier:string;label:string;unitLabel:string|null;defaultValue:string|null}[]};
type Output={target:{binding:{kind:'Product'|'Bundle';id:string};label:string;code:string|null;uom:string|null};
  quantity:string;lines?:BundleComponent[]|null};
type Calculation={companyId:string;actorId:string;previewId:string;items:Output[]};
type Preview={result:Calculation;request:{expectedVersion:string;inputs:{identifier:string;value:string}[]}};
const base='/candidate/reference/formula-sets';

export function OrderFormulaPanel({send,scope,disabled,onBusy,onAppend}:{
  send:BundleTransport;scope:{companyId:string;actorId:string};disabled:boolean;onBusy:(busy:boolean)=>void;
  onAppend:(lines:ItemDraft[],bundles:OrderBundleDraft[])=>void;
}) {
  const [choice,setChoice]=useState<Choice|null>(null);
  const [definition,setDefinition]=useState<Definition|null>(null);
  const [inputs,setInputs]=useState(new Map<string,string>());
  const [preview,setPreview]=useState<Preview|null>(null);
  const [busy,setBusy]=useState(false);
  const [error,setError]=useState('');
  const [message,setMessage]=useState('');
  const request=useRef<AbortController|null>(null);
  useEffect(()=>()=>{if(request.current){request.current.abort();request.current=null;onBusy(false);}},[onBusy]);

  const load=useCallback(async(q:string,cursor:string|null,signal:AbortSignal):Promise<ReferencePage<Choice>>=>{
    const query=new URLSearchParams({q});
    if(cursor)query.set('cursor',cursor);
    return formulaReply(await send(base+'?'+query,{method:'GET',cache:'no-store',signal}));
  },[send]);

  function clearPreview(){setPreview(null);setError('');setMessage('');}

  async function run(work:(signal:AbortSignal)=>Promise<void>) {
    if(disabled || request.current)return;
    const controller=new AbortController();
    request.current=controller;
    setBusy(true);onBusy(true);
    try{await work(controller.signal);}
    catch(fault){
      if(controller.signal.aborted)return;
      if(fault instanceof FormulaRequestError){
        if(fault.code==='StaleConflict' || fault.code==='NotFound')
          setError('فرمول یا اقلام آن تغییر کرده‌اند. فرمول را دوباره بخوانید و محاسبه کنید.');
        else if(fault.code==='InvalidBundleComponent')setError('یکی از اقلام پکیج برای سفارش قابل انتخاب نیست.');
        else if(fault.code==='InvalidBundleQuantity')setError('مقدار یکی از اقلام پکیج خارج از دامنهٔ قابل ثبت است.');
        else if(fault.code==='TooManyOrderLines')setError('تعداد اقلام حاصل از این محاسبه بیش از حد مجاز است.');
        else if(fault.code==='InvalidBinding')setError('یکی از کالاها یا پکیج‌های نتیجه دیگر در دسترس نیست.');
        else setError(fault.message);
      }else setError('انجام درخواست فرمول ممکن نیست. دوباره تلاش کنید.');
    }finally{
      if(!controller.signal.aborted){request.current=null;setBusy(false);onBusy(false);}
    }
  }

  function select(item:Choice|null) {
    if(disabled || request.current)return;
    setChoice(item);setDefinition(null);setInputs(new Map());clearPreview();
    if(!item)return;
    void run(async signal=>{
      const id=item.reference.id;
      const data=await formulaReply<Definition>(await send(base+'/'+encodeURIComponent(id),{method:'GET',cache:'no-store',signal}));
      if(data.id!==id || !data.version || !Array.isArray(data.variables))throw Error();
      if(!signal.aborted)setDefinition(data);
    });
  }

  async function calculate(action:'preview'|'confirm',id:string,body:Preview['request'] & {previewId?:string},signal:AbortSignal) {
    const result=await formulaReply<Calculation>(await send(base+'/'+encodeURIComponent(id)+'/'+action,{
      method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body),signal
    }));
    if(result.companyId!==scope.companyId || result.actorId!==scope.actorId || !result.previewId ||
      !Array.isArray(result.items) || result.items.some(x=>!x.target?.binding?.id || !x.target.label ||
        !['Product','Bundle'].includes(x.target.binding.kind) || !positiveQuantity(x.quantity)))throw Error();
    return result;
  }

  function execute(){
    if(!definition || disabled || request.current)return;
    clearPreview();
    const body={expectedVersion:definition.version,inputs:definition.variables.flatMap(({identifier})=>{
      const value=formulaDigits(inputs.get(identifier) ?? '');
      return value?[{identifier,value}]:[];
    })};
    void run(async signal=>{
      const result=await calculate('preview',definition.id,body,signal);
      if(!signal.aborted)setPreview({result,request:body});
    });
  }

  function confirm(){
    if(!definition || !preview?.result.items.length || disabled || request.current)return;
    const previous=preview;
    clearPreview();
    void run(async signal=>{
      const result=await calculate('confirm',definition.id,{...previous.request,previewId:previous.result.previewId},signal);
      if(signal.aborted)return;
      if(result.previewId!==previous.result.previewId || result.items.length!==previous.result.items.length)throw Error();
      const lines:ItemDraft[]=[];
      const bundles:OrderBundleDraft[]=[];
      for(const item of result.items){
        if(!item.lines?.length)throw Error();
        const draft=item.lines.map(({product,quantity})=>{
          const amount=positiveQuantity(quantity);
          if(!amount || product?.reference?.companyId!==scope.companyId || product.reference.objectType!=='Product' ||
            !product.reference.id || product.kind!=='Good' || !product.uom)throw Error();
          return {id:crypto.randomUUID(),product,quantity:amount};
        });
        if(item.target.binding.kind==='Bundle'){
          if(!item.target.code)throw Error();
          bundles.push({bundle:{groupId:crypto.randomUUID(),code:item.target.code,name:item.target.label},lines:draft});
        }else{
          if(draft.length!==1 || draft[0].product.reference.id!==item.target.binding.id ||
            draft[0].product.uom!==item.target.uom || draft[0].quantity!==item.quantity)throw Error();
          lines.push(draft[0]);
        }
      }
      onAppend(lines,bundles);
      setMessage('نتایج به اقلام سفارش اضافه شد.');
    });
  }

  return <details className="order-formula-panel">
    <summary>اجرای فرمول</summary>
    <div className="formula-panel">
      <ReferencePicker label="مجموعه فرمول" searchLabel="جست‌وجوی فرمول بر اساس نام یا کد" placeholder="نام یا کد مجموعه"
        fallback="مجموعه فرمول" noResults="مجموعه فرمول فعالی پیدا نشد." value={choice} load={load} disabled={disabled || busy} onSelect={select}/>
      {definition && definition.variables.length>0 && <div className="formula-fields">
        {definition.variables.map(variable=><label key={variable.identifier}>
          <span>{variable.label}{variable.unitLabel?' ('+variable.unitLabel+')':''}</span>
          <input dir="ltr" inputMode="decimal" maxLength={64} value={inputs.get(variable.identifier) ?? ''} disabled={disabled || busy}
            placeholder={variable.defaultValue ?? undefined} onChange={event=>{
              setInputs(new Map(inputs).set(variable.identifier,event.target.value));clearPreview();
            }}/>
          {variable.defaultValue!==null && <small>پیش‌فرض <bdi>{variable.defaultValue}</bdi></small>}
        </label>)}
      </div>}
      {choice && <div className="bundle-toolbar">
        {definition && <button type="button" className="button" onClick={execute} disabled={disabled || busy}>محاسبه</button>}
        <button type="button" onClick={()=>select(choice)} disabled={disabled || busy}>خواندن دوباره فرمول</button>
      </div>}
      {busy && <p role="status">در حال انجام درخواست…</p>}
      {error && <p role="alert">{error}</p>}
      {message && <p role="status">{message}</p>}
      {preview && (preview.result.items.length>0?<div className="formula-preview">
        <div className="bundle-table"><table aria-label="پیش‌نمایش خروجی فرمول">
          <thead><tr><th scope="col">نوع</th><th scope="col">نام</th><th scope="col">مقدار</th><th scope="col">واحد</th></tr></thead>
          <tbody>{preview.result.items.map(({target,quantity},index)=><tr key={index}>
            <td>{target.binding.kind==='Bundle'?'پکیج':'کالا'}</td><td>{target.label}</td><td><bdi>{quantity}</bdi></td>
            <td>{target.binding.kind==='Bundle'?'پکیج':displayUnit(target.uom)}</td>
          </tr>)}</tbody>
        </table></div>
        <button type="button" className="button" onClick={confirm} disabled={disabled || busy}>افزودن نتایج به سفارش</button>
      </div>:<p role="status">قلمی پیشنهاد نشد.</p>)}
    </div>
  </details>;
}
