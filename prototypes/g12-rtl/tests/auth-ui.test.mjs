import {test,afterEach} from 'node:test';
import assert from 'node:assert/strict';
import {JSDOM} from 'jsdom';
const dom=new JSDOM('<!doctype html><html><body></body></html>',{url:'http://localhost/'});
for(const key of ['window','document','location','history','sessionStorage','localStorage','HTMLElement','Event'])globalThis[key]=dom.window[key];
Object.defineProperty(globalThis,'navigator',{value:dom.window.navigator,configurable:true});globalThis.IS_REACT_ACT_ENVIRONMENT=true;
const React=(await import('react')).default;const {render,screen,fireEvent,cleanup,waitFor}=await import('@testing-library/react');const {CheckpointApp}=await import('../.test-build/main.mjs');
afterEach(()=>{cleanup();sessionStorage.clear();localStorage.clear();history.replaceState(null,'','/');delete window.hamgamAccessToken;});
test('landing opens dedicated login and browser history returns',async()=>{
  globalThis.fetch=async()=>Response.json({mode:'local'});
  render(React.createElement(CheckpointApp));await screen.findByRole('heading',{level:1,name:/همراه شما/});
  assert.equal(screen.queryByLabelText('نام کاربری'),null);fireEvent.click(screen.getByRole('button',{name:'ورود به سامانه'}));
  await screen.findByLabelText('نام کاربری');assert.equal(location.pathname,'/login');history.replaceState(null,'','/');fireEvent.popState(window);assert.ok(screen.getByRole('heading',{level:1,name:/همراه شما/}));
});
test('protected route redirects unauthenticated users',async()=>{
  history.replaceState(null,'','/app');globalThis.fetch=async()=>Response.json({mode:'local'});
  render(React.createElement(CheckpointApp));await waitFor(()=>assert.equal(location.pathname,'/login'));assert.ok(await screen.findByLabelText('نام کاربری'));
});
test('local login survives remount and logout clears stored token',async()=>{
  history.replaceState(null,'','/login');globalThis.fetch=async path=>String(path)==='/demo-auth.json'?Response.json({mode:'local'}):String(path)==='/demo/session'?Response.json({access_token:'test-token',token_type:'Bearer',expires_in:300}):Response.json({companyId:'company',actorId:'actor',actions:[]});
  const view=render(React.createElement(CheckpointApp));fireEvent.change(await screen.findByLabelText('نام کاربری'),{target:{value:'demo'}});fireEvent.change(screen.getByLabelText('گذرواژه'),{target:{value:'pass'}});fireEvent.click(screen.getByRole('button',{name:'ورود به سامانه'}));await waitFor(()=>assert.equal(location.pathname,'/app'));assert.ok(sessionStorage.getItem('hamgam.demo.local.session.v1'));view.unmount();render(React.createElement(CheckpointApp));await screen.findByRole('button',{name:'خروج از سامانه'});fireEvent.click(screen.getByRole('button',{name:'خروج از سامانه'}));assert.equal(sessionStorage.getItem('hamgam.demo.local.session.v1'),null);assert.equal(location.pathname,'/');
});
test('external provider does not silently reopen the app after logout',async()=>{
  history.replaceState(null,'','/app');window.hamgamAccessToken=async()=> 'external-token';globalThis.fetch=async()=>Response.json({companyId:'company',actorId:'actor',actions:[]});
  const view=render(React.createElement(CheckpointApp));fireEvent.click(await screen.findByRole('button',{name:'خروج از سامانه'}));assert.equal(location.pathname,'/');view.unmount();history.replaceState(null,'','/app');render(React.createElement(CheckpointApp));await waitFor(()=>assert.equal(location.pathname,'/login'));assert.ok(screen.getByRole('button',{name:'ورود به سامانه'}));
});
test('authentication interruption preserves unresolved acceptance and permits same-key recovery after sign-in',async()=>{
  history.replaceState(null,'','/login');window.hamgamAccessToken=async()=> 'external-token';
  const pending={companyId:'company',actorId:'actor',operation:'CO-accept',key:'original',target:'co',expectedVersion:'v1',submittedAt:'2026-01-01T00:00:00Z',recordId:'incident',schema:2,endpoint:'customer-accept',state:'RecoveryNeeded'};
  localStorage.setItem('hamgam.workflow.pending.v2.incident',JSON.stringify(pending));
  const recovery=[];let authenticated=true;
  globalThis.fetch=async(path,init)=>{
    if(String(path)==='/candidate/checkpoint/capabilities')return Response.json({companyId:'company',actorId:'actor',actions:['accept','customer-read']});
    if(String(path).endsWith('/recover-acceptance')){
      recovery.push(JSON.parse(init.body));
      if(authenticated){authenticated=false;return new Response(null,{status:401});}
      return Response.json({id:'co',number:'CO-000004',version:'v2',replayed:true,acceptance:{actorId:'actor',occurredAt:'2026-01-01T00:00:00Z'}});
    }
    return new Response(null,{status:404});
  };
  render(React.createElement(CheckpointApp));fireEvent.click(await screen.findByRole('button',{name:'ورود به سامانه'}));
  await waitFor(()=>assert.equal(location.pathname,'/app'));fireEvent.click(await screen.findByRole('button',{name:'مسیر سفارش'}));
  fireEvent.click(await screen.findByRole('button',{name:'بررسی دوباره نتیجه'}));
  await waitFor(()=>assert.equal(location.pathname,'/login'));assert.ok(localStorage.getItem('hamgam.workflow.pending.v2.incident'));
  fireEvent.click(screen.getByRole('button',{name:'ورود به سامانه'}));await waitFor(()=>assert.equal(location.pathname,'/app'));
  fireEvent.click(await screen.findByRole('button',{name:'مسیر سفارش'}));fireEvent.click(await screen.findByRole('button',{name:'بررسی دوباره نتیجه'}));
  await waitFor(()=>assert.equal(localStorage.getItem('hamgam.workflow.pending.v2.incident'),null));
  assert.deepEqual(recovery,[{expectedVersion:'v1',idempotencyKey:'original'},{expectedVersion:'v1',idempotencyKey:'original'}]);
});
