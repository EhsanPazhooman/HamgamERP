import {useEffect,useId,useRef,useState} from 'react';
import {gregorianToJalali,jalaliLabel,jalaliToGregorian,latinDigits,localJalali,localDateTimeDraft,parseDateDraft,persianDigits,splitDraft,timeLabel,validatePickerDraft,type DateTimeConstraints,type JalaliDate,type PickerMode} from './persian-date-time';
import './persian-date-time.css';

const months=['فروردین','اردیبهشت','خرداد','تیر','مرداد','شهریور','مهر','آبان','آذر','دی','بهمن','اسفند'];
const weekdays=['شنبه','یکشنبه','دوشنبه','سه‌شنبه','چهارشنبه','پنجشنبه','جمعه'];
const civil=(date:Date)=>date.toISOString().slice(0,10);
const sameDay=(a:JalaliDate,b:JalaliDate)=>a.year===b.year && a.month===b.month && a.day===b.day;

export function useOccurrenceClock(enabled=true) {
  const [now,setNow]=useState(Date.now);
  useEffect(()=>{
    if(!enabled)return;
    const update=()=>setNow(Date.now());
    const timer=setInterval(update,1000);
    window.addEventListener('focus',update);
    return ()=>{clearInterval(timer);window.removeEventListener('focus',update);};
  },[enabled]);
  return now;
}

type Props=DateTimeConstraints & {label:string;mode?:PickerMode;value:string;onChange:(draft:string)=>void;disabled?:boolean;readOnly?:boolean;now?:number};

