import {useEffect,useState} from 'react';
import {BusinessTime} from './BusinessTime';
import {readDestination} from './destination-client';
import {requestPendingSelection} from './usePendingSelection';
import {listPending,type PendingRecord} from './PendingOperationRegistryV2';

const operationLabels:Record<PendingRecord['operation'],string>={'CO-create':'ایجاد سفارش مشتری','CO-accept':'پذیرش سفارش مشتری','CO-reject':'رد سفارش مشتری',RelationshipLifecycle:'تغییر وضعیت رابطه مشتری',DerivedSalesCreate:'ایجاد سفارش فروش از سفارش مشتری',DirectSalesCreate:'ایجاد مستقیم سفارش فروش',DirectSalesMaintain:'ویرایش سفارش فروش',SalesCommit:'ثبت تعهد فروش',SalesPrice:'ثبت قیمت فروش',FulfillmentPlan:'برنامه‌ریزی اجرا',FulfillmentCancel:'لغو اجرا',FulfillmentDestination:'ثبت مقصد اجرا',ReservationCreate:'ایجاد رزرو',ReservationPolicy:'\u0633\u06cc\u0627\u0633\u062a \u0631\u0632\u0631\u0648',ReservationRelease:'آزادسازی رزرو',StockDeparture:'ثبت خروج فیزیکی کالا',ShipmentRecord:'ثبت ارسال',SuccessfulDelivery:'ثبت تحویل','SAL-13':'پایان سفارش فروش','SAL-14':'لغو سفارش فروش','SAL-15':'بستن سفارش فروش','WF-01':'تصمیم گردش کار','WF-02':'لغو تصمیم گردش کار','CFG-04':'تنظیم سیاست گردش کار'};

// Recovery is performed only by the owning workspace, after server validation.
export function PendingOperationsPanel({send,onSelect}:{send:(path:string,init:RequestInit)=>Promise<Response>;onSelect?:(operation:string)=>void}) {
  const [records,setRecords]=useState<PendingRecord[]>([]);const [unavailable,setUnavailable]=useState(false);
  const [numbers,setNumbers]=useState<Record<string,string>>({});
  useEffect(()=>{let active=true;let scope:{companyId:string;actorId:string}|null=null;
    function refresh(){if(!active || !scope)return;try{setRecords(listPending(scope));setUnavailable(false);}catch{setUnavailable(true);}}
    window.addEventListener('hamgam-pending-changed',refresh);window.addEventListener('storage',refresh);
    void send('/candidate/checkpoint/capabilities',{method:'GET',cache:'no-store'}).then(r=>r.ok?r.json():null).then(v=>{if(!active)return;if(typeof v?.companyId!=='string' || !v.companyId || typeof v?.actorId!=='string' || !v.actorId){setUnavailable(true);return;}scope={companyId:v.companyId,actorId:v.actorId};refresh();}).catch(()=>{if(active)setUnavailable(true);});
    return ()=>{active=false;window.removeEventListener('hamgam-pending-changed',refresh);window.removeEventListener('storage',refresh);};
  },[send]);
  useEffect(()=>{
    const abort=new AbortController();setNumbers({});
    void Promise.all(records.map(async record=>{
      if(record.businessNumber)return [record.recordId,record.businessNumber] as const;
      const customer=['CO-accept','CO-reject','DerivedSalesCreate'].includes(record.operation);
      const sales=['SalesPrice','SalesCommit','FulfillmentPlan','DirectSalesMaintain','SAL-13','SAL-14','SAL-15'].includes(record.operation);
      const fulfillment=['FulfillmentCancel','FulfillmentDestination','StockDeparture','ShipmentRecord','SuccessfulDelivery','ReservationCreate'].includes(record.operation);
      if(!customer && !sales && !fulfillment)return null;
      try{
        if(fulfillment){const view=await readDestination(send,record.companyId,record.target,abort.signal);return [record.recordId,view.number] as const;}
        const response=await send(`/candidate/${customer?'customer-orders':'sales-orders'}/${encodeURIComponent(record.target)}`,{method:'GET',cache:'no-store',signal:abort.signal});
        if(!response.ok)return null;const value=await response.json();
        if(value?.ref?.companyId!==record.companyId || value.ref.objectType!==(customer?'CustomerOrder':'SalesOrder') || value.ref.id!==record.target || typeof value.facts?.businessNumber!=='string' || !value.facts.businessNumber)return null;
        return [record.recordId,value.facts.businessNumber] as const;
      }catch{return null;}
    })).then(found=>{if(!abort.signal.aborted)setNumbers(Object.fromEntries(found.filter(x=>x!==null)));});
    return ()=>abort.abort();
  },[records,send]);
  if(!unavailable && records.length===0)return null;
  return <section className="card" dir="rtl" aria-label="درخواست‌های نیازمند بازیابی"><h2>درخواست‌های نیازمند بازیابی</h2>
    {unavailable?<p role="alert">هویت یا اطلاعات بازیابی قابل تأیید نیست؛ فرمان جدید ارسال نکنید و با پشتیبانی تماس بگیرید.</p>:<><p>اقدامات وابسته تا تعیین تکلیف این درخواست‌ها محدود می‌مانند. اطلاعات مرورگر را پاک نکنید.</p><ul>{records.map(x=><li key={x.recordId}><strong>{operationLabels[x.operation]}</strong> · {numbers[x.recordId]?<bdi dir="ltr">{numbers[x.recordId]}</bdi>:'شماره مرجع در دسترس نیست'} · <span>{x.state==='AuthenticationRejected'?'درخواست اجرا نشد':'نتیجه نیازمند بررسی'}</span> · زمان ثبت درخواست اصلی: <BusinessTime value={x.submittedAt}/>
      <p>{x.state==='AuthenticationRejected'?'می‌توانید ایجاد سفارش را با همان درخواست دوباره امتحان کنید.':x.operation==='CO-accept'?'پذیرش، رد و اقدامات وابسته به این سفارش تا تعیین تکلیف محدودند. ایجاد مستقل سفارش مشتری امکان‌پذیر است.':'اقداماتی که وابستگی یا تعارض آن‌ها مشخص نشده است تا بازیابی محدود می‌مانند.'}</p>
      <button type="button" onClick={()=>{onSelect?.(x.operation);requestPendingSelection(x.recordId);}}>انتخاب برای بازیابی</button></li>)}</ul></>}
  </section>;
}
