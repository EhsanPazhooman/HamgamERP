import { test, afterEach } from 'node:test';
import assert from 'node:assert/strict';
import { JSDOM } from 'jsdom';
const dom = new JSDOM('<!doctype html><html lang="fa" dir="rtl"><body></body></html>',{url:'http://localhost'});
globalThis.window=dom.window; globalThis.document=dom.window.document; Object.defineProperty(globalThis,'navigator',{value:dom.window.navigator,configurable:true});
globalThis.HTMLElement=dom.window.HTMLElement; globalThis.IS_REACT_ACT_ENVIRONMENT=true;
const React=(await import('react')).default;
const {render,screen,fireEvent,cleanup} = await import('@testing-library/react');
const {App}=await import('../.test-build/App.mjs');
afterEach(cleanup);
test('RTL, isolated identifiers, labelled controls and keyboard focus',()=>{
  const {container}=render(React.createElement(App)); assert.equal(container.querySelector('.shell').dir,'rtl');
  assert.equal(screen.getByText('CO-1042').getAttribute('dir'),'ltr');
  const button=screen.getByRole('button',{name:/برنامهٔ اجرا/}); button.focus(); assert.equal(document.activeElement,button);
  assert.ok(screen.getByLabelText('سناریوی نمایش')); assert.equal(screen.getByRole('link',{name:'رفتن به محتوای اصلی'}).getAttribute('href'),'#main');
});
test('explicit plan, blocked and partial departures, delivery and read-only document',()=>{
  render(React.createElement(App)); fireEvent.click(screen.getByRole('button',{name:/برنامهٔ اجرا/}));
  fireEvent.change(screen.getByLabelText(/مقدار برنامه‌ریزی/),{target:{value:'40'}}); fireEvent.click(screen.getByRole('button',{name:'ثبت برنامهٔ آزمایشی'}));
  assert.ok(screen.getByRole('heading',{name:'برنامه‌ریزی اجرا'})); fireEvent.click(screen.getByRole('button',{name:/خروج کالا/}));
  fireEvent.click(screen.getByLabelText('مقصد در سناریوی آزمایشی آماده است')); fireEvent.click(screen.getByRole('button',{name:'ثبت خروج آزمایشی'}));
  assert.match(screen.getByRole('status').textContent,/خروج ممکن نیست/); fireEvent.click(screen.getByLabelText('مقصد در سناریوی آزمایشی آماده است'));
  fireEvent.change(screen.getByLabelText(/مقدار خروج/),{target:{value:'20'}}); fireEvent.click(screen.getByRole('button',{name:'ثبت خروج آزمایشی'}));
  assert.equal(screen.getByRole('progressbar').getAttribute('aria-valuenow'),'20'); fireEvent.click(screen.getByRole('button',{name:'تحویل'}));
  fireEvent.change(screen.getByLabelText('نام دریافت‌کنندهٔ واقعی در سناریو'),{target:{value:'مریم'}}); fireEvent.click(screen.getByRole('button',{name:'ثبت تحویل آزمایشی'}));
  assert.match(screen.getByRole('status').textContent,/خروج کامل/); fireEvent.click(screen.getByRole('button',{name:/خروج کالا/}));
  fireEvent.click(screen.getByRole('button',{name:'ثبت خروج آزمایشی'})); assert.equal(screen.getByRole('progressbar').getAttribute('aria-valuenow'),'40');
  fireEvent.click(screen.getByRole('button',{name:'تحویل'})); fireEvent.click(screen.getByRole('button',{name:'ثبت تحویل آزمایشی'}));
  assert.ok(screen.getByRole('heading',{name:'تحویل موفق'})); fireEvent.click(screen.getByRole('button',{name:'مشاهدهٔ سند متناظر ←'}));
  assert.ok(screen.getByText('DOC-412')); assert.equal(screen.queryByRole('textbox'),null);
});
test('unknown outcome and stale conflict are distinct',()=>{
  render(React.createElement(App)); const selector=screen.getByLabelText('سناریوی نمایش');
  fireEvent.change(selector,{target:{value:'unknown'}}); assert.match(screen.getByRole('alert').textContent,/نتیجهٔ فرمان تأیید نشده/);
  fireEvent.change(selector,{target:{value:'stale'}}); assert.match(screen.getByRole('alert').textContent,/نسخهٔ مورد انتظار قدیمی/);
  fireEvent.click(screen.getByRole('button',{name:'بازخوانی آزمایشی'})); assert.equal(screen.queryByRole('alert'),null);
});
