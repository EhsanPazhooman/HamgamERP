import assert from 'node:assert/strict';
import {test,afterEach} from 'node:test';
import {JSDOM} from 'jsdom';
import {gregorianToJalali,jalaliToGregorian,localDateTimeDraft,parsePickerDraft,validatePickerDraft,latinDigits,persianDigits} from '../.test-build/persian-date-time.mjs';

const day=(year,month,day)=>({year,month,day});
const iso=date=>date?.toISOString().slice(0,10);
test('known conversion and round trip across Nowruz',()=>{
  assert.deepEqual(gregorianToJalali(2026,12,17),day(1405,9,26));
  assert.equal(iso(jalaliToGregorian(day(1405,9,26))),'2026-12-17');
  for(const [g,j] of [['2025-03-20',day(1403,12,30)],['2025-03-21',day(1404,1,1)],['2026-03-20',day(1404,12,29)],['2026-03-21',day(1405,1,1)]]){
    assert.equal(iso(jalaliToGregorian(j)),g);
    assert.deepEqual(gregorianToJalali(...g.split('-').map(Number)),j);
  }
});
test('invalid leap day, month, day and numeric ranges are rejected',()=>{
  for(const invalid of [day(1404,12,30),day(1405,7,31),day(1405,13,1),day(1405,1,0),day(0,1,1)]) assert.equal(jalaliToGregorian(invalid),null);
});
test('all supported digit sets and date-only values are normalized without timezone shifts',()=>{
  for(const value of ['۱۴۰۵/۰۹/۲۶','١٤٠٥/٠٩/٢٦','1405/09/26'])assert.equal(parsePickerDraft(value,'date'),'2026-12-17');
  assert.equal(latinDigits('۱۲٣4'),'1234');assert.equal(persianDigits('1234'),'۱۲۳۴');
});
test('24 hour time and precise time mode boundaries',()=>{
  assert.equal(parsePickerDraft('۰۰:۰۰','time'),'00:00:00.000');
  assert.equal(parsePickerDraft('۲۳:۵۹:۵۹.۱۲۳','time'),'23:59:59.123');
  for(const value of ['24:00','12:60','12:00 PM','12:00:60','12:00:00.1234'])assert.equal(parsePickerDraft(value,'time'),null);
});
test('device-local time is explicitly converted to UTC across timezone boundaries',()=>{
  const previous=process.env.TZ;
  try{
    process.env.TZ='Asia/Tehran';
    assert.equal(parsePickerDraft('۱۴۰۵/۰۹/۲۶ — ۰۰:۰۰','datetime'),'2026-12-16T20:30:00.000Z');
    const existing='2026-12-17T20:51:37.125+03:30';
    assert.equal(parsePickerDraft(localDateTimeDraft(new Date(existing),true),'datetime'),new Date(existing).toISOString());
    process.env.TZ='America/New_York';
    assert.equal(parsePickerDraft('۱۴۰۵/۰۹/۲۶ — ۲۳:۵۹','datetime'),'2026-12-18T04:59:00.000Z');
    assert.equal(parsePickerDraft('1404/12/17 — 02:30','datetime'),null); // 2026-03-08 DST gap
    const repeated='2026-11-01T01:30:00.1234567-05:00';
    assert.equal(validatePickerDraft(localDateTimeDraft(new Date(repeated),true),'datetime',{originalInstant:repeated}).value,repeated);
    assert.equal(parsePickerDraft('1405/09/26','date'),'2026-12-17');
  }finally{if(previous===undefined)delete process.env.TZ;else process.env.TZ=previous;}
});
test('validation distinguishes required, invalid, future, bounded and planning values',()=>{
  const now=new Date(2026,11,17,20,51).getTime();
  const strict={required:true,noFuture:true};
  assert.ok(validatePickerDraft('','datetime',strict,now).error);
  assert.equal(validatePickerDraft('','datetime',{},now).error,null);
  assert.ok(validatePickerDraft('1405/09/31 — 20:00','datetime',strict,now).error);
  assert.ok(validatePickerDraft('1405/09/27 — 00:00','datetime',strict,now).error);
  assert.ok(validatePickerDraft('1405/09/26 — 20:52','datetime',strict,now).error);
  assert.ok(validatePickerDraft('1405/09/26 — 20:50','datetime',strict,now).value);
  assert.ok(validatePickerDraft('1405/09/27 — 00:00','datetime',{required:true},now).value);
  assert.ok(validatePickerDraft('1405/09/26 — 20:50','datetime',{min:new Date(now).toISOString()},now).error);
  assert.ok(validatePickerDraft('1405/09/26','date',{max:'2026-12-16'},now).error);
  assert.ok(validatePickerDraft('1405/09/26 — 20:50 — bad','datetime',strict,now).error);
});

