import {test,afterEach} from 'node:test';
import assert from 'node:assert/strict';
import {webcrypto} from 'node:crypto';
import {JSDOM} from 'jsdom';
const dom=new JSDOM('<!doctype html><html lang="fa" dir="rtl"><body></body></html>',{url:'http://localhost'});
globalThis.window=dom.window;globalThis.document=dom.window.document;Object.defineProperty(globalThis,'navigator',{value:dom.window.navigator,configurable:true});globalThis.HTMLElement=dom.window.HTMLElement;globalThis.IS_REACT_ACT_ENVIRONMENT=true;
globalThis.localStorage=dom.window.localStorage;
globalThis.Event=dom.window.Event;
globalThis.CustomEvent=dom.window.CustomEvent;
Object.defineProperty(globalThis,'crypto',{value:webcrypto,configurable:true});
const React=(await import('react')).default;const {render,screen,fireEvent,cleanup,act,within,waitFor:waitForUi}=await import('@testing-library/react');const {App,CheckpointHttpCommands}=await import('../.test-build/App.mjs');
afterEach(()=>{cleanup();localStorage.clear();});
const ref=(objectType,id)=>({companyId:'c',objectType,id});
const customer={ref:ref('CustomerOrder','co'),version:'co-v',facts:{businessNumber:'CO',state:'Accepted',relationship:ref('CustomerRelationship','r'),lines:[]}};
const sales={ref:ref('SalesOrder','so'),version:'so-v',facts:{businessNumber:'SO',state:'Draft',source:ref('CustomerOrder','co'),relationship:ref('CustomerRelationship','r'),lines:[]}};
const independentRow=index=>within(screen.getByRole('table',{name:'اقلام مستقل'})).getAllByRole('row')[index];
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
const acceptanceDate='2026-03-01T10:00:00Z';
const acceptanceOrder=(id='co',version='cv1',state='Open',lines=[
  {lineId:'first-line',productId:'product',quantity:{amount:'50',uom:'EA'}},
  {lineId:'second-line',productId:'second',quantity:{amount:'2.5',uom:'KG'}}
])=>({ref:ref('CustomerOrder',id),version,facts:{businessNumber:id==='co'?'CO-1':'CO-57',relationship:ref('CustomerRelationship','relationship'),state,lines}});
const quoteFor=order=>{
  const lines=order.facts.lines.map((l,i)=>({lineId:l.lineId,productId:l.productId,productName:null,quantity:l.quantity.amount,uom:l.quantity.uom,unitPrice:String(100*(i+1)),lineAmount:String(Number(l.quantity.amount)*100*(i+1))}));
  return {companyId:order.ref.companyId,orderId:order.ref.id,version:order.version,currency:'IRR',lines,grossTotal:String(lines.reduce((sum,l)=>sum+Number(l.lineAmount),0))};
};
const acceptedPricingFor=(request,order)=>{const quote=quoteFor(order);return {lines:quote.lines.map(l=>({lineId:l.lineId,unitPrice:l.unitPrice,lineAmount:l.lineAmount})),currency:'IRR',grossTotal:quote.grossTotal,discount:request.discount,netTotal:String(Number(quote.grossTotal)-Number(request.discount))};};
const customerOrderFixture=(actions=['create'],handle=()=>null)=>async(path,init)=>{
  const url=new URL(path,'http://fixture');
  if(url.pathname==='/candidate/checkpoint/capabilities')return Response.json({actions,companyId:'c',actorId:'a'});
  const override=await handle(path,init);
  if(override)return override;
  if(url.pathname.endsWith('/pricing') && url.pathname.includes('/customer-orders/')){
    const id=url.pathname.split('/').at(-2);
    const orderResponse=await handle('/candidate/customer-orders/'+id,{method:'GET'});
    const order=orderResponse?.ok?await orderResponse.json():acceptanceOrder(id);
    return Response.json(quoteFor(order));
  }
  if(url.pathname==='/candidate/reference/customer-relationships')return Response.json({items:[{
    reference:ref('CustomerRelationship','relationship'),party:{type:'Company',id:'party'},state:'Active',displayName:'شرکت نمونه'
  }],nextCursor:null,hasMore:false});
  if(url.pathname==='/candidate/reference/products')return Response.json({items:[
    {reference:ref('Product','product'),displayName:'کالای نمونه',kind:'Good',uom:'EA'},
    {reference:ref('Product','second'),displayName:'کالای دوم',kind:'Good',uom:'KG'}
  ],nextCursor:null});
  if(url.pathname==='/candidate/reference/units')return Response.json({items:url.searchParams.get('productId')==='product'?[{code:'EA',label:'عدد'}]:[]});
  if(url.pathname==='/candidate/customer-orders/co')return Response.json(acceptanceOrder());
  if(url.pathname==='/candidate/reference/products/product')return Response.json({reference:ref('Product','product'),displayName:'کالای نمونه'});
  if(url.pathname==='/candidate/reference/products/second')return Response.json({reference:ref('Product','second'),displayName:'کالای دوم',kind:'Good',uom:'KG'});
  if(url.pathname==='/candidate/checkpoint/relationships/relationship/lifecycle')return Response.json({relationship:{companyId:'c',id:'relationship',state:'Active'},displayName:'شرکت نمونه',acceptOrder:true});
  return new Response(null,{status:404});
};
async function selectReference(label,name){
  fireEvent.click(await screen.findByRole('button',{name:new RegExp(`^${label} `)}));
  fireEvent.click(await screen.findByRole('option',{name:new RegExp(name)}));
}
const chooseCustomer=async()=>{await selectReference('مشتری','شرکت نمونه');};
function assertCreateStepper(step){
  const stepper=screen.getByRole('list',{name:'مراحل ایجاد سفارش مشتری'});
  assert.equal(stepper.parentElement.lastElementChild,stepper);
  assert.equal(stepper.previousElementSibling.tagName,'FIELDSET');
  assert.ok(stepper.previousElementSibling.querySelector('.order-create-actions'));
  assert.deepEqual([...stepper.children].map(item=>item.dataset.state),[1,2,3,4].map(n=>n<step?'completed':n===step?'current':'future'));
  assert.equal(stepper.children[step-1].getAttribute('aria-current'),'step');
}
async function fillOrder(){
  await chooseCustomer();
  fireEvent.click(screen.getByRole('button',{name:'ادامه به اقلام سفارش'}));
  await selectReference('کالا','کالای نمونه');
  fireEvent.change(within(independentRow(1)).getByLabelText('مقدار'),{target:{value:'1'}});
}
async function submitAction(label){
  if(label==='ایجاد سفارش مشتری')fireEvent.click(screen.getByRole('button',{name:'ادامه به توضیحات'}));
  fireEvent.click(screen.getByRole('button',{name:label==='ایجاد سفارش مشتری'?'ادامه به بازبینی سفارش':`بازبینی ${label}`}));
  await act(async()=>fireEvent.click(screen.getByRole('button',{name:`تأیید و ${label}`})));
}
test('journey preserves form input across actions and requires explicit confirmation',async()=>{
  let calls=0;const commands={enabled:()=>true,async execute(){calls++;return {kind:'failure',code:'InvalidInput'};}};
  render(React.createElement(App,{orderReads:{async customer(){throw Error('unexpected');},async sales(){throw Error('unexpected');},commands,commandTransport:customerOrderFixture()}}));journey();
  assertCreateStepper(1);
  await fillOrder();assertCreateStepper(2);
  action('accept');action('create');assert.ok(screen.getByText('مشتری: شرکت نمونه'));
  fireEvent.click(screen.getByRole('button',{name:'ادامه به توضیحات'}));assertCreateStepper(3);
  fireEvent.click(screen.getByRole('button',{name:'ادامه به بازبینی سفارش'}));assert.equal(calls,0);assertCreateStepper(4);
  await act(async()=>fireEvent.click(screen.getByRole('button',{name:'تأیید و ایجاد سفارش مشتری'})));assert.equal(calls,1);
  assertCreateStepper(2);
  assert.ok(screen.getByText('مشتری: شرکت نمونه'));
  assert.equal(within(independentRow(1)).getByLabelText('مقدار').value,'1');
  assert.ok(within(independentRow(1)).getByRole('button',{name:/^کالا کالای نمونه/}));
});
test('successful action offers a user-selected continuation without executing it',async()=>{
  const calls=[];const commands={enabled:()=>true,async execute(name){calls.push(name);return {kind:'success',body:{id:'co',number:'CO-1',version:'v1'}};}};
  render(React.createElement(App,{orderReads:{async customer(){throw Error('unexpected');},async sales(){throw Error('unexpected');},commands,commandTransport:customerOrderFixture()}}));journey();
  await fillOrder();
  await submitAction('ایجاد سفارش مشتری');assert.ok(screen.getByText('نتیجه ثبت شد'));
  assert.ok(within(screen.getByText('نتیجه ثبت شد').closest('.journey-result')).getByText('CO-1'));
  fireEvent.click(screen.getByRole('button',{name:'بررسی پذیرش سفارش مشتری'}));assert.deepEqual(calls,['create']);assert.equal(screen.getByLabelText('انتخاب اقدام').value,'accept');
});
test('successful customer creation resets the entire wizard while retaining the created order for continuation',async()=>{
  const calls=[];
  const commands={enabled:()=>true,async execute(name,fields){calls.push([name,fields]);return {kind:'success',body:{id:'co',number:'CO-1',version:'v1'}};}};
  render(React.createElement(App,{orderReads:{async customer(){throw Error('unexpected');},async sales(){throw Error('unexpected');},commands,commandTransport:customerOrderFixture(['create','accept'])}}));journey();
  await fillOrder();assertCreateStepper(2);
  fireEvent.click(screen.getByRole('button',{name:'افزودن قلم'}));
  const second=within(independentRow(2));
  fireEvent.click(second.getByRole('button',{name:/^کالا /}));fireEvent.click(await screen.findByRole('option',{name:/کالای دوم/}));
  fireEvent.change(second.getByLabelText('مقدار'),{target:{value:'0'}});
  assert.ok(screen.getByText('مقدار معتبر و بزرگ‌تر از صفر وارد کنید.'));
  fireEvent.change(second.getByLabelText('مقدار'),{target:{value:'3'}});
  await submitAction('ایجاد سفارش مشتری');
  assert.equal(calls.length,1);assert.equal(calls[0][1].customerLines.length,2);
  assertCreateStepper(1);assert.ok(screen.getByRole('button',{name:'مشتری انتخاب کنید'}));
  assert.equal(screen.getByRole('button',{name:'ادامه به اقلام سفارش'}).disabled,true);
  assert.equal(screen.queryByRole('group',{name:'قلم 1'}),null);
  assert.ok(within(screen.getByText('نتیجه ثبت شد').closest('.journey-result')).getByText('CO-1'));
  assert.ok(screen.getByRole('button',{name:'بررسی پذیرش سفارش مشتری'}));
  fireEvent.click(screen.getByRole('button',{name:'خانه'}));journey();
  assertCreateStepper(1);assert.ok(screen.getByRole('button',{name:'مشتری انتخاب کنید'}));
  assert.ok(screen.getByText('نتیجه ثبت شد'));
  fireEvent.click(screen.getByRole('button',{name:'بررسی پذیرش سفارش مشتری'}));
  assert.equal(screen.getByLabelText('انتخاب اقدام').value,'accept');assert.equal(calls.length,1);
  await waitForUi(()=>assert.match(screen.getByLabelText('مراجع انتخاب‌شده').textContent,/CO-1/));
  action('create');assertCreateStepper(1);assert.ok(screen.getByRole('button',{name:'مشتری انتخاب کنید'}));
  await chooseCustomer();fireEvent.click(screen.getByRole('button',{name:'ادامه به اقلام سفارش'}));
  assertCreateStepper(2);assert.equal(screen.queryByRole('group',{name:'قلم 2'}),null);
  const first=within(independentRow(1));
  assert.ok(first.getByRole('button',{name:'کالا انتخاب کنید'}));assert.equal(first.getByLabelText('مقدار').value,'');
  assert.equal(screen.queryByText('مقدار معتبر و بزرگ‌تر از صفر وارد کنید.'),null);
  assert.equal(screen.getByRole('button',{name:'ادامه به توضیحات'}).disabled,true);
});
test('customer creation keeps form data after unknown outcome until the original result is verified',async()=>{
  let submitted;let creates=0;let recoveries=0;
  const reads={async customer(){throw Error('unexpected');},async sales(){throw Error('unexpected');},commandTransport:customerOrderFixture(['create','accept'],(path,init)=>{
    if(path==='/candidate/checkpoint/customer-orders'){
      creates++;submitted=JSON.parse(init.body);return Response.json({code:'UnknownOutcome'},{status:503});
    }
    if(path==='/candidate/checkpoint/customer-orders/recover-create-key'){
      recoveries++;assert.deepEqual(JSON.parse(init.body),{idempotencyKey:submitted.idempotencyKey});
      return Response.json({id:'co',number:'CO-1',version:'v1',replayed:true,actorId:'a',relationshipId:'relationship',lines:submitted.lines.map(l=>({lineId:recoveries===1?'wrong-line':l.lineId,productId:l.productOrSalesLineId,amount:l.amount,uom:l.uom}))});
    }
  })};
  render(React.createElement(App,{orderReads:reads}));journey();await fillOrder();
  await submitAction('ایجاد سفارش مشتری');
  const assertPreserved=()=>{
    assertCreateStepper(2);assert.ok(screen.getByText('مشتری: شرکت نمونه'));
    const first=within(independentRow(1));
    assert.ok(first.getByRole('button',{name:/^کالا کالای نمونه/}));assert.equal(first.getByLabelText('مقدار').value,'1');
    assert.equal(screen.getByRole('button',{name:'ادامه به توضیحات'}).disabled,true);
  };
  assertPreserved();assert.equal(creates,1);
  fireEvent.click(await screen.findByRole('button',{name:'انتخاب برای بازیابی'}));assertPreserved();
  const recover=()=>screen.getByRole('button',{name:'بازیابی نتیجهٔ ایجاد سفارش مشتری'});
  await act(async()=>fireEvent.click(recover()));
  await screen.findByText(/نتیجه ایجاد سفارش تأیید نشد/);assertPreserved();
  await act(async()=>fireEvent.click(recover()));
  await screen.findByText('نتیجه اصلی ایجاد سفارش بازیابی شد.');
  assertCreateStepper(1);assert.ok(screen.getByRole('button',{name:'مشتری انتخاب کنید'}));
  assert.equal(screen.queryByRole('button',{name:'بازیابی نتیجهٔ ایجاد سفارش مشتری'}),null);
  assert.ok(screen.getByRole('button',{name:'بررسی پذیرش سفارش مشتری'}));
  assert.equal(creates,1);assert.equal(recoveries,2);
  await chooseCustomer();fireEvent.click(screen.getByRole('button',{name:'ادامه به اقلام سفارش'}));
  assert.equal(within(independentRow(1)).getByLabelText('مقدار').value,'');
});
test('pre-execution authentication rejection preserves customer creation for explicit same-key retry after sign-in',async()=>{
  const submissions=[];
  const reads={async customer(){throw Error('unexpected');},async sales(){throw Error('unexpected');},commandTransport:customerOrderFixture(['create','accept'],(path,init)=>{
    if(path!=='/candidate/checkpoint/customer-orders')return;
    submissions.push(JSON.parse(init.body));
    if(submissions.length===1)return Response.json({code:'AuthenticationRequiredBeforeExecution'},{status:401});
    return Response.json({id:'co',number:'CO-1',version:'v1'});
  })};
  const before=render(React.createElement(App,{orderReads:reads}));journey();await fillOrder();
  await submitAction('ایجاد سفارش مشتری');
  await screen.findByText(/نشست پیش از ثبت درخواست منقضی شد/);
  const [submitted]=submissions;
  assert.equal(submitted.expectedCompanyId,'c');assert.equal(submitted.expectedActorId,'a');
  before.unmount();
  render(React.createElement(App,{orderReads:reads}));journey();
  const retry=await screen.findByRole('button',{name:'ارسال دوبارهٔ درخواست اصلی ایجاد سفارش'});
  assert.equal(submissions.length,1);
  const previousConfirm=window.confirm;window.confirm=()=>true;
  try {await act(async()=>fireEvent.click(retry));} finally {window.confirm=previousConfirm;}
  await screen.findByText('CO-1',{selector:'.journey-result bdi'});
  assert.deepEqual(submissions,[submitted,submitted]);
  assert.ok(screen.getByRole('button',{name:'بررسی پذیرش سفارش مشتری'}));
  assert.equal(screen.queryByRole('button',{name:'ارسال دوبارهٔ درخواست اصلی ایجاد سفارش'}),null);
});
test('session expiry during customer creation preserves the committed result for the workspace after sign-in',async()=>{
  let submitted;let creates=0;let expired=false;let finishCreate;
  const reads={async customer(){throw Error('unexpected');},async sales(){throw Error('unexpected');},commandTransport:customerOrderFixture(['create','accept'],async(path,init)=>{
    if(path==='/candidate/checkpoint/customer-orders'){
      creates++;submitted=JSON.parse(init.body);
      return new Promise(resolve=>{finishCreate=resolve;});
    }
    if(path==='/candidate/checkpoint/customer-orders/recover-create-key'){
      assert.equal(expired,false);
      assert.deepEqual(JSON.parse(init.body),{idempotencyKey:submitted.idempotencyKey});
      return Response.json({id:'co',number:'CO-1',version:'v1',replayed:true,actorId:'a',relationshipId:'relationship',
        lines:submitted.lines.map(l=>({lineId:l.lineId,productId:l.productOrSalesLineId,amount:l.amount,uom:l.uom}))});
    }
  })};
  const before=render(React.createElement(App,{orderReads:reads}));journey();await fillOrder();
  await submitAction('ایجاد سفارش مشتری');
  await waitForUi(()=>assert.equal(creates,1));
  expired=true;before.unmount();
  await act(async()=>finishCreate(Response.json({id:'co',number:'CO-1',version:'v1'})));
  assert.ok(Array.from({length:localStorage.length},(_,i)=>localStorage.key(i)).some(k=>k?.startsWith('hamgam.workflow.pending.v2.')));
  expired=false;
  render(React.createElement(App,{orderReads:reads}));journey();
  const recover=await screen.findByRole('button',{name:'بازیابی نتیجهٔ ایجاد سفارش مشتری'});
  await act(async()=>fireEvent.click(recover));
  await screen.findByText('نتیجه اصلی ایجاد سفارش بازیابی شد.');
  assert.equal(creates,1);
  assert.ok(screen.getByRole('button',{name:'بررسی پذیرش سفارش مشتری'}));
});
for(const committed of [false,true])test(`legacy customer creation abandonment ${committed?'recovers a committed order':'waits for terminal closure before releasing the record'}`,async()=>{
  const recordId='legacy-create';
  const storageKey='hamgam.workflow.pending.v2.'+recordId;
  const unrelatedKey='hamgam.workflow.pending.v2.unrelated';
  const digest=await crypto.subtle.digest('SHA-256',new TextEncoder().encode(JSON.stringify(['relationship','line','product','1','EA'])));
  const contextIdentity=Buffer.from(digest).toString('hex');
  const record={companyId:'c',actorId:'a',operation:'CO-create',key:'original',target:'relationship',
    submittedAt:acceptanceDate,contextIdentity,recordId,schema:2,endpoint:'customer-create-key',state:'RecoveryNeeded'};
  localStorage.setItem(storageKey,JSON.stringify(record));
  localStorage.setItem(unrelatedKey,JSON.stringify({...record,recordId:'unrelated',key:'unrelated',target:'other-relationship',submittedAt:'2026-03-02T10:00:00Z'}));
  const calls=[];
  const reads={async customer(){throw Error('unexpected');},async sales(){throw Error('unexpected');},
    commandTransport:customerOrderFixture(['create','accept','close-customer-create-key'],(path,init)=>{
      if(path==='/candidate/checkpoint/customer-orders/close-create-key'){
        calls.push(JSON.parse(init.body));
        if(calls.length===1)return Response.json({code:'InProgress'},{status:409});
        if(committed)return Response.json({id:'co',number:'CO-1',version:'v1',replayed:true,actorId:'a',relationshipId:'relationship',
          lines:[{lineId:'line',productId:'product',amount:'1',uom:'EA'}]});
        return Response.json({code:'NotApplied'},{status:409});
      }
    })};
  render(React.createElement(App,{orderReads:reads}));journey();
  const label='صرف‌نظر از درخواست و شروع مجدد';
  const abandon=await screen.findByRole('button',{name:label});
  const previousConfirm=window.confirm;
  try{
    window.confirm=()=>false;
    await act(async()=>fireEvent.click(abandon));
    assert.deepEqual(calls,[]);
    window.confirm=()=>true;
    await act(async()=>fireEvent.click(abandon));
    await screen.findByText(/تعیین تکلیف درخواست تأیید نشد/);
    assert.equal(localStorage.getItem(storageKey),JSON.stringify(record));
    await act(async()=>fireEvent.click(screen.getByRole('button',{name:label})));
  }finally{window.confirm=previousConfirm;}
  await screen.findByText(committed?'نتیجه اصلی ایجاد سفارش بازیابی شد.':'درخواست اصلی بدون ثبت سفارش بسته شد. می‌توانید سفارش جدیدی ایجاد کنید.');
  assert.equal(!!screen.queryByRole('button',{name:'بررسی پذیرش سفارش مشتری'}),committed);
  assert.equal(localStorage.getItem(storageKey),null);
  assert.ok(localStorage.getItem(unrelatedKey));
  assert.deepEqual(calls,Array.from({length:2},()=>({idempotencyKey:'original',expectedCompanyId:'c',expectedActorId:'a'})));
});
test('customer order optional notes survive all four steps, appear in review and clear after confirmed success',async()=>{
  const notes='تحویل در صبح\nبا هماهنگی مشتری';let submitted;
  const reads={async customer(){throw Error('unexpected');},async sales(){throw Error('unexpected');},commandTransport:customerOrderFixture(['create','accept'],(path,init)=>{
    if(path==='/candidate/checkpoint/customer-orders'){
      submitted=JSON.parse(init.body);return Response.json({id:'co',number:'CO-1',version:'v1',notes:submitted.notes??null});
    }
  })};
  render(React.createElement(App,{orderReads:reads}));journey();assertCreateStepper(1);await fillOrder();assertCreateStepper(2);
  fireEvent.click(screen.getByRole('button',{name:'ادامه به توضیحات'}));assertCreateStepper(3);
  const input=()=>screen.getByLabelText('توضیحات سفارش (اختیاری)');assert.equal(input().tagName,'TEXTAREA');assert.equal(input().value,'');
  assert.equal(screen.getByRole('button',{name:'ادامه به بازبینی سفارش'}).disabled,false);
  fireEvent.change(input(),{target:{value:notes}});
  fireEvent.click(screen.getByRole('button',{name:'بازگشت به اقلام سفارش'}));assertCreateStepper(2);
  fireEvent.click(screen.getByRole('button',{name:'بازگشت به انتخاب مشتری'}));assertCreateStepper(1);
  fireEvent.click(screen.getByRole('button',{name:'ادامه به اقلام سفارش'}));
  assert.equal(within(independentRow(1)).getByLabelText('مقدار').value,'1');
  fireEvent.click(screen.getByRole('button',{name:'ادامه به توضیحات'}));assert.equal(input().value,notes);
  fireEvent.click(screen.getByRole('button',{name:'ادامه به بازبینی سفارش'}));assertCreateStepper(4);
  assert.equal(document.querySelector('.order-create .order-notes').textContent,notes);
  fireEvent.click(screen.getByRole('button',{name:'بازگشت به توضیحات'}));assert.equal(input().value,notes);
  fireEvent.click(screen.getByRole('button',{name:'ادامه به بازبینی سفارش'}));
  await act(async()=>fireEvent.click(screen.getByRole('button',{name:'تأیید و ایجاد سفارش مشتری'})));
  await screen.findByText('نتیجه ثبت شد');assert.equal(submitted.notes,notes);assertCreateStepper(1);
  await fillOrder();fireEvent.click(screen.getByRole('button',{name:'ادامه به توضیحات'}));assert.equal(input().value,'');
});
test('customer order notes recovery verifies original notes and retains them until recovery succeeds',async()=>{
  let submitted;let recoveries=0;const notes='توضیح اول\nتوضیح دوم';
  const reads={async customer(){throw Error('unexpected');},async sales(){throw Error('unexpected');},commandTransport:customerOrderFixture(['create','accept'],(path,init)=>{
    if(path==='/candidate/checkpoint/customer-orders'){submitted=JSON.parse(init.body);return Response.json({code:'UnknownOutcome'},{status:503});}
    if(path==='/candidate/checkpoint/customer-orders/recover-create-key'){
      assert.deepEqual(JSON.parse(init.body),{idempotencyKey:submitted.idempotencyKey});recoveries++;
      return Response.json({id:'co',number:'CO-1',version:'v1',replayed:true,actorId:'a',relationshipId:'relationship',notes:recoveries===1?'changed':submitted.notes,lines:submitted.lines.map(l=>({lineId:l.lineId,productId:l.productOrSalesLineId,amount:l.amount,uom:l.uom}))});
    }
  })};
  render(React.createElement(App,{orderReads:reads}));journey();await fillOrder();fireEvent.click(screen.getByRole('button',{name:'ادامه به توضیحات'}));
  fireEvent.change(screen.getByLabelText('توضیحات سفارش (اختیاری)'),{target:{value:notes}});
  fireEvent.click(screen.getByRole('button',{name:'ادامه به بازبینی سفارش'}));await act(async()=>fireEvent.click(screen.getByRole('button',{name:'تأیید و ایجاد سفارش مشتری'})));
  assert.equal(submitted.notes,notes);assertCreateStepper(2);
  const recover=()=>screen.getByRole('button',{name:'بازیابی نتیجهٔ ایجاد سفارش مشتری'});
  await act(async()=>fireEvent.click(recover()));await screen.findByText(/نتیجه ایجاد سفارش تأیید نشد/);assertCreateStepper(2);
  await act(async()=>fireEvent.click(recover()));await screen.findByText('نتیجه اصلی ایجاد سفارش بازیابی شد.');assertCreateStepper(1);
  await fillOrder();fireEvent.click(screen.getByRole('button',{name:'ادامه به توضیحات'}));assert.equal(screen.getByLabelText('توضیحات سفارش (اختیاری)').value,'');
});
test('delivery list opens the selected fulfillment without submitting a command',async()=>{
  const calls=[];const reads={async customer(){throw Error('unexpected');},async sales(){throw Error('unexpected');},async commandTransport(path,init){calls.push([path,init.method]);if(path==='/candidate/checkpoint/capabilities')return Response.json({companyId:'c',actorId:'a',actions:['visibility-delivery-attention','deliver']});if(path.startsWith('/candidate/visibility/delivery?'))return Response.json({items:[{objectId:'fulfillment',number:'FUL-1',version:'v1',state:'InProgress',warehouseId:'warehouse',destinationReady:true,physicalComplete:true,departureHistoryKnown:true,lines:[],shipmentVisibility:'Available',shipmentId:null,delivery:null,blockers:[]}],nextCursor:null,hasMore:false,scanned:1,asOf:'2026-01-01T00:00:00Z'});return new Response('',{status:404});}};
  render(React.createElement(App,{orderReads:reads}));fireEvent.click(screen.getByRole('button',{name:'تحویل و سند'}));
  fireEvent.click(await screen.findByRole('button',{name:'خواندن فهرست'}));await screen.findByText('FUL-1');fireEvent.click(screen.getByRole('button',{name:'انتخاب برای مسیر تحویل'}));
  assert.equal(screen.getByLabelText('انتخاب اقدام').value,'create');assert.match(screen.getByLabelText('مراجع انتخاب‌شده').textContent,/fulfillment/);assert.equal(calls.some(([,method])=>method==='POST'),false);
});
test('checkpoint actions remain disabled without authorized runtime bindings',()=>{
  render(React.createElement(App,{orderReads:{async customer(){throw Error('unexpected');},async sales(){throw Error('unexpected');}}}));
  journey();assert.equal(screen.getByRole('button',{name:'ادامه به اقلام سفارش'}).disabled,true);
  for(const [value,name] of [['accept','پذیرش سفارش مشتری'],['derive','ایجاد سفارش فروش'],['commit','ثبت تعهد فروش'],['plan','برنامه‌ریزی اجرا'],['destination','مقصد تحویل'],['depart','ثبت خروج کالا'],['deliver','ثبت تحویل موفق']]) {action(value);assert.equal(screen.getByRole('button',{name:`بازبینی ${name}`}).disabled,true);}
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
test('retired line pricing cannot send a mutation even with an old grant',async()=>{
  let calls=0;const client=new CheckpointHttpCommands(async()=>{calls++;throw Error('unexpected');},new Set(['price']));
  const result=await client.execute('price',{sales:'so',sourceLine:'sl',version:'v',key:'k',price:'12.50',currency:'IRR'});
  assert.equal(result.kind,'failure');assert.equal(result.code,'Unavailable');assert.equal(calls,0);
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
test('obsolete pricing grant is ignored',async()=>{
  const granted=await CheckpointHttpCommands.fromAuthorizedHost(async()=>Response.json({actions:['price']}));
  assert.equal(granted.enabled('price'),false);assert.equal(granted.enabled('commit'),false);
  const absent=await CheckpointHttpCommands.fromAuthorizedHost(async()=>Response.json({actions:['derive']}));
  assert.equal(absent.enabled('price'),false);
});
test('orders workspace connects only host-authorized G07 actions',async()=>{
  const reads={async customer(){throw Error('unexpected');},async sales(){throw Error('unexpected');},commandTransport:customerOrderFixture(['create','accept'])};
  render(React.createElement(App,{orderReads:reads}));
  journey();await fillOrder();assert.equal(screen.getByRole('button',{name:'ادامه به توضیحات'}).disabled,false);
  action('accept');assert.equal(screen.getByRole('button',{name:'بازبینی پذیرش سفارش مشتری'}).disabled,true);action('depart');assert.equal(screen.getByRole('button',{name:'بازبینی ثبت خروج کالا'}).disabled,true);
});
test('customer creation generates and persists its technical identity before submission',async()=>{
  let submitted;let creates=0;let recoveries=0;
  const reads={async customer(){throw Error('unexpected');},async sales(){throw Error('unexpected');},commandTransport:customerOrderFixture(['create'],(path,init)=>{
    if(path==='/candidate/checkpoint/customer-orders'){
      creates++;
      submitted=JSON.parse(init.body);
      const registryKey=Array.from({length:localStorage.length},(_,i)=>localStorage.key(i)).find(k=>k?.startsWith('hamgam.workflow.pending.v2.'));
      assert.ok(registryKey);assert.equal(JSON.parse(localStorage.getItem(registryKey)).key,submitted.idempotencyKey);
      return Response.json({code:'UnknownOutcome'},{status:503});
    }
    if(path==='/candidate/checkpoint/customer-orders/recover-create-key'){
      recoveries++;
      assert.deepEqual(JSON.parse(init.body),{idempotencyKey:submitted.idempotencyKey});
      const line=submitted.lines[0];
      return Response.json({id:'co',number:'CO-1',version:'v1',replayed:true,actorId:'a',relationshipId:'relationship',
        lines:submitted.lines.map((l,i)=>({lineId:recoveries===1 && i===0?'wrong-line':l.lineId,productId:l.productOrSalesLineId,amount:l.amount,uom:l.uom}))});
    }
  })};
  const view=render(React.createElement(App,{orderReads:reads}));journey();
  await chooseCustomer();
  for(const label of ['کلید فرمان','رابطهٔ مشتری','شناسهٔ خط','شناسهٔ کالا','واحد'])assert.equal(screen.queryByLabelText(`فرمان · ${label}`),null);
  assert.equal(screen.queryByRole('group',{name:'قلم 1'}),null);
  fireEvent.click(screen.getByRole('button',{name:'ادامه به اقلام سفارش'}));
  await selectReference('کالا','کالای نمونه');
  assert.equal(screen.getByLabelText('واحد اندازه‌گیری').textContent,'عدد');
  assert.equal(screen.queryByRole('combobox',{name:'واحد اندازه‌گیری'}),null);
  fireEvent.change(within(independentRow(1)).getByLabelText('مقدار'),{target:{value:'۲٫۵'}});
  fireEvent.click(screen.getByRole('button',{name:'افزودن قلم'}));
  const second=within(independentRow(2));
  fireEvent.click(second.getByRole('button',{name:/^کالا /}));
  fireEvent.click(await screen.findByRole('option',{name:/کالای دوم/}));
  assert.equal(second.getByLabelText('واحد اندازه‌گیری').textContent,'KG');
  fireEvent.change(second.getByLabelText('مقدار'),{target:{value:'3'}});
  fireEvent.click(screen.getByRole('button',{name:'افزودن قلم'}));
  fireEvent.click(within(independentRow(3)).getByRole('button',{name:'حذف قلم'}));
  fireEvent.click(screen.getByRole('button',{name:'ادامه به توضیحات'}));
  fireEvent.click(screen.getByRole('button',{name:'ادامه به بازبینی سفارش'}));
  const review=screen.getByRole('group',{name:'مرحلهٔ ۴ از ۴ — بازبینی و ایجاد سفارش'});
  assert.ok(within(review).getByText('شرکت نمونه'));
  const rows=within(within(review).getByRole('table',{name:'اقلام سفارش برای بازبینی'})).getAllByRole('row').slice(1);
  assert.deepEqual(rows.map(row=>within(row).getAllByRole('cell').map(cell=>cell.textContent)),[
    ['کالای نمونه','2.5','عدد'],['کالای دوم','3','KG']
  ]);
  assert.equal(within(review).queryByRole('textbox'),null);
  assert.equal(within(review).queryByRole('combobox'),null);
  assert.equal(creates,0);
  assert.equal(Array.from({length:localStorage.length},(_,i)=>localStorage.key(i)).some(k=>k?.startsWith('hamgam.workflow.pending.v2.')),false);
  fireEvent.click(screen.getByRole('button',{name:'بازگشت به توضیحات'}));
  fireEvent.click(screen.getByRole('button',{name:'بازگشت به اقلام سفارش'}));
  assert.equal(within(independentRow(1)).getByLabelText('مقدار').value,'۲٫۵');
  assert.equal(within(independentRow(2)).getByLabelText('مقدار').value,'3');
  fireEvent.click(screen.getByRole('button',{name:'بازگشت به انتخاب مشتری'}));
  assert.ok(screen.getByRole('button',{name:/^مشتری شرکت نمونه/}));
  fireEvent.click(screen.getByRole('button',{name:'پاک کردن مشتری'}));
  assert.equal(screen.getByRole('button',{name:'ادامه به اقلام سفارش'}).disabled,true);
  await chooseCustomer();
  fireEvent.click(screen.getByRole('button',{name:'ادامه به اقلام سفارش'}));
  assert.ok(within(independentRow(1)).getByRole('button',{name:/^کالا کالای نمونه/}));
  assert.ok(within(independentRow(2)).getByRole('button',{name:/^کالا کالای دوم/}));
  assert.equal(within(independentRow(1)).getByLabelText('مقدار').value,'۲٫۵');
  assert.equal(within(independentRow(2)).getByLabelText('مقدار').value,'3');
  assert.equal(creates,0);
  await submitAction('ایجاد سفارش مشتری');
  assert.ok(submitted,document.body.textContent);assert.match(submitted.idempotencyKey,/^[0-9a-f-]{36}$/i);
  assert.equal(submitted.relationshipId,'relationship');
  assert.match(submitted.lines[0].lineId,/^[0-9a-f-]{36}$/i);
  assert.deepEqual(submitted.lines.map(({lineId,...line})=>line),[{productOrSalesLineId:'product',amount:'2.5',uom:'EA'},{productOrSalesLineId:'second',amount:'3',uom:'KG'}]);
  view.unmount();render(React.createElement(App,{orderReads:reads}));journey();
  for(let n=0;n<2;n++){
    const recover=await screen.findByRole('button',{name:'بازیابی نتیجهٔ ایجاد سفارش مشتری'});
    await act(async()=>fireEvent.click(recover));
    if(n===0)await screen.findByText(/نتیجه ایجاد سفارش تأیید نشد/);
  }
  assert.ok(await screen.findByText('نتیجه اصلی ایجاد سفارش بازیابی شد.'));
  assert.equal(creates,1);assert.equal(recoveries,2);
});
for(const [label,collection,objectType] of [['مشتری','customer-relationships','CustomerRelationship'],['کالا','products','Product']]){
  test(`${objectType} selector performs bounded server search and supports keyboard selection and clearing`,async()=>{
    const calls=[];
    const item=(id,displayName,companyId='c')=>({reference:{...ref(objectType,id),companyId},displayName,code:`CODE-${id}`,kind:'Good',uom:'EA',state:'Active',party:{type:'Person',id:'party'}});
    const base=customerOrderFixture();
    const commandTransport=async(path,init)=>{
      const url=new URL(path,'http://fixture');
      if(url.pathname!==`/candidate/reference/${collection}`)return base(path,init);
      calls.push(url.searchParams);
      if(['جست‌وجو','CODE-far'].includes(url.searchParams.get('q')))return Response.json({items:[item('far','نام موردنظر')],nextCursor:null});
      if(url.searchParams.get('q')==='بیگانه')return Response.json({items:[item('foreign','غیرمجاز','another-company')],nextCursor:null});
      if(url.searchParams.has('q'))return Response.json({items:[],nextCursor:null});
      if(url.searchParams.get('cursor')==='next')return Response.json({items:[item('26','صفحه دوم')],nextCursor:null});
      return Response.json({items:Array.from({length:25},(_,i)=>item(String(i),`گزینه ${i+1}`)),nextCursor:'next'});
    };
    render(React.createElement(App,{orderReads:{async customer(){throw Error();},async sales(){throw Error();},commandTransport}}));journey();
    if(objectType==='Product'){await chooseCustomer();fireEvent.click(screen.getByRole('button',{name:'ادامه به اقلام سفارش'}));}
    const trigger=await screen.findByRole('button',{name:`${label} انتخاب کنید`});
    assert.equal(trigger.getAttribute('aria-expanded'),'false');assert.equal(calls.length,0);
    fireEvent.click(trigger);
    const input=screen.getByRole('combobox',{name:`جست‌وجوی ${label} بر اساس نام یا کد`});
    const picker=within(input.closest('.order-reference-picker'));
    assert.equal(document.activeElement,input);assert.ok(picker.getByText('در حال خواندن فهرست…'));
    await screen.findByRole('option',{name:/گزینه 25/});
    assert.equal(screen.getAllByRole('option').filter(x=>x.closest('[role=listbox]')).length,25);
    fireEvent.click(screen.getByRole('button',{name:'صفحهٔ بعد'}));await screen.findByRole('option',{name:/صفحه دوم/});
    assert.equal(screen.queryByRole('option',{name:/گزینه 25/}),null);
    fireEvent.click(screen.getByRole('button',{name:'صفحهٔ قبل'}));await screen.findByRole('option',{name:/گزینه 25/});
    fireEvent.change(input,{target:{value:'ناموجود'}});await screen.findByText('موردی مطابق جست‌وجو پیدا نشد.');
    fireEvent.change(input,{target:{value:'بیگانه'}});await screen.findByText('خواندن فهرست در دسترس نیست.');
    fireEvent.change(input,{target:{value:'CODE-far'}});await screen.findByRole('option',{name:/نام موردنظر.*CODE-far/});
    fireEvent.change(input,{target:{value:'جست‌وجو'}});await screen.findByRole('option',{name:/نام موردنظر/});
    fireEvent.keyDown(input,{key:'ArrowDown'});assert.ok(input.getAttribute('aria-activedescendant'));
    fireEvent.keyDown(input,{key:'Enter'});assert.equal(trigger.getAttribute('aria-expanded'),'false');assert.equal(document.activeElement,trigger);
    assert.ok(screen.getByRole('button',{name:new RegExp(`${label} نام موردنظر.*CODE-far`)}));
    fireEvent.click(screen.getByRole('button',{name:`پاک کردن ${label}`}));
    assert.ok(screen.getByRole('button',{name:`${label} انتخاب کنید`}));
    fireEvent.click(trigger);fireEvent.keyDown(input,{key:'Escape'});
    assert.equal(trigger.getAttribute('aria-expanded'),'false');
    assert.ok(calls.every(params=>params.get('limit')==='25'));
    assert.ok(calls.some(params=>params.get('q')==='جست‌وجو' && !params.has('cursor')));
  });
}
test('customer creation requires at least one configured line',async()=>{
  render(React.createElement(App,{orderReads:{async customer(){throw Error();},async sales(){throw Error();},commandTransport:customerOrderFixture()}}));
  journey();
  assert.equal(screen.getByRole('button',{name:'ادامه به اقلام سفارش'}).disabled,true);
  assert.equal(screen.queryByRole('button',{name:'ادامه به توضیحات'}),null);
  assert.equal(screen.queryByRole('button',{name:'تأیید و ایجاد سفارش مشتری'}),null);
  await chooseCustomer();
  assert.equal(screen.getByRole('button',{name:'ادامه به اقلام سفارش'}).disabled,false);
  fireEvent.click(screen.getByRole('button',{name:'ادامه به اقلام سفارش'}));
  assert.equal(screen.getByRole('button',{name:'ادامه به توضیحات'}).disabled,true);
  await selectReference('کالا','کالای نمونه');
  const quantity=within(independentRow(1)).getByLabelText('مقدار');
  assert.equal(screen.getByRole('button',{name:'ادامه به توضیحات'}).disabled,true);
  fireEvent.change(quantity,{target:{value:'0'}});
  assert.equal(screen.getByRole('button',{name:'ادامه به توضیحات'}).disabled,true);
  fireEvent.change(quantity,{target:{value:'2'}});
  assert.equal(screen.getByRole('button',{name:'ادامه به توضیحات'}).disabled,false);
  fireEvent.click(screen.getByRole('button',{name:'افزودن قلم'}));
  assert.equal(screen.getByRole('button',{name:'ادامه به توضیحات'}).disabled,true);
  fireEvent.click(within(independentRow(2)).getByRole('button',{name:'حذف قلم'}));
  fireEvent.click(screen.getByRole('button',{name:'حذف قلم'}));
  assert.equal(screen.getByRole('button',{name:'ادامه به توضیحات'}).disabled,true);
  assert.equal(screen.queryByRole('button',{name:'تأیید و ایجاد سفارش مشتری'}),null);
});
test('customer creation blocks review when the selected Good has no authoritative unit',async()=>{
  const commandTransport=customerOrderFixture(['create'],path=>{
    if(path.startsWith('/candidate/reference/products?'))return Response.json({items:[
      {reference:ref('Product','unconfigured'),displayName:'کالای بدون واحد',kind:'Good',uom:null}
    ],nextCursor:null});
  });
  render(React.createElement(App,{orderReads:{async customer(){throw Error();},async sales(){throw Error();},commandTransport}}));
  journey();await chooseCustomer();
  fireEvent.click(screen.getByRole('button',{name:'ادامه به اقلام سفارش'}));
  await selectReference('کالا','کالای بدون واحد');
  const line=within(independentRow(1));
  assert.equal(line.getByLabelText('واحد اندازه‌گیری').textContent,'—');
  assert.equal(line.getByLabelText('مقدار').disabled,true);
  assert.ok(line.getByText('واحد کالا در اطلاعات پایه تنظیم نشده است.'));
  assert.equal(screen.getByRole('button',{name:'ادامه به توضیحات'}).disabled,true);
  assert.equal(screen.queryByRole('button',{name:'تأیید و ایجاد سفارش مشتری'}),null);
});
test('grouped customer creation preserves customized bundles, independent quantities and recovery evidence',async()=>{
  const choices=[
    {reference:{id:'first'},displayName:'پکیج اول',code:'K-1'},
    {reference:{id:'second'},displayName:'پکیج دوم',code:'K-2'}
  ];
  const product={reference:ref('Product','product'),displayName:'کالای نمونه',kind:'Good',uom:'EA'};
  const other={reference:ref('Product','second'),displayName:'کالای دوم',kind:'Good',uom:'KG'};
  const submitted=[];
  let alteredReceipt=true;
  let lookups=0;
  const rows=()=>submitted[0].lines.map(line=>({lineId:line.lineId,productId:line.productOrSalesLineId,
    quantity:{amount:line.amount,uom:line.uom},bundle:line.bundle}));
  const reads={capabilities:['create','accept','customer-read'],async customer(){
    return {kind:'success',value:acceptanceOrder('co','v1','Open',rows())};
  },async sales(){throw Error('unexpected');},commandTransport:customerOrderFixture(['create','accept'],(path,init)=>{
    const url=new URL(path,'http://fixture');
    if(url.pathname==='/candidate/reference/product-bundles'){
      const query=url.searchParams.get('q');
      return Response.json({items:choices.filter(x=>!query || x.code.includes(query) || x.displayName.includes(query)),nextCursor:null});
    }
    if(url.pathname.startsWith('/candidate/reference/product-bundles/')){
      const choice=choices.find(x=>x.reference.id===url.pathname.split('/').at(-1));
      return Response.json({id:choice.reference.id,name:choice.displayName,code:choice.code,components:choice.code==='K-1'
        ?[{product,quantity:'2.5'},{product:other,quantity:'1'}]:[{product,quantity:'3'}]});
    }
    if(path==='/candidate/checkpoint/customer-orders'){
      submitted.push(JSON.parse(init.body));
      throw Error('lost response');
    }
    if(path==='/candidate/checkpoint/customer-orders/recover-create-key'){
      lookups++;
      assert.equal(JSON.parse(init.body).idempotencyKey,submitted[0].idempotencyKey);
      const lines=submitted[0].lines.map(({productOrSalesLineId,...line})=>({...line,productId:productOrSalesLineId}));
      if(alteredReceipt)lines[0].bundle={...lines[0].bundle,name:'نام دیگر'};
      return Response.json({id:'co',number:'CO-1',version:'v1',actorId:'a',relationshipId:'relationship',replayed:true,lines});
    }
  })};
  const view=render(React.createElement(App,{orderReads:reads}));journey();
  await fillOrder();
  const selected=()=>within(screen.getByRole('region',{name:'پکیج‌های انتخاب‌شده'}));
  const add=async(code,quantity,name)=>{
    fireEvent.click(selected().getByRole('button',{name:'پکیج انتخاب کنید'}));
    fireEvent.change(selected().getByRole('combobox'),{target:{value:code}});
    fireEvent.click(await selected().findByRole('option',{name:new RegExp(code)}));
    fireEvent.change(selected().getByLabelText('تعداد پکیج'),{target:{value:quantity}});
    fireEvent.click(selected().getByRole('button',{name:'افزودن پکیج'}));
    return (await selected().findByText(name,{selector:'summary strong'})).closest('details');
  };
  const first=await add('K-1','۲','پکیج اول');
  assert.deepEqual(within(first).getAllByLabelText('مقدار').map(x=>x.value),['5','2']);
  fireEvent.change(within(first).getAllByLabelText('مقدار')[0],{target:{value:'4.5'}});
  fireEvent.click(within(first).getAllByRole('button',{name:'حذف قلم'})[1]);
  const second=await add('K-2','1','پکیج دوم');
  fireEvent.click(within(second).getByRole('button',{name:'افزودن قلم'}));
  const added=within(within(second).getAllByRole('row')[2]);
  fireEvent.click(added.getByRole('button',{name:'کالا انتخاب کنید'}));
  fireEvent.click(await added.findByRole('option',{name:/کالای دوم/}));
  fireEvent.change(added.getByLabelText('مقدار'),{target:{value:'2'}});
  fireEvent.click(screen.getByRole('button',{name:'ادامه به توضیحات'}));
  fireEvent.click(screen.getByRole('button',{name:'بازگشت به اقلام سفارش'}));
  assert.equal(within(selected().getByText('پکیج اول').closest('details')).getByLabelText('مقدار').value,'4.5');
  assert.equal(within(independentRow(1)).getByLabelText('مقدار').value,'1');
  fireEvent.click(screen.getByRole('button',{name:'ادامه به توضیحات'}));
  fireEvent.click(screen.getByRole('button',{name:'ادامه به بازبینی سفارش'}));
  assertCreateStepper(4);
  assert.equal(within(selected().getByRole('table',{name:'پکیج اول'})).getAllByRole('row').length,2);
  assert.equal(within(selected().getByRole('table',{name:'پکیج دوم'})).getAllByRole('row').length,3);
  await act(async()=>fireEvent.click(screen.getByRole('button',{name:'تأیید و ایجاد سفارش مشتری'})));
  await waitForUi(()=>assert.equal(submitted.length,1));
  const material=submitted[0].lines;
  assert.deepEqual(material.map(l=>[l.productOrSalesLineId,l.amount,l.bundle?.code]),[
    ['product','4.5','K-1'],['product','3','K-2'],['second','2','K-2'],['product','1',undefined]
  ]);
  assert.equal(material[1].bundle.groupId,material[2].bundle.groupId);
  assert.notEqual(material[0].bundle.groupId,material[1].bundle.groupId);
  assert.ok(material.every(l=>!('price' in l)));
  const record=Array.from({length:localStorage.length},(_,i)=>localStorage.getItem(localStorage.key(i)))
    .map(value=>JSON.parse(value)).find(value=>value?.createRequest);
  assert.deepEqual(JSON.parse(record.createRequest).lines,material);
  view.unmount();
  render(React.createElement(App,{orderReads:reads}));journey();
  const recovery=await screen.findByRole('button',{name:'بازیابی نتیجهٔ ایجاد سفارش مشتری'});
  await act(async()=>fireEvent.click(recovery));
  assert.equal(lookups,1);
  await screen.findByText(/نتیجه ایجاد سفارش تأیید نشد/);
  alteredReceipt=false;
  await act(async()=>fireEvent.click(screen.getByRole('button',{name:'بازیابی نتیجهٔ ایجاد سفارش مشتری'})));
  assert.equal(lookups,2);
  await screen.findByText('نتیجه اصلی ایجاد سفارش بازیابی شد.');
  assert.equal(submitted.length,1);
  lookup();
  fireEvent.change(screen.getByLabelText('شناسهٔ سفارش مشتری'),{target:{value:'co'}});
  fireEvent.click(screen.getByRole('button',{name:'خواندن سفارش مشتری'}));
  const result=within(await screen.findByRole('region',{name:'نتیجهٔ سفارش مشتری'}));
  assert.ok(result.getByRole('table',{name:'پکیج اول'}));
  assert.ok(result.getByRole('table',{name:'پکیج دوم'}));
  assert.ok(result.getByRole('heading',{name:'اقلام مستقل'}));
});
test('Customer Order formula preview appends independent lines and editable repeated bundles once per confirmation',async()=>{
  const base='/candidate/reference/formula-sets';
  const product={reference:ref('Product','product'),displayName:'کالای نمونه',kind:'Good',uom:'EA'};
  const other={reference:ref('Product','other'),displayName:'کالای دوم',kind:'Good',uom:'KG'};
  const choice={reference:{id:'set-id'},displayName:'فرمول برآورد',code:'CALC'};
  const kit={reference:{id:'kit-id'},displayName:'پکیج نصب',code:'KIT'};
  const submitted=[],executions=[],confirmations=[];
  let behavior='success',releaseConfirm,confirmGate,lookups=0;
  const outputs=[
    {target:{binding:{kind:'Product',id:'product'},label:product.displayName,uom:'EA'},quantity:'3.75',lines:[{product,quantity:'3.75'}]},
    {target:{binding:{kind:'Bundle',id:'kit-id'},label:kit.displayName,code:kit.code},quantity:'3',lines:[{product,quantity:'7.5'},{product:other,quantity:'0.75'}]}
  ];
  const readLines=()=>submitted[0].lines.map(({productOrSalesLineId,amount,uom,lineId,bundle})=>({
    productId:productOrSalesLineId,lineId,quantity:{amount,uom},bundle
  }));
  const transport=customerOrderFixture(['create','customer-read'],async(path,init)=>{
    const url=new URL(path,'http://fixture');
    if(url.pathname==='/candidate/reference/products')return Response.json({items:[product,other],nextCursor:null});
    if(url.pathname==='/candidate/reference/product-bundles')return Response.json({items:[kit],nextCursor:null});
    if(url.pathname==='/candidate/reference/product-bundles/kit-id')
      return Response.json({id:'kit-id',name:kit.displayName,code:kit.code,components:[{product,quantity:'2.5'}]});
    if(url.pathname===base){
      const search=url.searchParams.get('q');
      return Response.json({items:!search || choice.code.includes(search)?[choice]:[],nextCursor:null});
    }
    if(url.pathname===base+'/set-id')return Response.json({id:'set-id',version:'v1',
      variables:[{identifier:'width',label:'عرض',unitLabel:'متر',defaultValue:'2'}]});
    if(url.pathname===base+'/set-id/preview'){
      executions.push(JSON.parse(init.body));
      if(behavior==='invalid')return Response.json({code:'DivisionByZero',identifier:'width'},{status:400});
      const items=behavior==='zero'?[]:outputs.map(x=>({...x,lines:null}));
      return Response.json({companyId:'c',actorId:'a',previewId:'preview-1',items});
    }
    if(url.pathname===base+'/set-id/confirm'){
      confirmations.push(JSON.parse(init.body));
      if(confirmGate)await confirmGate;
      if(behavior==='stale')return Response.json({code:'StaleConflict'},{status:409});
      const items=behavior==='mixed-scope'?[outputs[0],{...outputs[1],lines:[
        {...outputs[1].lines[0],product:{...product,reference:{...product.reference,companyId:'other'}}}
      ]}]:outputs;
      return Response.json({companyId:'c',actorId:'a',previewId:'preview-1',items});
    }
    if(url.pathname==='/candidate/checkpoint/customer-orders'){
      submitted.push(JSON.parse(init.body));
      throw Error('lost response');
    }
    if(url.pathname==='/candidate/checkpoint/customer-orders/recover-create-key'){
      lookups++;
      assert.equal(JSON.parse(init.body).idempotencyKey,submitted[0].idempotencyKey);
      const lines=submitted[0].lines.map(({productOrSalesLineId,...line})=>({...line,productId:productOrSalesLineId}));
      return Response.json({id:'co',number:'CO-1',version:'v1',actorId:'a',relationshipId:'relationship',replayed:true,lines});
    }
  });
  const reads={capabilities:['create','customer-read'],commandTransport:transport,async customer(){
    return {kind:'success',value:acceptanceOrder('co','v1','Open',readLines())};
  },async sales(){throw Error('unexpected');}};
  const view=render(React.createElement(App,{orderReads:reads}));journey();
  await fillOrder();
  assert.equal(screen.queryByRole('button',{name:'فرمول‌ساز'}),null);
  const selected=()=>within(screen.getByRole('region',{name:'پکیج‌های انتخاب‌شده'}));
  fireEvent.click(selected().getByRole('button',{name:'پکیج انتخاب کنید'}));
  fireEvent.click(await selected().findByRole('option',{name:/KIT/}));
  fireEvent.click(selected().getByRole('button',{name:'افزودن پکیج'}));
  await selected().findByText(kit.displayName,{selector:'summary strong'});
  const formulaElement=(await screen.findByText('اجرای فرمول',{selector:'summary'})).closest('details');
  formulaElement.open=true;
  const panel=within(formulaElement);
  fireEvent.click(panel.getByRole('button',{name:'مجموعه فرمول انتخاب کنید'}));
  fireEvent.change(panel.getByRole('combobox'),{target:{value:'CALC'}});
  fireEvent.click(await panel.findByRole('option',{name:/CALC/}));
  const input=await panel.findByRole('textbox',{name:/عرض.*متر/});
  assert.equal(input.placeholder,'2');
  const confirmLabel='افزودن نتایج به سفارش';
  const preview=async()=>{
    fireEvent.click(panel.getByRole('button',{name:'محاسبه'}));
    return panel.findByRole('button',{name:confirmLabel});
  };
  const counts=()=>[
    screen.getByRole('table',{name:'اقلام مستقل'}).querySelectorAll('tbody tr').length,
    selected().queryAllByText(kit.displayName,{selector:'summary strong'}).length
  ];
  await preview();
  fireEvent.change(input,{target:{value:'۳'}});
  assert.equal(panel.queryByRole('button',{name:confirmLabel}),null);
  behavior='invalid';
  fireEvent.click(panel.getByRole('button',{name:'محاسبه'}));
  assert.match((await panel.findByRole('alert')).textContent,/تقسیم بر صفر/);
  assert.deepEqual(executions.at(-1),{expectedVersion:'v1',inputs:[{identifier:'width',value:'3'}]});
  behavior='zero';
  fireEvent.click(panel.getByRole('button',{name:'محاسبه'}));
  await panel.findByText('قلمی پیشنهاد نشد.');
  assert.equal(panel.queryByRole('button',{name:confirmLabel}),null);
  assert.deepEqual(counts(),[1,1]);
  behavior='stale';
  fireEvent.click(await preview());
  assert.match((await panel.findByRole('alert')).textContent,/تغییر کرده‌اند/);
  assert.deepEqual(counts(),[1,1]);
  behavior='mixed-scope';
  fireEvent.click(await preview());
  await panel.findByRole('alert');
  assert.deepEqual(counts(),[1,1]);
  behavior='success';
  const confirm=await preview();
  confirmGate=new Promise(resolve=>{releaseConfirm=resolve;});
  const before=confirmations.length;
  act(()=>{
    fireEvent.click(confirm);
    fireEvent.click(confirm);
  });
  assert.equal(confirmations.length,before+1);
  assert.equal(screen.getByRole('button',{name:'ادامه به توضیحات'}).disabled,true);
  assert.deepEqual(counts(),[1,1]);
  await act(async()=>releaseConfirm());
  confirmGate=null;
  assert.deepEqual(counts(),[2,2]);
  assert.equal(panel.queryByRole('button',{name:confirmLabel}),null);
  assert.deepEqual(confirmations.at(-1),{...executions.at(-1),previewId:'preview-1'});
  assert.deepEqual(within(independentRow(2)).getAllByLabelText('مقدار').map(x=>x.value),['3.75']);
  const generated=selected().getAllByText(kit.displayName,{selector:'summary strong'})[1].closest('details');
  assert.deepEqual(within(generated).getAllByLabelText('مقدار').map(x=>x.value),['7.5','0.75']);
  fireEvent.change(within(generated).getAllByLabelText('مقدار')[0],{target:{value:'6.25'}});
  fireEvent.click(within(generated).getAllByRole('button',{name:'حذف قلم'})[1]);
  fireEvent.click(within(generated).getByRole('button',{name:'افزودن قلم'}));
  const added=within(within(generated).getAllByRole('row')[2]);
  fireEvent.click(added.getByRole('button',{name:'کالا انتخاب کنید'}));
  fireEvent.click(await added.findByRole('option',{name:/کالای دوم/}));
  fireEvent.change(added.getByLabelText('مقدار'),{target:{value:'4'}});
  fireEvent.click(await preview());
  await waitForUi(()=>assert.deepEqual(counts(),[3,3]));

  fireEvent.click(screen.getByRole('button',{name:'ادامه به توضیحات'}));
  fireEvent.click(screen.getByRole('button',{name:'بازگشت به اقلام سفارش'}));
  assertCreateStepper(2);
  assert.deepEqual(counts(),[3,3]);
  fireEvent.click(screen.getByRole('button',{name:'ادامه به توضیحات'}));
  fireEvent.click(screen.getByRole('button',{name:'ادامه به بازبینی سفارش'}));
  assertCreateStepper(4);
  assert.equal(selected().getAllByRole('table',{name:kit.displayName}).length,3);
  await act(async()=>fireEvent.click(screen.getByRole('button',{name:'تأیید و ایجاد سفارش مشتری'})));
  await waitForUi(()=>assert.equal(submitted.length,1));
  const lines=submitted[0].lines;
  assert.deepEqual(lines.map(x=>[x.productOrSalesLineId,x.amount,x.bundle?.code]),[
    ['product','2.5','KIT'],['product','6.25','KIT'],['other','4','KIT'],
    ['product','7.5','KIT'],['other','0.75','KIT'],['product','1',undefined],
    ['product','3.75',undefined],['product','3.75',undefined]
  ]);
  assert.equal(new Set(lines.filter(x=>x.bundle).map(x=>x.bundle.groupId)).size,3);
  assert.equal(new Set(lines.map(x=>x.lineId)).size,lines.length);
  assert.doesNotMatch(JSON.stringify(submitted[0]),/set-id|preview-1|width|expectedVersion/);
  const pending=Object.values(localStorage).map(value=>JSON.parse(value)).find(x=>x.createRequest);
  assert.deepEqual(JSON.parse(pending.createRequest).lines,lines);
  view.unmount();
  render(React.createElement(App,{orderReads:reads}));journey();
  const recovery=await screen.findByRole('button',{name:'بازیابی نتیجهٔ ایجاد سفارش مشتری'});
  await act(async()=>fireEvent.click(recovery));
  await screen.findByText('نتیجه اصلی ایجاد سفارش بازیابی شد.');
  assert.equal(lookups,1);
  assert.equal(submitted.length,1);
  lookup();
  fireEvent.change(screen.getByLabelText('شناسهٔ سفارش مشتری'),{target:{value:'co'}});
  fireEvent.click(screen.getByRole('button',{name:'خواندن سفارش مشتری'}));
  const result=within(await screen.findByRole('region',{name:'نتیجهٔ سفارش مشتری'}));
  assert.equal(result.getAllByRole('table',{name:kit.displayName}).length,3);
});

test('product bundle master supports searching, creating, editing and deactivating from the sidebar',async()=>{
  let bundle=null;
  let components=[];
  const writes=[];
  const product={reference:ref('Product','product'),displayName:'کالای نمونه',code:'BUNDLE-PRODUCT-1',kind:'Good',uom:'EA'};
  const grants=['product-price-read','product-create','product-price-maintain'];
  const transport=customerOrderFixture(grants,(path,init)=>{
    const url=new URL(path,'http://fixture');
    if(url.pathname==='/candidate/reference/products')return Response.json({items:url.searchParams.get('q')===product.code?[product]:[],nextCursor:null});
    if(!url.pathname.startsWith('/candidate/product-bundles'))return;
    if(init.method==='GET'){
      if(url.pathname.endsWith('/id'))return Response.json({bundle,components,currentValue:null,missingPrice:true});
      const query=url.searchParams.get('q');
      return Response.json({items:bundle && (!query || bundle.code.includes(query) || bundle.name.includes(query))?[bundle]:[],nextCursor:null});
    }
    const body=JSON.parse(init.body);
    writes.push({path,method:init.method,body});
    const version=String(writes.length);
    if(url.pathname.endsWith('/deactivate'))bundle={...bundle,version,active:false};
    else {
      bundle={id:'id',code:body.code,name:body.name,description:body.description,active:true,version};
      components=body.components.map(line=>({product,quantity:line.quantity}));
    }
    return Response.json({id:'id'});
  });
  render(React.createElement(App,{orderReads:{capabilities:grants,commandTransport:transport,async customer(){throw Error();},async sales(){throw Error();}}}));
  const sidebar=within(screen.getByRole('navigation',{name:'بخش‌های سامانه'}));
  const buttons=sidebar.getAllByRole('button');
  const entry=sidebar.getByRole('button',{name:'پکیج‌های کالا'});
  assert.equal(buttons[buttons.indexOf(entry)-1].title,'اطلاعات پایه کالا');
  fireEvent.click(entry);
  await screen.findByText('پکیجی یافت نشد.');
  fireEvent.click(screen.getByRole('button',{name:'ایجاد پکیج'}));
  assert.equal(screen.getByRole('button',{name:'ذخیره پکیج'}).disabled,true);
  fireEvent.change(screen.getByLabelText('کد پکیج'),{target:{value:'KIT-1'}});
  fireEvent.change(screen.getByLabelText('نام پکیج'),{target:{value:'پکیج نمونه'}});
  fireEvent.click(screen.getByRole('button',{name:'کالا انتخاب کنید'}));
  fireEvent.change(screen.getByRole('combobox',{name:'جست‌وجوی کالا بر اساس نام یا کد'}),{target:{value:product.code}});
  fireEvent.click(await screen.findByRole('option',{name:/کالای نمونه.*BUNDLE-PRODUCT-1/}));
  const editor=within(screen.getByRole('table',{name:'اقلام پکیج'}));
  assert.equal(editor.getByLabelText('واحد اندازه‌گیری').textContent,'عدد');
  fireEvent.change(editor.getByLabelText('مقدار'),{target:{value:'۲٫۵'}});
  await act(async()=>fireEvent.click(screen.getByRole('button',{name:'ذخیره پکیج'})));
  assert.deepEqual(writes[0].body.components,[{productId:'product',quantity:'2.5'}]);
  await screen.findByText(/قیمت یک یا چند قلم تنظیم نشده است/);
  fireEvent.click(screen.getByRole('button',{name:'ویرایش پکیج'}));
  assert.ok(screen.getByRole('button',{name:/کالا کالای نمونه.*BUNDLE-PRODUCT-1/}));
  fireEvent.change(screen.getByLabelText('نام پکیج'),{target:{value:'پکیج ویرایش‌شده'}});
  await act(async()=>fireEvent.click(screen.getByRole('button',{name:'ذخیره پکیج'})));
  assert.equal(writes[1].method,'PUT');
  assert.equal(writes[1].body.expectedVersion,'1');
  const confirm=window.confirm;
  window.confirm=()=>true;
  try {await act(async()=>fireEvent.click(screen.getByRole('button',{name:'غیرفعال کردن پکیج'})));}
  finally {window.confirm=confirm;}
  assert.equal(writes[2].body.expectedVersion,'2');
  await screen.findByText('غیرفعال');
  const search=screen.getByLabelText('جست‌وجوی نام یا کد پکیج');
  fireEvent.change(search,{target:{value:'missing'}});
  await screen.findByText('پکیجی یافت نشد.');
  fireEvent.change(search,{target:{value:'KIT-1'}});
  assert.ok(await screen.findByRole('button',{name:'مشاهده پکیج ویرایش‌شده'}));
});
test('Formula Builder edits ordered rows, binds targets, previews temporary inputs and saves versioned changes',async()=>{
  const base='/candidate/formula-sets';
  const productId='product';
  const bundleId='0a1de867-4810-41d5-8802-40768d52dea2';
  const product={reference:ref('Product',productId),displayName:'کالای نمونه',code:'FORMULA-PRODUCT-1',kind:'Good',uom:'EA'};
  const bundle={id:bundleId,code:'KIT',name:'پکیج نمونه',active:true};
  const grants=['product-price-read','product-create','product-price-maintain'];
  const writes=[],previews=[];
  let detail=null;
  const targets=[
    {binding:{kind:'Product',id:productId},label:product.displayName,code:product.code,uom:'EA'},
    {binding:{kind:'Bundle',id:bundleId},label:bundle.name,code:bundle.code}
  ];
  const transport=customerOrderFixture(grants,(path,init)=>{
    const url=new URL(path,'http://fixture');
    if(url.pathname==='/candidate/reference/products')return Response.json({items:url.searchParams.get('q')===product.code?[product]:[],nextCursor:null});
    if(url.pathname==='/candidate/product-bundles'){
      assert.equal(url.searchParams.get('activeOnly'),'true');
      return Response.json({items:[bundle],nextCursor:null});
    }
    if(!url.pathname.startsWith(base))return;
    if(init.method==='GET'){
      if(url.pathname===base+'/id')return Response.json(detail);
      const query=url.searchParams.get('q');
      return Response.json({items:detail && (!query || detail.set.code.includes(query))?[detail.set]:[],nextCursor:null});
    }
    const body=JSON.parse(init.body);
    if(url.pathname===base+'/preview'){
      previews.push(body);
      if(body.inputs[0]?.value==='0')return Response.json({code:'DivisionByZero',identifier:'needed'},{status:400});
      return Response.json({results:[{identifier:'needed',label:'مقدار کالا',value:'7.5'}],
        items:[{identifier:'needed',target:targets[0],quantity:'7.5'},{identifier:'kits',target:targets[1],quantity:'7'}]});
    }
    writes.push({method:init.method,body});
    const version=String(writes.length);
    if(url.pathname.endsWith('/deactivate'))detail={...detail,set:{...detail.set,active:false,version}};
    else detail={set:{id:'id',code:body.code,name:body.name,active:true,version},program:body.program,targets};
    return Response.json({id:'id'});
  });
  render(React.createElement(App,{orderReads:{capabilities:grants,commandTransport:transport,async customer(){throw Error();},async sales(){throw Error();}}}));
  const sidebar=within(screen.getByRole('navigation',{name:'بخش‌های سامانه'}));
  const buttons=sidebar.getAllByRole('button');
  const entry=sidebar.getByRole('button',{name:'فرمول‌ساز'});
  assert.equal(buttons[buttons.indexOf(entry)-1].title,'پکیج‌های کالا');
  fireEvent.click(entry);
  await screen.findByText('مجموعه‌ای یافت نشد.');
  const click=name=>fireEvent.click(screen.getByRole('button',{name}));
  const field=(label,value,scope=screen)=>fireEvent.change(scope.getByLabelText(label),{target:{value}});
  const tab=name=>fireEvent.click(screen.getByRole('tab',{name}));
  const row=i=>within(document.querySelectorAll('.formula-row')[i]);
  click('ایجاد مجموعه فرمول');
  field('کد مجموعه','CALC');
  field('نام مجموعه','برآورد');
  click('افزودن متغیر');
  field('شناسه','width');
  field('عنوان','عرض');
  field('پیش‌فرض (اختیاری)','۲٫۵');
  click('افزودن متغیر');
  field('شناسه','extra',row(1));
  field('عنوان','اضافی',row(1));
  fireEvent.click(row(1).getByRole('button',{name:'انتقال به بالا'}));
  assert.equal(row(0).getByLabelText('شناسه').value,'extra');
  fireEvent.click(row(0).getByRole('button',{name:'حذف'}));
  fireEvent.keyDown(screen.getByRole('tab',{name:'متغیرها'}),{key:'ArrowLeft'});
  assert.equal(screen.getByRole('tab',{name:'فرمول‌ها'}).getAttribute('aria-selected'),'true');
  click('افزودن فرمول');
  field('شناسهٔ نتیجه','needed');
  field('عنوان نتیجه','مقدار کالا');
  field('عبارت','width * 2.5');
  click('افزودن فرمول');
  field('شناسهٔ نتیجه','kits',row(1));
  field('عنوان نتیجه','تعداد پکیج',row(1));
  field('عبارت','ROUNDDOWN(needed, 0)',row(1));
  assert.ok(row(1).getByRole('button',{name:'افزودن needed به عبارت'}));
  fireEvent.click(row(1).getByRole('button',{name:'انتقال به بالا'}));
  assert.equal(row(0).getByLabelText('شناسهٔ نتیجه').value,'kits');
  assert.equal(row(0).queryByRole('button',{name:'افزودن needed به عبارت'}),null);
  fireEvent.click(row(0).getByRole('button',{name:'انتقال به پایین'}));
  tab('خروجی‌ها');
  field('نوع خروجی','Product',row(0));
  fireEvent.click(row(0).getByRole('button',{name:'کالا انتخاب کنید'}));
  fireEvent.change(screen.getByRole('combobox',{name:'جست‌وجوی کالا بر اساس نام یا کد'}),{target:{value:product.code}});
  fireEvent.click(await screen.findByRole('option',{name:/کالای نمونه.*FORMULA-PRODUCT-1/}));
  assert.ok(row(0).getByRole('button',{name:/کالا کالای نمونه.*FORMULA-PRODUCT-1/}));
  field('نوع خروجی','Bundle',row(1));
  fireEvent.click(row(1).getByRole('button',{name:'پکیج انتخاب کنید'}));
  fireEvent.change(screen.getByRole('combobox',{name:'جست‌وجوی پکیج بر اساس نام یا کد'}),{target:{value:'KIT'}});
  fireEvent.click(await screen.findByRole('option',{name:/پکیج نمونه/}));
  tab('آزمایش');
  field('عرض','۳');
  click('اجرای آزمایش');
  assert.ok(await screen.findByRole('table',{name:'اقلام پیشنهادی'}));
  assert.deepEqual(previews[0].inputs,[{identifier:'width',value:'3'}]);
  assert.equal(previews[0].program.variables[0].defaultValue,'2.5');
  assert.deepEqual(previews[0].program.formulas.map(x=>x.binding),targets.map(x=>x.binding));
  assert.equal(writes.length,0);
  field('عرض','۰');
  assert.equal(screen.queryByRole('table',{name:'اقلام پیشنهادی'}),null);
  click('اجرای آزمایش');
  assert.match((await screen.findByRole('alert')).textContent,/تقسیم بر صفر.*needed/);
  await act(async()=>click('ذخیره مجموعه'));
  assert.equal(writes[0].body.program.variables[0].defaultValue,'2.5');
  assert.deepEqual(writes[0].body.program.formulas.map(x=>x.identifier),['needed','kits']);
  click('ویرایش');
  field('نام مجموعه','برآورد جدید');
  await act(async()=>click('ذخیره مجموعه'));
  assert.equal(writes[1].method,'PUT');
  assert.equal(writes[1].body.expectedVersion,'1');
  const confirm=window.confirm;
  window.confirm=()=>true;
  try{await act(async()=>click('غیرفعال کردن'));}
  finally{window.confirm=confirm;}
  assert.equal(writes[2].body.expectedVersion,'2');
  await screen.findByRole('button',{name:'مشاهده برآورد جدید'});
  field('جست‌وجوی نام یا کد مجموعه','missing');
  await screen.findByText('مجموعه‌ای یافت نشد.');
  field('جست‌وجوی نام یا کد مجموعه','CALC');
  fireEvent.click(await screen.findByRole('button',{name:'مشاهده برآورد جدید'}));
  await screen.findByText((_,node)=>node?.tagName==='P' && node.textContent==='CALC · غیرفعال');
});

test('checkpoint carries server identities and versions through explicit actions',async()=>{
  const calls=[];let accepted=false;
  const sourceLine={lineId:'first-line',productId:'product',quantity:{amount:'50',uom:'EA'}};
  const commands={enabled:()=>true,async execute(action,fields){calls.push({action,...fields});
    if(action==='create')return {kind:'success',body:{id:'co',number:'CO-1',version:'create-version'}};
    if(action==='accept'){accepted=true;return {kind:'success',body:{id:'co',number:'CO-1',version:'cv2',pricing:acceptedPricingFor(fields.acceptancePricing,acceptanceOrder()),acceptance:{actorId:'a',occurredAt:acceptanceDate}}};}
    if(action==='derive')return {kind:'success',body:{id:'so',number:'SO-1',version:'sv1',sourceOrderId:'co',lines:[{...sourceLine,lineId:'sl',sourceLineId:'first-line'}]}};
    return {kind:'failure',code:'TechnicalFailure'};}};
  const commandTransport=customerOrderFixture([],path=>{
    if(path==='/candidate/customer-orders/co' && accepted)return Response.json(acceptanceOrder('co','fresh-source','Accepted',[sourceLine]));
    if(path==='/candidate/customer-orders/co/derived-sales-order')return Response.json({companyId:'c',sourceOrderId:'co',version:'fresh-source',exists:false,salesOrder:null});
    if(path==='/candidate/sales-orders/so')return Response.json({ref:ref('SalesOrder','so'),version:'fresh-sales',facts:{
      businessNumber:'SO-1',state:'Draft',source:ref('CustomerOrder','co'),relationship:ref('CustomerRelationship','relationship'),
      lines:[{...sourceLine,lineId:'sl',sourceLineId:'first-line',price:{amount:'12.50',currency:'IRR'}}]
    }});
  });
  render(React.createElement(App,{orderReads:{async customer(){throw Error('unexpected');},async sales(){throw Error('unexpected');},commands,commandTransport}}));
  journey();await fillOrder();await submitAction('ایجاد سفارش مشتری');
  fireEvent.click(await screen.findByRole('button',{name:'بررسی پذیرش سفارش مشتری'}));
  assert.ok(await screen.findByRole('button',{name:'سفارش مشتری CO-1'}));
  await screen.findByText('کالای دوم');
  await submitAction('پذیرش سفارش مشتری');
  assert.ok(await screen.findByText('پذیرش سفارش ثبت شد.'));
  fireEvent.click(screen.getByRole('button',{name:'ایجاد سفارش فروش از این سفارش مشتری'}));
  await screen.findByText('برای این مبدأ هنوز سفارش فروش ثبت نشده است.');
  assert.equal(screen.queryByLabelText('فرمان · نسخهٔ مورد انتظار'),null);
  assert.equal(screen.queryByLabelText('فرمان · کلید فرمان'),null);
  fireEvent.click(screen.getByRole('button',{name:'بازبینی ایجاد سفارش فروش'}));
  assert.equal(calls.length,2);
  await act(async()=>fireEvent.click(screen.getByRole('button',{name:'تأیید و ایجاد سفارش فروش'})));
  await screen.findByText('سفارش فروش با موفقیت ایجاد شد.');
  fireEvent.click(screen.getByRole('button',{name:'بررسی ثبت تعهد فروش'}));
  assert.ok(await screen.findByRole('button',{name:'سفارش فروش SO-1'}));
  assert.ok(await screen.findByText('مبلغ کل محاسبه‌شدهٔ سفارش',{exact:false}));
  assert.equal(screen.queryByLabelText('فرمان · شناسهٔ خط فروش'),null);
  assert.equal(screen.queryByLabelText('فرمان · نسخهٔ مورد انتظار'),null);
  assert.match(calls[0].key,/^[0-9a-f-]{36}$/i);
  assert.match(calls[1].key,/^[0-9a-f-]{36}$/i);
  assert.notEqual(calls[1].key,calls[0].key);
  assert.match(calls[2].key,/^[0-9a-f-]{36}$/i);
  assert.deepEqual(calls.map(c=>[c.action,c.version,c.key]),[['create','',calls[0].key],['accept','cv1',calls[1].key],['derive','fresh-source',calls[2].key]]);
});
const reviewAcceptance=()=>screen.getByRole('button',{name:'بازبینی پذیرش سفارش مشتری'});
const waitForAcceptance=async()=>await (await import('@testing-library/react')).waitFor(()=>assert.equal(reviewAcceptance().disabled,false));
async function findAcceptanceOrder(number){
  fireEvent.click(await screen.findByRole('button',{name:/^سفارش مشتری /}));
  const search=screen.getByRole('combobox',{name:'جست‌وجو با شمارهٔ کامل سفارش'});
  fireEvent.change(search,{target:{value:number}});
  await screen.findByRole('option',{name:number});
  fireEvent.keyDown(search,{key:'ArrowDown'});fireEvent.keyDown(search,{key:'Enter'});
}
test('acceptance uses exact authorized number search, current details, separate checks and explicit versioned confirmation',async()=>{
  const requests=[];let version='v-current';let approval='Missing';let stage='Open';let allowedRelationship=false;
  const transport=customerOrderFixture(['accept','derive','visibility-sales-attention'],(path,init)=>{
    requests.push([path,init?.method]);
    if(path.startsWith('/candidate/visibility/sales-attention?')){
      const params=new URL(path,'http://fixture').searchParams;
      assert.equal(params.get('kind'),'undecided');assert.equal(params.get('limit'),'25');
      return Response.json({items:[],hasMore:true,nextCursor:'next'});
    }
    if(path.startsWith('/candidate/customer-orders/by-number?')){
      assert.equal(new URL(path,'http://fixture').searchParams.get('number'),'CO-57');
      return Response.json(acceptanceOrder('other','v-list'));
    }
    if(path==='/candidate/customer-orders/other')return Response.json(acceptanceOrder('other',version,stage));
    if(path==='/candidate/checkpoint/relationships/relationship/lifecycle')return Response.json({relationship:{companyId:'c',id:'relationship',state:allowedRelationship?'Active':'Inactive'},displayName:'شرکت نمونه',acceptOrder:allowedRelationship});
    if(path==='/candidate/visibility/customer-orders/other/acceptance-readiness')return Response.json({companyId:'c',version,readiness:{
      objectId:'other',objectType:'CustomerOrder',action:'CustomerOrderAcceptance',state:'Unknown',asOf:acceptanceDate,
      blockers:[{code:'AdditionalValidationRequired',correction:'ReviewActionPrerequisites'}]
    }});
    if(path==='/candidate/workflow/applicability/SAL-04/other')return Response.json({value:{
      action:'SAL-04',target:'other',version,state:approval,eligible:approval==='Satisfied',prerequisites:[{prerequisite:'اعتبار مشتری',state:approval}]
    }});
    if(path==='/candidate/checkpoint/customer-orders/other/accept'){
      const payload=JSON.parse(init.body);
      assert.deepEqual(Object.keys(payload).sort(),['expectedVersion','idempotencyKey','pricing']);
      assert.deepEqual(payload.pricing.lines,[{lineId:'first-line',unitPrice:'100'},{lineId:'second-line',unitPrice:'200'}]);assert.equal(payload.pricing.discount,'100');
      assert.match(payload.idempotencyKey,/^[0-9a-f-]{36}$/i);
      assert.equal(payload.expectedVersion,version);
      if(version==='v-current'){version='v-reloaded';return Response.json({code:'StaleConflict'},{status:409});}
      stage='Accepted';version='v-accepted';
      return Response.json({id:'other',number:'CO-57',version,pricing:acceptedPricingFor(payload.pricing,acceptanceOrder('other')),acceptance:{actorId:'a',occurredAt:acceptanceDate}});
    }
  });
  render(React.createElement(App,{orderReads:{async customer(){throw Error();},async sales(){throw Error();},commandTransport:transport}}));
  journey();action('accept');
  await findAcceptanceOrder('CO-57');
  const summary=await screen.findByRole('region',{name:'اطلاعات و اقلام سفارش'});
  await within(summary).findByText('شرکت نمونه');assert.equal(within(summary).getAllByRole('row').length,3);
  assert.ok(within(summary).getByText('کالای نمونه'));assert.ok(within(summary).getByText('کالای دوم'));
  assert.ok(within(summary).getByText('عدد'));assert.ok(within(summary).getByText('KG'));
  const conditions=screen.getByRole('region',{name:'شرایط پذیرش سفارش'});
  assert.ok(within(conditions).getByText('رابطهٔ مشتری برای پذیرش فعال نیست.'));
  assert.ok(within(conditions).getByText('اعتبار مشتری'));
  assert.equal(reviewAcceptance().disabled,true);
  for(const name of ['فرمان · شناسهٔ سفارش مشتری','فرمان · نسخهٔ مورد انتظار','فرمان · کلید فرمان'])
    assert.equal(screen.queryByLabelText(name),null);
  assert.equal(screen.queryByRole('button',{name:'استفاده از مرجع جاری'}),null);
  approval='Satisfied';allowedRelationship=true;
  fireEvent.click(screen.getByRole('button',{name:'خواندن دوبارهٔ سفارش'}));
  await waitForAcceptance();
  const discount=screen.getByRole('checkbox',{name:/آیا قصد اضافه کردن تخفیف/});
  assert.equal(discount.checked,false);
  fireEvent.click(discount);
  const input=screen.getByLabelText('مبلغ تخفیف (ریال)');
  fireEvent.change(input,{target:{value:'-1'}});assert.equal(reviewAcceptance().disabled,true);
  fireEvent.change(input,{target:{value:'5501'}});assert.equal(reviewAcceptance().disabled,true);
  fireEvent.change(input,{target:{value:'100'}});assert.equal(reviewAcceptance().disabled,false);
  fireEvent.click(discount);assert.equal(reviewAcceptance().disabled,false);
  assert.equal(screen.queryByLabelText('مبلغ تخفیف (ریال)'),null);
  fireEvent.click(discount);
  fireEvent.click(reviewAcceptance());
  const review=screen.getByRole('group',{name:'بازبینی و تأیید اقدام'});
  assert.ok(within(review).getByText('CO-57'));assert.ok(within(review).getByText('شرکت نمونه'));
  assert.equal(requests.filter(([,method])=>method==='POST').length,0);
  await act(async()=>fireEvent.click(within(review).getByRole('button',{name:'تأیید و پذیرش سفارش مشتری'})));
  await screen.findByText('سفارش پس از بازبینی تغییر کرد. اطلاعات تازه را بازبینی و دوباره تأیید کنید.');
  await waitForAcceptance();
  await submitAction('پذیرش سفارش مشتری');
  await screen.findByText('پذیرش سفارش ثبت شد.');
  assert.ok(screen.getByText('ثبت‌کنندهٔ پذیرش'));
  assert.ok(screen.getByRole('button',{name:'ایجاد سفارش فروش از این سفارش مشتری'}));
  assert.equal(requests.filter(([,method])=>method==='POST').length,2);
});
test('acceptance pricing blocks missing prices and displays exact review totals',async()=>{
  let available=false;let posted;
  const transport=customerOrderFixture(['accept'],(path,init)=>{
    if(path.startsWith('/candidate/customer-orders/by-number?') || path==='/candidate/customer-orders/other')return Response.json(acceptanceOrder('other','v1'));
    if(path==='/candidate/checkpoint/customer-orders/other/pricing'){
      const quote=quoteFor(acceptanceOrder('other','v1'));
      if(!available){quote.lines[1].unitPrice=null;quote.lines[1].lineAmount=null;quote.grossTotal=null;}
      return Response.json(quote);
    }
    if(path.endsWith('/other/accept')){posted=JSON.parse(init.body);return Response.json({id:'other',number:'CO-57',version:'v2',pricing:acceptedPricingFor(posted.pricing,acceptanceOrder('other')),acceptance:{actorId:'a',occurredAt:acceptanceDate}});}
  });
  render(React.createElement(App,{orderReads:{async customer(){throw Error();},async sales(){throw Error();},commandTransport:transport}}));journey();action('accept');await findAcceptanceOrder('CO-57');
  await screen.findByText('قیمت معتبر برای همه کالاها لازم است.');assert.equal(reviewAcceptance().disabled,true);
  available=true;fireEvent.click(screen.getByRole('button',{name:'خواندن دوبارهٔ سفارش'}));await waitForAcceptance();
  const box=screen.getByRole('checkbox',{name:/آیا قصد اضافه کردن تخفیف/});assert.equal(box.checked,false);
  fireEvent.click(box);fireEvent.change(screen.getByLabelText('مبلغ تخفیف (ریال)'),{target:{value:'۵۰۰٫۵'}});
  fireEvent.click(reviewAcceptance());const review=screen.getByRole('group',{name:'بازبینی و تأیید اقدام'});
  assert.ok(within(review).getByText('قیمت فروش واحد (ریال)'));assert.ok(within(review).getByText('مبلغ ردیف (ریال)'));
  assert.ok(within(review).getByText('مبلغ ناخالص سفارش'));assert.ok(within(review).getByText('تخفیف سفارش'));assert.ok(within(review).getByText('مبلغ نهایی سفارش'));
  await act(async()=>fireEvent.click(within(review).getByRole('button',{name:'تأیید و پذیرش سفارش مشتری'})));
  assert.equal(posted.pricing.discount,'500.5');await screen.findByText('پذیرش سفارش ثبت شد.');
});
test('unknown acceptance restores the original key, permits independent creation and reconciles after remount',async()=>{
  let submitted;let creates=0;let recovered=0;let stage='Open';let independent=0;
  const transport=customerOrderFixture(['create','accept','derive'],(path,init)=>{
    if(path.startsWith('/candidate/customer-orders/by-number?') || path==='/candidate/customer-orders/other')
      return Response.json(acceptanceOrder('other','fresh',stage));
    if(path==='/candidate/checkpoint/customer-orders/other/accept'){
      creates++;submitted=JSON.parse(init.body);
      assert.equal(submitted.expectedVersion,'fresh');
      const pending=[...Object.values(localStorage)].map(JSON.parse).find(x=>x.operation==='CO-accept');
      assert.equal(pending.key,submitted.idempotencyKey);assert.equal(pending.expectedVersion,'fresh');
      return Response.json({code:'UnknownOutcome'},{status:503});
    }
    if(path==='/candidate/checkpoint/customer-orders/other/recover-acceptance'){
      recovered++;assert.deepEqual(JSON.parse(init.body),submitted);stage='Accepted';
      return Response.json({id:'other',number:'CO-57',version:'accepted-version',replayed:true,pricing:acceptedPricingFor(submitted.pricing,acceptanceOrder('other')),acceptance:{actorId:'a',occurredAt:acceptanceDate}});
    }
    if(path==='/candidate/checkpoint/customer-orders'){independent++;return Response.json({id:'co',number:'CO-1',version:'created-version'});}
  });
  const app=React.createElement(App,{orderReads:{async customer(){throw Error();},async sales(){throw Error();},commandTransport:transport}});
  const view=render(app);journey();action('accept');
  await findAcceptanceOrder('CO-57');await waitForAcceptance();
  await submitAction('پذیرش سفارش مشتری');
  assert.ok(await screen.findByRole('button',{name:'بررسی دوباره نتیجه'}));
  assert.equal(reviewAcceptance().disabled,true);
  action('create');await fillOrder();await submitAction('ایجاد سفارش مشتری');
  assert.equal(independent,1);assert.equal([...Object.values(localStorage)].map(JSON.parse).filter(x=>x.operation==='CO-accept').length,1);
  view.unmount();render(app);journey();
  const recover=await screen.findByRole('button',{name:'بررسی دوباره نتیجه'});
  await act(async()=>fireEvent.click(recover));
  assert.ok(await screen.findByText('پذیرش سفارش ثبت شد.'));
  assert.equal(creates,1);assert.equal(recovered,1);
});
test('7-A isolates inline acceptance recovery by operation and target while keeping the global registry',async()=>{
  const firstTime='2026-03-01T10:00:00Z';const secondTime='2026-03-01T11:00:00Z';
  const records=[['other','CO-57','first-key','first',firstTime],['third','CO-58','second-key','second',secondTime]];
  for(const [target,businessNumber,key,recordId,submittedAt] of records)localStorage.setItem('hamgam.workflow.pending.v2.'+recordId,JSON.stringify({companyId:'c',actorId:'a',operation:'CO-accept',target,businessNumber,key,recordId,submittedAt,expectedVersion:'v-'+target,schema:2,endpoint:'customer-accept',state:'RecoveryNeeded'}));
  const orders=Object.fromEntries([['other','CO-57'],['co','CO-1'],['third','CO-58']].map(([id,number])=>{const order=acceptanceOrder(id,'v-'+id);order.facts.businessNumber=number;return [id,order];}));
  const posts=[];const previous=window.confirm;const confirmations=[];window.confirm=message=>{confirmations.push(message);return true;};
  let releaseOld;let delayed=false;
  const transport=customerOrderFixture(['accept','create','derive'],async(path,init)=>{
    if(path.startsWith('/candidate/customer-orders/by-number?'))return Response.json(Object.values(orders).find(o=>o.facts.businessNumber===new URL(path,'http://fixture').searchParams.get('number')));
    if(path.startsWith('/candidate/customer-orders/') && orders[path.split('/').at(-1)])return Response.json(orders[path.split('/').at(-1)]);
    if(path.includes('/acceptance-readiness')){
      const id=path.split('/').at(-2);
      if(id==='other' && delayed){await new Promise(r=>{releaseOld=r;});}
      return Response.json({companyId:'c',version:'v-'+id,readiness:{objectId:id,objectType:'CustomerOrder',action:'CustomerOrderAcceptance',state:'Unknown',asOf:id==='co'?'2026-03-01T12:15:00Z':'2026-03-01T12:00:00Z',blockers:[{code:'AdditionalValidationRequired',correction:'ReviewActionPrerequisites'}]}});
    }
    if(init.method==='POST'){posts.push([path,JSON.parse(init.body)]);return Response.json({code:path.endsWith('/close-acceptance-key')?'NotApplied':'UnknownOutcome'},{status:path.endsWith('/close-acceptance-key')?409:503});}
  });
  const panel=()=>screen.getByRole('region',{name:'درخواست‌های نیازمند بازیابی'});
  const inline=()=>screen.getByRole('region',{name:'بازیابی پذیرش سفارش مشتری'});
  try{
    render(React.createElement(App,{orderReads:{async customer(){throw Error();},async sales(){throw Error();},commandTransport:transport}}));journey();
    await screen.findByRole('region',{name:'بازیابی پذیرش سفارش مشتری'});
    assert.match(inline().textContent,/CO-57/);assert.ok(inline().querySelector(`time[datetime="${firstTime}"]`));
    await findAcceptanceOrder('CO-1');await waitForAcceptance();
    assert.equal(screen.queryByRole('region',{name:'بازیابی پذیرش سفارش مشتری'}),null);
    const conditions=screen.getByRole('region',{name:'شرایط پذیرش سفارش'});
    assert.doesNotMatch(conditions.textContent,/درخواست پذیرش این سفارش نیازمند بازیابی/);
    assert.match(conditions.textContent,/زمان بررسی آمادگی/);assert.ok(conditions.querySelector('time[datetime="2026-03-01T12:15:00Z"]'));
    assert.match(panel().textContent,/CO-57/);assert.match(panel().textContent,/CO-58/);
    fireEvent.click(screen.getByRole('button',{name:'پاک کردن سفارش مشتری'}));
    assert.equal(screen.queryByRole('region',{name:'بازیابی پذیرش سفارش مشتری'}),null);
    action('derive');assert.equal(screen.queryByRole('region',{name:'بازیابی پذیرش سفارش مشتری'}),null);
    action('accept');delayed=true;await findAcceptanceOrder('CO-57');
    await waitForUi(()=>assert.ok(releaseOld));
    await findAcceptanceOrder('CO-1');await waitForAcceptance();
    await act(async()=>releaseOld());
    assert.equal(screen.queryByRole('region',{name:'بازیابی پذیرش سفارش مشتری'}),null);
    assert.equal(reviewAcceptance().disabled,false);
    assert.ok(screen.getByRole('region',{name:'شرایط پذیرش سفارش'}).querySelector('time[datetime="2026-03-01T12:15:00Z"]'));
    const thirdItem=within(panel()).getByText('CO-58').closest('li');
    fireEvent.click(within(thirdItem).getByRole('button',{name:'انتخاب برای بازیابی'}));
    await waitForUi(()=>assert.match(inline().textContent,/CO-58/));
    assert.ok(inline().querySelector(`time[datetime="${secondTime}"]`));assert.equal(reviewAcceptance().disabled,true);
    await act(async()=>fireEvent.click(within(inline()).getByRole('button',{name:'بررسی دوباره نتیجه'})));
    assert.match(inline().textContent,/زمان آخرین بررسی نتیجه/);assert.ok(inline().querySelector(`time[datetime="${secondTime}"]`));
    await act(async()=>fireEvent.click(within(inline()).getByRole('button',{name:'تعیین تکلیف بدون ثبت عملیات'})));
    assert.match(confirmations[0],/CO-58/);
    assert.deepEqual(posts,[['/candidate/checkpoint/customer-orders/third/recover-acceptance',{expectedVersion:'v-third',idempotencyKey:'second-key'}],['/candidate/checkpoint/customer-orders/third/close-acceptance-key',{expectedVersion:'v-third',idempotencyKey:'second-key'}]]);
    assert.ok(localStorage.getItem('hamgam.workflow.pending.v2.first'));assert.equal(localStorage.getItem('hamgam.workflow.pending.v2.second'),null);
    assert.match(panel().textContent,/CO-57/);
  }finally{window.confirm=previous;}
});
for(const mode of ['retry','close'])test(`acceptance ${mode} uses the persisted identity after explicit confirmation`,async()=>{
  const original={expectedVersion:'v1',idempotencyKey:'original-key'};
  const record={companyId:'c',actorId:'a',operation:'CO-accept',key:original.idempotencyKey,target:'other',expectedVersion:original.expectedVersion,submittedAt:acceptanceDate,recordId:'incident',schema:2,endpoint:'customer-accept',state:'RecoveryNeeded'};
  localStorage.setItem('hamgam.workflow.pending.v2.incident',JSON.stringify(record));
  const calls=[];const confirmations=[];const previous=window.confirm;window.confirm=message=>{confirmations.push(message);return true;};
  try{
    const transport=customerOrderFixture(['accept'],(path,init)=>{
      if(path==='/candidate/customer-orders/other')return Response.json(acceptanceOrder('other','v1','Open'));
      if(path.endsWith('/recover-acceptance')){calls.push(JSON.parse(init.body));return Response.json({code:calls.length===1?'RecoveryUnavailable':'UnknownOutcome'},{status:503});}
      if(path.endsWith('/close-acceptance-key') || path.endsWith('/accept')){
        calls.push(JSON.parse(init.body));
        return mode==='close'?Response.json({code:'NotApplied'},{status:409}):Response.json({id:'other',number:'CO-57',version:'v2',replayed:false,acceptance:{actorId:'a',occurredAt:acceptanceDate}});
      }
    });
    render(React.createElement(App,{orderReads:{async customer(){throw Error();},async sales(){throw Error();},commandTransport:transport}}));journey();
    const lookupButton=await screen.findByRole('button',{name:'بررسی دوباره نتیجه'});
    await act(async()=>fireEvent.click(lookupButton));
    assert.ok(localStorage.getItem('hamgam.workflow.pending.v2.incident'));
    await act(async()=>fireEvent.click(lookupButton));
    await act(async()=>fireEvent.click(lookupButton));
    assert.ok(localStorage.getItem('hamgam.workflow.pending.v2.incident'));
    const button=await screen.findByRole('button',{name:mode==='retry'?'تلاش مجدد برای ثبت عملیات':'تعیین تکلیف بدون ثبت عملیات'});
    await act(async()=>fireEvent.click(button));
    assert.match(confirmations[0],/CO-57/);
    assert.equal(localStorage.getItem('hamgam.workflow.pending.v2.incident'),null);assert.deepEqual(calls,[original,original,original,original]);
  }finally{window.confirm=previous;}
});
test('7-A customer rejection recovery follows the exact selected order after switching',async()=>{
  for(const [target,key] of [['other','reject-first'],['co','reject-second']]){
    const version='v-'+target;const fingerprint=Buffer.from(await crypto.subtle.digest('SHA-256',new TextEncoder().encode(JSON.stringify([target,version,null])))).toString('hex');
    localStorage.setItem('hamgam.workflow.pending.v2.'+key,JSON.stringify({companyId:'c',actorId:'a',operation:'CO-reject',target,key,recordId:key,submittedAt:acceptanceDate,expectedVersion:version,contextIdentity:fingerprint,schema:2,endpoint:'customer-reject',state:'RecoveryNeeded'}));
  }
  const posts=[];
  const transport=customerOrderFixture(['reject'],(path,init)=>{
    if(path==='/candidate/customer-orders/other')return Response.json(acceptanceOrder('other','v-other'));
    if(init.method==='POST'){posts.push([path,JSON.parse(init.body)]);return Response.json({code:'UnknownOutcome'},{status:503});}
  });
  render(React.createElement(App,{orderReads:{async customer(){throw Error();},async sales(){throw Error();},commandTransport:transport}}));
  fireEvent.click(await screen.findByRole('button',{name:'فروش و سفارش‌ها'}));
  const region=await screen.findByRole('region',{name:'رد سفارش مشتری'});
  const target=within(region).getByLabelText('شناسه سفارش');
  await waitForUi(()=>assert.ok(within(region).getByRole('button',{name:'بازیابی نتیجه'})));
  fireEvent.change(target,{target:{value:'unrelated'}});
  assert.equal(within(region).queryByRole('button',{name:'بازیابی نتیجه'}),null);
  fireEvent.change(target,{target:{value:'co'}});
  const recover=await within(region).findByRole('button',{name:'بازیابی نتیجه'});
  await act(async()=>fireEvent.click(recover));
  assert.deepEqual(posts,[['/candidate/checkpoint/customer-orders/co/recover-rejection',{expectedVersion:'v-co',idempotencyKey:'reject-second',reason:null}]]);
  assert.equal(localStorage.length,2);
});
test('7-A finalization recovery preserves the explicitly selected operation for the same Sales Order',async()=>{
  for(const [operation,key,action] of [['SAL-14','cancel-key','cancel'],['SAL-15','close-key','close']]){
    const fingerprint=Buffer.from(await crypto.subtle.digest('SHA-256',new TextEncoder().encode(JSON.stringify([action,null])))).toString('hex');
    localStorage.setItem('hamgam.workflow.pending.v2.'+key,JSON.stringify({companyId:'c',actorId:'a',operation,target:'so-ctx',businessNumber:'SO-CTX',key,recordId:key,submittedAt:acceptanceDate,expectedVersion:'v-so',contextIdentity:fingerprint,schema:2,endpoint:'sales-finalization-key',state:'RecoveryNeeded'}));
  }
  const posts=[];
  const transport=customerOrderFixture(['sales-read','sales-cancel','sales-close'],(path,init)=>{
    if(path.endsWith('/recover-finalization-key')){posts.push([path,JSON.parse(init.body)]);return Response.json({code:'UnknownOutcome'},{status:503});}
  });
  render(React.createElement(App,{orderReads:{async customer(){throw Error();},async sales(){throw Error();},commandTransport:transport}}));
  fireEvent.click(await screen.findByRole('button',{name:'فروش و سفارش‌ها'}));
  const region=await screen.findByRole('region',{name:'نهایی‌سازی سفارش فروش'});
  const panel=screen.getByRole('region',{name:'درخواست‌های نیازمند بازیابی'});
  const items=await within(panel).findAllByRole('button',{name:'انتخاب برای بازیابی'});
  assert.equal(items.length,2);
  fireEvent.click(items[1]);
  const recover=await within(region).findByRole('button',{name:'بازیابی نتیجه'});
  await act(async()=>fireEvent.click(recover));
  assert.deepEqual(posts,[['/candidate/checkpoint/sales-orders/so-ctx/recover-finalization-key',{idempotencyKey:'close-key',action:'close'}]]);
  assert.equal(localStorage.length,2);
});
test('reservation policy recovery restores the exact original request after reload',async()=>{
  const original={idempotencyKey:'policy-key',expectedRevision:0,policy:'Required',occurredAt:acceptanceDate};
  const fingerprint=Buffer.from(await crypto.subtle.digest('SHA-256',new TextEncoder().encode(JSON.stringify([0,'Required',acceptanceDate])))).toString('hex');
  const record={companyId:'c',actorId:'a',operation:'ReservationPolicy',target:'company-policy',key:original.idempotencyKey,expectedRevision:0,contextIdentity:fingerprint,policyRequest:JSON.stringify(original),submittedAt:acceptanceDate,recordId:'policy',schema:2,endpoint:'reservation-policy',state:'RecoveryNeeded'};
  localStorage.setItem('hamgam.workflow.pending.v2.policy',JSON.stringify(record));
  const calls=[];
  const transport=customerOrderFixture(['reservation-read','reservation-policy'],(path,init)=>{
    if(path==='/candidate/checkpoint/reservation-policy/recover') {
      calls.push(JSON.parse(init.body));
      return Response.json({replayed:true,policy:{revision:1,policy:'Required',history:[{revision:1,policy:'Required',actorId:'a',occurredAt:acceptanceDate}]}});
    }
    if(init.method==='POST')throw Error('Unexpected mutation');
  });
  render(React.createElement(App,{orderReads:{async customer(){throw Error();},async sales(){throw Error();},commandTransport:transport}}));
  fireEvent.click(await screen.findByRole('button',{name:'انبار و رزرو'}));
  const recovery=await screen.findByRole('button',{name:'بازیابی نتیجه'});
  await act(async()=>fireEvent.click(recovery));
  assert.deepEqual(calls,[original]);
  assert.equal(localStorage.getItem('hamgam.workflow.pending.v2.policy'),null);
});
test('derivation lookup blocks unaccepted sources and preserves the cancelled order link',async()=>{
  const posts=[];let sourceState='Open';
  const order=()=>acceptanceOrder('other','source-current',sourceState);
  const transport=customerOrderFixture(['derive','sales-read','visibility-sales-attention'],(path,init)=>{
    if(init.method==='POST')posts.push(path);
    if(path.startsWith('/candidate/visibility/sales-attention?')){
      assert.match(path,/kind=accepted&limit=25/);
      return Response.json({items:[],nextCursor:null,hasMore:false});
    }
    if(path.startsWith('/candidate/customer-orders/by-number?') || path==='/candidate/customer-orders/other')return Response.json(order());
    if(path==='/candidate/customer-orders/other/derived-sales-order')return Response.json({
      companyId:'c',sourceOrderId:'other',version:'source-current',exists:true,salesOrder:{id:'cancelled',number:'SO-CANCELLED'}
    });
  });
  let opened;
  render(React.createElement(App,{orderReads:{async customer(){throw Error();},async sales(id){opened=id;return {kind:'failure',code:'NotFound'};},commandTransport:transport}}));
  journey();action('derive');
  fireEvent.click(await screen.findByRole('button',{name:'سفارش مشتری انتخاب کنید'}));
  const input=screen.getByRole('combobox',{name:'جست‌وجو با شمارهٔ کامل سفارش'});
  fireEvent.change(input,{target:{value:'CO-57'}});
  await screen.findByText('سفارش مبدأ باید پذیرفته‌شده باشد.');
  assert.equal(screen.getByRole('button',{name:'بازبینی ایجاد سفارش فروش'}).disabled,true);
  sourceState='Accepted';fireEvent.change(input,{target:{value:'CO-057'}});
  fireEvent.click(await screen.findByRole('option',{name:'CO-57'}));
  await screen.findByText('SO-CANCELLED');
  assert.equal(screen.getByRole('button',{name:'بازبینی ایجاد سفارش فروش'}).disabled,true);
  await act(async()=>fireEvent.click(screen.getByRole('button',{name:'مشاهدهٔ سفارش فروش موجود'})));
  assert.equal(opened,'cancelled');assert.deepEqual(posts,[]);
});
test('derivation requires fresh review after stale conflict and verifies complete provenance before resolving recovery',async()=>{
  let version='initial';let replayCount=0;const submits=[];
  const current=()=>acceptanceOrder('other',version,'Accepted');
  const lines=()=>current().facts.lines.map((line,i)=>({...line,lineId:`sales-line-${i}`,sourceLineId:line.lineId}));
  const transport=customerOrderFixture(['derive','price'],(path,init)=>{
    if(path.startsWith('/candidate/customer-orders/by-number?') || path==='/candidate/customer-orders/other')return Response.json(current());
    if(path==='/candidate/customer-orders/other/derived-sales-order')return Response.json({companyId:'c',sourceOrderId:'other',version,exists:false,salesOrder:null});
    if(path.endsWith('/derive-sales-order')){
      const request=JSON.parse(init.body);submits.push(request);
      assert.deepEqual(Object.keys(request).sort(),['expectedVersion','idempotencyKey']);assert.equal(request.expectedVersion,version);
      if(version==='initial'){version='fresh';return Response.json({code:'StaleConflict'},{status:409});}
      return Response.json({code:'UnknownOutcome'},{status:503});
    }
    if(path.endsWith('/recover-derivation')){
      assert.deepEqual(JSON.parse(init.body),submits[1]);replayCount++;
      return Response.json({id:'so',number:'SO-57',version:'original-sales',sourceOrderId:'other',replayed:true,lines:replayCount===1?lines().slice(0,1):lines()});
    }
    if(path==='/candidate/sales-orders/so')return Response.json({ref:ref('SalesOrder','so'),version:'current-sales',facts:{
      businessNumber:'SO-57',state:'Draft',source:ref('CustomerOrder','other'),relationship:ref('CustomerRelationship','relationship'),lines:lines()
    }});
  });
  const app=React.createElement(App,{orderReads:{async customer(){throw Error();},async sales(){throw Error();},commandTransport:transport}});
  const view=render(app);journey();action('derive');await findAcceptanceOrder('CO-57');
  await screen.findByText('برای این مبدأ هنوز سفارش فروش ثبت نشده است.');
  await submitAction('ایجاد سفارش فروش');
  await screen.findByText('سفارش مبدأ تغییر کرده است. اطلاعات تازه را بازبینی و دوباره تأیید کنید.');
  assert.equal(submits.length,1);
  await screen.findByText('برای این مبدأ هنوز سفارش فروش ثبت نشده است.');
  await submitAction('ایجاد سفارش فروش');
  await screen.findByRole('button',{name:'بازیابی نتیجهٔ ایجاد سفارش فروش'});
  assert.notEqual(submits[0].idempotencyKey,submits[1].idempotencyKey);
  view.unmount();render(app);journey();
  const recover=async()=>{const button=await screen.findByRole('button',{name:'بازیابی نتیجهٔ ایجاد سفارش فروش'});await act(async()=>fireEvent.click(button));};
  await recover();await screen.findByText('اقلام سفارش بازیابی‌شده با مبدأ قابل تطبیق نیست.');
  await recover();await screen.findByText('سفارش فروش با موفقیت ایجاد شد.');
  assert.ok(await screen.findByText('کالای دوم'));
  assert.deepEqual([submits.length,replayCount],[2,2]);
});
const reviewPrice=()=>screen.getByRole('button',{name:'بازبینی ثبت قیمت'});
const amountInput=()=>within(screen.getByRole('region',{name:'ویرایش قیمت ردیف'})).getByLabelText('قیمت واحد');
const currencyInput=()=>within(screen.getByRole('region',{name:'ویرایش قیمت ردیف'})).getByLabelText('ارز معامله');
async function findPricingOrder(number){
  fireEvent.click(await screen.findByRole('button',{name:/^سفارش فروش /}));
  const search=screen.getByRole('combobox',{name:'جست‌وجو با شمارهٔ کامل سفارش فروش'});
  fireEvent.change(search,{target:{value:number}});
  const found=await screen.findByRole('option',{name:number});
  fireEvent.click(found);
}
test('Product details save name and code together with independent price and unit saves',async()=>{
  const capabilities=['create','commit','product-price-read','product-create','product-price-maintain'];
  let product={reference:ref('Product','p'),kind:'Good',displayName:'کالای نمونه',code:'PR-OLD',uom:null,salesUnitPrice:{amount:'1000',currency:'IRR'},version:'p1'};
  const posts=[];
  const transport=customerOrderFixture(capabilities,(path,init)=>{
    if(path.startsWith('/candidate/reference/products?')){
      const query=new URL(path,'http://fixture').searchParams.get('q') ?? '';
      return Response.json({items:product.code.toLowerCase().includes(query.toLowerCase()) || product.displayName.includes(query)?[product]:[],nextCursor:null});
    }
    if(path==='/candidate/reference/units')return Response.json({items:[{code:'EA',label:'عدد'}]});
    if(path==='/candidate/products/p/uom'){const body=JSON.parse(init.body);posts.push(body);product={...product,uom:body.uom,version:'unit-v'};return Response.json(product);}
    if(path==='/candidate/products/p/sales-price'){
      const body=JSON.parse(init.body);posts.push(body);
      product={...product,version:'p2',salesUnitPrice:{amount:body.salesUnitPrice,currency:'IRR'}};
      return Response.json(product);
    }
    if(path==='/candidate/products/p/details'){
      const body=JSON.parse(init.body);posts.push(body);
      if(body.code==='TAKEN')return Response.json({code:'DuplicateCode'},{status:409});
      product={...product,displayName:body.displayName,code:body.code,version:`details-${posts.length}`};
      return Response.json(product);
    }
    if(path==='/candidate/products'){
      const body=JSON.parse(init.body);posts.push(body);
      product={reference:ref('Product','new'),kind:'Good',displayName:body.displayName,code:body.code,version:'n1',uom:body.uom,salesUnitPrice:{amount:body.salesUnitPrice,currency:'IRR'}};
      return Response.json(product);
    }
  });
  render(React.createElement(App,{orderReads:{capabilities,commandTransport:transport,async customer(){throw Error();},async sales(){throw Error();}}}));
  journey();assert.equal(screen.queryByRole('option',{name:'قیمت‌گذاری سفارش فروش'}),null);
  fireEvent.click(screen.getByRole('button',{name:'اطلاعات پایه کالا'}));
  assert.ok(await screen.findByRole('columnheader',{name:'کد کالا'}));
  fireEvent.click(await screen.findByRole('button',{name:'مشاهده و ویرایش'}));
  fireEvent.change(screen.getByLabelText('واحد اندازه‌گیری'),{target:{value:'EA'}});
  fireEvent.click(screen.getByRole('button',{name:'ذخیره واحد اندازه‌گیری'}));
  await screen.findByText('واحد اندازه‌گیری ذخیره شد.');
  fireEvent.change(screen.getByLabelText('قیمت فروش واحد (ریال ایران)'),{target:{value:'۱۲٬۳۴۵٫۱۲۵'}});
  fireEvent.click(screen.getByRole('button',{name:'ذخیره قیمت فروش'}));
  await screen.findByText('قیمت فروش واحد ذخیره شد.');
  assert.deepEqual(posts,[{expectedVersion:'p1',uom:'EA'},{expectedVersion:'unit-v',salesUnitPrice:'12345.125'}]);
  const name=screen.getByLabelText('نام کالا');
  const code=screen.getByLabelText('کد کالا');
  const saveDetails=screen.getByRole('button',{name:'ذخیره مشخصات کالا'});
  assert.equal(name.closest('form'),code.closest('form'));
  assert.notEqual(name.closest('form'),screen.getByLabelText('قیمت فروش واحد (ریال ایران)').closest('form'));
  assert.equal(saveDetails.disabled,true);
  fireEvent.change(name,{target:{value:'  '}});
  assert.equal(saveDetails.disabled,true);
  fireEvent.change(name,{target:{value:' کالای تازه‌نام '}});
  fireEvent.click(saveDetails);
  await screen.findByText('مشخصات کالا ذخیره شد.');
  await screen.findByRole('cell',{name:'کالای تازه‌نام'});
  fireEvent.change(name,{target:{value:'کالای ویرایش‌شده'}});
  fireEvent.change(code,{target:{value:'TAKEN'}});
  fireEvent.click(saveDetails);
  await screen.findByText('کد کالا تکراری است.');
  assert.ok(screen.getByRole('cell',{name:'کالای تازه‌نام'}));
  fireEvent.change(code,{target:{value:' PR-NEW '}});
  fireEvent.click(saveDetails);
  await screen.findByText('مشخصات کالا ذخیره شد.');
  assert.deepEqual(posts.slice(2),[
    {expectedVersion:'p2',displayName:'کالای تازه‌نام',code:'PR-OLD'},
    {expectedVersion:'details-3',displayName:'کالای ویرایش‌شده',code:'TAKEN'},
    {expectedVersion:'details-3',displayName:'کالای ویرایش‌شده',code:'PR-NEW'}
  ]);
  const search=screen.getByLabelText('جست‌وجوی نام یا کد کالا');
  fireEvent.change(search,{target:{value:'PR-OLD'}});
  await screen.findByText('کالایی یافت نشد.');
  fireEvent.change(search,{target:{value:'pr-new'}});
  await screen.findByRole('cell',{name:'PR-NEW'});
  fireEvent.change(search,{target:{value:'کالای نمونه'}});
  await screen.findByText('کالایی یافت نشد.');
  fireEvent.change(search,{target:{value:'کالای ویرایش‌شده'}});
  await screen.findByRole('cell',{name:'PR-NEW'});
  journey();
  await chooseCustomer();
  fireEvent.click(screen.getByRole('button',{name:'ادامه به اقلام سفارش'}));
  fireEvent.click(screen.getByRole('button',{name:'کالا انتخاب کنید'}));
  fireEvent.change(screen.getByRole('combobox',{name:'جست‌وجوی کالا بر اساس نام یا کد'}),{target:{value:'ویرایش‌شده'}});
  fireEvent.click(await screen.findByRole('option',{name:/کالای ویرایش‌شده.*PR-NEW/}));
  assert.ok(screen.getByRole('button',{name:/کالا کالای ویرایش‌شده.*PR-NEW/}));
  fireEvent.click(screen.getByRole('button',{name:'اطلاعات پایه کالا'}));
  const master=within(screen.getByRole('region',{name:'اطلاعات پایه کالا'}));
  fireEvent.click(master.getByRole('button',{name:'ایجاد کالا'}));
  assert.equal(screen.getByRole('button',{name:'ذخیره'}).disabled,true);
  fireEvent.change(screen.getByLabelText('نام کالا'),{target:{value:'کالای جدید'}});
  fireEvent.change(screen.getByLabelText('قیمت فروش واحد (ریال ایران)'),{target:{value:'۱۰۰٬۰۰۰'}});
  assert.equal(screen.getByRole('button',{name:'ذخیره'}).disabled,true);
  await master.findByRole('option',{name:'عدد'});
  fireEvent.change(master.getByLabelText('واحد اندازه‌گیری'),{target:{value:'EA'}});
  assert.equal(screen.getByRole('button',{name:'ذخیره'}).disabled,true);
  fireEvent.change(screen.getByLabelText('کد کالا'),{target:{value:'PR-CREATE'}});
  fireEvent.click(screen.getByRole('button',{name:'ذخیره'}));
  await waitForUi(()=>assert.deepEqual(posts[5],{displayName:'کالای جدید',code:'PR-CREATE',salesUnitPrice:'100000',uom:'EA'}));
  await screen.findByText('کالا ایجاد شد.');
});

const commitmentLine=(lineId,amount,currency='IRR')=>({
  lineId,sourceLineId:`source-${lineId}`,productId:'product',quantity:{amount:'50',uom:'EA'},
  price:amount===null?null:{amount,currency}
});
const commitmentOrder=(version,lines,state='Draft')=>({
  ref:ref('SalesOrder','commit-order'),version,facts:{businessNumber:'SO-8',state,
    source:lines.length?ref('CustomerOrder','co'):null,relationship:ref('CustomerRelationship','relationship'),lines,
    ...(state==='Draft'?{}:{commitment:{actorId:'a',at:acceptanceDate,partyKind:'Company',partyId:'snapshot-party',
      lines:lines.map(line=>({...line,productKind:'Good'}))}}),
    ...(state==='Cancelled'?{finalization:{state:'Cancelled',actorId:'a',at:acceptanceDate,reason:'fixture'}}:{})
  }
});
const commitReply=(lines,version='original',replayed=false)=>({id:'commit-order',number:'SO-8',sourceOrderId:'co',version,replayed,commitment:{
  actorId:'a',occurredAt:acceptanceDate,party:{kind:'Company',id:'snapshot-party'},lines:lines.map(line=>({...line,productKind:'Good'}))
}});
const reviewCommitment=()=>screen.getByRole('button',{name:'بازبینی ثبت تعهد فروش'});
const reviewPlan=()=>screen.getByRole('button',{name:'بازبینی برنامه‌ریزی اجرا'});
const confirmPlan=()=>screen.getByRole('button',{name:'تأیید و ایجاد برنامه اجرا'});
function planningFixture({inventory=true,foreignWarehouse=false,initialCapacity='ready'}={}){
  const calls=[];
  const items=[commitmentLine('good-a','100'),commitmentLine('good-b','100'),{...commitmentLine('service','20'),productId:'second'}];
  const order=commitmentOrder('v1',items,'Committed');
  order.facts.commitment.lines[2].productKind='Service';
  const direct=structuredClone(order);
  direct.ref.id='direct';
  direct.facts.businessNumber='SO-9';
  direct.facts.source=null;
  for(const line of [...direct.facts.lines,...direct.facts.commitment.lines])delete line.sourceLineId;
  const warehouse=(id='central',companyId='c')=>({reference:{...ref('Warehouse',id),companyId},displayName:id==='central'?'انبار مرکزی':'انبار شعبه'});
  const row=(lineId,unallocated,openAllocated)=>({lineId,productId:'product',uom:'EA',committed:'50',
    delivered:'5',terminated:'2',remaining:'43',openAllocated,unallocated});
  const a=row('good-a','33','10'), b=row('good-b','43','0');
  const state={a,b,capacity:initialCapacity,failure:'',outcome:null,current:null};
  const transport=customerOrderFixture(['plan','destination','visibility-sales-orders'],(path,init)=>{
    const url=new URL(path,'http://fixture');
    const target=url.pathname.includes('/direct')?'direct':'commit-order';
    const selected=target==='direct'?direct:order;
    if(url.pathname==='/candidate/visibility/sales-orders'){
      assert.equal(url.searchParams.get('state'),'committed');
      assert.equal(url.searchParams.get('limit'),'25');
      return Response.json(url.searchParams.has('cursor')
        ?{items:[{objectId:'direct',objectType:'SalesOrder',stage:'committed',businessNumber:'SO-9'}],hasMore:false}
        :{items:[{objectId:order.ref.id,objectType:'SalesOrder',stage:'committed',businessNumber:'SO-8'}],hasMore:true,nextCursor:'next'});
    }
    if(url.pathname==='/candidate/sales-orders/by-number')return Response.json(url.searchParams.get('number')==='SO-9'?direct:order);
    if(url.pathname==='/candidate/sales-orders/'+target)return Response.json(selected);
    if(url.pathname==='/candidate/customer-orders/co')return Response.json(acceptanceOrder('co','co-v','Accepted'));
    if(url.pathname==='/candidate/reference/warehouses'){
      assert.equal(url.searchParams.get('limit'),'25');
      const filter=url.searchParams.get('q');
      return Response.json({items:filter && !'انبار مرکزی'.includes(filter)?[]:[warehouse('central',foreignWarehouse?'other':'c')],nextCursor:null});
    }
    if(url.pathname==='/candidate/reference/warehouses/central')return Response.json(warehouse());
    if(url.pathname==='/candidate/reference/warehouses/branch')return Response.json(warehouse('branch'));
    if(url.pathname==='/candidate/checkpoint/fulfillments/fulfill/destination-workspace' && state.current){
      return Response.json({reference:ref('Fulfillment','fulfill'),number:state.plan.number,version:state.current.version,state:state.current.state,
        salesOrderId:state.plan.salesOrderId,warehouseId:state.current.warehouseId,destinationStatus:'Missing',destination:null,recordedAt:null,
        canEdit:true,canReviewDeparture:false,lines:state.plan.lines.map(line=>({id:line.lineId,salesOrderLineId:line.salesOrderLineId,...line.quantity}))});
    }
    if(path.endsWith('/goods/product/reservations'))return inventory
      ?Response.json({onHand:{amount:'1',uom:'EA'},activeReserved:{amount:'0',uom:'EA'}}):new Response(null,{status:404});
    if(path.endsWith('/fulfillment-progress')){
      if(state.capacity==='unavailable')return new Response(null,{status:503});
      return Response.json({companyId:'c',salesOrderId:target,salesVersion:state.capacity==='stale'?'different':selected.version,
        lines:state.capacity==='inconsistent'?[{...a,uom:'KG'},b]:[a,b],fulfillments:state.current?[state.current]:[]});
    }
    if(init.method==='POST'){
      const payload=JSON.parse(init.body);
      calls.push({path,payload});
      if(path.endsWith('/recover-fulfillment-key') || path.endsWith('/close-unused-fulfillment-key')){
        assert.equal(payload.idempotencyKey,(state.outcome ?? state.attempted).requestKey);
        if(state.recoveryCode)return Response.json({code:state.recoveryCode},{status:state.recoveryCode==='InProgress'?409:503});
        if(!state.outcome){
          if(path.endsWith('/close-unused-fulfillment-key'))return Response.json({code:'NotApplied'});
          return Response.json({code:'UnknownOutcome'},{status:503});
        }
        const request=state.outcome;
        return Response.json({replayed:true,originalRequest:{source:request.salesOrderId,version:request.expectedVersion,
          warehouse:request.warehouseId,destinationContext:null,destinationAddress:null,
          lines:request.lines.map(line=>({id:state.wrongRecoveryLine?'different-line':line.lineId,source:line.productOrSalesLineId,
            amount:line.amount==='0.0000000000000000000000000001'?'1E-28':line.amount,uom:line.uom}))},plan:state.plan});
      }
      assert.equal(path,'/candidate/checkpoint/fulfillments');
      state.attempted=payload;
      if(state.failure==='DropBeforeCommit')throw Error('response lost before commit');
      if(state.failure==='StaleConflict' || state.failure==='BusinessPrecondition'){
        order.version='v2';
        Object.assign(a,{openAllocated:'15',unallocated:'28'});
        return Response.json({code:state.failure},{status:state.failure==='StaleConflict'?409:422});
      }
      state.outcome=payload;
      state.plan={id:'fulfill',number:'FUL-1',version:'f1',warehouseId:payload.warehouseId,salesOrderId:payload.salesOrderId,
        lines:payload.lines.map(line=>({lineId:line.lineId,salesOrderLineId:line.productOrSalesLineId,quantity:{amount:line.amount,uom:line.uom}}))};
      state.current={...state.plan,state:'Planned',destinationReady:false,deliveryReadiness:{blockers:[]},
        historicalReservations:[],lines:state.plan.lines.map(line=>({
        lineId:line.lineId,salesOrderLineId:line.salesOrderLineId,uom:line.quantity.uom,allocated:line.quantity.amount,
        departures:[],departureReadiness:{blockers:[]}
      }))};
      if(state.failure==='UnknownOutcome')throw Error('response lost');
      if(state.failure==='SupplementaryReadUnavailable')state.capacity='unavailable';
      Object.assign(a,{unallocated:'30.5',openAllocated:'12.5'});
      Object.assign(b,{unallocated:'0',openAllocated:'43'});
      return Response.json(state.plan);
    }
  });
  const app=React.createElement(App,{orderReads:{async customer(){throw Error();},async sales(){throw Error();},commandTransport:transport}});
  return {app,calls,state,order};
}
async function openPlanning(app,number='SO-8',browse=false){
  const view=render(app);journey();action('plan');
  fireEvent.click(await screen.findByRole('button',{name:'سفارش فروش انتخاب کنید'}));
  if(browse){
    await screen.findByRole('option',{name:'SO-8'});
    fireEvent.click(screen.getByRole('button',{name:'صفحهٔ بعد'}));
  }else fireEvent.change(screen.getByRole('combobox',{name:'جست‌وجو با شمارهٔ کامل سفارش فروش'}),{target:{value:number}});
  fireEvent.click(await screen.findByRole('option',{name:number}));
  await screen.findByRole('button',{name:'سفارش فروش '+number});
  return view;
}
function planningRow(index){
  return within(screen.getByRole('group',{name:new RegExp(`^ردیف ${index.toLocaleString('fa-IR')} ·`)}));
}
async function choosePlanningWarehouse(){
  fireEvent.click(screen.getByRole('button',{name:'انبار انتخاب کنید'}));
  const search=screen.getByRole('combobox',{name:'جست‌وجوی نام انبار'});
  fireEvent.change(search,{target:{value:'مرکزی'}});
  await screen.findByRole('option',{name:'انبار مرکزی'});
  fireEvent.keyDown(search,{key:'ArrowDown'});
  fireEvent.keyDown(search,{key:'Enter'});
}
function enterPlanQuantity(row,value){
  const controls=planningRow(row);
  const checkbox=controls.getByRole('checkbox');
  if(!checkbox.checked)fireEvent.click(checkbox);
  fireEvent.change(controls.getByRole('textbox',{name:'مقدار برنامه‌ریزی‌شده'}),{target:{value}});
}
test('planning shows authoritative independent quantities and explicitly creates one atomic multi-line plan',async()=>{
  const fixture=planningFixture();
  await openPlanning(fixture.app,'SO-9',true);
  assert.equal(screen.queryByText('سفارش مشتری مبدأ'),null);
  await screen.findByText('شرکت نمونه');
  const rows=screen.getAllByRole('row');
  assert.deepEqual([...rows[1].querySelectorAll('[title]')].map(cell=>cell.title),['50','5','2','43','10','33']);
  assert.match(rows[1].textContent,/کالای نمونه/);
  assert.match(rows[2].textContent,/ردیف ۲/);
  assert.match(rows[3].textContent,/خارج از برنامه‌ریزی اجرای فیزیکی/);
  assert.equal(screen.getAllByRole('checkbox',{name:'انتخاب برای برنامه اجرا'}).length,2);
  assert.equal(screen.queryByLabelText(/^فرمان ·/),null);
  assert.equal(screen.queryByRole('button',{name:'استفاده از مرجع جاری'}),null);
  await choosePlanningWarehouse();
  await screen.findAllByText(/موجودی فیزیکی/);
  enterPlanQuantity(1,'34');
  assert.ok(screen.getByText('مقدار از ظرفیت قابل تخصیص بیشتر است.'));
  assert.equal(reviewPlan().disabled,true);
  for(const invalid of ['0','-1','1e2','1 KG','0.00000000000000000000000000001']){
    enterPlanQuantity(1,invalid);
    assert.equal(reviewPlan().disabled,true);
  }
  enterPlanQuantity(1,'۲٫۵');
  fireEvent.click(planningRow(2).getByRole('button',{name:'تخصیص تمام مقدار قابل تخصیص'}));
  assert.equal(planningRow(2).getByRole('textbox').value,'43');
  await screen.findAllByText(/موجودی فیزیکی کمتر از مقدار پیشنهادی/);
  assert.equal(fixture.calls.length,0);
  fireEvent.click(reviewPlan());
  const review=screen.getByRole('group',{name:'بازبینی برنامه‌ریزی اجرا'});
  assert.ok(within(review).getByText(/پیش‌نمایش ظرفیت پس از ایجاد/,{selector:'li:first-child'}));
  assert.ok(review.querySelector('[title="30.5"]'));
  assert.equal(fixture.calls.length,0);
  await act(async()=>fireEvent.click(confirmPlan()));
  await screen.findByText('برنامه اجرا با موفقیت ایجاد شد.');
  await screen.findByRole('button',{name:'بررسی ثبت مقصد'});
  assert.equal(fixture.calls.length,1);
  const {payload}=fixture.calls[0];
  assert.equal(payload.warehouseId,'central');
  assert.equal(payload.salesOrderId,'direct');
  assert.equal(payload.expectedVersion,'v1');
  assert.match(payload.requestKey,/^[0-9a-f-]{36}$/i);
  assert.deepEqual(payload.lines.map(({productOrSalesLineId,amount,uom})=>[productOrSalesLineId,amount,uom]),
    [['good-a','2.5','EA'],['good-b','43','EA']]);
  assert.equal(new Set(payload.lines.map(line=>line.lineId)).size,2);
  assert.ok(screen.getAllByTitle('30.5').length>=2);
  assert.equal(reviewPlan().disabled,true);
  fireEvent.click(screen.getByRole('button',{name:'بررسی ثبت مقصد'}));
  await screen.findByRole('button',{name:'اجرا FUL-1'});
  const destination=screen.getByRole('heading',{name:'ثبت مقصد تحویل'}).closest('.fulfillment-destination');
  await within(destination).findByText('SO-9');
  assert.equal(within(destination).queryByText('سفارش مشتری مبدأ'),null);
  assert.equal(screen.queryByRole('button',{name:'استفاده از مرجع جاری'}),null);
  assert.equal(screen.queryByLabelText(/^فرمان ·/),null);
  assert.equal(fixture.calls.length,1);
});
test('planning fails closed for warehouse scope, stale or inconsistent capacity, and tolerates unavailable stock',async()=>{
  for(const [options,message] of [
    [{foreignWarehouse:true},'خواندن فهرست در دسترس نیست.'],
    [{initialCapacity:'unavailable'},'اطلاعات معتبر ظرفیت در دسترس نیست.'],
    [{initialCapacity:'stale'},'نسخهٔ ظرفیت با نسخهٔ سفارش هم‌خوانی ندارد. دوباره بخوانید.'],
    [{initialCapacity:'inconsistent'},'داده‌های ظرفیت با اقلام تعهد سازگار نیست.']
  ]){
    const fixture=planningFixture(options);
    const view=await openPlanning(fixture.app);
    if(options.foreignWarehouse)fireEvent.click(screen.getByRole('button',{name:'انبار انتخاب کنید'}));
    if(options.foreignWarehouse)await screen.findByRole('alert');else await screen.findByText(message);
    assert.equal(reviewPlan().disabled,true);
    assert.equal(fixture.calls.length,0);
    view.unmount();
  }
  const fixture=planningFixture({inventory:false});
  await openPlanning(fixture.app);await choosePlanningWarehouse();
  await screen.findAllByText('اطلاعات موجودی و رزرو این کالا در دسترس نیست.');
  enterPlanQuantity(1,'1');
  assert.equal(reviewPlan().disabled,false);
});
test('planning invalidates changed evidence and preserves unsaved input after server concurrency failures',async()=>{
  const fixture=planningFixture();
  await openPlanning(fixture.app);await choosePlanningWarehouse();
  enterPlanQuantity(1,'20');
  fireEvent.click(reviewPlan());
  Object.assign(fixture.state.a,{openAllocated:'20',unallocated:'23'});
  await act(async()=>fireEvent.click(confirmPlan()));
  await screen.findByText(/ظرفیت یا نسخهٔ سفارش تغییر کرده/);
  await waitForUi(()=>assert.equal(reviewPlan().disabled,false));
  assert.equal(fixture.calls.length,0);
  assert.equal(planningRow(1).getByRole('textbox').value,'20');
  for(const code of ['StaleConflict','BusinessPrecondition']){
    fixture.state.failure=code;
    fireEvent.click(reviewPlan());
    await act(async()=>fireEvent.click(confirmPlan()));
    await screen.findByText(/ثبت انجام نشد/);
    await waitForUi(()=>assert.equal(reviewPlan().disabled,false));
    assert.equal(screen.queryByRole('button',{name:'تأیید و ایجاد برنامه اجرا'}),null);
    assert.equal(planningRow(1).getByRole('textbox').value,'20');
  }
  assert.deepEqual(fixture.calls.map(call=>call.payload.expectedVersion),['v1','v2']);
  assert.notEqual(fixture.calls[0].payload.requestKey,fixture.calls[1].payload.requestKey);
});
test('planning recovers the original key and line identities and shows current fulfillment state after reload',async()=>{
  const fixture=planningFixture();
  fixture.state.failure='UnknownOutcome';
  const view=await openPlanning(fixture.app);await choosePlanningWarehouse();
  enterPlanQuantity(1,'0.0000000000000000000000000001');
  fireEvent.click(reviewPlan());
  await act(async()=>fireEvent.click(confirmPlan()));
  await screen.findByRole('button',{name:'بازیابی نتیجهٔ برنامه‌ریزی اجرا'});
  assert.equal(reviewPlan().disabled,true);
  const [submitted]=fixture.calls;
  view.unmount();
  fixture.state.current={...fixture.state.current,state:'Cancelled',version:'f2',warehouseId:'branch'};
  render(fixture.app);
  fireEvent.click(await screen.findByRole('button',{name:'انتخاب برای بازیابی'}));
  const recover=await screen.findByRole('button',{name:'بازیابی نتیجهٔ برنامه‌ریزی اجرا'});
  fixture.state.wrongRecoveryLine=true;
  await act(async()=>fireEvent.click(recover));
  await screen.findByText(/نتیجهٔ درخواست هنوز تأیید نشده است/);
  assert.equal(reviewPlan().disabled,true);
  assert.equal(localStorage.length,1);
  fixture.state.wrongRecoveryLine=false;
  const retry=await screen.findByRole('button',{name:'بازیابی نتیجهٔ برنامه‌ریزی اجرا'});
  await act(async()=>fireEvent.click(retry));
  await screen.findByText('برنامه اجرا با موفقیت ایجاد شد.');
  await screen.findByText('لغوشده',{selector:'.fulfillment-planning .journey-result dd'});
  await screen.findByText('انبار شعبه',{selector:'.fulfillment-planning .journey-result dd'});
  assert.equal(screen.queryByRole('button',{name:'بررسی ثبت مقصد'}),null);
  assert.deepEqual(fixture.calls[1].payload,{idempotencyKey:submitted.payload.requestKey});
  assert.deepEqual(fixture.calls[2],fixture.calls[1]);
  assert.equal(fixture.calls.length,3);
  assert.equal(localStorage.length,0);
});
test('planning keeps the confirmed original result when the capacity refresh fails',async()=>{
  const fixture=planningFixture();
  fixture.state.failure='SupplementaryReadUnavailable';
  await openPlanning(fixture.app);await choosePlanningWarehouse();
  enterPlanQuantity(1,'2.5');
  fireEvent.click(reviewPlan());
  await act(async()=>fireEvent.click(confirmPlan()));
  await screen.findByText('برنامه اجرا با موفقیت ایجاد شد.');
  await screen.findByText('اطلاعات معتبر ظرفیت در دسترس نیست.');
  assert.ok(screen.getByText('FUL-1',{selector:'.fulfillment-planning .journey-result bdi'}));
  assert.equal(screen.queryByRole('button',{name:'بازیابی نتیجهٔ برنامه‌ریزی اجرا'}),null);
  assert.equal(localStorage.length,0);
  assert.equal(fixture.calls.length,1);
});
test('a pending planning retry after reload requires confirmation and uses exactly the saved request',async()=>{
  const fixture=planningFixture();
  fixture.state.failure='DropBeforeCommit';
  const view=await openPlanning(fixture.app);await choosePlanningWarehouse();
  enterPlanQuantity(1,'12.50');
  fireEvent.click(reviewPlan());
  await act(async()=>fireEvent.click(confirmPlan()));
  await screen.findByText(/نتیجهٔ ثبت نامشخص است/);
  view.unmount();
  render(fixture.app);
  fireEvent.click(await screen.findByRole('button',{name:'انتخاب برای بازیابی'}));
  const recover=async()=>{
    const button=await screen.findByRole('button',{name:'بازیابی نتیجهٔ برنامه‌ریزی اجرا'});
    await act(async()=>fireEvent.click(button));
  };
  fixture.state.recoveryCode='RecoveryUnavailable';
  await recover();
  await screen.findByText(/بررسی نتیجه در حال حاضر در دسترس نیست/);
  assert.equal(screen.queryByRole('button',{name:'بازبینی ارسال دوبارهٔ همان درخواست'}),null);
  assert.equal(localStorage.length,1);
  fixture.state.recoveryCode='InProgress';
  await recover();
  await screen.findByText(/درخواست در حال بررسی است/);
  assert.equal(localStorage.length,1);
  fixture.state.recoveryCode='';
  await recover();
  const retry=await screen.findByRole('button',{name:'بازبینی ارسال دوبارهٔ همان درخواست'});
  await act(async()=>fireEvent.click(retry));
  const confirmation=await screen.findByRole('button',{name:'تأیید ارسال دوبارهٔ همان درخواست'});
  const before=fixture.calls.length;
  assert.equal(fixture.calls.filter(call=>call.path.endsWith('/fulfillments')).length,1);
  fixture.state.failure='';
  await act(async()=>fireEvent.click(confirmation));
  await screen.findByText('برنامه اجرا با موفقیت ایجاد شد.');
  assert.equal(fixture.calls.length,before+1);
  assert.deepEqual(fixture.calls.at(-1),fixture.calls[0]);
  assert.equal(localStorage.length,0);
});
test('a legacy pending entry is closed by the server before new planning can be reviewed',async()=>{
  const fixture=planningFixture();
  fixture.state.failure='DropBeforeCommit';
  const view=await openPlanning(fixture.app);await choosePlanningWarehouse();
  enterPlanQuantity(1,'12');
  fireEvent.click(reviewPlan());
  await act(async()=>fireEvent.click(confirmPlan()));
  await screen.findByText(/نتیجهٔ ثبت نامشخص است/);
  view.unmount();
  const key=localStorage.key(0);
  const legacy=JSON.parse(localStorage.getItem(key));
  delete legacy.planRequest;
  localStorage.setItem(key,JSON.stringify(legacy));
  render(fixture.app);
  fireEvent.click(await screen.findByRole('button',{name:'انتخاب برای بازیابی'}));
  const recover=await screen.findByRole('button',{name:'بازیابی نتیجهٔ برنامه‌ریزی اجرا'});
  await act(async()=>fireEvent.click(recover));
  assert.equal(screen.queryByRole('button',{name:'بازبینی ارسال دوبارهٔ همان درخواست'}),null);
  fireEvent.click(await screen.findByRole('button',{name:'بستن درخواست قبلی و بررسی ظرفیت جاری'}));
  const confirmation=await screen.findByRole('button',{name:'تأیید بستن درخواست قبلی'});
  assert.equal(localStorage.length,1);
  assert.equal(fixture.calls.length,2);
  await act(async()=>fireEvent.click(confirmation));
  await screen.findByText(/برنامه‌ای با درخواست قبلی ثبت نشد/);
  assert.equal(localStorage.length,0);
  assert.equal(fixture.calls.length,3);
  assert.match(fixture.calls.at(-1).path,/close-unused-fulfillment-key$/);
  assert.deepEqual(fixture.calls.at(-1).payload,{idempotencyKey:legacy.key});
  assert.equal(screen.queryByText('برنامه اجرا با موفقیت ایجاد شد.'),null);
});
const destinationValues={context:'دفتر مشتری',locality:'تهران',fullAddress:'خیابان اصلی\nپلاک ۱۰'};
function destinationFixture(){
  const calls=[];
  const state={version:'destination-v1',fulfillmentState:'Planned',destination:null,nextError:null,loseResponse:false,dropBeforeSave:false,
    saved:null,foreign:false,unavailable:false};
  const order=commitmentOrder('sales-v1',[commitmentLine('good-line','50')],'Committed');
  const option=(id,number)=>({reference:ref('Fulfillment',id),displayName:number});
  const fixture=customerOrderFixture(['destination','depart'],(path,init)=>{
    const url=new URL(path,'http://fixture');
    if(url.pathname==='/candidate/checkpoint/destination-fulfillments'){
      const search=url.searchParams.get('q');
      if(search)return Response.json({items:search==='FUL-2'?[option('selected','FUL-2')]:[],nextCursor:null});
      return Response.json(url.searchParams.has('cursor')?{items:[option('selected','FUL-2')],nextCursor:null}
        :{items:[option('other','FUL-1')],nextCursor:'FUL-1'});
    }
    if(url.pathname==='/candidate/sales-orders/commit-order')return Response.json(order);
    if(url.pathname==='/candidate/customer-orders/co')return Response.json(acceptanceOrder('co','co-v','Accepted'));
    if(url.pathname==='/candidate/reference/warehouses/central')return Response.json({reference:ref('Warehouse','central'),displayName:'انبار مرکزی'});
    if(path.endsWith('/destination-workspace')){
      calls.push({path,method:init.method});
      if(state.unavailable)return Response.json({code:'TechnicalFailure'},{status:503});
      const id=url.pathname.includes('/selected/')?'selected':'other';
      return Response.json({reference:{...ref('Fulfillment',id),companyId:state.foreign?'foreign':'c'},number:id==='selected'?'FUL-2':'FUL-1',
        version:state.version,state:state.fulfillmentState,salesOrderId:'commit-order',warehouseId:'central',recordedAt:state.destination?acceptanceDate:null,
        destinationStatus:state.destination?'Recorded':'Missing',destination:state.destination,canEdit:state.fulfillmentState==='Planned',
        canReviewDeparture:!!state.destination,lines:[{id:'allocated-id',salesOrderLineId:'good-line',amount:'50',uom:'EA'}]});
    }
    if(!path.endsWith('/destination-correlated') && !path.endsWith('/recover-destination-key'))return;
    const payload=JSON.parse(init.body);
    calls.push({path,method:init.method,payload});
    if(path.endsWith('/recover-destination-key')){
      return state.saved?.key===payload.idempotencyKey?Response.json({...state.saved.outcome,replayed:true})
        :Response.json({code:'UnknownOutcome'},{status:503});
    }
    if(state.dropBeforeSave)throw Error('response lost before commit');
    if(state.nextError){
      const [code,status]=state.nextError;state.nextError=null;
      if(code==='StaleConflict')state.version='later';
      return Response.json({code},{status});
    }
    const base64=value=>Buffer.from(JSON.stringify(value),'utf8').toString('base64');
    state.destination={context:payload.context,locality:payload.locality,fullAddress:payload.fullAddress};
    state.version+='-next';
    const outcome={id:'selected',number:'FUL-2',actorId:'a',expectedVersion:payload.expectedVersion,version:state.version,replayed:false,recordedAt:acceptanceDate,
      destination:{contextBase64:base64({Schema:1,Context:payload.context}),addressBase64:base64({Schema:1,Locality:payload.locality,FullAddress:payload.fullAddress})}};
    state.saved={key:payload.idempotencyKey,outcome};
    if(state.loseResponse)throw Error('response lost');
    return Response.json(outcome);
  });
  return {state,calls,app:React.createElement(App,{orderReads:{async customer(){throw Error();},async sales(){throw Error();},commandTransport:fixture}})};
}
async function selectDestination(app,{search=false}={}){
  const rendered=render(app);journey();action('destination');
  fireEvent.click(await screen.findByRole('button',{name:'اجرا انتخاب کنید'}));
  if(search)fireEvent.change(screen.getByRole('combobox',{name:'جست‌وجو با شمارهٔ اجرا'}),{target:{value:'FUL-2'}});
  else{
    await screen.findByRole('option',{name:'FUL-1'});
    fireEvent.click(screen.getByRole('button',{name:'صفحهٔ بعد'}));
  }
  await screen.findByRole('option',{name:'FUL-2'});
  const input=screen.getByRole('combobox',{name:'جست‌وجو با شمارهٔ اجرا'});
  fireEvent.keyDown(input,{key:'ArrowDown'});fireEvent.keyDown(input,{key:'Enter'});
  return rendered;
}
function enterDestination(address=destinationValues){
  fireEvent.change(screen.getByRole('textbox',{name:'عنوان یا مشخصات مقصد'}),{target:{value:address.context}});
  fireEvent.change(screen.getByRole('textbox',{name:'شهر یا محدودهٔ مقصد'}),{target:{value:address.locality}});
  fireEvent.change(screen.getByRole('textbox',{name:'نشانی کامل مقصد'}),{target:{value:address.fullAddress}});
}
const destinationReview=async()=>{
  const button=await screen.findByRole('button',{name:'بازبینی مقصد تحویل'});
  await act(async()=>fireEvent.click(button));
};
const destinationPosts=fixture=>fixture.calls.filter(call=>call.method==='POST');
test('destination shows business facts, requires review and records once before refreshing current facts',async()=>{
  const fixture=destinationFixture();
  await selectDestination(fixture.app);
  await screen.findByText('کالای نمونه',{selector:'td'});
  for(const reference of ['CO-1','SO-8','FUL-2','انبار مرکزی','شرکت نمونه','عدد'])assert.ok(screen.getAllByText(reference).length);
  assert.equal(Boolean(screen.queryByText('selected',{exact:true})),false);
  assert.equal(Boolean(screen.queryByText('allocated-id',{exact:true})),false);
  assert.equal(screen.queryByLabelText(/^فرمان ·/),null);
  assert.equal(screen.getByRole('textbox',{name:'نشانی کامل مقصد'}).tagName,'TEXTAREA');
  await destinationReview();
  assert.ok(screen.getByText(/هر سه بخش مقصد لازم است/));
  assert.equal(destinationPosts(fixture).length,0);
  enterDestination();
  await destinationReview();
  assert.equal(destinationPosts(fixture).length,0);
  fireEvent.click(screen.getByRole('button',{name:'بازگشت به ویرایش'}));
  await destinationReview();
  const confirm=screen.getByRole('button',{name:'تأیید و ثبت مقصد'});
  await act(async()=>{fireEvent.click(confirm);fireEvent.click(confirm);});
  await screen.findByText('مقصد تحویل با موفقیت ثبت شد.');
  await screen.findByRole('heading',{name:'ویرایش مقصد تحویل'});
  assert.equal(screen.getByRole('textbox',{name:'نشانی کامل مقصد'}).value,destinationValues.fullAddress);
  assert.ok(screen.getByRole('button',{name:'بررسی خروج فیزیکی کالا'}));
  assert.equal(destinationPosts(fixture).length,1);
  assert.equal(destinationPosts(fixture)[0].payload.expectedVersion,'destination-v1');
  assert.equal(fixture.calls.at(-1).method,'GET');
  assert.equal(localStorage.length,0);
  fireEvent.click(screen.getByRole('button',{name:'بررسی خروج فیزیکی کالا'}));
  assert.equal(screen.getByLabelText('انتخاب اقدام').value,'depart');
  assert.equal(destinationPosts(fixture).length,1);
});
test('destination loads an existing snapshot, edits it, and becomes read-only after departure',async()=>{
  const fixture=destinationFixture();fixture.state.destination=destinationValues;
  await selectDestination(fixture.app,{search:true});
  await screen.findByRole('heading',{name:'ویرایش مقصد تحویل'});
  assert.equal(screen.getByRole('textbox',{name:'نشانی کامل مقصد'}).value,destinationValues.fullAddress);
  const edit={...destinationValues,fullAddress:'خیابان دوم، پلاک ۲۰'};
  enterDestination(edit);
  await destinationReview();
  await act(async()=>fireEvent.click(screen.getByRole('button',{name:'تأیید و ذخیرهٔ ویرایش مقصد'})));
  await screen.findByText('مقصد تحویل با موفقیت ثبت شد.');
  assert.deepEqual(fixture.state.destination,edit);
  fixture.state.version='protected-v';fixture.state.fulfillmentState='InProgress';
  fireEvent.click(screen.getByRole('button',{name:'خواندن دوبارهٔ اجرا و شرایط ثبت'}));
  await screen.findByText(/ویرایش مقصد برای این وضعیت اجرا در دسترس نیست/);
  assert.equal(screen.queryByRole('textbox',{name:'نشانی کامل مقصد'}),null);
  assert.equal(destinationPosts(fixture).length,1);
  fireEvent.click(screen.getByRole('button',{name:'پاک کردن اجرا'}));
  assert.ok(screen.getByRole('button',{name:'اجرا انتخاب کنید'}));
  assert.equal(Boolean(screen.queryByRole('table',{name:'اقلام اجرا'})),false);
});
test('destination confirms a lost response by the same key after reload even when the supplementary read is unavailable',async()=>{
  const fixture=destinationFixture();
  fixture.state.loseResponse=true;
  const rendered=await selectDestination(fixture.app);
  await screen.findByRole('textbox',{name:'نشانی کامل مقصد'});enterDestination();
  await destinationReview();await act(async()=>fireEvent.click(screen.getByRole('button',{name:'تأیید و ثبت مقصد'})));
  await screen.findByText(/نتیجهٔ ثبت مقصد مشخص نیست/);
  const key=destinationPosts(fixture)[0].payload.idempotencyKey;
  assert.equal(localStorage.length,1);
  assert.equal(localStorage.getItem(localStorage.key(0)).includes(destinationValues.context),false);
  rendered.unmount();fixture.state.unavailable=true;
  render(fixture.app);fireEvent.click(await screen.findByRole('button',{name:'انتخاب برای بازیابی'}));
  const recover=await screen.findByRole('button',{name:'بازیابی نتیجهٔ ثبت مقصد'});
  await act(async()=>fireEvent.click(recover));
  await screen.findByText('مقصد تحویل با موفقیت ثبت شد.');
  assert.deepEqual(destinationPosts(fixture)[1].payload,{idempotencyKey:key});
  assert.equal(localStorage.length,0);
  assert.equal(screen.queryByRole('button',{name:'بررسی خروج فیزیکی کالا'}),null);
});
test('7-A destination recovery follows its selected fulfillment and retains the original registry entry',async()=>{
  const fixture=destinationFixture();fixture.state.dropBeforeSave=true;
  await selectDestination(fixture.app,{search:true});
  await screen.findByRole('textbox',{name:'نشانی کامل مقصد'});enterDestination();
  await destinationReview();await act(async()=>fireEvent.click(screen.getByRole('button',{name:'تأیید و ثبت مقصد'})));
  await screen.findByRole('button',{name:'بازیابی نتیجهٔ ثبت مقصد'});
  const key=destinationPosts(fixture)[0].payload.idempotencyKey;
  fireEvent.click(await screen.findByRole('button',{name:'اجرا FUL-2'}));
  fireEvent.click(await screen.findByRole('option',{name:'FUL-1'}));
  await screen.findByRole('textbox',{name:'نشانی کامل مقصد'});
  assert.equal(screen.queryByRole('button',{name:'بازیابی نتیجهٔ ثبت مقصد'}),null);
  assert.ok([...Object.values(localStorage)].map(JSON.parse).some(x=>x.key===key));
  fireEvent.click(screen.getByRole('button',{name:'اجرا FUL-1'}));
  fireEvent.change(screen.getByRole('combobox',{name:'جست‌وجو با شمارهٔ اجرا'}),{target:{value:'FUL-2'}});
  fireEvent.click(await screen.findByRole('option',{name:'FUL-2'}));
  await act(async()=>fireEvent.click(await screen.findByRole('button',{name:'بازیابی نتیجهٔ ثبت مقصد'})));
  assert.match(destinationPosts(fixture).at(-1).path,/fulfillments\/selected\/recover-destination-key$/);
  assert.deepEqual(destinationPosts(fixture).at(-1).payload,{idempotencyKey:key});
  assert.ok([...Object.values(localStorage)].map(JSON.parse).some(x=>x.key===key));
});
test('destination rejects foreign read material and refreshes after stale or denied submissions',async()=>{
  const fixture=destinationFixture();fixture.state.foreign=true;
  await selectDestination(fixture.app);
  await screen.findByText('جزئیات اجرا قابل تأیید نیست.');
  assert.equal(screen.queryByRole('textbox',{name:'نشانی کامل مقصد'}),null);
  fixture.state.foreign=false;
  fireEvent.click(screen.getByRole('button',{name:'خواندن دوبارهٔ اجرا و شرایط ثبت'}));
  await screen.findByRole('textbox',{name:'نشانی کامل مقصد'});enterDestination();
  for(const [code,status] of [['StaleConflict',409],['Unauthorized',403]]){
    fixture.state.nextError=[code,status];
    await destinationReview();await act(async()=>fireEvent.click(screen.getByRole('button',{name:'تأیید و ثبت مقصد'})));
    await screen.findByText(code==='StaleConflict'?/نسخهٔ اجرا تغییر کرده است/:/مجوز ثبت مقصد تأیید نشد/);
    assert.equal(localStorage.length,0);
    await screen.findByRole('textbox',{name:'نشانی کامل مقصد'});
  }
  assert.deepEqual(destinationPosts(fixture).map(call=>call.payload.expectedVersion),['destination-v1','later']);
  assert.equal(fixture.state.destination,null);
});
test('destination retry after reload only submits the original key, version and exact address after confirmation',async()=>{
  const fixture=destinationFixture();fixture.state.dropBeforeSave=true;
  const rendered=await selectDestination(fixture.app);
  await screen.findByRole('textbox',{name:'نشانی کامل مقصد'});enterDestination();
  await destinationReview();await act(async()=>fireEvent.click(screen.getByRole('button',{name:'تأیید و ثبت مقصد'})));
  await screen.findByText(/نتیجهٔ ثبت مقصد مشخص نیست/);
  const original=destinationPosts(fixture)[0].payload;
  rendered.unmount();render(fixture.app);
  fireEvent.click(await screen.findByRole('button',{name:'انتخاب برای بازیابی'}));
  const recover=await screen.findByRole('button',{name:'بازیابی نتیجهٔ ثبت مقصد'});
  await act(async()=>fireEvent.click(recover));
  fireEvent.click(await screen.findByRole('button',{name:'بازبینی ارسال دوبارهٔ همان درخواست'}));
  await screen.findByRole('textbox',{name:'نشانی کامل مقصد'});
  enterDestination({...destinationValues,locality:'اصفهان'});
  const reviewAgain=async()=>await act(async()=>fireEvent.click(screen.getByRole('button',{name:'بازبینی ارسال دوباره',exact:true})));
  await reviewAgain();
  await screen.findByText(/باید عیناً با درخواست قبلی یکسان باشند/);
  assert.equal(destinationPosts(fixture).length,2);
  enterDestination();await reviewAgain();
  assert.equal(destinationPosts(fixture).length,2);
  fixture.state.dropBeforeSave=false;
  await act(async()=>fireEvent.click(screen.getByRole('button',{name:'تأیید ارسال دوبارهٔ همان درخواست'})));
  await screen.findByText('مقصد تحویل با موفقیت ثبت شد.');
  assert.deepEqual(destinationPosts(fixture)[2].payload,original);
  assert.equal(localStorage.length,0);
});
async function findCommitOrder(){
  fireEvent.click(await screen.findByRole('button',{name:'سفارش فروش انتخاب کنید'}));
  fireEvent.change(screen.getByRole('combobox',{name:'جست‌وجو با شمارهٔ کامل سفارش فروش'}),{target:{value:'SO-8'}});
  fireEvent.click(await screen.findByRole('option',{name:'SO-8'}));
}
test('commitment displays current provenance, financial and approval blockers, then requires review of complete material',async()=>{
  let version='v1',state='Draft',relationshipActive=false,approval='Missing',allowed=false;
  let lines=[];
  const posts=[];
  const transport=async(path,init)=>{
    if(path==='/candidate/checkpoint/capabilities')return Response.json({companyId:'c',actorId:'a',actions:['price','plan','workflow-applicability',...(allowed?['commit']:[])]});
    return customerOrderFixture([],p=>{
      if(init.method==='POST')posts.push([p,JSON.parse(init.body)]);
      if(p.startsWith('/candidate/sales-orders/by-number?') || p==='/candidate/sales-orders/commit-order')return Response.json(commitmentOrder(version,lines,state));
      if(p.endsWith('/relationships/relationship/lifecycle'))return Response.json({displayName:'شرکت نمونه',relationship:{id:'relationship',companyId:'c',state:relationshipActive?'Active':'Inactive'}});
      if(p.endsWith('/commitment-readiness'))return Response.json({companyId:'c',version,readiness:{action:'SalesCommitment',objectType:'SalesOrder',
        objectId:'commit-order',state:'Unknown',asOf:acceptanceDate,blockers:[{code:'AdditionalValidationRequired',correction:'ReviewActionPrerequisites'}]}});
      if(p.endsWith('/applicability/SAL-10/commit-order'))return Response.json({value:{action:'SAL-10',target:'commit-order',version,
        state:approval,eligible:approval==='Satisfied',prerequisites:[{prerequisite:'بررسی مالی',state:approval}]}});
      if(p.endsWith('/commit')){state='Committed';version='v3';return Response.json(commitReply(lines,version));}
    })(path,init);
  };
  const app=React.createElement(App,{orderReads:{async customer(){throw Error();},async sales(){throw Error();},commandTransport:transport}});
  const view=render(app);journey();action('commit');await findCommitOrder();
  await screen.findByText('رابطهٔ مشتری غیرفعال است.');
  assert.ok(screen.getByText('سفارش فروش هیچ قلمی ندارد.',{selector:'li'}));
  assert.ok(screen.getByText('مجوز اقدام ثبت تعهد در دسترس نیست.'));
  assert.ok(await screen.findByText('تأیید ثبت نشده است.',{selector:'p'}));
  assert.equal(reviewCommitment().disabled,true);
  assert.equal(posts.length,0);
  allowed=true;version='v2';
  lines=[commitmentLine('a','500000000'),commitmentLine('b',null),commitmentLine('c','1','EUR')];
  view.unmount();render(app);journey();action('commit');await findCommitOrder();
  await screen.findByText('این پیش‌نویس قدیمی دارای اقلام بدون قیمت ثبت‌شده است؛ تعیین تکلیف آن برای ثبت تعهد لازم است.');
  assert.ok(screen.getByText('ثبت تعهد به یک ارز مشترک برای همهٔ اقلام نیاز دارد.'));
  assert.equal(screen.queryByText('مبلغ کل محاسبه‌شدهٔ سفارش'),null);
  assert.equal(reviewCommitment().disabled,true);
  assert.equal(screen.queryByRole('button',{name:'رفتن به قیمت‌گذاری این سفارش'}),null);
  relationshipActive=true;approval='Satisfied';lines=[commitmentLine('a','500000000'),commitmentLine('b','-0.125')];
  fireEvent.click(screen.getByRole('button',{name:'خواندن دوبارهٔ سفارش و شرایط تعهد'}));
  const {waitFor}=await import('@testing-library/react');
  await waitFor(()=>assert.equal(reviewCommitment().disabled,false));
  const finance=screen.getByRole('region',{name:'اقلام و اطلاعات مالی سفارش'});
  assert.equal(within(finance).getAllByRole('row').length,3);
  assert.ok(finance.querySelector('[title="24999999993.75"]'));
  assert.ok(screen.getByText('CO-1'));
  for(const name of ['فرمان · شناسهٔ سفارش فروش','فرمان · نسخهٔ مورد انتظار','فرمان · کلید فرمان'])
    assert.equal(screen.queryByLabelText(name),null);
  fireEvent.click(reviewCommitment());
  const review=screen.getByRole('group',{name:'بازبینی و تأیید اقدام'});
  assert.ok(review.querySelector('[title="25000000000"]'));
  assert.equal(posts.length,0);
  await act(async()=>fireEvent.click(within(review).getByRole('button',{name:'تأیید و ثبت تعهد فروش'})));
  await screen.findByText('تعهد فروش با موفقیت ثبت شد.');
  assert.equal(posts.length,1);assert.equal(posts[0][0],'/candidate/checkpoint/sales-orders/commit-order/commit');
  assert.deepEqual(Object.keys(posts[0][1]).sort(),['expectedVersion','idempotencyKey']);
  assert.equal(posts[0][1].expectedVersion,'v2');assert.match(posts[0][1].idempotencyKey,/^[0-9a-f-]{36}$/i);
  assert.ok(await screen.findByRole('button',{name:'بررسی برنامه‌ریزی اجرا'}));
  assert.ok(screen.getByText('اقلام ثبت‌شده در سابقهٔ تعهد'));
  assert.ok(screen.getByText('snapshot-party'));
  assert.equal(screen.queryByRole('button',{name:'بازبینی ثبت تعهد فروش'}),null);
  fireEvent.click(screen.getByRole('button',{name:'بررسی برنامه‌ریزی اجرا'}));
  assert.ok(await screen.findByRole('button',{name:'سفارش فروش SO-8'}));
  assert.ok(await within(screen.getByRole('region',{name:'سفارش مورد بررسی برای برنامه‌ریزی'})).findByText('CO-1'));
  assert.equal(screen.queryByRole('button',{name:'استفاده از مرجع جاری'}),null);
});
test('commitment refreshes on stale conflict and restores the original request and snapshot after an uncertain result',async()=>{
  let version='old',state='Draft';const posts=[];
  const lines=[commitmentLine('a','3')];
  const commandTransport=customerOrderFixture(['commit','plan'],(path,init)=>{
    if(path.startsWith('/candidate/sales-orders/by-number?') || path==='/candidate/sales-orders/commit-order')return Response.json(commitmentOrder(version,lines,state));
    if(path.endsWith('/commit')){
      posts.push(JSON.parse(init.body));
      if(version==='old'){version='new';return Response.json({code:'StaleConflict'},{status:409});}
      return Response.json({code:'UnknownOutcome'},{status:503});
    }
    if(path.endsWith('/recover-commit')){
      const request=JSON.parse(init.body);assert.deepEqual(request,posts[1]);posts.push(request);
      state='Cancelled';version='later-version';return Response.json(commitReply(lines,'historic-version',true));
    }
  });
  const app=React.createElement(App,{orderReads:{async customer(){throw Error();},async sales(){throw Error();},commandTransport}});
  const view=render(app);journey();action('commit');await findCommitOrder();
  await screen.findByText('بررسی آمادگی تعهد در دسترس نیست.');
  assert.ok(screen.getByText('وضعیت پیش‌نیازهای تأیید در دسترس نیست.'));
  await submitAction('ثبت تعهد فروش');
  await screen.findByText(/اطلاعات و شرایط تازه را بازبینی/);
  assert.equal(posts.length,1);
  await screen.findByText('بررسی آمادگی تعهد در دسترس نیست.');
  await submitAction('ثبت تعهد فروش');
  assert.equal(posts[1].expectedVersion,'new');assert.notEqual(posts[0].idempotencyKey,posts[1].idempotencyKey);
  await screen.findByRole('button',{name:'بازیابی نتیجهٔ تعهد فروش'});
  view.unmount();render(app);journey();
  const recover=await screen.findByRole('button',{name:'بازیابی نتیجهٔ تعهد فروش'});
  await act(async()=>fireEvent.click(recover));
  const result=(await screen.findByText('تعهد فروش با موفقیت ثبت شد.')).closest('.journey-result');
  assert.ok(await within(result).findByText('لغوشده'));
  assert.ok(within(result).getByText('متعهدشده'));
  assert.equal(screen.queryByRole('button',{name:'بررسی برنامه‌ریزی اجرا'}),null);
  assert.equal(posts.length,3);
});
test('historical pending price recovery uses its original key without a price mutation',async()=>{
  const {registerPending}=await import('../.test-build/PendingOperationRegistryV2.mjs');
  const amount='-0.125',currency='IRR',target='pricing',expectedVersion='old',line='sell-line';
  const contextIdentity=Buffer.from(await crypto.subtle.digest('SHA-256',new TextEncoder().encode(JSON.stringify([target,expectedVersion,line,amount,currency])))).toString('hex');
  registerPending({companyId:'c',actorId:'a',operation:'SalesPrice',target,key:'old-key',expectedVersion,contextIdentity,submittedAt:acceptanceDate});
  let recovered=0;let mutated=0;
  const transport=customerOrderFixture(['commit'],(path,init)=>{
    if(path.endsWith('/line-price-correlated')){mutated++;throw Error('unexpected');}
    if(path.endsWith('/recover-line-price-key')){recovered++;assert.deepEqual(JSON.parse(init.body),{idempotencyKey:'old-key'});return Response.json({id:target,version:'saved',actorId:'a',replayed:true,originalRequest:{schema:1,id:target,version:expectedVersion,line,amount,currency}});}
    if(path==='/candidate/sales-orders/pricing')return Response.json({ref:ref('SalesOrder',target),version:'saved',facts:{businessNumber:'SO-8',state:'Draft',relationship:ref('CustomerRelationship','relationship'),lines:[{lineId:line,productId:'product',quantity:{amount:'2.5',uom:'EA'},price:{amount,currency}}]}});
  });
  render(React.createElement(App,{orderReads:{async customer(){throw Error();},async sales(){throw Error();},commandTransport:transport}}));
  journey();
  const recovery=await screen.findByRole('button',{name:'بازیابی قیمت'});
  await act(async()=>fireEvent.click(recovery));
  await screen.findByText('نتیجهٔ ثبت قبلی قیمت بازیابی شد.');
  assert.deepEqual([mutated,recovered],[0,1]);
});
test('commercial price workspace does not appear for an operations-only actor',()=>{
  render(React.createElement(App,{orderReads:{capabilities:['plan','visibility-operations-attention'],async customer(){throw Error();},async sales(){throw Error();}}}));
  assert.equal(screen.queryByRole('button',{name:'اطلاعات پایه کالا'}),null);
});
function successfulDeliveryFixture() {
  const choice={reference:ref('Fulfillment','delivery-target'),displayName:'FUL-000001'};
  const base='/candidate/checkpoint/fulfillments/delivery-target';
  const status={blockers:[],lose:'',receipt:null,original:null,version:'delivery-v1',closed:false};
  const calls=[];
  const documents=[];
  const workspace=preview=> {
    const recorded=!!status.receipt;
    return {reference:choice.reference,number:choice.displayName,version:status.version,state:recorded?'Completed':'InProgress',
      salesOrder:ref('SalesOrder','delivery-sales'),salesOrderNumber:'SO-000001',hasOrigin:true,originNumber:'CO-000001',
      customerName:'شرکت فناوری آریا',warehouseName:'انبار مرکزی',destinationStatus:'Recorded',destination:destinationValues,
      recordedAt:acceptanceDate,protectedDestination:true,blockers:recorded?['AlreadyDelivered','NotInProgress']:status.blockers,
      prediction:preview?{state:'Completed',documentCount:1}:null,
      lines:[{id:'allocated-id',productId:'product',productName:'Lenovo laptop',uom:'EA',allocated:'50',departed:'50',undeparted:'0',
        delivered:recorded?'50':'0',fulfilled:recorded?'50':'0',remainingCommitment:recorded?'0':'50',
        predictedFulfilled:preview?'50':null,predictedRemaining:preview?'0':null}],
      outcome:recorded?{delivery:ref('Delivery','delivery-fact'),document:ref('DeliveryDocument','doc'),documentNumber:'DOC-000001',
        receiver:status.original.receiver,occurredAt:status.original.occurredAt,actorId:'a'}:null};
  };
  const send=customerOrderFixture(['deliver','document-read'],(path,init)=>{
    if(path.startsWith('/candidate/checkpoint/delivery-fulfillments?'))return Response.json({items:[choice],nextCursor:null});
    if(path===base+'/delivery-workspace')return Response.json(workspace(false));
    if(!path.startsWith(base+'/'))return undefined;
    const body=JSON.parse(init.body);
    calls.push({path,body});
    if(path===base+'/delivery-review')return Response.json(workspace(true));
    if(path===base+'/delivery'){
      status.original=body;
      if(status.lose==='before'){status.lose='';return Response.json({code:'UnknownOutcome'},{status:503});}
      status.version='delivery-v2';
      status.receipt={deliveryId:'delivery-fact',documentId:'doc',number:'DOC-000001',version:status.version};
      return status.lose==='after'?Response.json({code:'UnknownOutcome'},{status:503}):Response.json(status.receipt);
    }
    if(status.receipt){
      const {expectedVersion,receiver,occurredAt}=status.original;
      return Response.json({...status.receipt,fulfillmentId:'delivery-target',actorId:'a',receiver,occurredAt,replayed:true,
        originalRequest:{fulfillment:'delivery-target',version:expectedVersion,receiver,occurrence:occurredAt}});
    }
    if(path===base+'/close-delivery-key')status.closed=true;
    return status.closed?Response.json({code:'NotApplied'}):Response.json({code:'UnknownOutcome'},{status:503});
  });
  const commands=new CheckpointHttpCommands(send,new Set(['deliver']));
  const mount=()=>render(React.createElement(App,{orderReads:{async customer(){throw Error('unexpected');},async sales(){throw Error('unexpected');},
    async document(id){documents.push(id);return {kind:'failure',code:'NotFound'};},commands,commandTransport:send}}));
  return {mount,status,calls,documents};
}
const deliveryReview=()=>screen.getByRole('button',{name:'بازبینی ثبت تحویل موفق'});
const confirmDelivery=()=>screen.getByRole('button',{name:'تأیید و ثبت تحویل موفق'});
const deliveryWrites=fixture=>fixture.calls.filter(x=>x.path.endsWith('/delivery'));
async function chooseDelivery(){
  journey();action('deliver');
  fireEvent.click(await screen.findByRole('button',{name:'اجرای مورد بررسی انتخاب کنید'}));
  fireEvent.click(await screen.findByRole('option',{name:'FUL-000001'}));
  await waitForUi(()=>assert.ok(screen.queryAllByText('Lenovo laptop').length));
}
async function reviewSuccessfulDelivery(){
  fireEvent.click(deliveryReview());
  await screen.findByRole('heading',{name:'پیش‌نمایش آثار ثبت تحویل موفق'});
}
test('delivery reviews without mutation, preserves edits and opens the returned document',async()=>{
  const fixture=successfulDeliveryFixture();fixture.mount();
  await chooseDelivery();
  const receiver=screen.getByLabelText('نام دریافت‌کننده کالا');
  assert.equal(receiver.value,'');
  assert.equal(deliveryReview().disabled,true);
  fireEvent.change(receiver,{target:{value:'   '}});
  assert.equal(deliveryReview().disabled,true);
  fireEvent.change(receiver,{target:{value:'دریافت‌کننده واقعی'}});
  const occurrenceField=screen.getByLabelText('تاریخ و ساعت وقوع تحویل');
  fireEvent.change(occurrenceField,{target:{value:'۱۵۰۰/۰۱/۰۱ — ۰۹:۳۰'}});
  assert.equal(deliveryReview().disabled,true);
  fireEvent.change(occurrenceField,{target:{value:'۱۴۰۴/۰۱/۰۱ — ۰۹:۳۰'}});
  await reviewSuccessfulDelivery();
  assert.equal(deliveryWrites(fixture).length,0);
  fireEvent.click(screen.getByRole('button',{name:'بازگشت به ویرایش'}));
  assert.equal(screen.getByLabelText('نام دریافت‌کننده کالا').value,'دریافت‌کننده واقعی');
  assert.equal(screen.getByLabelText('تاریخ و ساعت وقوع تحویل').value,'۱۴۰۴/۰۱/۰۱ — ۰۹:۳۰');
  fireEvent.change(screen.getByLabelText('تاریخ و ساعت وقوع تحویل'),{target:{value:'۱۴۰۴/۰۱/۰۱ — ۱۰:۳۰'}});
  await reviewSuccessfulDelivery();
  const confirm=confirmDelivery();
  fireEvent.click(confirm);fireEvent.click(confirm);
  await screen.findByRole('heading',{name:'تحویل موفق ثبت شد.'});
  assert.equal(deliveryWrites(fixture).length,1);
  assert.equal(deliveryWrites(fixture)[0].body.expectedVersion,'delivery-v1');
  assert.equal(deliveryWrites(fixture)[0].body.receiver,'دریافت‌کننده واقعی');
  assert.equal(deliveryWrites(fixture)[0].body.occurredAt,new Date(2025,2,21,10,30).toISOString());
  assert.ok(!screen.queryByLabelText('نام دریافت‌کننده کالا'));
  assert.deepEqual(fixture.documents,[]);
  fireEvent.click(screen.getByRole('button',{name:'مشاهده سند تحویل'}));
  assert.deepEqual(fixture.documents,['doc']);
  cleanup();fixture.mount();await chooseDelivery();
  assert.ok(screen.getByText('DOC-000001'));
  assert.ok(!screen.queryByRole('button',{name:'بازبینی ثبت تحویل موفق'}));
});
test('delivery recovers the original outcome across reload after a lost response',async()=>{
  const fixture=successfulDeliveryFixture();fixture.status.lose='after';fixture.mount();
  await chooseDelivery();
  fireEvent.change(screen.getByLabelText('نام دریافت‌کننده کالا'),{target:{value:'Actual receiver'}});
  await reviewSuccessfulDelivery();fireEvent.click(confirmDelivery());
  await screen.findByText('نتیجهٔ ثبت هنوز مشخص نیست. نتیجهٔ همان درخواست را بازیابی کنید.');
  cleanup();fixture.mount();journey();action('deliver');
  fireEvent.click(await screen.findByRole('button',{name:'بازیابی نتیجه ثبت تحویل موفق'}));
  await waitForUi(()=>assert.ok(!screen.queryByRole('button',{name:'بازیابی نتیجه ثبت تحویل موفق'})));
  assert.ok(await screen.findByText('DOC-000001'));
  const recovery=fixture.calls.find(x=>x.path.endsWith('/recover-delivery-key'));
  assert.equal(recovery.body.idempotencyKey,deliveryWrites(fixture)[0].body.idempotencyKey);
  assert.equal(deliveryWrites(fixture).length,1);
});
test('delivery holds submissions after an unknown lookup until explicit unused-key closure',async()=>{
  const fixture=successfulDeliveryFixture();fixture.status.lose='before';fixture.mount();
  await chooseDelivery();
  fireEvent.change(screen.getByLabelText('نام دریافت‌کننده کالا'),{target:{value:'Actual receiver'}});
  await reviewSuccessfulDelivery();fireEvent.click(confirmDelivery());
  await screen.findByText('نتیجهٔ ثبت هنوز مشخص نیست. نتیجهٔ همان درخواست را بازیابی کنید.');
  fireEvent.click(screen.getByRole('button',{name:'بازیابی نتیجه ثبت تحویل موفق'}));
  await waitForUi(()=>assert.equal(screen.getByRole('button',{name:'بررسی بستن درخواست تحویل'}).disabled,false));
  assert.equal(deliveryReview().disabled,true);
  fireEvent.click(screen.getByRole('button',{name:'بررسی بستن درخواست تحویل'}));
  assert.equal(fixture.status.closed,false);
  fireEvent.click(screen.getByRole('button',{name:'تأیید تعیین تکلیف درخواست تحویل'}));
  await screen.findByText('درخواست قبلی بدون ثبت تحویل بسته شد.');
  assert.equal(fixture.status.closed,true);
  assert.equal(deliveryWrites(fixture).length,1);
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
  const encode=value=>Buffer.from(JSON.stringify(value)).toString('base64');
  const value={document:ref('DeliveryDocument','doc'),businessNumber:'DOC-1',delivery:ref('Delivery','delivery'),fulfillment:ref('Fulfillment','fulfillment'),receiver:'receiver',actorId:'actor',occurredAt:'2026-01-01T00:00:00Z',destinationSnapshotBase64:encode({schema:1,context:encode({Schema:1,Context:'historical destination'}),address:encode({Schema:1,Locality:'city',FullAddress:'old address'})}),salesOrderNumber:'SO-1',customerOrderId:null,departures:[{id:'d1',lineId:'line',occurredAt:'2026-01-01T00:00:00Z',quantity:{amount:'20',uom:'EA'}},{id:'d2',lineId:'line',occurredAt:'2026-01-01T00:01:00Z',quantity:{amount:'30',uom:'EA'}}],lines:[{fulfillmentLineId:'line',salesOrderLineId:'sales-line',quantity:{amount:'50',uom:'EA'}}]};
  render(React.createElement(App,{orderReads:{companyId:'c',async customer(){throw Error('unexpected');},async sales(){throw Error('unexpected');},async document(){return {kind:'success',value};},async documentByNumber(number){return number==='DOC-1'?{kind:'success',value}:{kind:'failure',code:'Forbidden'};}}}));
  lookup();
  fireEvent.change(screen.getByLabelText('نوع مرجع'),{target:{value:'DeliveryDocument'}});
  fireEvent.change(screen.getByLabelText('شماره سند تحویل'),{target:{value:'DOC-1'}});fireEvent.click(screen.getByRole('button',{name:'جست‌وجوی سند تحویل'}));
  await screen.findByText('old address');assert.ok(screen.getByText('historical destination'));assert.ok(screen.getAllByText('receiver').length);assert.ok(screen.getByText('۵۰'));assert.ok(screen.getByText('۲۰'));assert.ok(screen.getByText('۳۰'));
  assert.equal(screen.queryByText('سفارش مشتری',{selector:'strong'}),null);assert.equal(screen.queryByText('ارسال',{selector:'strong'}),null);assert.equal(screen.queryByText('sales-line'),null);
  fireEvent.click(screen.getAllByRole('button',{name:'نمایش زمان اصلی'})[0]);assert.ok(screen.getByText(value.occurredAt));
  fireEvent.change(screen.getByLabelText('شماره سند تحویل'),{target:{value:'denied'}});assert.equal(screen.queryByLabelText('نتیجهٔ سند تحویل'),null);fireEvent.click(screen.getByRole('button',{name:'جست‌وجوی سند تحویل'}));
  await screen.findByRole('alert');assert.equal(screen.queryByLabelText('نتیجهٔ سند تحویل'),null);
});

test('delivery sidebar selects an authorized document by number and clears stale results',async()=>{
  localStorage.setItem('hamgam.workflow.pending.v2.read-only',JSON.stringify({companyId:'c',actorId:'actor',operation:'CO-accept',key:'original',target:'unresolved-co',expectedVersion:'v1',submittedAt:acceptanceDate,recordId:'read-only',schema:2,endpoint:'customer-accept',state:'RecoveryNeeded'}));
  const choice={reference:ref('DeliveryDocument','doc'),displayName:'DOC-000001'};
  const value={document:choice.reference,businessNumber:choice.displayName,delivery:ref('Delivery','delivery'),fulfillment:ref('Fulfillment','fulfillment'),receiver:'recipient',actorId:'actor',occurredAt:'2026-01-01T00:00:00Z',destinationSnapshotBase64:'AQI=',salesOrderId:'so',salesOrderNumber:'SO-1',customerOrderId:'co',customerOrderNumber:'CO-1',lines:[{fulfillmentLineId:'line',salesOrderLineId:'sales-line',productId:'laptop',quantity:{amount:'50',uom:'EA'}},{fulfillmentLineId:'second',salesOrderLineId:'second-sales',productId:'monitor',quantity:{amount:'2',uom:'EA'}}]};
  const calls=[];let finish;
  const send=async(path,init)=>{
    calls.push({path,method:init.method});
    if(path.startsWith('/candidate/delivery-documents?'))return Response.json({items:path.includes('DOC-999999')?[]:[choice],nextCursor:null});
    if(path==='/candidate/checkpoint/fulfillments/fulfillment/delivery-workspace')return Response.json({reference:value.fulfillment,number:'FUL-1',version:'v',state:'Completed',salesOrder:ref('SalesOrder','so'),salesOrderNumber:'SO-1',originNumber:'CO-1',hasOrigin:true,customerName:'customer name',warehouseName:'warehouse name',destinationStatus:'Recorded',destination:{context:'current context',locality:'current city',fullAddress:'current address'},blockers:['AlreadyDelivered'],outcome:{delivery:value.delivery,document:value.document,documentNumber:value.businessNumber,receiver:value.receiver,actorId:value.actorId,occurredAt:value.occurredAt},lines:value.lines.map((line,index)=>({id:line.fulfillmentLineId,productId:line.productId,productName:index?'monitor name':'laptop name',uom:'EA',allocated:line.quantity.amount,departed:line.quantity.amount,undeparted:'0',delivered:line.quantity.amount,fulfilled:line.quantity.amount,remainingCommitment:'0'}))});
    if(path==='/candidate/checkpoint/capabilities')return Response.json({companyId:'c',actorId:'actor',actions:['document-read']});
    return new Response(null,{status:403});
  };
  render(React.createElement(App,{orderReads:{capabilities:['document-read'],companyId:'c',commandTransport:send,async customer(){throw Error('unexpected');},async sales(){throw Error('unexpected');},document:id=>{assert.equal(id,'doc');return new Promise(resolve=>{finish=resolve;});}}}));
  fireEvent.click(screen.getByRole('button',{name:'تحویل و سند'}));
  assert.ok(screen.getByText('برای مشاهده اطلاعات، یک سند تحویل انتخاب کنید.'));
  fireEvent.click(screen.getByRole('button',{name:'انتخاب سند تحویل انتخاب کنید'}));
  fireEvent.change(screen.getByRole('combobox',{name:'شماره سند تحویل'}),{target:{value:'DOC-999999'}});
  await screen.findByText('سند تحویل مطابق جست‌وجو یافت نشد.');
  fireEvent.change(screen.getByRole('combobox',{name:'شماره سند تحویل'}),{target:{value:'DOC-000001'}});
  fireEvent.click(await screen.findByRole('option',{name:'DOC-000001'}));
  assert.ok(screen.getByText('در حال خواندن اطلاعات سند تحویل…'));
  await act(async()=>finish({kind:'success',value}));
  assert.ok(screen.getByLabelText('نتیجهٔ سند تحویل'));
  await screen.findByText('laptop name');assert.ok(screen.getByText('monitor name'));assert.ok(screen.getByText('customer name'));assert.ok(screen.getByText('warehouse name'));
  assert.ok(screen.getAllByText('FUL-1').length);assert.ok(screen.getAllByText('SO-1').length);assert.ok(screen.getAllByText('CO-1').length);
  assert.equal(screen.queryByText('current address'),null);
  assert.ok(calls.some(x=>x.path.includes('q=DOC-000001')));
  fireEvent.click(screen.getByRole('button',{name:'خواندن دوباره سند تحویل'}));
  assert.equal(screen.queryByLabelText('نتیجهٔ سند تحویل'),null);
  await act(async()=>finish({kind:'failure',code:'NotFound'}));
  assert.ok(screen.getByText('سند تحویل موردنظر یافت نشد.'));
  fireEvent.click(screen.getByRole('button',{name:'خواندن دوباره سند تحویل'}));
  await act(async()=>finish({kind:'failure',code:'TechnicalFailure'}));
  assert.ok(screen.getByText('خواندن اطلاعات سند با مشکل مواجه شد. دوباره تلاش کنید.'));
  assert.ok(calls.every(x=>x.method==='GET'));
});

function departureFixture(){
  const target='departure-target', version='departure-v1', next='departure-v2';
  const base='/candidate/checkpoint/fulfillments/'+target;
  const order=commitmentOrder('sales-v1',[commitmentLine('good-line','50')],'Committed');
  const status={version, departed:0, inventory:65, destination:destinationValues, lose:'', conflict:false, receipt:null, closed:null, foreign:false,
    required:false,reservations:[]};
  const calls=[];
  const choice={reference:ref('Fulfillment',target),displayName:'FUL-000001'};
  const fixture=customerOrderFixture(['depart','destination','deliver'],(path,init)=>{
    if(path.startsWith('/candidate/checkpoint/departure-fulfillments?') || path.startsWith('/candidate/checkpoint/destination-fulfillments?'))
      return Response.json({items:[choice],nextCursor:null});
    if(path==='/candidate/sales-orders/commit-order')return Response.json(order);
    if(path===base+'/destination-workspace')return Response.json({reference:choice.reference,number:choice.displayName,version:status.version,
      state:'Planned',salesOrderId:'commit-order',warehouseId:'central',recordedAt:acceptanceDate,destinationStatus:'Recorded',
      destination:status.destination,canEdit:true,canReviewDeparture:true,lines:[{id:'allocated-id',salesOrderLineId:'good-line',amount:'50',uom:'EA'}]});
    if(path===base+'/departure-workspace'){
      calls.push({path,method:init.method});
      const remaining=50-status.departed;
      return Response.json({reference:{...choice.reference,companyId:status.foreign?'other':'c'},number:choice.displayName,version:status.version,
        state:status.departed?'InProgress':'Planned',salesOrderId:'commit-order',salesOrderNumber:'SO-000001',hasOrigin:true,originNumber:'CO-000001',
        warehouseId:'central',warehouseName:'انبار مرکزی',destinationStatus:status.destination?'Recorded':'Missing',destination:status.destination,
        recordedAt:status.destination?acceptanceDate:null,policy:status.required?'Required':'Optional',
        blockers:status.destination?[]:[{code:'DestinationUnavailable',message:'پیش از اولین خروج، مقصد معتبر تحویل را ثبت کنید.'}],
        lines:[{id:'allocated-id',productId:'product',productName:'Lenovo laptop',uom:'EA',allocated:'50',departed:String(status.departed),
          remaining:String(remaining),onHand:String(status.inventory),otherReserved:'15',
          maximum:status.destination?String(status.required?Math.min(remaining,status.reservations.reduce((sum,x)=>sum+Number(x.remaining),0)):remaining):'0',
          eligible:!!status.destination && remaining>0,reservations:status.reservations},
        {id:'other-line',productId:'second',productName:'Monitor',uom:'EA',allocated:'5',departed:'0',remaining:'5',onHand:'4',
          otherReserved:'1',maximum:status.destination?'3':'0',eligible:!!status.destination,reservations:[]}],
        history:status.receipt?.history ?? []});
    }
    if(!path.startsWith(base+'/') || init.method!=='POST')return;
    const payload=JSON.parse(init.body);
    calls.push({path,method:init.method,payload});
    if(path.endsWith('/departure-readiness')){
      const quantity=Number(payload.amount);
      const remaining=payload.lineId==='allocated-id'?50-status.departed:5;
      const stock=payload.lineId==='allocated-id'?status.inventory:4;
      const reserved=payload.reservations.reduce((sum,x)=>sum+Number(x.amount),0);
      return Response.json({advisory:true,canProceed:true,fulfillmentId:target,lineId:payload.lineId,currentVersion:status.version,
        warehouseId:'central',uom:'EA',blockers:[],expectedRemaining:String(remaining-quantity),expectedOnHand:String(stock-quantity),
        expectedState:'InProgress',firstDeparture:status.departed===0,reserved:String(reserved),unreserved:String(quantity-reserved)});
    }
    if(path.endsWith('/recover-departure-key') || path.endsWith('/close-departure-key')){
      if(status.receipt?.key===payload.idempotencyKey)
        return Response.json({replayed:true,originalRequest:status.receipt.original,departure:{...status.receipt.fact,replayed:true}});
      if(path.endsWith('/close-departure-key'))status.closed=payload.idempotencyKey;
      return status.closed===payload.idempotencyKey?Response.json({code:'NotApplied'}):Response.json({code:'UnknownOutcome'},{status:503});
    }
    if(!path.endsWith('/departures'))return;
    if(status.conflict){status.version=next;return Response.json({code:'StaleConflict'},{status:409});}
    if(status.lose==='before')return Response.json({code:'UnknownOutcome'},{status:503});
    if(status.receipt?.key===payload.idempotencyKey)return Response.json({...status.receipt.fact,replayed:true});
    const quantity=Number(payload.amount);
    status.inventory-=quantity;
    status.departed+=quantity;
    status.version=next+(status.departed>20?'-final':'');
    const fact={id:'departure-'+status.departed,fulfillmentId:target,actorId:'a',lineId:payload.lineId,
      warehouseId:payload.warehouseId,quantity:{amount:payload.amount,uom:payload.uom},occurredAt:payload.occurredAt,
      version:status.version,reservations:payload.reservations,replayed:false};
    const original={fulfillment:target,line:payload.lineId,version:payload.expectedVersion,warehouse:payload.warehouseId,
      amount:payload.amount,uom:payload.uom,occurrence:payload.occurredAt,mapping:payload.reservations.map(x=>({...x,id:x.reservationId}))};
    status.receipt={fact,original,key:payload.idempotencyKey,history:[...(status.receipt?.history ?? []),
      {id:fact.id,lineId:payload.lineId,amount:payload.amount,occurredAt:payload.occurredAt,reserved:'0'}]};
    if(status.lose==='after')throw Error('response lost after commit');
    return Response.json(fact);
  });
  const commands=new CheckpointHttpCommands(fixture,new Set(['depart','destination','deliver']));
  return {status,calls,app:React.createElement(App,{orderReads:{async customer(){throw Error();},async sales(){throw Error();},
    commandTransport:fixture,commands}})};
}
const departureReview=()=>screen.getByRole('button',{name:'بازبینی ثبت خروج کالا'});
const departureRegion=()=>within(screen.getByRole('heading',{name:'ثبت خروج فیزیکی کالا'}).parentElement);
const enterDeparture=value=>fireEvent.change(departureRegion().getByLabelText('مقدار خروج'),{target:{value}});
const openDepartureReview=async()=>{
  await waitForUi(()=>assert.equal(departureReview().disabled,false));
  fireEvent.click(departureReview());
  return screen.findByRole('button',{name:'تأیید و ثبت خروج کالا'});
};
const writes=fixture=>fixture.calls.filter(x=>x.path.endsWith('/departures'));
async function selectDeparture(app,fromDestination=false){
  const rendered=render(app);journey();action(fromDestination?'destination':'depart');
  await selectReference('اجرا','FUL-000001');
  if(fromDestination)fireEvent.click(await screen.findByRole('button',{name:'بررسی خروج فیزیکی کالا'}));
  await screen.findByText('Lenovo laptop',{selector:'td'});
  return rendered;
}

test('departure carries the destination selection and reviews Persian quantities before each partial write',async()=>{
  const fixture=departureFixture();
  await selectDeparture(fixture.app,true);
  assert.equal(screen.getByLabelText('انتخاب اقدام').value,'depart');
  assert.equal(screen.getByRole('heading',{name:'ثبت خروج فیزیکی کالا'}).closest('[dir]').dir,'rtl');
  for(const label of ['SO-000001','CO-000001','انبار مرکزی','دفتر مشتری','تهران','خیابان اصلی پلاک ۱۰','شرکت نمونه','Lenovo laptop'])
    assert.ok(await departureRegion().findByText(label,{selector:label==='Lenovo laptop'?'td':undefined}));
  assert.equal(screen.queryByLabelText(/^فرمان ·/),null);
  for(const internal of ['departure-target','central','allocated-id','departure-v1'])assert.equal(screen.queryByText(internal),null);

  fireEvent.click(screen.getByRole('button',{name:'انتخاب ردیف ۲'}));
  fireEvent.click(screen.getByRole('button',{name:'خروج تمام مقدار مجاز'}));
  assert.equal(departureRegion().getByLabelText('مقدار خروج').value,'3');
  fireEvent.click(screen.getByRole('button',{name:'انتخاب ردیف ۱'}));
  for(const rejected of ['۰','-1','۵۱']){
    enterDeparture(rejected);
    assert.equal(departureReview().disabled,true);
  }
  assert.equal(writes(fixture).length,0);
  enterDeparture('۲۰');
  const occurrenceField=departureRegion().getByLabelText('تاریخ و ساعت وقوع');
  fireEvent.change(occurrenceField,{target:{value:'۱۴۰۴/۱۲/۳۰ — ۰۹:۳۰'}});
  assert.equal(departureReview().disabled,true);
  fireEvent.change(occurrenceField,{target:{value:'۱۴۰۴/۰۱/۰۱ — ۰۹:۳۰'}});
  const confirm=await openDepartureReview();
  assert.equal(writes(fixture).length,0);
  const review=fixture.calls.find(x=>x.path.endsWith('/departure-readiness'));
  assert.equal(review.payload.amount,'20');
  assert.ok(review.payload.occurredAt.endsWith('Z'));
  assert.equal(review.payload.occurredAt,new Date(2025,2,21,9,30).toISOString());
  assert.equal(Object.hasOwn(review.payload,'idempotencyKey'),false);
  assert.ok(screen.getByText('موجودی فیزیکی پیش‌بینی‌شده'));
  fireEvent.click(screen.getByRole('button',{name:'بازگشت به ویرایش'}));
  assert.equal(departureRegion().getByLabelText('مقدار خروج').value,'۲۰');
  assert.equal(departureRegion().getByLabelText('تاریخ و ساعت وقوع').value,'۱۴۰۴/۰۱/۰۱ — ۰۹:۳۰');
  const confirmAgain=await openDepartureReview();
  assert.notEqual(confirmAgain,confirm);
  await act(async()=>{fireEvent.click(confirmAgain);fireEvent.click(confirmAgain);});
  await screen.findByText('خروج فیزیکی کالا با موفقیت ثبت شد.');
  await screen.findByRole('table',{name:'سوابق ثبت‌شدهٔ خروج'});
  assert.equal(writes(fixture).length,1);
  assert.equal(fixture.status.inventory,45);
  assert.ok(screen.getByText(/انبار مبدأ این اجرا محفوظ هستند/));

  fireEvent.click(screen.getByRole('button',{name:'خواندن دوبارهٔ اجرا و موجودی'}));
  await screen.findByRole('table',{name:'سوابق ثبت‌شدهٔ خروج'});
  fireEvent.click(screen.getByRole('button',{name:'انتخاب ردیف ۱'}));
  fireEvent.click(screen.getByRole('button',{name:'خروج تمام مقدار مجاز'}));
  assert.equal(departureRegion().getByLabelText('مقدار خروج').value,'30');
  const secondConfirm=await openDepartureReview();
  await act(async()=>fireEvent.click(secondConfirm));
  await screen.findByRole('table',{name:'سوابق ثبت‌شدهٔ خروج'});
  assert.equal(writes(fixture).length,2);
  assert.equal(writes(fixture)[1].payload.expectedVersion,'departure-v2');
  assert.notEqual(writes(fixture)[0].payload.idempotencyKey,writes(fixture)[1].payload.idempotencyKey);
  assert.equal(fixture.status.inventory,15);
  assert.equal(fixture.status.departed,50);
  assert.equal(fixture.calls.some(x=>x.path.endsWith('/delivery')),false);
  const clear=await screen.findByRole('button',{name:'پاک کردن اجرا'});
  await waitForUi(()=>assert.equal(clear.disabled,false));
  fireEvent.click(clear);
  assert.equal(screen.queryByRole('table',{name:'اقلام و پیشرفت خروج'}),null);
});

test('departure blocks missing destination, mismatched selection and a stale version',async()=>{
  const fixture=departureFixture();
  fixture.status.destination=null;
  await selectDeparture(fixture.app);
  assert.equal(departureReview().disabled,true);
  assert.ok(screen.getByText(/مقصد معتبر تحویل را ثبت کنید/));
  fixture.status.foreign=true;
  fireEvent.click(screen.getByRole('button',{name:'خواندن دوبارهٔ اجرا و موجودی'}));
  await screen.findByText(/خواندن وضعیت اجرا و موجودی در دسترس نیست/);
  assert.equal(departureReview().disabled,true);
  fixture.status.destination=destinationValues;fixture.status.foreign=false;fixture.status.conflict=true;
  fireEvent.click(screen.getByRole('button',{name:'خواندن دوبارهٔ اجرا و موجودی'}));
  fireEvent.click(await screen.findByRole('button',{name:'انتخاب ردیف ۱'}));
  enterDeparture('20');
  const confirm=await openDepartureReview();
  await act(async()=>fireEvent.click(confirm));
  await screen.findByText(/اجرا پس از بازبینی تغییر کرده است/);
  assert.equal(localStorage.length,0);
  assert.equal(fixture.status.departed,0);
});

test('reload recovers a committed departure using its original identity without a second write',async()=>{
  const fixture=departureFixture();fixture.status.lose='after';
  const rendered=await selectDeparture(fixture.app);
  fireEvent.click(screen.getByRole('button',{name:'انتخاب ردیف ۱'}));
  enterDeparture('۲۰');
  const confirm=await openDepartureReview();
  await act(async()=>fireEvent.click(confirm));
  await screen.findByText(/نتیجهٔ ثبت خروج مشخص نیست/);
  const original=writes(fixture)[0].payload;
  const saved=JSON.parse(localStorage.getItem(localStorage.key(0)));
  assert.equal(saved.key,original.idempotencyKey);
  assert.equal(JSON.parse(saved.departureRequest).amount,'20');
  rendered.unmount();render(fixture.app);
  fireEvent.click(await screen.findByRole('button',{name:'انتخاب برای بازیابی'}));
  const recover=await screen.findByRole('button',{name:'بازیابی نتیجهٔ خروج کالا'});
  assert.equal(departureReview().disabled,true);
  await act(async()=>fireEvent.click(recover));
  await screen.findByText('خروج فیزیکی کالا با موفقیت ثبت شد.');
  assert.equal(localStorage.length,0);
  assert.equal(writes(fixture).length,1);
  assert.equal(fixture.calls.find(x=>x.path.endsWith('/recover-departure-key')).payload.idempotencyKey,original.idempotencyKey);
});

test('departure preserves the exact request on retry and requires explicit closure of an unused request',async()=>{
  const fixture=departureFixture();fixture.status.lose='before';
  await selectDeparture(fixture.app);
  fireEvent.click(screen.getByRole('button',{name:'انتخاب ردیف ۱'}));
  enterDeparture('20');
  const confirm=await openDepartureReview();
  await act(async()=>fireEvent.click(confirm));
  const retry=await screen.findByRole('button',{name:'ارسال دوبارهٔ همان درخواست'});
  await waitForUi(()=>assert.equal(retry.disabled,false));
  await act(async()=>fireEvent.click(retry));
  await waitForUi(()=>assert.equal(writes(fixture).length,2));
  await waitForUi(()=>assert.equal(retry.disabled,false));
  assert.deepEqual(writes(fixture)[0].payload,writes(fixture)[1].payload);
  assert.equal(localStorage.length,1);
  await act(async()=>fireEvent.click(screen.getByRole('button',{name:'بازیابی نتیجهٔ خروج کالا'})));
  assert.equal(localStorage.length,1);
  fireEvent.click(screen.getByRole('button',{name:'بررسی بستن درخواست'}));
  assert.equal(fixture.status.closed,null);
  await act(async()=>fireEvent.click(screen.getByRole('button',{name:'تأیید تعیین تکلیف درخواست'})));
  await screen.findByText(/درخواست قبلی بسته شد/);
  assert.equal(fixture.status.closed,writes(fixture)[0].payload.idempotencyKey);
  assert.equal(localStorage.length,0);
  assert.equal(fixture.status.departed,0);
});

test('departure maximum fills multiple eligible reservations and blocks incomplete required coverage',async()=>{
  const fixture=departureFixture();
  fixture.status.required=true;
  fixture.status.reservations=[
    {id:'private-res-a',remaining:'8',createdAt:acceptanceDate},
    {id:'private-res-b',remaining:'2',createdAt:acceptanceDate}
  ];
  await selectDeparture(fixture.app);
  fireEvent.click(screen.getByRole('button',{name:'انتخاب ردیف ۱'}));
  enterDeparture('۵');
  assert.equal(departureReview().disabled,true);
  assert.ok(departureRegion().getByText('رزرو برای خروج الزامی است'));
  assert.equal(departureRegion().queryByText('private-res-a'),null);
  fireEvent.click(screen.getByRole('button',{name:'خروج تمام مقدار مجاز'}));
  assert.equal(departureRegion().getByLabelText('مقدار خروج').value,'10');
  assert.equal(departureRegion().getByLabelText('مقدار مصرف رزرو ۱').value,'8');
  assert.equal(departureRegion().getByLabelText('مقدار مصرف رزرو ۲').value,'2');
  await openDepartureReview();
  assert.equal(writes(fixture).length,0);
  assert.deepEqual(fixture.calls.at(-1).payload.reservations,[
    {reservationId:'private-res-a',amount:'8',uom:'EA'},
    {reservationId:'private-res-b',amount:'2',uom:'EA'}
  ]);
});

test('customer master forms use customer code, type-specific identifiers and optional contact details',async()=>{
  const calls=[];
  const grants=['customer-master-read','customer-master-create','customer-master-maintain','customer-master-delete','product-price-read'];
  const row={reference:ref('CustomerRelationship','internal-identity'),name:'Customer A',code:'CUSTOM-001',type:'Person',phone:'0912',address:'Address\nLine 2',nationalIdentifier:'0123456789',version:'v1',state:'Active'};
  let records=[row];
  const send=async(path,init)=>{
    calls.push([path,init.method,init.body?JSON.parse(init.body):null]);
    if(path==='/candidate/checkpoint/capabilities')return Response.json({actions:grants,companyId:'c',actorId:'a'});
    if(path.startsWith('/candidate/customers?'))return Response.json({items:records.map(r=>({...r,address:null,nationalIdentifier:null})),total:records.length,page:1});
    if(path==='/candidate/customers/internal-identity' && init.method==='GET')return Response.json(row);
    if(path==='/candidate/customers' && init.method==='POST') {const saved={...row,...JSON.parse(init.body),reference:ref('CustomerRelationship','new-id'),version:'v2'};records=[...records,saved];return Response.json(saved);}
    if(path==='/candidate/customers/internal-identity' && init.method==='PUT')return Response.json({...row,...JSON.parse(init.body),version:'v2'});
    if(path.endsWith('/lifecycle')){records=records.filter(r=>r.reference.id!=='internal-identity');return Response.json({state:'Inactive'});}
    return new Response(null,{status:404});
  };
  render(React.createElement(App,{orderReads:{companyId:'c',capabilities:grants,commandTransport:send,async customer(){throw Error();},async sales(){throw Error();}}}));
  fireEvent.click(screen.getByRole('button',{name:'اطلاعات مشتریان'}));
  await screen.findByText('CUSTOM-001');assert.equal(screen.queryByText('0123456789'),null);
  fireEvent.click(screen.getByRole('button',{name:'مشاهده'}));
  await screen.findByDisplayValue('0123456789');assert.equal(screen.getByLabelText('نشانی').tagName,'TEXTAREA');
  fireEvent.click(screen.getByRole('button',{name:'بستن'}));
  fireEvent.click(screen.getByRole('button',{name:'ایجاد مشتری'}));
  fireEvent.change(screen.getByLabelText('نام مشتری'),{target:{value:'New'}});
  fireEvent.change(screen.getByLabelText('کد مشتری'),{target:{value:'NEW-01'}});
  fireEvent.change(screen.getByLabelText('نوع مشتری'),{target:{value:'Company'}});
  fireEvent.change(screen.getByLabelText('شماره تماس'),{target:{value:'۰٩۱۲'}});
  fireEvent.change(screen.getByLabelText('شناسه ملی'),{target:{value:'۰۱۲۳۴۵۶۷۸۹'}});
  assert.equal(screen.getByRole('button',{name:'ذخیره'}).disabled,true);
  fireEvent.change(screen.getByLabelText('شناسه ملی'),{target:{value:'۰۱۲۳۴۵۶۷۸۹۰'}});
  fireEvent.click(screen.getByRole('button',{name:'ذخیره'}));
  await screen.findByText('اطلاعات مشتری ذخیره شد.');
  const created=calls.find(c=>c[0]==='/candidate/customers'&&c[1]==='POST')[2];assert.equal(created.phone,'0912');assert.equal(created.nationalIdentifier,'01234567890');assert.equal(created.type,'Company');
  fireEvent.click(screen.getByRole('button',{name:'بستن'}));
  const existing=within((await screen.findByText('CUSTOM-001')).closest('tr'));
  fireEvent.click(existing.getByRole('button',{name:'ویرایش'}));
  await screen.findByDisplayValue('0123456789');assert.equal(screen.getByLabelText('نوع مشتری').disabled,true);
  fireEvent.change(screen.getByLabelText('کد مشتری'),{target:{value:'CHANGED'}});
  fireEvent.click(screen.getByRole('button',{name:'ذخیره'}));await screen.findByText('اطلاعات مشتری ذخیره شد.');
  assert.equal(calls.find(c=>c[1]==='PUT')[2].expectedVersion,'v1');
  fireEvent.click(screen.getByRole('button',{name:'بستن'}));
  await screen.findByText('CUSTOM-001');
  window.confirm=()=>false;fireEvent.click(within(screen.getByText('CUSTOM-001').closest('tr')).getByRole('button',{name:'حذف'}));assert.equal(calls.some(c=>c[0].endsWith('/lifecycle')),false);
  window.confirm=()=>true;fireEvent.click(within(screen.getByText('CUSTOM-001').closest('tr')).getByRole('button',{name:'حذف'}));await screen.findByText('مشتری غیرفعال شد.');assert.equal(calls.find(c=>c[0].endsWith('/lifecycle'))[2].target,'Inactive');
});

test('customer order selector displays editable customer code and retains internal relationship identity',async()=>{
  const send=customerOrderFixture(['create'],async path=>path.startsWith('/candidate/reference/customer-relationships')?Response.json({items:[{reference:ref('CustomerRelationship','stable-id'),party:{type:'Person',id:'party'},state:'Active',displayName:'Customer',code:'VISIBLE-01'}],nextCursor:null}):null);
  render(React.createElement(App,{orderReads:{async customer(){throw Error();},async sales(){throw Error();},commands:{enabled:()=>true},commandTransport:send}}));journey();
  await selectReference('مشتری','VISIBLE-01');assert.match(screen.getByRole('button',{name:/^مشتری /}).textContent,/VISIBLE-01/);
});
