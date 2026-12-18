export type PickerMode='date'|'time'|'datetime';
export type JalaliDate={year:number;month:number;day:number};
export type DateTimeConstraints={required?:boolean;min?:string;max?:string;noFuture?:boolean;originalInstant?:string};

const dayMs=86_400_000;
const calendar=new Intl.DateTimeFormat('en-US-u-ca-persian-nu-latn',{timeZone:'UTC',year:'numeric',month:'numeric',day:'numeric'});
const pad=(n:number,width=2)=>String(n).padStart(width,'0');
export const persianDigits=(value:string|number)=>String(value).replace(/[0-9]/g,d=>'۰۱۲۳۴۵۶۷۸۹'[Number(d)]);
export const latinDigits=(value:string)=>value.replace(/[۰-۹٠-٩]/g,d=>String(d.charCodeAt(0)-(d>='۰'?0x6f0:0x660)));

function utcDate(year:number,month:number,day:number) {
  const date=new Date(0);
  date.setUTCFullYear(year,month-1,day);
  return date;
}

export function gregorianToJalali(year:number,month:number,day:number):JalaliDate {
  const parts=calendar.formatToParts(utcDate(year,month,day));
  const number=(name:string)=>Number(parts.find(p=>p.type===name)?.value);
  return {year:number('year'),month:number('month'),day:number('day')};
}

const order=(date:JalaliDate)=>date.year*10000+date.month*100+date.day;
// Invert the same ICU Persian calendar used for display. Search civil UTC days,
// never local instants, and require an exact match (including leap days).
export function jalaliToGregorian(value:JalaliDate):Date|null {
  if(![value.year,value.month,value.day].every(Number.isInteger) || value.year<1 || value.year>9378 ||
    value.month<1 || value.month>12 || value.day<1 || value.day>31)return null;
  let low=utcDate(value.year+620,1,1).getTime()/dayMs;
  let high=Math.min(utcDate(value.year+624,1,1).getTime(),utcDate(9999,12,31).getTime())/dayMs;
  const target=order(value);
  while(low<=high){
    const middle=Math.floor((low+high)/2);
    const date=new Date(middle*dayMs);
    const actual=order(gregorianToJalali(date.getUTCFullYear(),date.getUTCMonth()+1,date.getUTCDate()));
    if(actual===target)return date;
    if(actual<target)low=middle+1;else high=middle-1;
  }
  return null;
}

export function localJalali(date:Date):JalaliDate {
  return gregorianToJalali(date.getFullYear(),date.getMonth()+1,date.getDate());
}
export function jalaliLabel(date:JalaliDate):string {
  return persianDigits(`${pad(date.year,4)}/${pad(date.month)}/${pad(date.day)}`);
}
export function timeLabel(date:Date,precise=false):string {
  const seconds=precise && (date.getSeconds() || date.getMilliseconds())?`:${pad(date.getSeconds())}${date.getMilliseconds()?'.'+pad(date.getMilliseconds(),3):''}`:'';
  return persianDigits(`${pad(date.getHours())}:${pad(date.getMinutes())}${seconds}`);
}
export function localDateTimeDraft(date:Date,precise=false):string {
  return `${jalaliLabel(localJalali(date))} — ${timeLabel(date,precise)}`;
}

export function parseDateDraft(value:string):Date|null {
  const match=/^(\d{1,4})[/-](\d{1,2})[/-](\d{1,2})$/.exec(latinDigits(value.trim()));
  return match?jalaliToGregorian({year:+match[1],month:+match[2],day:+match[3]}):null;
}
function parseTime(value:string) {
  const match=/^(\d{1,2}):(\d{2})(?::(\d{2})(?:\.(\d{1,3}))?)?$/.exec(latinDigits(value.trim()));
  if(!match || +match[1]>23 || +match[2]>59 || +(match[3]??0)>59)return null;
  return {hour:+match[1],minute:+match[2],second:+(match[3]??0),ms:+(match[4]??'').padEnd(3,'0')};
}
export function splitDraft(value:string):[string,string] {
  const match=/^([^\s—–T]+)(?:\s*[—–T]\s*|\s+)(.*)$/.exec(value.trim());
  return match?[match[1],match[2]]:[value.trim(),''];
}
export function parsePickerDraft(value:string,mode:PickerMode):string|null {
  const [dateText,timeText]=mode==='datetime'?splitDraft(value):mode==='date'?[value,'']:['',value];
  const time=mode==='date'?{hour:0,minute:0,second:0,ms:0}:parseTime(timeText);
  if(!time)return null;
  if(mode==='time')return `${pad(time.hour)}:${pad(time.minute)}:${pad(time.second)}.${pad(time.ms,3)}`;
  const date=parseDateDraft(dateText);
  if(!date)return null;
  if(mode==='date')return date.toISOString().slice(0,10);
  const local=new Date(0);
  local.setFullYear(date.getUTCFullYear(),date.getUTCMonth(),date.getUTCDate());
  local.setHours(time.hour,time.minute,time.second,time.ms);
  // Reject nonexistent local wall times (for example a DST spring-forward gap).
  if(local.getFullYear()!==date.getUTCFullYear() || local.getMonth()!==date.getUTCMonth() || local.getDate()!==date.getUTCDate() ||
    local.getHours()!==time.hour || local.getMinutes()!==time.minute || local.getSeconds()!==time.second)return null;
  return local.toISOString();
}

export function validatePickerDraft(draft:string,mode:PickerMode,constraints:DateTimeConstraints={},now=Date.now()) {
  if(!draft.trim())return {value:null,error:constraints.required?'وارد کردن تاریخ یا ساعت الزامی است.':null};
  let value=parsePickerDraft(draft,mode);
  if(!value)return {value:null,error:'تاریخ یا ساعت واردشده معتبر نیست.'};
  // When editing an existing timestamp, retain its original offset, sub-ms
  // precision and choice of instant in a repeated local hour if untouched.
  const original=constraints.originalInstant;
  if(mode==='datetime' && original && /(?:Z|[+-]\d\d:\d\d)$/i.test(original) && Number.isFinite(Date.parse(original)) &&
    localDateTimeDraft(new Date(value),true)===localDateTimeDraft(new Date(original),true))value=original;
  const compare=(v:string)=>mode==='datetime'?Date.parse(v):mode==='time'?parsePickerDraft(v,'time')??v:v;
  const current=new Date(now);
  const today=`${pad(current.getFullYear(),4)}-${pad(current.getMonth()+1)}-${pad(current.getDate())}`;
  const limit=mode==='datetime'?current.toISOString():mode==='date'?today:`${pad(current.getHours())}:${pad(current.getMinutes())}:${pad(current.getSeconds())}.${pad(current.getMilliseconds(),3)}`;
  if(constraints.noFuture && compare(value)>compare(limit))return {value:null,error:'زمان انتخاب‌شده نمی‌تواند در آینده باشد.'};
  if(constraints.min && compare(value)<compare(constraints.min))return {value:null,error:'زمان انتخاب‌شده قبل از حد مجاز است.'};
  if(constraints.max && compare(value)>compare(constraints.max))return {value:null,error:'زمان انتخاب‌شده بعد از حد مجاز است.'};
  return {value,error:null};
}