export function PersianDateTimePicker({label,mode='datetime',value,onChange,disabled=false,readOnly=false,now:providedNow,...constraints}:Props) {
  const id=useId();
  const [open,setOpen]=useState(false);
  const clock=useOccurrenceClock(providedNow===undefined && !!constraints.noFuture);
  const now=providedNow??(constraints.noFuture?clock:Date.now());
  const today=localJalali(new Date(now));
  const [dateText,timeText]=mode==='datetime'?splitDraft(value):[value,''];
  const selected=mode==='time'?null:parseDateDraft(dateText);
  const selectedDate=selected?gregorianToJalali(selected.getUTCFullYear(),selected.getUTCMonth()+1,selected.getUTCDate()):null;
  const [month,setMonth]=useState<JalaliDate>(selectedDate??today);
  const toggle=useRef<HTMLButtonElement>(null);
  const calendar=useRef<HTMLDivElement>(null);
  const focusDay=useRef<string|null>(null);
  const error=validatePickerDraft(value,mode,constraints,now).error;
  const locked=disabled||readOnly;
  const first=open?jalaliToGregorian({...month,day:1}):null;
  const days:JalaliDate[]=[];
  if(open && first)for(let offset=0;offset<31;offset++){
    const day=new Date(first.getTime()+offset*86400000);
    const jalali=gregorianToJalali(day.getUTCFullYear(),day.getUTCMonth()+1,day.getUTCDate());
    if(jalali.month!==month.month)break;
    days.push(jalali);
  }
  const dayAllowed=(day:JalaliDate)=>{
    const date=jalaliToGregorian(day);
    if(!date)return false;
    if(constraints.noFuture && civil(date)>civil(jalaliToGregorian(today)!))return false;
    if(mode==='date')return !validatePickerDraft(jalaliLabel(day),'date',constraints,now).error;
    const start=Date.parse(validatePickerDraft(`${jalaliLabel(day)} — ۰۰:۰۰`,'datetime').value??'');
    const end=Date.parse(validatePickerDraft(`${jalaliLabel(day)} — ۲۳:۵۹:۵۹.۹۹۹`,'datetime').value??'');
    return (!constraints.min || !Number.isFinite(end) || end>=Date.parse(constraints.min)) &&
      (!constraints.max || !Number.isFinite(start) || start<=Date.parse(constraints.max));
  };
  const close=()=>{setOpen(false);toggle.current?.focus();};
  function choose(day:JalaliDate){
    if(locked || !dayAllowed(day))return;
    onChange(mode==='date'?jalaliLabel(day):`${jalaliLabel(day)} — ${timeText||timeLabel(new Date(now))}`);
    close();
  }
  function navigate(delta:number){
    const index=month.year*12+month.month-1+delta;
    const next={year:Math.floor(index/12),month:index%12+1,day:1};
    if(jalaliToGregorian(next))setMonth(next);
  }
  useEffect(()=>{
    if(open && focusDay.current){
      calendar.current?.querySelector<HTMLButtonElement>(`[data-civil="${focusDay.current}"]`)?.focus();
      focusDay.current=null;
    }
  },[open,month]);
  const placeholder=mode==='date'?'۱۴۰۵/۰۹/۲۶':mode==='time'?'۲۰:۵۱':'۱۴۰۵/۰۹/۲۶ — ۲۰:۵۱';
  const currentTime=latinDigits(mode==='time'?value:timeText);
  const parsedTime=/^(\d{1,2}):(\d{2})/.exec(currentTime);
  const hour=parsedTime&&+parsedTime[1]<24?String(+parsedTime[1]):'';
  const minute=parsedTime&&+parsedTime[2]<60?String(+parsedTime[2]):'';
  function chooseTime(h:string,m:string){
    const time=persianDigits(`${h.padStart(2,'0')}:${m.padStart(2,'0')}`);
    onChange(mode==='time'?time:`${dateText||jalaliLabel(today)} — ${time}`);
  }
  return <div className="persian-picker" dir="rtl" onBlur={event=>{if(!event.currentTarget.contains(event.relatedTarget))setOpen(false);}}
    onKeyDown={event=>{if(event.key==='Escape' && open){event.stopPropagation();close();}}}>
    <label htmlFor={id}>{label}</label>
    <div className="persian-picker-input">
      <input id={id} dir="ltr" type="text" value={value} placeholder={placeholder} autoComplete="off" spellCheck={false}
        disabled={disabled} readOnly={readOnly} aria-required={constraints.required||undefined} aria-invalid={!!error}
        aria-describedby={`${id}-hint`} onChange={event=>onChange(persianDigits(latinDigits(event.target.value)))}/>
      {mode!=='time' && <button ref={toggle} type="button" disabled={locked} aria-expanded={open && !locked} aria-controls={`${id}-calendar`}
        onClick={()=>{if(open)close();else{setMonth(selectedDate??today);setOpen(true);}}}>تقویم</button>}
      {!locked && value && !constraints.required && <button type="button" onClick={()=>{onChange('');setOpen(false);}}>پاک کردن</button>}
    </div>
    {mode!=='date' && !readOnly && <div className="persian-time-select">
      <label>ساعت<select aria-label={`${label}، ساعت`} disabled={disabled} value={hour} onChange={event=>chooseTime(event.target.value,minute||'0')}>
        <option value="" disabled>—</option>{Array.from({length:24},(_,n)=><option key={n} value={n}>{persianDigits(String(n).padStart(2,'0'))}</option>)}
      </select></label>
      <label>دقیقه<select aria-label={`${label}، دقیقه`} disabled={disabled} value={minute} onChange={event=>chooseTime(hour||'0',event.target.value)}>
        <option value="" disabled>—</option>{Array.from({length:60},(_,n)=><option key={n} value={n}>{persianDigits(String(n).padStart(2,'0'))}</option>)}
      </select></label>
    </div>}
    <small id={`${id}-hint`} className={error?'persian-picker-error':undefined} aria-live="polite">{error??(mode==='datetime'?'تاریخ شمسی و ساعت ۲۴ ساعته، به وقت محلی دستگاه':mode==='date'?'تاریخ شمسی':'ساعت ۲۴ ساعته')}</small>
    {open && !locked && first && <div ref={calendar} id={`${id}-calendar`} className="persian-calendar" aria-label="تقویم شمسی">
      <div className="persian-calendar-nav">
        <button type="button" aria-label="سال قبل" onClick={()=>navigate(-12)}>«</button>
        <button type="button" aria-label="ماه قبل" onClick={()=>navigate(-1)}>‹</button>
        <strong aria-live="polite">{months[month.month-1]} {persianDigits(month.year)}</strong>
        <button type="button" aria-label="ماه بعد" onClick={()=>navigate(1)}>›</button>
        <button type="button" aria-label="سال بعد" onClick={()=>navigate(12)}>»</button>
      </div>
      <div className="persian-calendar-grid">
        {weekdays.map((day,index)=><span className="persian-weekday" key={day} title={day}><span className="persian-weekday-full">{day}</span><span className="persian-weekday-short" aria-hidden="true">{'شیدسچپج'[index]}</span></span>)}
        {Array.from({length:(first.getUTCDay()+1)%7},(_,i)=><span key={`blank-${i}`}/>)}
        {days.map(day=>{
          const date=jalaliToGregorian(day)!;
          const current=sameDay(day,today);
          return <button key={day.day} type="button" data-civil={civil(date)} disabled={!dayAllowed(day)}
            aria-label={`${jalaliLabel(day)}${current?'، امروز':''}`} aria-current={current?'date':undefined}
            aria-pressed={!!selectedDate && sameDay(day,selectedDate)} onClick={()=>choose(day)}
            onKeyDown={event=>{
              const delta:Record<string,number>={ArrowLeft:1,ArrowRight:-1,ArrowUp:-7,ArrowDown:7};
              if(!(event.key in delta))return;
              event.preventDefault();
              const next=new Date(date.getTime()+delta[event.key]*86400000);
              const target=gregorianToJalali(next.getUTCFullYear(),next.getUTCMonth()+1,next.getUTCDate());
              if(!dayAllowed(target))return;
              focusDay.current=civil(next);setMonth(target);
            }}>{persianDigits(day.day)}</button>;
        })}
      </div>
      <button type="button" disabled={!dayAllowed(today)} onClick={()=>choose(today)}>امروز</button>
    </div>}
    {!locked && mode!=='date' && <button className="persian-now" type="button" onClick={()=>{const current=new Date(providedNow??Date.now());onChange(mode==='time'?timeLabel(current):localDateTimeDraft(current));}}>زمان اکنون</button>}
  </div>;
}
