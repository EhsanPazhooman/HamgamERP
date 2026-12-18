// Isolated ASP.NET controllers + real browser; Chrome must already listen on CDP port 43819.
import assert from 'node:assert/strict';
import {spawn} from 'node:child_process';
import {fileURLToPath} from 'node:url';
const dll=fileURLToPath(new URL('../../../tests/Hamgam.G12ReadHttp.Tests/bin/Debug/net10.0/Hamgam.G12ReadHttp.Tests.dll',import.meta.url));
const children=[];
async function host(mode) {
  for(let attempt=0;attempt<5;attempt++) {
    const child=spawn('dotnet',[dll,'--isolated-read-tests'],{env:{...process.env,G12_READ_TEST_MODE:mode,G12_READ_TEST_UI:'1'},stdio:['ignore','pipe','pipe']});children.push(child);
    const base=await new Promise((ok,fail)=>{let out='',err='';const timer=setTimeout(()=>fail(new Error(err||'host timeout')),10000);child.stderr.on('data',x=>err+=x);child.stdout.on('data',x=>{out+=x;const m=out.match(/READ_TEST_URL=(http:\/\/127\.0\.0\.1:\d+)/);if(m){clearTimeout(timer);ok(m[1]);}});child.on('exit',()=>{clearTimeout(timer);fail(new Error(err||'host exited'));});});
    try {const r=await fetch(`${base}/_test/read-ui`);if(!r.ok)throw new Error('UI bundle unavailable');return base;} catch(e) {child.kill();if(e.cause?.message!=='bad port')throw e;}
  } throw new Error('No browser-allowed test port');
}
let socket;
try {
  const targets=await (await fetch('http://127.0.0.1:43819/json')).json();const page=targets.find(x=>x.type==='page');assert.ok(page);
  socket=new WebSocket(page.webSocketDebuggerUrl);await new Promise((ok,fail)=>{socket.onopen=ok;socket.onerror=fail;});
  let seq=0;const pending=new Map(),requests=[];
  socket.onmessage=e=>{const m=JSON.parse(e.data);if(m.method==='Network.requestWillBeSent')requests.push({url:m.params.request.url,method:m.params.request.method});if(m.id&&pending.has(m.id)){const [ok,fail]=pending.get(m.id);pending.delete(m.id);m.error?fail(new Error(m.error.message)):ok(m.result);}};
  const call=(method,params={})=>new Promise((ok,fail)=>{const id=++seq;pending.set(id,[ok,fail]);socket.send(JSON.stringify({id,method,params}));});
  const evaluate=async expression=>(await call('Runtime.evaluate',{expression,returnByValue:true})).result.value;
  const wait=async expression=>{for(let i=0;i<100;i++){if(await evaluate(expression))return;await new Promise(r=>setTimeout(r,50));}throw new Error(`Not found: ${expression}`);};
  const input=async(selector,value)=>{await evaluate(`document.querySelector(${JSON.stringify(selector)}).focus()`);await call('Input.dispatchKeyEvent',{type:'keyDown',key:'a',code:'KeyA',windowsVirtualKeyCode:65,modifiers:2});await call('Input.dispatchKeyEvent',{type:'keyUp',key:'a',code:'KeyA',windowsVirtualKeyCode:65,modifiers:2});await call('Input.insertText',{text:value});};
  const submit=async selector=>{await evaluate(`document.querySelector(${JSON.stringify(selector)}).closest('form').requestSubmit()`);};
  const openLookup=async()=>{
    await wait(`!!document.querySelector('button[title="خواندن اطلاعات"]')`);
    await evaluate(`document.querySelector('button[title="خواندن اطلاعات"]').click()`);
    await wait(`!!document.querySelector('#read-customer-id')?.getClientRects().length`);
  };
  await call('Network.enable');
  const valid=await host('valid');await call('Page.navigate',{url:`${valid}/_test/read-ui`});await openLookup();
  assert.equal(await evaluate(`document.body.textContent.includes('TEST-ONLY')`),true);
  await input('#read-customer-id','co');await submit('#read-customer-id');await wait(`document.querySelector('[aria-label="نتیجهٔ سفارش مشتری"]')?.textContent.includes('co-version')`);
  await input('#read-sales-id','so');await submit('#read-sales-id');await wait(`document.querySelector('[aria-label="نتیجهٔ سفارش فروش"]')?.textContent.includes('so-version')`);
  assert.equal(await evaluate(`document.querySelector('[aria-label="نتیجهٔ سفارش مشتری"]').textContent.includes('company-a') && document.querySelector('[aria-label="نتیجهٔ سفارش فروش"]').textContent.includes('company-a')`),true);
  assert.equal(await evaluate(`document.querySelector('[aria-label="نتیجهٔ سفارش فروش"]').textContent.includes('co')`),true);
  await input('#read-customer-id','missing');await submit('#read-customer-id');await wait(`document.querySelector('[role=alert]')?.textContent.includes('یافت نشد')`);
  for(const [mode,phrase] of [['invalid-identity','هویت معتبر نیست'],['denied','مجاز نیست'],['missing-reader','در دسترس نیست'],['bad-version','در دسترس نیست'],['foreign','یافت نشد']]) {
    const base=await host(mode);await call('Page.navigate',{url:`${base}/_test/read-ui`});await openLookup();await input('#read-customer-id','co');await submit('#read-customer-id');await wait(`document.querySelector('[role=alert]')?.textContent.includes(${JSON.stringify(phrase)})`);
  }
  const business=requests.filter(r=>r.url.includes('/candidate/'));
  assert.ok(business.some(r=>r.url.endsWith('/customer-orders/co')));assert.ok(business.some(r=>r.url.endsWith('/sales-orders/so')));assert.ok(business.every(r=>r.method==='GET'));
  assert.ok(!requests.some(r=>r.url.includes('fixture-client')));
  console.log('PASS: Chrome → injected OrderReadClient → isolated G12 read controllers and Application; errors and GET-only traffic verified');
  socket.send(JSON.stringify({id:++seq,method:'Browser.close'}));socket.close();socket=undefined;
} finally {if(socket)socket.close();for(const child of children)child.kill();}
