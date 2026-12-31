import {useCallback,useEffect,useId,useRef,useState} from 'react';

type ReferenceType = 'CustomerRelationship' | 'Product';
export type OrderCreateReference = {
  reference:{companyId:string;objectType:ReferenceType;id:string};
  displayName?:string|null;
  kind?:string;
  uom?:string|null;
  code?:string;
};
type LookupItem = OrderCreateReference & {state?:string;party?:{id:string;type:string}};
type Props = {
  send:(path:string,init:RequestInit)=>Promise<Response>;
  companyId:string;
  type:ReferenceType;
  value:OrderCreateReference|null;
  onSelect:(item:OrderCreateReference|null)=>void;
  disabled?:boolean;
  includeServices?:boolean;
  configuredUnitOnly?:boolean;
};
const pageSize=25;
type PickerItem={reference:{id:string};displayName?:string|null;code?:string};
export type ReferencePage<T>={items:T[];nextCursor:string|null};
export class ReferenceLookupError extends Error {}

export function CustomerOrderReferenceSelector({send,companyId,type,value,onSelect,disabled,includeServices=false,configuredUnitOnly=false}:Props) {
  const customer=type==='CustomerRelationship';
  const load=useCallback(async(search:string,cursor:string|null,signal:AbortSignal):Promise<ReferencePage<OrderCreateReference>>=>{
    const params=new URLSearchParams({limit:String(pageSize)});
    if(search)params.set('q',search);
    if(cursor)params.set('cursor',cursor);
    const response=await send(`/candidate/reference/${customer?'customer-relationships':'products'}?${params}`,{method:'GET',cache:'no-store',signal});
    if(response.status===401 || response.status===403)throw new ReferenceLookupError('دسترسی به این فهرست مجاز نیست.');
    if(!response.ok)throw Error();
    const result=await response.json();
    if(!Array.isArray(result?.items) || result.items.some((item:LookupItem)=>item?.reference?.companyId!==companyId ||
      item.reference.objectType!==type || (customer && (item.state!=='Active' || !item.party?.id || !['Person','Company'].includes(item.party.type)))))throw Error();
    return {...result,items:result.items.filter((item:LookupItem)=>customer ||
      (includeServices || item.kind==='Good') && (!configuredUnitOnly || !!item.uom))
      .map((item:LookupItem)=>({...item,code:item.code ?? item.reference.id}))};
  },[companyId,customer,configuredUnitOnly,includeServices,send,type]);
  return <ReferencePicker label={customer?'مشتری':'کالا'} searchLabel={`جست‌وجوی ${customer?'مشتری':'کالا'} بر اساس نام یا کد`}
    placeholder={`جست‌وجوی نام یا کد ${customer?'مشتری':'کالا'}`} fallback={customer?'مشتری بدون نام':'کالای بدون نام'}
    noResults="موردی مطابق جست‌وجو پیدا نشد." value={value} onSelect={onSelect} disabled={disabled} load={load} searchLimit={customer?100:200}/>;
}

