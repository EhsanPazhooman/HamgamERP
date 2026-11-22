import {useState} from 'react';

// Keep the original server timestamp accessible without losing its offset or precision.
export function BusinessTime({value}:{value:string}) {
  const [showOriginal,setShowOriginal]=useState(false);
  const date=new Date(value);
  if(Number.isNaN(date.getTime())) return <bdi>{value}</bdi>;
  const label=new Intl.DateTimeFormat('fa-IR-u-ca-persian',{dateStyle:'medium',timeStyle:'short',timeZoneName:undefined}).format(date);
  return <span className="business-time"><time dateTime={value} title={value}><bdi>{label}</bdi></time>{' '}<button className="business-time-toggle" type="button" aria-expanded={showOriginal} onClick={()=>setShowOriginal(open=>!open)}>{showOriginal?'پنهان کردن زمان اصلی':'نمایش زمان اصلی'}</button>{showOriginal && <> <bdi dir="ltr">{value}</bdi></>}</span>;
}
