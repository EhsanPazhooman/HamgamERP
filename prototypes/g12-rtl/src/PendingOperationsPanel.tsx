import {useEffect,useState} from 'react';
import {BusinessTime} from './BusinessTime';
import {requestPendingSelection} from './usePendingSelection';
import {listPending,type PendingRecord} from './PendingOperationRegistryV2';

const operationLabels:Record<PendingRecord['operation'],string>={'CO-create':'ایجاد سفارش مشتری','CO-accept':'پذیرش سفارش مشتری','CO-reject':'رد سفارش مشتری',RelationshipLifecycle:'تغییر وضعیت رابطه مشتری',DerivedSalesCreate:'ایجاد سفارش فروش از سفارش مشتری',DirectSalesCreate:'ایجاد مستقیم سفارش فروش',DirectSalesMaintain:'ویرایش سفارش فروش',SalesCommit:'ثبت تعهد فروش',SalesPrice:'ثبت قیمت فروش',FulfillmentPlan:'برنامه‌ریزی اجرا',FulfillmentCancel:'لغو اجرا',FulfillmentDestination:'ثبت مقصد اجرا',ReservationCreate:'ایجاد رزرو',ReservationRelease:'آزادسازی رزرو',StockDeparture:'ثبت خروج فیزیکی کالا',ShipmentRecord:'ثبت ارسال',SuccessfulDelivery:'ثبت تحویل','SAL-13':'پایان سفارش فروش','SAL-14':'نهایی‌سازی سفارش فروش','SAL-15':'نهایی‌سازی سفارش فروش','WF-01':'تصمیم گردش کار','WF-02':'لغو تصمیم گردش کار','CFG-04':'تنظیم سیاست گردش کار'};

// Recovery is performed only by the owning workspace, after server validation.
export function PendingOperationsPanel({send,onSelect}:{send:(path:string,init:RequestInit)=>Promise<Response>;onSelect?:(operation:string)=>void}) {
  const [records,setRecords]=useState<PendingRecord[]>([]);const [unavailable,setUnavailable]=useState(false);
  useEffect(()=>{let active=true;let scope:{companyId:string;actorId:string}|null=null;
    function refresh(){if(!active || !scope)return;try{setRecords(listPending(scope));setUnavailable(false);}catch{setUnavailable(true);}}
    window.addEventListener('hamgam-pending-changed',refresh);window.addEventListener('storage',refresh);
    void send('/candidate/checkpoint/capabilities',{method:'GET',cache:'no-store'}).then(r=>r.ok?r.json():null).then(v=>{if(!active)return;if(typeof v?.companyId!=='string' || !v.companyId || typeof v?.actorId!=='string' || !v.actorId){setUnavailable(true);return;}scope={companyId:v.companyId,actorId:v.actorId};refresh();}).catch(()=>{if(active)setUnavailable(true);});
    return ()=>{active=false;window.removeEventListener('hamgam-pending-changed',refresh);window.removeEventListener('storage',refresh);};
  },[send]);
  if(!unavailable && records.length===0)return null;
  return <section className="card" dir="rtl" aria-label="درخواست‌های نیازمند بازیابی"><h2>درخواست‌های نیازمند بازیابی</h2>
    {unavailable?<p role="alert">هویت یا اطلاعات بازیابی قابل تأیید نیست؛ فرمان جدید ارسال نکنید و با پشتیبانی تماس بگیرید.</p>:<><p>نتیجه این درخواست‌ها هنوز تأیید نشده است. برای جلوگیری از تکرار عملیات، درخواست را انتخاب و نتیجه اصلی را بازیابی کنید. اگر نتیجه تأیید نشد، اطلاعات مرورگر را پاک نکنید و برای بررسی با پشتیبانی تماس بگیرید.</p><ul>{records.map(x=><li key={x.recordId}>{operationLabels[x.operation]} {!['StockDeparture','SuccessfulDelivery'].includes(x.operation) && <> · مرجع <bdi>{x.target}</bdi></>} · <BusinessTime value={x.submittedAt}/> <button type="button" onClick={()=>{onSelect?.(x.operation);requestPendingSelection(x.recordId);}}>انتخاب برای بازیابی</button></li>)}</ul></>}
  </section>;
}
