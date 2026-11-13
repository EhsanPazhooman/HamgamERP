import { test, afterEach } from 'node:test';
import assert from 'node:assert/strict';
import { JSDOM } from 'jsdom';
const dom = new JSDOM('<!doctype html><html lang="fa" dir="rtl"><body></body></html>',{url:'http://localhost'});
globalThis.window=dom.window; globalThis.document=dom.window.document; Object.defineProperty(globalThis,'navigator',{value:dom.window.navigator,configurable:true});
globalThis.HTMLElement=dom.window.HTMLElement; globalThis.IS_REACT_ACT_ENVIRONMENT=true;
const React=(await import('react')).default;
const {render,screen,fireEvent,cleanup,waitFor,act} = await import('@testing-library/react');
const {App}=await import('../.test-build/App.mjs');
const {createFixtureClient}=await import('../.test-build/fixture-client.mjs');
afterEach(cleanup);
test('RTL, isolated identifiers, labelled controls and keyboard focus',async()=>{
  const {container}=render(React.createElement(App)); await screen.findByText('CO-1042'); assert.equal(container.querySelector('.shell').dir,'rtl');
  assert.equal(screen.getByText('CO-1042').getAttribute('dir'),'ltr');
  const button=screen.getByRole('button',{name:/برنامهٔ اجرا/}); button.focus(); assert.equal(document.activeElement,button);
  assert.ok(screen.getByLabelText('سناریوی نمایش')); assert.equal(screen.getByRole('link',{name:'رفتن به محتوای اصلی'}).getAttribute('href'),'#main');
});
test('explicit plan, blocked and partial departures, delivery and read-only document',async()=>{
  render(React.createElement(App)); await screen.findByText('CO-1042'); fireEvent.click(screen.getByRole('button',{name:/برنامهٔ اجرا/}));
  fireEvent.change(screen.getByLabelText(/مقدار برنامه‌ریزی/),{target:{value:'40'}}); fireEvent.click(screen.getByRole('button',{name:'ثبت برنامهٔ آزمایشی'}));
  await waitFor(()=>assert.match(screen.getByRole('status').textContent,/عملیات آزمایشی ثبت شد/)); assert.ok(screen.getByRole('heading',{name:'برنامه‌ریزی اجرا'})); fireEvent.click(screen.getByRole('button',{name:/خروج کالا/}));
  fireEvent.click(screen.getByLabelText('مقصد در سناریوی آزمایشی آماده است')); fireEvent.click(screen.getByRole('button',{name:'ثبت خروج آزمایشی'}));
  await waitFor(()=>assert.match(screen.getByRole('status').textContent,/خروج ممکن نیست/)); fireEvent.click(screen.getByLabelText('مقصد در سناریوی آزمایشی آماده است'));
  fireEvent.change(screen.getByLabelText(/مقدار خروج/),{target:{value:'20'}}); fireEvent.click(screen.getByRole('button',{name:'ثبت خروج آزمایشی'}));
  await waitFor(()=>assert.equal(screen.getByRole('progressbar').getAttribute('aria-valuenow'),'20')); fireEvent.click(screen.getByRole('button',{name:'تحویل'}));
  fireEvent.change(screen.getByLabelText('نام دریافت‌کنندهٔ واقعی در سناریو'),{target:{value:'مریم'}}); fireEvent.click(screen.getByRole('button',{name:'ثبت تحویل آزمایشی'}));
  await waitFor(()=>assert.match(screen.getByRole('status').textContent,/خروج کامل/)); fireEvent.click(screen.getByRole('button',{name:/خروج کالا/}));
  fireEvent.click(screen.getByRole('button',{name:'ثبت خروج آزمایشی'})); await waitFor(()=>assert.equal(screen.getByRole('progressbar').getAttribute('aria-valuenow'),'40'));
  fireEvent.click(screen.getByRole('button',{name:'تحویل'})); fireEvent.click(screen.getByRole('button',{name:'ثبت تحویل آزمایشی'}));
  assert.ok(screen.getByRole('heading',{name:'تحویل موفق'})); fireEvent.click(await screen.findByRole('button',{name:'مشاهدهٔ سند متناظر ←'}));
  assert.ok(screen.getByText('DOC-412')); assert.equal(screen.queryByRole('textbox'),null);
});
test('unknown outcome and stale conflict are distinct',async()=>{
  render(React.createElement(App)); await screen.findByText('CO-1042'); const selector=screen.getByLabelText('سناریوی نمایش');
  fireEvent.change(selector,{target:{value:'unknown'}}); assert.match(screen.getByRole('alert').textContent,/نتیجهٔ فرمان تأیید نشده/);
  fireEvent.change(selector,{target:{value:'stale'}}); assert.match(screen.getByRole('alert').textContent,/نسخهٔ مورد انتظار قدیمی/);
  await act(async()=>{fireEvent.click(screen.getByRole('button',{name:'بازخوانی آزمایشی'}));}); assert.equal(screen.queryByRole('alert'),null);
});
test('unknown command outcome locks subsequent actions rather than fabricating recovery',async()=>{
  const fixture=createFixtureClient(); let calls=0;
  const client={read:fixture.client.read,async execute(){calls++;return {kind:'failure',code:'UnknownOutcome',message:'نتیجه نامشخص'};}};
  render(React.createElement(App,{client,createIdempotencyKey:()=> 'test-key'})); await screen.findByText('CO-1042');
  fireEvent.click(screen.getByRole('button',{name:'برنامهٔ اجرا'})); fireEvent.click(screen.getByRole('button',{name:'ثبت برنامهٔ آزمایشی'}));
  await waitFor(()=>assert.match(screen.getByRole('alert').textContent,/نتیجهٔ فرمان تأیید نشده/));
  assert.equal(screen.getByLabelText('سناریوی نمایش').disabled,true);
  fireEvent.click(screen.getByRole('button',{name:'ثبت برنامهٔ آزمایشی'})); assert.equal(calls,1);
});
test('client stale conflict requires an actual read before another action',async()=>{
  const fixture=createFixtureClient(); let reads=0;
  const client={async read(company){reads++;return fixture.client.read(company);},async execute(){return {kind:'failure',code:'StaleConflict',message:'نسخه تغییر کرده است'};}};
  render(React.createElement(App,{client,createIdempotencyKey:()=> 'test-key'})); await screen.findByText('CO-1042');
  fireEvent.click(screen.getByRole('button',{name:'برنامهٔ اجرا'})); fireEvent.click(screen.getByRole('button',{name:'ثبت برنامهٔ آزمایشی'}));
  await screen.findByRole('alert'); assert.equal(reads,1);
  await act(async()=>{fireEvent.click(screen.getByRole('button',{name:'بازخوانی آزمایشی'}));});
  assert.equal(reads,2); assert.equal(screen.queryByRole('alert'),null);
});
test('unavailable authorization is not displayed as a missing record',async()=>{
  const client={async read(){return {kind:'failure',code:'Unauthorized',message:'denied'};},async execute(){throw new Error('not called');}};
  render(React.createElement(App,{client,createIdempotencyKey:()=> 'test-key'})); assert.match((await screen.findByRole('alert')).textContent,/مجاز نیست/);
});
test('pending command cannot be submitted twice',async()=>{
  const fixture=createFixtureClient(); let calls=0; let finish;
  const client={read:fixture.client.read,execute(command){calls++;return new Promise(resolve=>{finish=async()=>resolve(await fixture.client.execute(command));});}};
  render(React.createElement(App,{client,createIdempotencyKey:()=> 'test-key'})); await screen.findByText('CO-1042');
  fireEvent.click(screen.getByRole('button',{name:'برنامهٔ اجرا'}));
  const button=screen.getByRole('button',{name:'ثبت برنامهٔ آزمایشی'}); fireEvent.click(button); fireEvent.click(button);
  assert.equal(button.disabled,true); assert.equal(calls,1); await act(async()=>{await finish();});
  assert.match(screen.getByRole('status').textContent,/عملیات آزمایشی ثبت شد/);
});
test('a foreign-company read is rejected without exposing its order',async()=>{
  const fixture=createFixtureClient();
  const client={async read(){const r=await fixture.client.read('COMP-01');return {...r,value:{...r.value,company:'OTHER'}};},execute:fixture.client.execute};
  render(React.createElement(App,{client,createIdempotencyKey:()=> 'test-key'}));
  assert.match((await screen.findByRole('alert')).textContent,/دسترس نیست/); assert.equal(screen.queryByText('CO-1042'),null);
});
test('an injected client without an approved key provider cannot issue commands',async()=>{
  const fixture=createFixtureClient(); let calls=0;
  const client={read:fixture.client.read,async execute(){calls++;throw new Error('not called');}};
  render(React.createElement(App,{client})); await screen.findByText('CO-1042');
  fireEvent.click(screen.getByRole('button',{name:'برنامهٔ اجرا'})); fireEvent.click(screen.getByRole('button',{name:'ثبت برنامهٔ آزمایشی'}));
  assert.ok(screen.getByRole('alert')); assert.equal(calls,0);
});
