import React, {useEffect,useState} from 'react';
import { createRoot } from 'react-dom/client';
import { App } from './App';
import {OrderReadClient} from './order-read-client';
import type {OrderReadService} from './OrderReadScreen';
import {beginDemoLogin,clearDemoAccessToken,demoLoginMode,demoPasswordLogin,getDemoAccessToken} from './demoOidc';
import './styles.css';
import './public.css';
import './shell-design.css';

declare global { interface Window { hamgamAccessToken?: () => Promise<string|null>; } }
const unavailable:OrderReadService={customer:async()=>({kind:'failure',code:'Unauthorized'}),sales:async()=>({kind:'failure',code:'Unauthorized'})};
let externalLoggedOut=false;
export function CheckpointApp() {
  const [reads,setReads]=useState<OrderReadService>(unavailable);
  const [mode,setMode]=useState<'local'|'oidc'|null>(null);const [username,setUsername]=useState('');const [password,setPassword]=useState('');const [authRevision,setAuthRevision]=useState(0);const [loginError,setLoginError]=useState('');
  const [path,setPath]=useState(location.pathname);const [checking,setChecking]=useState(true);const [busy,setBusy]=useState(false);const [showPassword,setShowPassword]=useState(false);
  function navigate(to:string,replace=false){if(replace)history.replaceState(null,'',to);else history.pushState(null,'',to);setPath(to);}
  useEffect(()=>{const changed=()=>setPath(location.pathname);window.addEventListener('popstate',changed);return()=>window.removeEventListener('popstate',changed);},[]);
  useEffect(()=>{
    let active=true;
    if(!window.hamgamAccessToken)void demoLoginMode().then(value=>{if(active)setMode(value);});
    const send=async (path:string,init:RequestInit)=>{
      const material=(init.method ?? 'GET').toUpperCase()==='POST' && !path.endsWith('/departure-readiness');
      let externalSuppressed=externalLoggedOut;try{externalSuppressed=externalSuppressed || (!!window.hamgamAccessToken && sessionStorage.getItem('hamgam.external.loggedout')==='1');}catch{externalSuppressed=!!window.hamgamAccessToken;}
      const token=externalSuppressed?null:window.hamgamAccessToken?await window.hamgamAccessToken():await getDemoAccessToken();
      if(!token) {
        if(active)setReads(unavailable);
        return Response.json({code:'AuthenticationRequiredBeforeExecution'},{status:401});
      }
      const headers=new Headers(init.headers); headers.set('Authorization',`Bearer ${token}`);
      // Bound the request duration. The scoped pending registry governs command
      // conflicts; timeout leaves the durable identity available for recovery.
      const deadline=material?AbortSignal.timeout(30_000):undefined;
      const signal=deadline && init.signal?AbortSignal.any([deadline,init.signal]):deadline ?? init.signal;
      const response=await fetch(path,{...init,headers,signal});
      if(response.status===401 && active){if(!window.hamgamAccessToken)clearDemoAccessToken();setReads(unavailable);}
      return response;
    };
    void (async()=>{ try {
      const response=await send('/candidate/checkpoint/capabilities',{method:'GET',cache:'no-store'});
      if(!response.ok) {if(active && authRevision>0)setLoginError('ورود انجام نشد؛ دسترسی یا اتصال به سامانه را بررسی کنید.');return;}
      const data=await response.json() as {companyId?:unknown};
      if(typeof data.companyId!=='string' || !data.companyId.trim()) return;
      const client=new OrderReadClient(send,data.companyId);
      if(active) {setReads({customer:client.customer.bind(client),customerByNumber:client.customerByNumber.bind(client),sales:client.sales.bind(client),document:client.document.bind(client),documentByNumber:client.documentByNumber.bind(client),companyId:data.companyId,commandTransport:send,...(Array.isArray((data as {actions?:unknown}).actions)?{capabilities:(data as {actions:string[]}).actions}:{})});if(location.pathname==='/' || location.pathname==='/login')navigate('/app',true);}
    } catch { if(active)setLoginError('ورود به سامانه امکان‌پذیر نیست؛ تنظیمات سرویس هویت را بررسی کنید.'); } finally {if(active)setChecking(false);} })();
    return ()=>{active=false;};
  },[authRevision]);
  useEffect(()=>{if(!checking && path==='/app' && reads===unavailable)navigate('/login',true);},[checking,path,reads]);
  if(checking && path==='/app')return <div className="public-loading" dir="rtl" role="status">در حال بررسی نشست…</div>;
  if(path==='/app' && reads!==unavailable)return <App orderReads={reads} onLogout={()=>{clearDemoAccessToken();if(window.hamgamAccessToken){externalLoggedOut=true;try{sessionStorage.setItem('hamgam.external.loggedout','1');}catch{}}setReads(unavailable);navigate('/',true);}} />;
  if(path==='/login')return <div className="public-page" dir="rtl"><div className="auth-card"><button className="public-back" type="button" onClick={()=>navigate('/')}>→ بازگشت به صفحه اصلی</button><div className="public-logo">ه</div><h1>ورود به همگام</h1><p>به فضای کاری یکپارچه کسب‌وکار خود خوش آمدید.</p>{window.hamgamAccessToken?<button className="public-primary" type="button" onClick={()=>{externalLoggedOut=false;try{sessionStorage.removeItem('hamgam.external.loggedout');}catch{}setChecking(true);setAuthRevision(value=>value+1);}}>ورود به سامانه</button>:mode==='oidc'?<button className="public-primary" type="button" disabled={busy} onClick={()=>{setBusy(true);void beginDemoLogin().catch(()=>{setBusy(false);setLoginError('اتصال به سرویس ورود امکان‌پذیر نیست.');});}}>ورود امن به سامانه</button>:mode==='local'?<form onSubmit={e=>{e.preventDefault();if(!username.trim() || !password)return;const secret=password;setPassword('');setLoginError('');setBusy(true);void demoPasswordLogin(username.trim(),secret).then(()=>{setChecking(true);setAuthRevision(value=>value+1);}).catch(()=>setLoginError('نام کاربری یا گذرواژه معتبر نیست، یا سرویس در دسترس نیست.')).finally(()=>setBusy(false));}}><label>نام کاربری<input required autoComplete="username" value={username} onChange={e=>setUsername(e.target.value)}/></label><label>گذرواژه<span className="password-control"><input required type={showPassword?'text':'password'} autoComplete="current-password" value={password} onChange={e=>setPassword(e.target.value)}/><button type="button" onClick={()=>setShowPassword(!showPassword)}>{showPassword?'پنهان':'نمایش'}</button></span></label><button className="public-primary" disabled={busy} type="submit">{busy?'در حال ورود…':'ورود به سامانه'}</button></form>:<p role="status">سرویس ورود در دسترس نیست.</p>}{loginError && <p role="alert" className="public-error">{loginError}</p>}</div></div>;
  return <div className="landing" dir="rtl"><header><div className="landing-brand"><span className="public-logo">ه</span><strong>همگام <small>ERP</small></strong></div><button className="public-primary" type="button" onClick={()=>navigate('/login')}>ورود به سامانه</button></header><main className="landing-hero"><div><p className="landing-kicker">مدیریت یکپارچه کسب‌وکار</p><h1>همراه شما،<br/>از سفارش تا تحویل</h1><p>فرآیندهای فروش و عملیات خود را در یک فضای یکپارچه، شفاف و قابل پیگیری مدیریت کنید.</p><button className="public-primary" type="button" onClick={()=>navigate('/login')}>ورود به سامانه ←</button></div><div className="landing-art" aria-hidden="true"><div className="art-card"><span>نمای کلی عملیات</span><strong>همه چیز، در یک نگاه</strong><div className="art-bars"><i/><i/><i/><i/></div><div className="art-line"/><div className="art-line short"/></div></div></main><footer>همگام · راهکاری برای مدیریت یکپارچه کسب‌وکار</footer></div>;

}
const root=document.getElementById('root');if(root)createRoot(root).render(<React.StrictMode><CheckpointApp /></React.StrictMode>);
