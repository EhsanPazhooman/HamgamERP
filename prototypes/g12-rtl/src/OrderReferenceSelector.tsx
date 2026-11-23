import {useState} from 'react';

type Send=(path:string,init:RequestInit)=>Promise<Response>;
export type OrderReference={objectType:'CustomerOrder'|'SalesOrder';objectId:string;businessNumber:string;version:string;stage:string};
type Page={items:OrderReference[];hasMore:boolean;nextCursor:string|null};

/** UI-SCR-027: the visibility endpoint supplies only its own, authorized order type. */
export function OrderReferenceSelector({send,type,onSelect}:{send:Send;type:'CustomerOrder'|'SalesOrder';onSelect:(item:OrderReference)=>void}) {
  const [page,setPage]=useState<Page|null>(null);const [cursor,setCursor]=useState<string|null>(null);const [previous,setPrevious]=useState<(string|null)[]>([]);
  const [query,setQuery]=useState('');const [busy,setBusy]=useState(false);const [error,setError]=useState('');
  async function read(next:string|null){
    setBusy(true);setError('');
    try {
      const params=new URLSearchParams({limit:'25',[type==='CustomerOrder'?'kind':'state']:'all'});if(next)params.set('cursor',next);
      const response=await send(`/candidate/visibility/${type==='CustomerOrder'?'sales-attention':'sales-orders'}?${params}`,{method:'GET',cache:'no-store'});
      if(response.status===401 || response.status===403){setPage(null);setError('دسترسی به فهرست سفارش‌ها مجاز نیست.');return;}
      const value=await response.json();
      if(!response.ok || !Array.isArray(value?.items) || typeof value.hasMore!=='boolean' || (value.hasMore && typeof value.nextCursor!=='string') || value.items.some((x:unknown)=>{const item=x as OrderReference;return !item || item.objectType!==type || typeof item.objectId!=='string' || !item.objectId || typeof item.businessNumber!=='string' || typeof item.version!=='string' || !item.version || typeof item.stage!=='string';}))throw Error();
      setPage({items:value.items,hasMore:value.hasMore,nextCursor:value.nextCursor ?? null});setCursor(next);
    } catch {setPage(null);setError('فهرست سفارش‌ها در دسترس نیست. دوباره تلاش کنید.');} finally {setBusy(false);}
  }
  const items=page?.items.filter(x=>`${x.businessNumber} ${x.objectId}`.toLocaleLowerCase().includes(query.trim().toLocaleLowerCase())) ?? [];
  return <details className="order-reference-selector"><summary>انتخاب {type==='CustomerOrder'?'سفارش مشتری':'سفارش فروش'} از فهرست مجاز</summary><p>{type==='CustomerOrder'?'این فهرست سفارش‌های مشتری نیازمند پیگیری را نشان می‌دهد و همه سفارش‌ها را در بر نمی‌گیرد.':'این فهرست سفارش‌های فروش مجاز شرکت جاری را نشان می‌دهد.'} جست‌وجو فقط در صفحه خوانده‌شده انجام می‌شود.</p>
    <button type="button" disabled={busy} onClick={()=>{setPrevious([]);void read(null);}}>خواندن فهرست سفارش‌ها</button>
    {busy && <p role="status">در حال خواندن سفارش‌ها…</p>}{error && <p role="alert">{error}</p>}
    {page && <><label>جست‌وجو در صفحه جاری<input type="search" value={query} onChange={e=>setQuery(e.target.value)} placeholder="شماره یا شناسه سفارش" /></label>{items.length===0?<p>سفارشی در این صفحه یافت نشد.</p>:<table><thead><tr><th scope="col">شماره</th><th scope="col">وضعیت</th><th scope="col">انتخاب</th></tr></thead><tbody>{items.map(item=><tr key={item.objectId}><td><bdi>{item.businessNumber}</bdi></td><td><bdi>{item.stage}</bdi></td><td><button type="button" onClick={()=>onSelect(item)}>انتخاب سفارش <bdi>{item.businessNumber}</bdi></button></td></tr>)}</tbody></table>}
      <button type="button" disabled={busy || !previous.length} onClick={()=>{const next=previous[previous.length-1];setPrevious(previous.slice(0,-1));void read(next);}}>صفحه قبل</button><button type="button" disabled={busy || !page.hasMore || !page.nextCursor} onClick={()=>{setPrevious([...previous,cursor]);void read(page.nextCursor);}}>صفحه بعد</button></>}
  </details>;
}
