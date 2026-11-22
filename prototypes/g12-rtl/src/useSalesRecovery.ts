import {useEffect,useRef,useState} from 'react';
import {readWorkflowPending,recoveryFingerprint,useWorkflow,workflowPendingStorage,type WorkflowPending} from './workflow';

type Operation='SAL-13'|'SAL-14'|'SAL-15';
export function useSalesRecovery(send:(path:string,init:RequestInit)=>Promise<Response>,operations:readonly Operation[]) {
  const workflow=useWorkflow();const [scope,setScope]=useState<{companyId:string;actorId:string}|null>(null);const [pending,setPending]=useState<WorkflowPending|null>(null);const reference=useRef<WorkflowPending|null>(null);
  const operationKey=operations.join(',');
  useEffect(()=>{let active=true;void send('/candidate/checkpoint/capabilities',{method:'GET',cache:'no-store'}).then(r=>r.ok?r.json():null).then(v=>{if(!active || typeof v?.companyId!=='string' || !v.companyId || typeof v?.actorId!=='string' || !v.actorId)return;setScope({companyId:v.companyId,actorId:v.actorId});try{const saved=readWorkflowPending();if(saved && saved.companyId===v.companyId && saved.actorId===v.actorId && operations.includes(saved.operation as Operation)){reference.current=saved;setPending(saved);workflow?.setUncertain('sales-recovery');}else if(saved && (saved.companyId!==v.companyId || saved.actorId!==v.actorId)){localStorage.removeItem(workflowPendingStorage);workflow?.setUncertain(null);}}catch{workflow?.setUncertain('sales-recovery');}}).catch(()=>{});return ()=>{active=false;};},[send,operationKey]);
  async function begin(operation:Operation,target:string,key:string,expectedVersion:string,values:unknown[]):Promise<boolean>{if(!scope || !target || !key || !expectedVersion || workflow?.uncertain)return false;try{const saved:WorkflowPending={...scope,operation,target,key,expectedVersion,submittedAt:new Date().toISOString(),contextIdentity:await recoveryFingerprint(values)};if(localStorage.getItem(workflowPendingStorage)!==null)return false;localStorage.setItem(workflowPendingStorage,JSON.stringify(saved));reference.current=saved;setPending(saved);workflow?.setUncertain('sales-recovery');return true;}catch{return false;}}
  async function matches(fact:{actorId:string;orderId:string},originalVersion:string,values:unknown[]):Promise<boolean>{const saved=reference.current;return !!saved && fact.actorId===saved.actorId && fact.orderId===saved.target && originalVersion===saved.expectedVersion && await recoveryFingerprint(values)===saved.contextIdentity;}
  function clear(){localStorage.removeItem(workflowPendingStorage);reference.current=null;setPending(null);workflow?.setUncertain(null);}
  return {pending,begin,matches,clear};
}
