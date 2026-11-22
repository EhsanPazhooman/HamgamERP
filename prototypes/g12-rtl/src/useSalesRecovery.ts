import {useEffect,useRef,useState} from 'react';
import {recoveryFingerprint,useWorkflow,type WorkflowPending,type StoredWorkflowPending} from './workflow';
import {listPending,registerPending,resolvePending,clearResolved} from './PendingOperationRegistryV2';
import {usePendingSelection} from './usePendingSelection';

type Operation='SAL-13'|'SAL-14'|'SAL-15';
export function useSalesRecovery(send:(path:string,init:RequestInit)=>Promise<Response>,operations:readonly Operation[],canSelect:()=>boolean,focusId:string) {
  const workflow=useWorkflow();const [scope,setScope]=useState<{companyId:string;actorId:string}|null>(null);const [pending,setPending]=useState<StoredWorkflowPending|null>(null);const reference=useRef<StoredWorkflowPending|null>(null);
  const operationKey=operations.join(',');
  usePendingSelection(scope,operations,saved=>{if(!canSelect())return false;reference.current=saved;setPending(saved);workflow?.setUncertain('sales-recovery');return true;},focusId);
  useEffect(()=>{let active=true;void send('/candidate/checkpoint/capabilities',{method:'GET',cache:'no-store'}).then(r=>r.ok?r.json():null).then(v=>{if(!active || typeof v?.companyId!=='string' || !v.companyId || typeof v?.actorId!=='string' || !v.actorId)return;const identity={companyId:v.companyId,actorId:v.actorId};setScope(identity);try{const saved=listPending(identity).find(x=>operations.includes(x.operation as Operation));if(saved){reference.current=saved;setPending(saved);workflow?.setUncertain('sales-recovery');}}catch{workflow?.setUncertain('sales-recovery');}}).catch(()=>{});return ()=>{active=false;};},[send,operationKey]);
  async function begin(operation:Operation,target:string,key:string,expectedVersion:string,values:unknown[]):Promise<boolean>{if(!scope || !target || !key || !expectedVersion || workflow?.uncertain)return false;try{const input:WorkflowPending={...scope,operation,target,key,expectedVersion,submittedAt:new Date().toISOString(),contextIdentity:await recoveryFingerprint(values)};const saved=registerPending(input);reference.current=saved;setPending(saved);workflow?.setUncertain('sales-recovery');return true;}catch{return false;}}
  async function matches(fact:{actorId:string;orderId:string},originalVersion:string,values:unknown[]):Promise<boolean>{const saved=reference.current;return !!saved && fact.actorId===saved.actorId && fact.orderId===saved.target && originalVersion===saved.expectedVersion && await recoveryFingerprint(values)===saved.contextIdentity;}
  function clear(){const saved=reference.current;if(!saved)throw Error('Pending missing');resolvePending(saved,saved.recordId);clearResolved(saved,saved.recordId);const next=listPending(saved).find(x=>operations.includes(x.operation as Operation));reference.current=next ?? null;setPending(next ?? null);workflow?.setUncertain(listPending(saved).length?'sales-recovery':null);}
  return {pending,begin,matches,clear};
}