export function ReferencePicker<T extends PickerItem>({label,searchLabel,placeholder,fallback,noResults,value,onSelect,disabled,load,help,searchLimit=100}:{
  label:string;searchLabel:string;placeholder:string;fallback:string;noResults:string;value:T|null;
  onSelect:(item:T|null)=>void;disabled?:boolean;help?:string;searchLimit?:number;
  load:(search:string,cursor:string|null,signal:AbortSignal)=>Promise<ReferencePage<T>>;
}) {
  const name=(item:T)=>item.displayName?.trim() || fallback;
  const panel=useId();
  const trigger=useRef<HTMLButtonElement>(null);
  const input=useRef<HTMLInputElement>(null);
  const [open,setOpen]=useState(false);
  const [query,setQuery]=useState('');
  const [paging,setPaging]=useState<{query:string;cursors:(string|null)[]}>({query:'',cursors:[null]});
  const [retry,setRetry]=useState(0);
  const [active,setActive]=useState(-1);
  const [page,setPage]=useState<ReferencePage<T>|null>(null);
  const [error,setError]=useState('');
  const search=query.trim();
  const cursors=paging.query===search?paging.cursors:[null];
  const cursor=cursors.at(-1) ?? null;
  const shown=open && !disabled;
  const items=page?.items ?? [];

  useEffect(()=>{if(shown)input.current?.focus();},[shown]);
  useEffect(()=>{if(disabled)setOpen(false);},[disabled]);
  useEffect(()=>{
    if(!shown)return;
    const request=new AbortController();
    const timer=window.setTimeout(async()=>{
      try {
        const result=await load(search,cursor,request.signal);
        if(!Array.isArray(result?.items) || result.items.length>pageSize ||
           !(result.nextCursor===null || typeof result.nextCursor==='string' && result.nextCursor && result.nextCursor!==cursor) ||
           result.items.some(item=>typeof item?.reference?.id!=='string' || !item.reference.id ||
             (item.displayName!=null && typeof item.displayName!=='string')) ||
           new Set(result.items.map(item=>item.reference.id)).size!==result.items.length)throw Error();
        if(!request.signal.aborted)setPage(result);
      } catch(error) {
        if(!request.signal.aborted)setError(error instanceof ReferenceLookupError?error.message:'خواندن فهرست در دسترس نیست.');
      }
    },search?220:0);
    return ()=>{window.clearTimeout(timer);request.abort();};
  },[shown,search,cursor,load,retry]);

  function resetResults() {setPage(null);setError('');setActive(-1);}
  function close(focus=false) {
    setOpen(false);
    resetResults();
    if(focus)trigger.current?.focus();
  }
  function select(item:T) {onSelect(item);close(true);}
  function move(index:number) {
    setActive(index);
    document.getElementById(`${panel}-option-${index}`)?.scrollIntoView?.({block:'nearest'});
  }
  function changePage(next:(string|null)[]) {
    resetResults();
    setPaging({query:search,cursors:next});
    input.current?.focus();
  }

  return <div dir="rtl" className="order-reference-picker" onBlur={event=>{
    if(!event.currentTarget.contains(event.relatedTarget))close();
  }} onKeyDown={event=>{
    if(event.key==='Escape' && shown){event.preventDefault();close(true);}
  }}>
    <span id={`${panel}-label`} className="order-reference-label">{label}</span>
    <div className="order-reference-controls">
      <button ref={trigger} type="button" aria-labelledby={`${panel}-label ${panel}-value`} aria-expanded={shown}
        aria-controls={`${panel}-panel`} disabled={disabled} onClick={()=>{
          if(shown){close();return;}
          setQuery('');setPaging({query:'',cursors:[null]});resetResults();setOpen(true);
        }}><span id={`${panel}-value`}>{value?name(value)+(value.code?" · "+value.code:""):'انتخاب کنید'}</span><span aria-hidden="true">⌄</span></button>
      {value && <button type="button" aria-label={`پاک کردن ${label}`} disabled={disabled} onClick={()=>{onSelect(null);close(true);}}>پاک کردن</button>}
    </div>
    <div id={`${panel}-panel`} className="order-reference-panel" hidden={!shown}>
      <input ref={input} type="search" dir="auto" role="combobox" aria-label={searchLabel} placeholder={placeholder}
        aria-expanded={shown} aria-controls={panel} aria-autocomplete="list" aria-activedescendant={active>=0?`${panel}-option-${active}`:undefined}
        maxLength={searchLimit} value={query} onChange={event=>{
          const next=event.target.value;
          if(next.trim()!==search){resetResults();setPaging({query:next.trim(),cursors:[null]});}
          setQuery(next);
        }} onKeyDown={event=>{
          if(event.nativeEvent.isComposing)return;
          if(event.key==='ArrowDown' || event.key==='ArrowUp'){
            event.preventDefault();
            if(items.length)move(event.key==='ArrowDown'?Math.min(active+1,items.length-1):active<0?items.length-1:Math.max(active-1,0));
          }
          if(event.key==='Enter'){event.preventDefault();if(active>=0 && items[active])select(items[active]);}
        }} />
      {error && <><p role="alert">{error}</p><button type="button" onClick={()=>{resetResults();setRetry(count=>count+1);input.current?.focus();}}>تلاش دوباره</button></>}
      {!page && !error && <p role="status">در حال خواندن فهرست…</p>}
      {help && <p className="order-reference-help">{help}</p>}
      {page && !items.length && <p role="status">{search?noResults:page.nextCursor?'در این صفحه موردی دیده نشد.':'موردی برای انتخاب وجود ندارد.'}</p>}
      <ul id={panel} role="listbox" aria-label={`نتیجهٔ جست‌وجوی ${label}`} className="order-reference-results">
        {items.map((item,index)=><li key={item.reference.id} id={`${panel}-option-${index}`} role="option"
          aria-selected={value?.reference.id===item.reference.id} className={index===active?'active':undefined}
          onMouseDown={event=>event.preventDefault()} onClick={()=>select(item)}>{name(item)}{item.code && <small> · <bdi>{item.code}</bdi></small>}</li>)}
      </ul>
      {(cursors.length>1 || page?.nextCursor) && <div className="order-reference-pagination">
        <button type="button" disabled={cursors.length<2} onClick={()=>changePage(cursors.slice(0,-1))}>صفحهٔ قبل</button>
        <button type="button" disabled={!page?.nextCursor} onClick={()=>{if(page?.nextCursor)changePage([...cursors,page.nextCursor]);}}>صفحهٔ بعد</button>
      </div>}
    </div>
  </div>;
}
