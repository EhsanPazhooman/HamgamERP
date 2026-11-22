import {createContext,useContext} from 'react';

// Client navigation context only. Every value comes from an authenticated owner response.
export type Workflow={companyId?:string;customerId?:string;customerVersion?:string;salesId?:string;salesVersion?:string;fulfillmentId?:string;fulfillmentVersion?:string;warehouseId?:string;lineId?:string;uom?:string;reservationId?:string;reservationVersion?:string;departureId?:string;shipmentId?:string;deliveryId?:string;documentId?:string};
export type WorkflowContextValue={current:Workflow;update:(patch:Partial<Workflow>)=>void;uncertain:string|null;setUncertain:(owner:string|null)=>void};
export const WorkflowContext=createContext<WorkflowContextValue|null>(null);
export function useWorkflow(){return useContext(WorkflowContext);}

// Only the server-issued identity, operation and replay key are retained. The
// business proposal remains on the server in the original outcome record.
export type WorkflowPending={companyId:string;actorId:string;operation:'WF-01'|'WF-02'|'CFG-04'|'SAL-13'|'SAL-14'|'SAL-15'|'CO-create'|'CO-accept'|'ShipmentRecord';key:string;submittedAt:string;target:string;action?:string;contextIdentity?:string;decision?:string;prerequisite?:string;expectedRevision?:number;expectedVersion?:string};
export const workflowPendingStorage='hamgam.workflow.pending.v1';
export function readWorkflowPending():WorkflowPending|null {
  const raw=localStorage.getItem(workflowPendingStorage);if(raw===null)return null;
  const value:unknown=JSON.parse(raw);
  if(!value || typeof value!=='object')throw new Error('Invalid pending operation');
  const v=value as Record<string,unknown>;
  if(typeof v.companyId!=='string' || !v.companyId || typeof v.actorId!=='string' || !v.actorId || !['WF-01','WF-02','CFG-04','SAL-13','SAL-14','SAL-15','CO-create','CO-accept','ShipmentRecord'].includes(String(v.operation)) || typeof v.key!=='string' || !v.key || v.key.length>200 || typeof v.submittedAt!=='string' || !Number.isFinite(Date.parse(v.submittedAt)) || typeof v.target!=='string' || !v.target || (v.operation==='WF-01' && (typeof v.action!=='string' || !v.action || typeof v.contextIdentity!=='string' || !v.contextIdentity || (v.decision!=='Approved' && v.decision!=='Rejected') || (v.prerequisite!==undefined && (typeof v.prerequisite!=='string' || !v.prerequisite)))) || (v.operation==='CFG-04' && (typeof v.expectedRevision!=='number' || !Number.isSafeInteger(v.expectedRevision) || v.expectedRevision<0 || typeof v.contextIdentity!=='string' || !v.contextIdentity)) || (String(v.operation).startsWith('SAL-') && (typeof v.expectedVersion!=='string' || !v.expectedVersion || typeof v.contextIdentity!=='string' || !v.contextIdentity)) || (v.operation==='CO-create' && (typeof v.contextIdentity!=='string' || !v.contextIdentity)) || (v.operation==='CO-accept' && (typeof v.expectedVersion!=='string' || !v.expectedVersion)) || (v.operation==='ShipmentRecord' && (typeof v.expectedVersion!=='string' || !v.expectedVersion || typeof v.contextIdentity!=='string' || !v.contextIdentity)))throw new Error('Invalid pending operation');
  return v as WorkflowPending;
}
export function hasWorkflowPending():boolean {try{return localStorage.getItem(workflowPendingStorage)!==null;}catch{return false;}}
export async function recoveryFingerprint(values:unknown[]):Promise<string> {const bytes=new TextEncoder().encode(JSON.stringify(values));const hash=await crypto.subtle.digest('SHA-256',bytes);return Array.from(new Uint8Array(hash),b=>b.toString(16).padStart(2,'0')).join('');}
export function recoveryDecimal(value:string):string|null {const match=/^(\d+)(?:\.(\d+))?(?:[eE]([+-]?\d+))?$/.exec(value);if(!match)return null;const exponent=Number(match[3] ?? 0);if(!Number.isSafeInteger(exponent) || Math.abs(exponent)>128)return null;const digits=match[1]+(match[2] ?? '');const point=match[1].length+exponent;const whole=point<=0?'0':point>=digits.length?digits+'0'.repeat(point-digits.length):digits.slice(0,point);const fraction=point<=0?'0'.repeat(-point)+digits:point>=digits.length?'':digits.slice(point);const w=whole.replace(/^0+(?=\d)/,'');const f=fraction.replace(/0+$/,'');return f?`${w}.${f}`:w;}
