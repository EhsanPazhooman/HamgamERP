import React, {useEffect,useState} from 'react';
import { createRoot } from 'react-dom/client';
import { App } from './App';
import {OrderReadClient} from './order-read-client';
import type {OrderReadService} from './OrderReadScreen';
import './styles.css';

declare global { interface Window { hamgamAccessToken?: () => Promise<string|null>; } }
const unavailable:OrderReadService={customer:async()=>({kind:'failure',code:'Unauthorized'}),sales:async()=>({kind:'failure',code:'Unauthorized'})};
function CheckpointApp() {
  const [reads,setReads]=useState<OrderReadService>(unavailable);
  useEffect(()=>{
    let active=true;
    let materialInFlight=false;
    const send=async (path:string,init:RequestInit)=>{
      const material=(init.method ?? 'GET').toUpperCase()==='POST' && !path.endsWith('/departure-readiness');
      if(material && materialInFlight) return new Response(JSON.stringify({code:'InProgress'}),{status:409,headers:{'Content-Type':'application/json'}});
      if(material) materialInFlight=true;
      try {
      const token=await window.hamgamAccessToken?.();
      if(!token) return new Response(null,{status:401});
      const headers=new Headers(init.headers); headers.set('Authorization',`Bearer ${token}`);
      return await fetch(path,{...init,headers});
      } finally {if(material) materialInFlight=false;}
    };
    void (async()=>{ try {
      const response=await send('/candidate/checkpoint/capabilities',{method:'GET',cache:'no-store'});
      if(!response.ok) return;
      const data=await response.json() as {companyId?:unknown};
      if(typeof data.companyId!=='string' || !data.companyId.trim()) return;
      const client=new OrderReadClient(send,data.companyId);
      if(active) setReads({customer:client.customer.bind(client),sales:client.sales.bind(client),document:client.document.bind(client),commandTransport:send});
    } catch { /* The workspace stays unavailable without a trusted session. */ } })();
    return ()=>{active=false;};
  },[]);
  return <App orderReads={reads} />;
}
createRoot(document.getElementById('root')!).render(<React.StrictMode><CheckpointApp /></React.StrictMode>);
