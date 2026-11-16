// Isolated Chrome/CDP + real fixture HTTP host. Requires a separately started Chrome on 43819.
import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import { writeFile } from 'node:fs/promises';
const dll=fileURLToPath(new URL('../../g12-http-fixture/bin/Debug/net10.0/Hamgam.G12HttpFixture.dll',import.meta.url));
const child=spawn('dotnet',[dll,'--fixture-only'],{stdio:['ignore','pipe','pipe'],env:{...process.env,HAMGAM_FIXTURE_UI:'1'}});
let socket;
try {
  let output='';let error='';child.stderr.on('data',x=>error+=x.toString());
  const base=await new Promise((resolve,reject)=>{const timer=setTimeout(()=>reject(new Error(`Fixture host unavailable: ${error}`)),12000);child.stdout.on('data',c=>{output+=c.toString();const m=output.match(/FIXTURE_URL=(http:\/\/127\.0\.0\.1:\d+)/);if(m){clearTimeout(timer);resolve(m[1]);}});child.on('exit',code=>{clearTimeout(timer);reject(new Error(`Fixture host exited ${code}`));});});
  const targets=await (await fetch('http://127.0.0.1:43819/json')).json();const page=targets.find(x=>x.type==='page');assert.ok(page);
  socket=new WebSocket(page.webSocketDebuggerUrl);await new Promise((resolve,reject)=>{socket.onopen=resolve;socket.onerror=reject;});
  let id=0;const pending=new Map();socket.onmessage=event=>{const m=JSON.parse(event.data);if(m.id&&pending.has(m.id)){const [ok,fail]=pending.get(m.id);pending.delete(m.id);m.error?fail(new Error(m.error.message)):ok(m.result);}};
  const call=(method,params={})=>new Promise((resolve,reject)=>{const n=++id;pending.set(n,[resolve,reject]);socket.send(JSON.stringify({id:n,method,params}));});
  const evaluate=async expression=>(await call('Runtime.evaluate',{expression,returnByValue:true})).result.value;
  const wait=async predicate=>{for(let n=0;n<100;n++){if(await evaluate(predicate))return;await new Promise(r=>setTimeout(r,50));}throw new Error(`Condition not met: ${predicate}`);};
  const click=async label=>{const safe=JSON.stringify(label);await wait(`Array.from(document.querySelectorAll('button')).some(b=>(b.getAttribute('aria-label')===${safe} || b.textContent.trim()===${safe}) && !b.disabled)`);assert.equal(await evaluate(`(()=>{const b=Array.from(document.querySelectorAll('button')).find(x=>(x.getAttribute('aria-label')===${safe} || x.textContent.trim()===${safe}) && !x.disabled);if(!b)return false;b.click();return true;})()`),true);};
  const enter=async (selector,text)=>{assert.equal(await evaluate(`!!document.querySelector(${JSON.stringify(selector)})`),true);await evaluate(`document.querySelector(${JSON.stringify(selector)}).focus()`);await call('Input.dispatchKeyEvent',{type:'keyDown',key:'a',code:'KeyA',windowsVirtualKeyCode:65,modifiers:2});await call('Input.dispatchKeyEvent',{type:'keyUp',key:'a',code:'KeyA',windowsVirtualKeyCode:65,modifiers:2});await call('Input.insertText',{text});};
  await call('Emulation.setDeviceMetricsOverride',{width:1024,height:768,deviceScaleFactor:1,mobile:false});await call('Page.navigate',{url:`${base}/_fixture/ui`});
  await wait(`document.querySelector('main')?.textContent?.includes('so-1')`);
  assert.equal(await evaluate(`document.querySelector('.prototype-banner')?.textContent?.includes('بدون اتصال')`),true);
  await click('برنامهٔ اجرا');await enter('#plan-quantity','4');await click('ثبت برنامهٔ آزمایشی');
  await wait(`document.querySelector('.heading-status')?.textContent?.includes('برنامه‌ریزی‌شده')`);
  await click('خروج کالا');await enter('#depart-quantity','2');await click('ثبت خروج آزمایشی');
  await wait(`document.querySelector('[role=progressbar]')?.getAttribute('aria-valuenow')==='2'`);
  await click('ثبت خروج آزمایشی');await wait(`document.querySelector('[role=progressbar]')?.getAttribute('aria-valuenow')==='4'`);
  assert.equal(await evaluate(`document.querySelector('.heading-status')?.textContent?.includes('در حال اجرا')`),true);
  await click('تحویل');await enter('#receiver','دریافت‌کننده');await click('ثبت تحویل آزمایشی');
  await wait(`document.querySelector('.heading-status')?.textContent?.includes('تکمیل‌شده')`);
  await click('سند تحویل');await wait(`document.querySelector('.primary')?.textContent?.includes('document-1')`);
  assert.equal(await evaluate(`document.querySelectorAll('.primary input').length`),0);
  const image=await call('Page.captureScreenshot',{format:'png'});await writeFile('.test-build/http-chain.png',Buffer.from(image.data,'base64'));
  console.log('PASS: Chrome original React App → test-only TypeScript HTTP adapter → ASP.NET → Plan/Departure/Delivery/Document');
  socket.send(JSON.stringify({id:++id,method:'Browser.close'}));socket.close();socket=undefined;
} finally {socket?.close();child.kill();}
