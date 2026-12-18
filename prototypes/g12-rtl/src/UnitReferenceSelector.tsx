import {useEffect,useState} from 'react';

type Send=(path:string,init:RequestInit)=>Promise<Response>;
type Unit={code:string;label:string};

/** Units are offered only for the selected product from the authorized owner binding. */
export function UnitReferenceSelector({send,productId,value,onSelect,disabled=false,businessLabel=false}:{send:Send;productId:string;value:string;onSelect:(code:string,label:string)=>void;disabled?:boolean;businessLabel?:boolean}) {
  const [items,setItems]=useState<Unit[]>([]);const [busy,setBusy]=useState(false);const [error,setError]=useState('');
  useEffect(()=>{setItems([]);setError('');if(!productId)return;const controller=new AbortController();setBusy(true);
    void (async()=>{try{const response=await send(`/candidate/reference/units?${new URLSearchParams({productId})}`,{method:'GET',cache:'no-store',signal:controller.signal});if(!response.ok)throw Error();const body=await response.json();if(!Array.isArray(body?.items) || body.items.some((item:Unit)=>typeof item?.code!=='string' || !item.code || typeof item.label!=='string' || !item.label))throw Error();if(!controller.signal.aborted)setItems(body.items);}catch{if(!controller.signal.aborted)setError('خواندن واحدهای این کالا در دسترس نیست.');}finally{if(!controller.signal.aborted)setBusy(false);}})();return ()=>controller.abort();
  },[send,productId]);
  return <div className="unit-reference"><label>{businessLabel?'واحد اندازه‌گیری':'واحد کالا'}<select value={items.some(item=>item.code===value)?value:''} disabled={disabled || busy || !items.length} onChange={e=>{const code=e.target.value;onSelect(code,items.find(item=>item.code===code)?.label ?? '');}}><option value="">انتخاب واحد</option>{items.map(item=><option key={item.code} value={item.code}>{businessLabel?item.label:`${item.label} (${item.code})`}</option>)}</select></label>{!productId && <p>ابتدا کالا را انتخاب کنید.</p>}{busy && <p role="status">در حال خواندن واحدها…</p>}{error && <p role="alert">{error}</p>}{productId && !busy && !error && !items.length && <p>واحدی برای این کالا در دسترس نیست.</p>}</div>;
}
