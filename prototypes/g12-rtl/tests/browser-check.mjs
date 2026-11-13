// Optional local Chrome DevTools check; requires a separately started headless Chrome and test server.
import assert from 'node:assert/strict';
import { writeFile } from 'node:fs/promises';
const targets = await (await fetch('http://127.0.0.1:43819/json')).json();
const page = targets.find(x=>x.type==='page'); if(!page) throw new Error('Chrome page unavailable');
const socket = new WebSocket(page.webSocketDebuggerUrl); await new Promise((resolve,reject)=>{socket.onopen=resolve;socket.onerror=reject;});
let id=0; const pending=new Map(); socket.onmessage=event=>{const m=JSON.parse(event.data);if(m.id && pending.has(m.id)){const [resolve,reject]=pending.get(m.id);pending.delete(m.id);m.error?reject(new Error(m.error.message)):resolve(m.result);}};
const call=(method,params={})=>new Promise((resolve,reject)=>{const n=++id;pending.set(n,[resolve,reject]);socket.send(JSON.stringify({id:n,method,params}));});
const evaluate=async expression=>(await call('Runtime.evaluate',{expression,returnByValue:true})).result.value;
await call('Emulation.setDeviceMetricsOverride',{width:390,height:844,deviceScaleFactor:1,mobile:true});
await call('Page.navigate',{url:'http://127.0.0.1:43718/'}); await new Promise(r=>setTimeout(r,1200));
const metrics=await evaluate(`JSON.stringify({width:innerWidth,scroll:document.documentElement.scrollWidth,dir:document.querySelector('.shell')?.dir,code:document.querySelector('bdi')?.dir,labels:!!document.querySelector('label[for="demo-state"]')})`);
const result=JSON.parse(metrics); assert.equal(result.width,390); assert.equal(result.dir,'rtl'); assert.equal(result.code,'ltr'); assert.equal(result.labels,true); assert.ok(result.scroll<=result.width,`horizontal overflow ${metrics}`);
await call('Input.dispatchKeyEvent',{type:'keyDown',key:'Tab',code:'Tab',windowsVirtualKeyCode:9}); await call('Input.dispatchKeyEvent',{type:'keyUp',key:'Tab',code:'Tab',windowsVirtualKeyCode:9});
assert.equal(await evaluate('document.activeElement?.getAttribute("href")'),'#main');
assert.notEqual(await evaluate('getComputedStyle(document.activeElement).outlineStyle'),'none');
const image=await call('Page.captureScreenshot',{format:'png'}); await writeFile('.test-build/mobile-cdp.png',Buffer.from(image.data,'base64'));
await evaluate(`(()=>{const s=document.querySelector('#demo-state');s.value='unknown';s.dispatchEvent(new Event('change',{bubbles:true}));})()`);
await new Promise(r=>setTimeout(r,100)); assert.match(await evaluate('document.querySelector("[role=alert]")?.textContent'),/نتیجهٔ فرمان تأیید نشده/);
await evaluate(`(()=>{const s=document.querySelector('#demo-state');s.value='stale';s.dispatchEvent(new Event('change',{bubbles:true}));})()`);
await new Promise(r=>setTimeout(r,100)); assert.match(await evaluate('document.querySelector("[role=alert]")?.textContent'),/نسخهٔ مورد انتظار قدیمی/);
await evaluate(`(()=>{const s=document.querySelector('#demo-state');s.value='ready';s.dispatchEvent(new Event('change',{bubbles:true}));document.querySelector('button[aria-label="سند تحویل"]').click();})()`);
await new Promise(r=>setTimeout(r,100)); assert.equal(await evaluate('!!document.querySelector(".empty")'),true); assert.equal(await evaluate('document.querySelectorAll(".primary input").length'),0);
await call('Emulation.setDeviceMetricsOverride',{width:1440,height:900,deviceScaleFactor:1,mobile:false}); await call('Page.navigate',{url:'http://127.0.0.1:43718/'}); await new Promise(r=>setTimeout(r,500));
assert.equal(await evaluate('document.documentElement.scrollWidth <= innerWidth'),true);
const desktop=await call('Page.captureScreenshot',{format:'png'}); await writeFile('.test-build/desktop-cdp.png',Buffer.from(desktop.data,'base64'));
const key=async(name,code,virtual)=>{await call('Input.dispatchKeyEvent',{type:'keyDown',key:name,code,windowsVirtualKeyCode:virtual,...(name==='Enter'?{text:'\r',unmodifiedText:'\r'}:{})});await call('Input.dispatchKeyEvent',{type:'keyUp',key:name,code,windowsVirtualKeyCode:virtual});};
await key('Tab','Tab',9); assert.equal(await evaluate('document.activeElement?.getAttribute("href")'),'#main');
for(const label of ['سفارش‌ها','برنامهٔ اجرا','خروج کالا','تحویل','سند تحویل']){
  await key('Tab','Tab',9); assert.equal(await evaluate('document.activeElement?.getAttribute("aria-label")'),label);
  assert.notEqual(await evaluate('getComputedStyle(document.activeElement).outlineStyle'),'none');
  await key('Enter','Enter',13); await new Promise(r=>setTimeout(r,50));
  assert.equal(await evaluate('document.querySelector("main h1")?.textContent'),label);
}
// Continue with keyboard events only: reject excessive allocation, then create a valid plan.
async function tabUntil(predicate) { for(let i=0;i<35;i++){if(await evaluate(predicate))return;await key('Tab','Tab',9);}throw new Error(`Keyboard target not reached: ${predicate}`); }
await tabUntil('document.activeElement?.getAttribute("aria-label")==="برنامهٔ اجرا"'); await key('Enter','Enter',13);
await tabUntil('document.activeElement?.id==="plan-quantity"');
await call('Input.dispatchKeyEvent',{type:'keyDown',key:'a',code:'KeyA',windowsVirtualKeyCode:65,modifiers:2}); await call('Input.dispatchKeyEvent',{type:'keyUp',key:'a',code:'KeyA',windowsVirtualKeyCode:65,modifiers:2});
await call('Input.insertText',{text:'101'}); await key('Tab','Tab',9); await key('Enter','Enter',13); await new Promise(r=>setTimeout(r,100));
assert.match(await evaluate('document.querySelector("[role=status]")?.textContent'),/ظرفیت تعهد/);
await tabUntil('document.activeElement?.id==="plan-quantity"');
await call('Input.dispatchKeyEvent',{type:'keyDown',key:'a',code:'KeyA',windowsVirtualKeyCode:65,modifiers:2}); await call('Input.dispatchKeyEvent',{type:'keyUp',key:'a',code:'KeyA',windowsVirtualKeyCode:65,modifiers:2});
await call('Input.insertText',{text:'40'}); await key('Tab','Tab',9); await key('Enter','Enter',13); await new Promise(r=>setTimeout(r,100));
assert.match(await evaluate('document.querySelector("[role=status]")?.textContent'),/عملیات آزمایشی ثبت شد/);
await tabUntil('document.activeElement?.getAttribute("aria-label")==="خروج کالا"'); await key('Enter','Enter',13);
await tabUntil('document.activeElement?.type==="checkbox"'); await key(' ','Space',32);
await tabUntil('document.activeElement?.id==="depart-quantity"'); await key('Tab','Tab',9); await key('Enter','Enter',13); await new Promise(r=>setTimeout(r,100));
assert.match(await evaluate('document.querySelector("[role=status]")?.textContent'),/خروج ممکن نیست/);
console.log('Chrome keyboard navigation of five screens, mobile/desktop bounds, RTL/LTR, focus, labels, stale, unknown and read-only document passed:',metrics);
// Close only the dedicated test browser opened for this check.
socket.send(JSON.stringify({id:++id,method:'Browser.close'})); socket.close();
