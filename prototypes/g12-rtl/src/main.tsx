import React, {useEffect,useState} from 'react';
import { createRoot } from 'react-dom/client';
import { App } from './App';
import {OrderReadClient} from './order-read-client';
import type {OrderReadService} from './OrderReadScreen';
import {beginDemoLogin,clearDemoAccessToken,demoLoginMode,demoPasswordLogin,getDemoAccessToken} from './demoOidc';
import './styles.css';

declare global { interface Window { hamgamAccessToken?: () => Promise<string|null>; } }
const unavailable:OrderReadService={customer:async()=>({kind:'failure',code:'Unauthorized'}),sales:async()=>({kind:'failure',code:'Unauthorized'})};
function CheckpointApp() {
  const [reads,setReads]=useState<OrderReadService>(unavailable);
  const [mode,setMode]=useState<'local'|'oidc'|null>(null);const [username,setUsername]=useState('');const [password,setPassword]=useState('');const [authRevision,setAuthRevision]=useState(0);const [loginError,setLoginError]=useState('');
  useEffect(()=>{
    let active=true;
    let materialInFlight=false;
    if(!window.hamgamAccessToken)void demoLoginMode().then(value=>{if(active)setMode(value);});
    const send=async (path:string,init:RequestInit)=>{
      const material=(init.method ?? 'GET').toUpperCase()==='POST' && !path.endsWith('/departure-readiness');
      if(material && materialInFlight) return new Response(JSON.stringify({code:'InProgress'}),{status:409,headers:{'Content-Type':'application/json'}});
      if(material) materialInFlight=true;
      try {
      const token=window.hamgamAccessToken?await window.hamgamAccessToken():await getDemoAccessToken();
      if(!token) {if(active)setReads(unavailable);return new Response(null,{status:401});}
      const headers=new Headers(init.headers); headers.set('Authorization',`Bearer ${token}`);
      const response=await fetch(path,{...init,headers});
      if(response.status===401 && !window.hamgamAccessToken){clearDemoAccessToken();if(active)setReads(unavailable);}
      return response;
      } finally {if(material) materialInFlight=false;}
    };
    void (async()=>{ try {
      const response=await send('/candidate/checkpoint/capabilities',{method:'GET',cache:'no-store'});
      if(!response.ok) return;
      const data=await response.json() as {companyId?:unknown};
      if(typeof data.companyId!=='string' || !data.companyId.trim()) return;
      const client=new OrderReadClient(send,data.companyId);
      if(active) setReads({customer:client.customer.bind(client),customerByNumber:client.customerByNumber.bind(client),sales:client.sales.bind(client),document:client.document.bind(client),commandTransport:send});
    } catch { if(active)setLoginError('ورود به سامانه امکان‌پذیر نیست؛ تنظیمات سرویس هویت را بررسی کنید.'); } })();
    return ()=>{active=false;};
  },[authRevision]);
  return <>{mode && <div dir="rtl" className="auth-strip">{mode==='oidc' ? <button type="button" onClick={()=>void beginDemoLogin().catch(()=>setLoginError('ورود به سامانه امکان‌پذیر نیست.'))}>ورود به سامانه</button> : reads===unavailable && <form onSubmit={e=>{e.preventDefault();const secret=password;setPassword('');setLoginError('');void demoPasswordLogin(username,secret).then(()=>setAuthRevision(value=>value+1)).catch(()=>setLoginError('ورود به سامانه امکان‌پذیر نیست.'));}}><label>نام کاربری آزمایشی<input autoComplete="username" value={username} onChange={e=>setUsername(e.target.value)}/></label><label>گذرواژه آزمایشی<input type="password" autoComplete="current-password" value={password} onChange={e=>setPassword(e.target.value)}/></label><button type="submit">ورود به سامانه</button></form>}{reads!==unavailable && <button type="button" onClick={()=>{clearDemoAccessToken();setReads(unavailable);}}>پاک کردن نشست مرورگر</button>}{loginError && <p role="alert">{loginError}</p>}</div>}<App orderReads={reads} /></>;

}
createRoot(document.getElementById('root')!).render(<React.StrictMode><CheckpointApp /></React.StrictMode>);
