import {test,afterEach} from 'node:test';
import assert from 'node:assert/strict';
import {JSDOM} from 'jsdom';

const dom=new JSDOM('<!doctype html><html lang="fa" dir="rtl"><body></body></html>',{url:'http://localhost'});
globalThis.window=dom.window;globalThis.document=dom.window.document;Object.defineProperty(globalThis,'navigator',{value:dom.window.navigator,configurable:true});globalThis.HTMLElement=dom.window.HTMLElement;globalThis.IS_REACT_ACT_ENVIRONMENT=true;
const React=(await import('react')).default;
const {render,screen,fireEvent,cleanup,waitFor}=await import('@testing-library/react');
const {OrderReferenceSelector}=await import('../.test-build/OrderReferenceSelector.mjs');
afterEach(cleanup);
const item=(type,id,number)=>({objectType:type,objectId:id,businessNumber:number,version:`v-${id}`,stage:'draft'});
const page=(items,hasMore=false,nextCursor=null)=>Response.json({items,hasMore,nextCursor});
function start(send,type,onSelect=()=>{}){const view=render(React.createElement(OrderReferenceSelector,{send,type,onSelect}));fireEvent.click(view.container.querySelector('summary'));fireEvent.click(screen.getByRole('button',{name:'خواندن فهرست سفارش‌ها'}));}

test('customer and sales selectors call their own authorized page routes',async()=>{
  for(const [type,path] of [['CustomerOrder','sales-attention'],['SalesOrder','sales-orders']]){
    let called='';start(async url=>{called=url;return page([]);},type);
    await screen.findByText('سفارشی در این صفحه یافت نشد.');
    const parsed=new URL(called,'http://localhost');assert.equal(parsed.pathname,`/candidate/visibility/${path}`);assert.equal(parsed.searchParams.get(type==='CustomerOrder'?'kind':'state'),'all');
    cleanup();
  }
});
test('rejects a response containing an order of a different type',async()=>{
  let selected=false;start(async()=>page([item('SalesOrder','other','SO-1')]),'CustomerOrder',()=>{selected=true;});
  assert.ok(await screen.findByRole('alert'));assert.equal(screen.queryByText('SO-1'),null);assert.equal(selected,false);
});
test('reports a denied collection without offering a selection',async()=>{
  start(async()=>new Response(null,{status:403}),'SalesOrder');
  assert.match((await screen.findByRole('alert')).textContent,/مجاز نیست/);assert.equal(screen.queryByRole('button',{name:/انتخاب سفارش/}),null);
});
test('filters only the loaded page and returns the selected typed reference',async()=>{
  const calls=[];let selected=null;const first=item('SalesOrder','one','SO-001');const second=item('SalesOrder','two','SO-002');
  start(async url=>{calls.push(url);return url.includes('cursor=next')?page([second]):page([first],true,'next');},'SalesOrder',value=>{selected=value;});
  await screen.findByRole('button',{name:'انتخاب سفارش SO-001'});fireEvent.change(screen.getByRole('searchbox'),{target:{value:'SO-002'}});
  assert.ok(screen.getByText('سفارشی در این صفحه یافت نشد.'));assert.equal(calls.length,1);
  fireEvent.click(screen.getByRole('button',{name:'صفحه بعد'}));await screen.findByRole('button',{name:'انتخاب سفارش SO-002'});
  fireEvent.click(screen.getByRole('button',{name:'انتخاب سفارش SO-002'}));assert.deepEqual(selected,second);
  fireEvent.click(screen.getByRole('button',{name:'صفحه قبل'}));await waitFor(()=>assert.equal(calls.length,3));
  assert.ok(screen.getByText('سفارشی در این صفحه یافت نشد.'));
});