const dom=new JSDOM('<!doctype html><html lang="fa" dir="rtl"><body></body></html>',{url:'http://localhost'});
globalThis.window=dom.window;globalThis.document=dom.window.document;
Object.defineProperty(globalThis,'navigator',{value:dom.window.navigator,configurable:true});
globalThis.HTMLElement=dom.window.HTMLElement;globalThis.IS_REACT_ACT_ENVIRONMENT=true;
const React=(await import('react')).default;
const {render,screen,fireEvent,cleanup}=await import('@testing-library/react');
const {PersianDateTimePicker}=await import('../.test-build/PersianDateTimePicker.mjs');
afterEach(cleanup);
const now=new Date(2026,11,17,20,51).getTime();
function Picker(props){const [value,setValue]=React.useState(props.initial??'۱۴۰۵/۰۹/۲۶ — ۲۰:۵۰');return React.createElement(PersianDateTimePicker,{label:'زمان',value,onChange:setValue,now,required:true,noFuture:true,...props});}
test('Persian RTL calendar renders Saturday first, marks today and disables future days',()=>{
  render(React.createElement(Picker));
  fireEvent.click(screen.getByRole('button',{name:'تقویم'}));
  assert.equal(document.querySelector('.persian-calendar-grid .persian-weekday-full').textContent,'شنبه');
  assert.equal(screen.getByText('آذر ۱۴۰۵').closest('[dir]').dir,'rtl');
  assert.equal(screen.getByRole('button',{name:'۱۴۰۵/۰۹/۲۶، امروز'}).getAttribute('aria-current'),'date');
  assert.equal(screen.getByRole('button',{name:'۱۴۰۵/۰۹/۲۷'}).disabled,true);
  const selected=screen.getByRole('button',{name:'۱۴۰۵/۰۹/۲۵'});
  selected.focus();fireEvent.keyDown(selected,{key:'ArrowRight'});
  assert.equal(document.activeElement.getAttribute('aria-label'),'۱۴۰۵/۰۹/۲۴');
  fireEvent.click(document.activeElement);
  assert.match(screen.getByLabelText('زمان').value,/۱۴۰۵\/۰۹\/۲۴/);
});
test('manual invalid input, 24-hour selectors, read-only and disabled states',()=>{
  const view=render(React.createElement(Picker));
  fireEvent.change(screen.getByLabelText('زمان'),{target:{value:'١٤٠٥/٠٩/٢٦ — ٢١:٠٠'}});
  assert.equal(screen.getByLabelText('زمان').getAttribute('aria-invalid'),'true');
  assert.ok(screen.getByText('زمان انتخاب‌شده نمی‌تواند در آینده باشد.'));
  fireEvent.change(screen.getByLabelText('زمان، ساعت'),{target:{value:'19'}});
  assert.equal(screen.getByLabelText('زمان').getAttribute('aria-invalid'),'false');
  view.rerender(React.createElement(Picker,{readOnly:true}));
  assert.equal(screen.getByLabelText('زمان').readOnly,true);
  assert.equal(screen.getByRole('button',{name:'تقویم'}).disabled,true);
  view.rerender(React.createElement(Picker,{disabled:true}));
  assert.equal(screen.getByLabelText('زمان').disabled,true);
});
test('date-only mode allows planning, navigates years and months and clears an optional value',()=>{
  render(React.createElement(Picker,{mode:'date',initial:'۱۴۰۵/۰۹/۲۶',required:false,noFuture:false}));
  fireEvent.click(screen.getByRole('button',{name:'تقویم'}));
  fireEvent.click(screen.getByRole('button',{name:'سال بعد'}));
  assert.ok(screen.getByText('آذر ۱۴۰۶'));
  fireEvent.click(screen.getByRole('button',{name:'ماه بعد'}));
  assert.ok(screen.getByText('دی ۱۴۰۶'));
  fireEvent.click(screen.getByRole('button',{name:'۱۴۰۶/۱۰/۰۱'}));
  assert.equal(screen.getByLabelText('زمان').value,'۱۴۰۶/۱۰/۰۱');
  fireEvent.click(screen.getByRole('button',{name:'پاک کردن'}));
  assert.equal(screen.getByLabelText('زمان').value,'');
  assert.equal(screen.getByLabelText('زمان').getAttribute('aria-invalid'),'false');
});
