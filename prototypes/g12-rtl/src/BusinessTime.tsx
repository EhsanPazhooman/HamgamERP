import {useState} from 'react';
import {localDateTimeDraft} from './persian-date-time';

// Keep the original server timestamp accessible without losing its offset or precision.
export function BusinessTime({value}:{value:string}) {
  const [showOriginal,setShowOriginal]=useState(false);
  const date=new Date(value);
  if(Number.isNaN(date.getTime())) return <bdi>{value}</bdi>;
  const label=localDateTimeDraft(date,true);
  return <span className="business-time"><time dateTime={value} title={value}><bdi dir="ltr">{label}</bdi></time>{' '}<button className="business-time-toggle" type="button" aria-expanded={showOriginal} onClick={()=>setShowOriginal(open=>!open)}>{showOriginal?'پنهان کردن زمان اصلی':'نمایش زمان اصلی'}</button>{showOriginal && <> <bdi dir="ltr">{value}</bdi></>}</span>;
}
