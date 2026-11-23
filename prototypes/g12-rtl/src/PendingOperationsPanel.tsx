import {useEffect,useState} from 'react';
import {BusinessTime} from './BusinessTime';
import {listPending,type PendingRecord} from './PendingOperationRegistryV2';

// Recovery is performed only by the owning workspace, after server validation.
export function PendingOperationsPanel({send,onSelect}:{send:(path:string,init:RequestInit)=>Promise<Response>;onSelect?:(operation:string)=>void}) {
  const [records,setRecords]=useState<PendingRecord[]>([]);const [unavailable,setUnavailable]=useState(false);
  useEffect(()=>{let active=true;let scope:{companyId:string;actorId:string}|null=null;
    function refresh(){if(!active || !scope)return;try{setRecords(listPending(scope));setUnavailable(false);}catch{setUnavailable(true);}}
    window.addEventListener('hamgam-pending-changed',refresh);window.addEventListener('storage',refresh);
    void send('/candidate/checkpoint/capabilities',{method:'GET',cache:'no-store'}).then(r=>r.ok?r.json():null).then(v=>{if(!active || typeof v?.companyId!=='string' || !v.companyId || typeof v?.actorId!=='string' || !v.actorId)return;scope={companyId:v.companyId,actorId:v.actorId};refresh();}).catch(()=>{if(active)setUnavailable(true);});
    return ()=>{active=false;window.removeEventListener('hamgam-pending-changed',refresh);window.removeEventListener('storage',refresh);};
  },[send]);
  if(!unavailable && records.length===0)return null;
  return <section className="card" dir="rtl" aria-label="درخواست‌های نیازمند بازیابی"><h2>درخواست‌های نیازمند بازیابی</h2>
    {unavailable?<p role="alert">هویت یا اطلاعات بازیابی قابل تأیید نیست؛ فرمان جدید ارسال نکنید.</p>:<><p>درخواست را انتخاب کنید و نتیجه اصلی را در بخش مربوط بازیابی کنید.</p><ul>{records.map(x=><li key={x.recordId}><bdi>{x.operation}</bdi> · مرجع <bdi>{x.target}</bdi> · <BusinessTime value={x.submittedAt}/> {['DirectSalesCreate','DirectSalesMaintain','CO-create','CO-accept','CO-reject','RelationshipLifecycle','DerivedSalesCreate','SalesCommit','SalesPrice','FulfillmentPlan','FulfillmentCancel','FulfillmentDestination','ReservationCreate','ReservationRelease','StockDeparture','ShipmentRecord','SuccessfulDelivery','SAL-13','SAL-14','SAL-15','WF-01','WF-02','CFG-04'].includes(x.operation) && <button type="button" onClick={()=>{onSelect?.(x.operation);window.dispatchEvent(new CustomEvent('hamgam-pending-select',{detail:x.recordId}));}}>انتخاب برای بازیابی</button>}</li>)}</ul></>}
  </section>;
}
