import {test,afterEach} from 'node:test';
import assert from 'node:assert/strict';
import {webcrypto} from 'node:crypto';
import {JSDOM} from 'jsdom';
const dom=new JSDOM('<!doctype html><html lang="fa" dir="rtl"><body></body></html>',{url:'http://localhost'});
globalThis.window=dom.window;globalThis.document=dom.window.document;Object.defineProperty(globalThis,'navigator',{value:dom.window.navigator,configurable:true});globalThis.HTMLElement=dom.window.HTMLElement;globalThis.IS_REACT_ACT_ENVIRONMENT=true;
globalThis.localStorage=dom.window.localStorage;
globalThis.Event=dom.window.Event;
Object.defineProperty(globalThis,'crypto',{value:webcrypto,configurable:true});
const React=(await import('react')).default;const {render,screen,fireEvent,cleanup,act}=await import('@testing-library/react');const {App,CheckpointHttpCommands}=await import('../.test-build/App.mjs');
afterEach(()=>{cleanup();localStorage.clear();});
const ref=(objectType,id)=>({companyId:'c',objectType,id});
const customer={ref:ref('CustomerOrder','co'),version:'co-v',facts:{businessNumber:'CO',state:'Accepted',relationship:ref('CustomerRelationship','r'),lines:[]}};
const sales={ref:ref('SalesOrder','so'),version:'so-v',facts:{businessNumber:'SO',state:'Draft',source:ref('CustomerOrder','co'),relationship:ref('CustomerRelationship','r'),lines:[]}};
test('navigation exposes only workspaces supported by current capabilities',()=>{
  render(React.createElement(App,{orderReads:{capabilities:['customer-read'],async customer(){throw Error('unexpected');},async sales(){throw Error('unexpected');}}}));
  assert.ok(screen.getByRole('button',{name:'خواندن اطلاعات'}));
  assert.equal(screen.queryByRole('button',{name:'مدیریت'}),null);
  assert.equal(screen.queryByRole('button',{name:'مسیر سفارش'}),null);
});
test('typed customer number search opens its owner detail',async()=>{
  const calls=[];
  render(React.createElement(App,{orderReads:{async customer(){return {kind:'success',value:customer};},async customerByNumber(number){calls.push(number);return {kind:'success',value:customer};},async sales(){throw Error('unexpected');}}}));
  fireEvent.click(screen.getByRole('button',{name:'خواندن اطلاعات'}));
  fireEvent.change(screen.getByLabelText('نوع مرجع'),{target:{value:'CustomerOrder'}});
  fireEvent.change(screen.getByLabelText('شماره سفارش مشتری'),{target:{value:'CO'}});
  fireEvent.click(screen.getByRole('button',{name:'جست‌وجو'}));
  await screen.findByText('co-v');assert.deepEqual(calls,['CO']);assert.ok(screen.getByLabelText('نتیجهٔ سفارش مشتری'));
});
const journey=()=>fireEvent.click(screen.getByRole('button',{name:'مسیر سفارش'}));
const lookup=()=>fireEvent.click(screen.getByRole('button',{name:'خواندن اطلاعات'}));
const action=(value)=>fireEvent.change(screen.getByLabelText('انتخاب اقدام'),{target:{value}});
async function submitAction(label){fireEvent.click(screen.getByRole('button',{name:`بازبینی ${label}`}));await act(async()=>fireEvent.click(screen.getByRole('button',{name:`تأیید و ${label}`})));}
test('journey preserves form input across actions and requires explicit confirmation',async()=>{
  let calls=0;const commands={enabled:()=>true,async execute(){calls++;return {kind:'failure',code:'InvalidInput'};}};
  render(React.createElement(App,{orderReads:{async customer(){throw Error('unexpected');},async sales(){throw Error('unexpected');},commands}}));journey();
  fireEvent.change(screen.getByLabelText('فرمان · رابطهٔ مشتری'),{target:{value:'relationship'}});
  action('accept');action('create');assert.equal(screen.getByLabelText('فرمان · رابطهٔ مشتری').value,'relationship');
  fireEvent.click(screen.getByRole('button',{name:'بازبینی ایجاد سفارش مشتری'}));assert.equal(calls,0);
  await act(async()=>fireEvent.click(screen.getByRole('button',{name:'تأیید و ایجاد سفارش مشتری'})));assert.equal(calls,1);
});
test('successful action offers a user-selected continuation without executing it',async()=>{
  const calls=[];const commands={enabled:()=>true,async execute(name){calls.push(name);return {kind:'success',body:{id:'co',number:'CO-1',version:'v1'}};}};
  render(React.createElement(App,{orderReads:{async customer(){throw Error('unexpected');},async sales(){throw Error('unexpected');},commands}}));journey();
  await submitAction('ایجاد سفارش مشتری');assert.ok(screen.getByText('نتیجه ثبت شد'));assert.ok(screen.getByText('CO-1'));
  fireEvent.click(screen.getByRole('button',{name:'بررسی پذیرش سفارش مشتری'}));assert.deepEqual(calls,['create']);assert.equal(screen.getByLabelText('انتخاب اقدام').value,'accept');
});
test('delivery list opens the selected fulfillment without submitting a command',async()=>{
  const calls=[];const reads={async customer(){throw Error('unexpected');},async sales(){throw Error('unexpected');},async commandTransport(path,init){calls.push([path,init.method]);if(path==='/candidate/checkpoint/capabilities')return Response.json({companyId:'c',actorId:'a',actions:['visibility-delivery-attention','deliver']});if(path.startsWith('/candidate/visibility/delivery?'))return Response.json({items:[{objectId:'fulfillment',number:'FUL-1',version:'v1',state:'InProgress',warehouseId:'warehouse',destinationReady:true,physicalComplete:true,departureHistoryKnown:true,lines:[],shipmentVisibility:'Available',shipmentId:null,delivery:null,blockers:[]}],nextCursor:null,hasMore:false,scanned:1,asOf:'2026-01-01T00:00:00Z'});return new Response('',{status:404});}};
  render(React.createElement(App,{orderReads:reads}));fireEvent.click(screen.getByRole('button',{name:'تحویل و سند'}));
  fireEvent.click(await screen.findByRole('button',{name:'خواندن فهرست'}));await screen.findByText('FUL-1');fireEvent.click(screen.getByRole('button',{name:'انتخاب برای مسیر تحویل'}));
  assert.equal(screen.getByLabelText('انتخاب اقدام').value,'create');assert.match(screen.getByLabelText('مراجع انتخاب‌شده').textContent,/fulfillment/);assert.equal(calls.some(([,method])=>method==='POST'),false);
});
test('checkpoint actions remain disabled without authorized runtime bindings',()=>{
  render(React.createElement(App,{orderReads:{async customer(){throw Error('unexpected');},async sales(){throw Error('unexpected');}}}));
  journey();for(const [value,name] of [['create','ایجاد سفارش مشتری'],['accept','پذیرش سفارش مشتری'],['derive','ایجاد سفارش فروش مشتق'],['price','ثبت قیمت خط فروش'],['commit','ثبت تعهد فروش'],['plan','برنامه‌ریزی اجرا'],['destination','ثبت مقصد'],['depart','ثبت خروج کالا'],['deliver','ثبت تحویل موفق']]) {action(value);assert.equal(screen.getByRole('button',{name:`بازبینی ${name}`}).disabled,true);}
});
test('checkpoint transport scopes action input and does not claim an uncertain result',async()=>{
  let call;const client=new CheckpointHttpCommands(async(path,init)=>{call={path,init};return Response.json({deliveryId:'delivery',documentId:'doc',number:'DOC',version:'v2'});},new Set(['deliver']));
  const result=await client.execute('deliver',{fulfillment:'f',version:'v1',key:'k',receiver:'receiver',occurredAt:'2026-01-01T00:00:00Z'});
  assert.equal(result.kind,'success');assert.equal(call.path,'/candidate/checkpoint/fulfillments/f/delivery');
  assert.deepEqual(JSON.parse(call.init.body),{expectedVersion:'v1',idempotencyKey:'k',receiver:'receiver',occurredAt:'2026-01-01T00:00:00Z'});
  assert.equal((await client.execute('accept',{})).code,'Unavailable');
  const uncertain=new CheckpointHttpCommands(async()=>new Response('',{status:503}),new Set(['deliver']));
  assert.equal((await uncertain.execute('deliver',{fulfillment:'f'})).code,'UnknownOutcome');
});
test('creation recovery only reads original evidence with the original request',async()=>{
  let call;const client=new CheckpointHttpCommands(async(path,init)=>{call={path,init};return Response.json({id:'co',number:'CO-000001',version:'v',replayed:true});},new Set(['create']));
  const fields={relationship:'r',key:'k',line:'l',product:'p',amount:'1.00',uom:'u'};
  assert.equal((await client.recoverCreate(fields)).kind,'success');
  assert.equal(call.path,'/candidate/checkpoint/customer-orders/recover-create');
  assert.deepEqual(JSON.parse(call.init.body),{relationshipId:'r',idempotencyKey:'k',lines:[{lineId:'l',productOrSalesLineId:'p',amount:'1.00',uom:'u'}]});
  const missing=new CheckpointHttpCommands(async()=>Response.json({code:'UnknownOutcome'},{status:503}),new Set(['create']));
  assert.equal((await missing.recoverCreate(fields)).code,'UnknownOutcome');
});
test('derivation recovery reads only original evidence and validates provenance',async()=>{
  let call;const body={id:'so',number:'SO-000001',version:'v2',replayed:true,sourceOrderId:'co',lines:[{lineId:'sl',sourceLineId:'cl',productId:'p',quantity:{amount:'1',uom:'u'}}]};
  const client=new CheckpointHttpCommands(async(path,init)=>{call={path,init};return Response.json(body);},new Set(['derive']));
  assert.equal((await client.recoverDerive({customer:'co',version:'v1',key:'original'})).kind,'success');
  assert.equal(call.path,'/candidate/checkpoint/customer-orders/co/recover-derivation');
  assert.deepEqual(JSON.parse(call.init.body),{expectedVersion:'v1',idempotencyKey:'original'});
  const absent=new CheckpointHttpCommands(async()=>Response.json({code:'UnknownOutcome'},{status:503}),new Set(['derive']));
  assert.equal((await absent.recoverDerive({customer:'co',version:'v1',key:'original'})).code,'UnknownOutcome');
});
test('acceptance recovery uses only the original target, version and key',async()=>{
  let call;const client=new CheckpointHttpCommands(async(path,init)=>{call={path,init};return Response.json({id:'co',version:'v2',replayed:true});},new Set(['accept']));
  assert.equal((await client.recoverAccept({customer:'co',version:'v1',key:'original'})).kind,'success');
  assert.equal(call.path,'/candidate/checkpoint/customer-orders/co/recover-acceptance');
  assert.deepEqual(JSON.parse(call.init.body),{expectedVersion:'v1',idempotencyKey:'original'});
  const absent=new CheckpointHttpCommands(async()=>Response.json({code:'UnknownOutcome'},{status:503}),new Set(['accept']));
  assert.equal((await absent.recoverAccept({customer:'co',version:'v1',key:'original'})).code,'UnknownOutcome');
});
test('draft line pricing sends the target version and preserves stale conflicts',async()=>{
  let call;const client=new CheckpointHttpCommands(async(path,init)=>{call={path,init};return Response.json({code:'StaleConflict'},{status:409});},new Set(['price']));
  const result=await client.execute('price',{sales:'so',sourceLine:'sl',version:'v',key:'k',price:'12.50',currency:'IRR'});
  assert.equal(call.path,'/candidate/checkpoint/sales-orders/so/line-price-correlated');
  assert.deepEqual(JSON.parse(call.init.body),{expectedVersion:'v',idempotencyKey:'k',lineId:'sl',amount:'12.50',currency:'IRR'});assert.equal(result.code,'StaleConflict');
});
test('derivation exposes actual source-line identities and rejects incomplete provenance',async()=>{
  const body={id:'so',number:'SO',version:'v2',sourceOrderId:'co',lines:[{lineId:'sl',sourceLineId:'cl',productId:'p',quantity:{amount:'2',uom:'kg'}}]};
  const client=new CheckpointHttpCommands(async()=>Response.json(body),new Set(['derive']));
  const result=await client.execute('derive',{customer:'co',version:'v',key:'k'});assert.equal(result.kind,'success');assert.equal(result.body.lines[0].sourceLineId,'cl');
  const malformed=new CheckpointHttpCommands(async()=>Response.json({...body,lines:[{...body.lines[0],sourceLineId:null}]}),new Set(['derive']));
  assert.equal((await malformed.execute('derive',{customer:'co'})).code,'UnknownOutcome');
});
test('checkpoint capability discovery grants only server-authorized G07 actions',async()=>{
  const enabled=await CheckpointHttpCommands.fromAuthorizedHost(async()=>Response.json({actions:['create','accept']}));
  assert.equal(enabled.enabled('create'),true);assert.equal(enabled.enabled('accept'),true);assert.equal(enabled.enabled('depart'),false);
  const departure=await CheckpointHttpCommands.fromAuthorizedHost(async()=>Response.json({actions:['create','depart']}));assert.equal(departure.enabled('depart'),true);
  const invalid=await CheckpointHttpCommands.fromAuthorizedHost(async()=>Response.json({actions:['create','unsupported']}));assert.equal(invalid.enabled('create'),true);assert.equal(invalid.enabled('depart'),false);
  const unavailable=await CheckpointHttpCommands.fromAuthorizedHost(async()=>new Response('',{status:503}));assert.equal(unavailable.enabled('accept'),false);
});
test('destination capability requires an explicit server grant',async()=>{
  const granted=await CheckpointHttpCommands.fromAuthorizedHost(async()=>Response.json({actions:['destination']}));
  assert.equal(granted.enabled('destination'),true);assert.equal(granted.enabled('create'),false);
  const absent=await CheckpointHttpCommands.fromAuthorizedHost(async()=>Response.json({actions:['create']}));
  assert.equal(absent.enabled('destination'),false);
});
test('delivery capability requires an explicit server grant',async()=>{
  const granted=await CheckpointHttpCommands.fromAuthorizedHost(async()=>Response.json({actions:['deliver']}));
  assert.equal(granted.enabled('deliver'),true);assert.equal(granted.enabled('destination'),false);
  const absent=await CheckpointHttpCommands.fromAuthorizedHost(async()=>Response.json({actions:['create']}));
  assert.equal(absent.enabled('deliver'),false);
});
test('derivation capability requires an explicit server grant',async()=>{
  const granted=await CheckpointHttpCommands.fromAuthorizedHost(async()=>Response.json({actions:['derive']}));
  assert.equal(granted.enabled('derive'),true);assert.equal(granted.enabled('commit'),false);
  const absent=await CheckpointHttpCommands.fromAuthorizedHost(async()=>Response.json({actions:['accept']}));
  assert.equal(absent.enabled('derive'),false);
});
test('draft pricing capability requires an explicit server grant',async()=>{
  const granted=await CheckpointHttpCommands.fromAuthorizedHost(async()=>Response.json({actions:['price']}));
  assert.equal(granted.enabled('price'),true);assert.equal(granted.enabled('commit'),false);
  const absent=await CheckpointHttpCommands.fromAuthorizedHost(async()=>Response.json({actions:['derive']}));
  assert.equal(absent.enabled('price'),false);
});
test('orders workspace connects only host-authorized G07 actions',async()=>{
  const reads={async customer(){throw Error('unexpected');},async sales(){throw Error('unexpected');},async commandTransport(path){assert.equal(path,'/candidate/checkpoint/capabilities');return Response.json({actions:['create','accept'],companyId:'c',actorId:'a'});}};
  render(React.createElement(App,{orderReads:reads}));
  journey();await (await import('@testing-library/react')).waitFor(()=>assert.equal(screen.getByRole('button',{name:'بازبینی ایجاد سفارش مشتری'}).disabled,false));
  action('accept');assert.equal(screen.getByRole('button',{name:'بازبینی پذیرش سفارش مشتری'}).disabled,false);action('depart');assert.equal(screen.getByRole('button',{name:'بازبینی ثبت خروج کالا'}).disabled,true);
});
test('customer creation generates and persists its technical identity before submission',async()=>{
  let submitted;
  const reads={async customer(){throw Error('unexpected');},async sales(){throw Error('unexpected');},async commandTransport(path,init){
    if(path==='/candidate/checkpoint/capabilities')return Response.json({actions:['create'],companyId:'c',actorId:'a'});
    if(path==='/candidate/checkpoint/customer-orders'){
      submitted=JSON.parse(init.body);
      const registryKey=Array.from({length:localStorage.length},(_,i)=>localStorage.key(i)).find(k=>k?.startsWith('hamgam.workflow.pending.v2.'));
      assert.ok(registryKey);assert.equal(JSON.parse(localStorage.getItem(registryKey)).key,submitted.idempotencyKey);
      return Response.json({code:'UnknownOutcome'},{status:503});
    }
    return Response.json({items:[]});
  }};
  render(React.createElement(App,{orderReads:reads}));journey();
  await (await import('@testing-library/react')).waitFor(()=>assert.equal(screen.getByRole('button',{name:'بازبینی ایجاد سفارش مشتری'}).disabled,false));
  assert.equal(screen.queryByLabelText('فرمان · کلید فرمان'),null);
  for(const [label,value] of [['رابطهٔ مشتری','relationship'],['شناسهٔ خط','line'],['شناسهٔ کالا','product'],['مقدار','1'],['واحد','EA']])fireEvent.change(screen.getByLabelText(`فرمان · ${label}`),{target:{value}});
  await submitAction('ایجاد سفارش مشتری');
  assert.ok(submitted,document.body.textContent);assert.match(submitted.idempotencyKey,/^[0-9a-f-]{36}$/i);
  assert.ok(screen.getByRole('button',{name:'بازیابی نتیجهٔ ایجاد سفارش مشتری'}));
});
test('checkpoint workflow blocks further commands after an unknown outcome',async()=>{
  let calls=0;const reads={async customer(){throw Error('unexpected');},async sales(){throw Error('unexpected');},commands:{enabled:()=>true,async execute(){calls++;return {kind:'failure',code:'UnknownOutcome'};}}};
  render(React.createElement(App,{orderReads:reads}));journey();action('deliver');await submitAction('ثبت تحویل موفق');
  await screen.findByRole('alert');assert.equal(screen.getByRole('button',{name:'بازبینی ثبت تحویل موفق'}).disabled,true);
  action('depart');fireEvent.click(screen.getByRole('button',{name:'بازبینی ثبت خروج کالا'}));assert.equal(calls,1);
});
test('unknown creation recovers its captured request without submitting again',async()=>{
  let submitted=0;let recovered;
  const commands={enabled:action=>action==='create',async execute(){submitted++;return {kind:'failure',code:'UnknownOutcome'};},async recoverCreate(fields){recovered=fields;return {kind:'success',body:{id:'co',number:'CO-000001',version:'v1',replayed:true}};}};
  render(React.createElement(App,{orderReads:{async customer(){throw Error('unexpected');},async sales(){throw Error('unexpected');},commands}}));
  journey();
  fireEvent.change(screen.getByLabelText('فرمان · کلید فرمان'),{target:{value:'original-key'}});
  await submitAction('ایجاد سفارش مشتری');
  fireEvent.change(screen.getByLabelText('فرمان · کلید فرمان'),{target:{value:'different-key'}});
  await act(async()=>fireEvent.click(screen.getByRole('button',{name:'بازیابی نتیجهٔ ایجاد سفارش مشتری'})));
  assert.equal(submitted,1);assert.equal(recovered.key,'original-key');
  action('accept');assert.equal(screen.getByLabelText('فرمان · شناسهٔ سفارش مشتری').value,'co');
  assert.equal(screen.getByLabelText('فرمان · نسخهٔ مورد انتظار').value,'v1');
});
test('checkpoint carries server identities and versions through explicit actions',async()=>{
  const calls=[];const commands={enabled:()=>true,async execute(action,fields){calls.push({action,...fields});
    if(action==='create')return {kind:'success',body:{id:'co',number:'CO-1',version:'cv1'}};
    if(action==='accept')return {kind:'success',body:{id:'co',version:'cv2'}};
    if(action==='derive')return {kind:'success',body:{id:'so',number:'SO-1',version:'sv1',sourceOrderId:'co',lines:[{lineId:'sl',sourceLineId:'cl'}]}};
    return {kind:'failure',code:'TechnicalFailure'};}};
  render(React.createElement(App,{orderReads:{async customer(){throw Error('unexpected');},async sales(){throw Error('unexpected');},commands}}));
  journey();fireEvent.change(screen.getByLabelText('فرمان · کلید فرمان'),{target:{value:'create-key'}});await submitAction('ایجاد سفارش مشتری');action('accept');
  await (await import('@testing-library/react')).waitFor(()=>assert.equal(screen.getByLabelText('فرمان · شناسهٔ سفارش مشتری').value,'co'));
  assert.equal(screen.getByLabelText('فرمان · نسخهٔ مورد انتظار').value,'cv1');assert.equal(screen.getByLabelText('فرمان · کلید فرمان').value,'');
  fireEvent.change(screen.getByLabelText('فرمان · کلید فرمان'),{target:{value:'accept-key'}});await submitAction('پذیرش سفارش مشتری');
  await (await import('@testing-library/react')).waitFor(()=>assert.equal(screen.getByLabelText('فرمان · نسخهٔ مورد انتظار').value,'cv2'));
  action('derive');fireEvent.change(screen.getByLabelText('فرمان · کلید فرمان'),{target:{value:'derive-key'}});await submitAction('ایجاد سفارش فروش مشتق');action('price');
  await (await import('@testing-library/react')).waitFor(()=>assert.equal(screen.getByLabelText('فرمان · شناسهٔ خط فروش').value,'sl'));
  assert.equal(screen.getByLabelText('فرمان · شناسهٔ سفارش فروش').value,'so');assert.equal(screen.getByLabelText('فرمان · نسخهٔ مورد انتظار').value,'sv1');
  assert.deepEqual(calls.map(c=>[c.action,c.version,c.key]),[['create','','create-key'],['accept','cv1','accept-key'],['derive','cv2','derive-key']]);
});
test('delivery result supplies the linked document for an explicit read',async()=>{
  let reads=0;const commands={enabled:action=>action==='deliver',async execute(){return {kind:'success',body:{deliveryId:'d',documentId:'doc',number:'DOC',version:'v2'}};}};
  const services={async customer(){throw Error('unexpected');},async sales(){throw Error('unexpected');},async document(){reads++;return {kind:'failure',code:'NotFound'};},commands};
  render(React.createElement(App,{orderReads:services}));journey();action('deliver');await submitAction('ثبت تحویل موفق');lookup();
  await (await import('@testing-library/react')).waitFor(()=>assert.equal(screen.getByLabelText('شناسهٔ سند تحویل').value,'doc'));
  assert.equal(reads,0);fireEvent.click(screen.getByRole('button',{name:'خواندن سند تحویل'}));await screen.findByRole('alert');assert.equal(reads,1);
});
test('orders workspace renders only injected read facts and checks provenance',async()=>{
  const calls=[];const reads={async customer(id){calls.push(id);return {kind:'success',value:customer};},async sales(id){calls.push(id);return {kind:'success',value:sales};}};
  render(React.createElement(App,{orderReads:reads})); lookup();assert.ok(screen.getByText('شناسه‌ای برای نمایش انتخاب نشده است.'));
  fireEvent.change(screen.getByLabelText('شناسهٔ سفارش مشتری'),{target:{value:'co'}});fireEvent.click(screen.getByRole('button',{name:'خواندن سفارش مشتری'}));
  await screen.findByText('co-v');assert.ok(screen.getByText('این سفارش خطی ندارد.'));
  fireEvent.change(screen.getByLabelText('شناسهٔ سفارش فروش'),{target:{value:'so'}});fireEvent.click(screen.getByRole('button',{name:'خواندن سفارش فروش'}));
  await screen.findByText('so-v');assert.equal(calls[0],'co');assert.equal(calls.at(-1),'so');assert.ok(calls.every(id=>id==='co' || id==='so'));assert.equal(screen.queryByText('CO-1042'),null);
});
test('orders workspace displays forbidden read without fabricated records',async()=>{
  render(React.createElement(App,{orderReads:{async customer(){return {kind:'failure',code:'Forbidden'};},async sales(){throw Error('unexpected');}}}));
  lookup();
  fireEvent.change(screen.getByLabelText('شناسهٔ سفارش مشتری'),{target:{value:'co'}});fireEvent.click(screen.getByRole('button',{name:'خواندن سفارش مشتری'}));
  assert.match((await screen.findByRole('alert')).textContent,/مجاز نیست/);assert.equal(screen.queryByLabelText('نتیجهٔ سفارش مشتری'),null);
});
test('orders workspace reports loading and rejects unrelated Sales Order',async()=>{
  let finish;const reads={customer(){return new Promise(resolve=>{finish=resolve;});},async sales(){return {kind:'success',value:{...sales,facts:{...sales.facts,source:ref('CustomerOrder','other')}}};}};
  render(React.createElement(App,{orderReads:reads}));lookup();fireEvent.change(screen.getByLabelText('شناسهٔ سفارش مشتری'),{target:{value:'co'}});fireEvent.click(screen.getByRole('button',{name:'خواندن سفارش مشتری'}));
  assert.match(screen.getByRole('status').textContent,/در حال خواندن/);finish({kind:'success',value:customer});await screen.findByText('co-v');
  fireEvent.change(screen.getByLabelText('شناسهٔ سفارش فروش'),{target:{value:'so'}});fireEvent.click(screen.getByRole('button',{name:'خواندن سفارش فروش'}));
  assert.match((await screen.findByRole('alert')).textContent,/در دسترس نیست/);assert.equal(screen.queryByLabelText('نتیجهٔ سفارش فروش'),null);
});
test('direct Sales Order can be read without a fabricated Customer Order',async()=>{
  const direct={...sales,facts:{...sales.facts,source:null,lines:[]}};
  render(React.createElement(App,{orderReads:{async customer(){throw Error('unexpected');},async sales(){return {kind:'success',value:direct};}}}));
  lookup();
  fireEvent.change(screen.getByLabelText('شناسهٔ سفارش فروش'),{target:{value:'so'}});fireEvent.click(screen.getByRole('button',{name:'خواندن سفارش فروش'}));
  await screen.findByText('so-v');assert.ok(screen.getByText('مستقیم'));assert.equal(screen.queryByLabelText('نتیجهٔ سفارش مشتری'),null);
});
test('document read shows linked historical facts and clears them after a denied read',async()=>{
  const value={document:ref('DeliveryDocument','doc'),businessNumber:'DOC-1',delivery:ref('Delivery','delivery'),fulfillment:ref('Fulfillment','fulfillment'),receiver:'receiver',actorId:'actor',occurredAt:'2026-01-01T00:00:00Z',destinationSnapshotBase64:'AQI=',lines:[{fulfillmentLineId:'line',salesOrderLineId:'sales-line',quantity:{amount:'2',uom:'kg'}}]};
  render(React.createElement(App,{orderReads:{async customer(){throw Error('unexpected');},async sales(){throw Error('unexpected');},async document(id){return id==='doc'?{kind:'success',value}:{kind:'failure',code:'Forbidden'};}}}));
  lookup();
  fireEvent.change(screen.getByLabelText('شناسهٔ سند تحویل'),{target:{value:'doc'}});fireEvent.click(screen.getByRole('button',{name:'خواندن سند تحویل'}));
  await screen.findByText('DOC-1');assert.ok(screen.getByText('sales-line'));assert.ok(screen.getByText('receiver'));
  fireEvent.change(screen.getByLabelText('شناسهٔ سند تحویل'),{target:{value:'denied'}});fireEvent.click(screen.getByRole('button',{name:'خواندن سند تحویل'}));
  await screen.findByRole('alert');assert.equal(screen.queryByLabelText('نتیجهٔ سند تحویل'),null);
});
