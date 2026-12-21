import {createContext,useContext} from 'react';
import {hasAnyPending,type PendingInput,type PendingRecord,type PendingOperation,type OperationDependencies} from './PendingOperationRegistryV2';

// Client navigation context only. Every value comes from an authenticated owner response.
export type Workflow={companyId?:string;customerId?:string;customerVersion?:string;customerNumber?:{id:string;value:string};salesId?:string;salesVersion?:string;salesNumber?:{id:string;value:string};fulfillmentId?:string;fulfillmentVersion?:string;warehouseId?:string;lineId?:string;uom?:string;reservationId?:string;reservationVersion?:string;departureId?:string;shipmentId?:string;deliveryId?:string;documentId?:string};
export type WorkflowContextValue={current:Workflow;update:(patch:Partial<Workflow>)=>void;uncertain:string|null;setUncertain:(owner:string|null)=>void;blocks?:(operation:PendingOperation,target:string,deps?:OperationDependencies)=>boolean;navigateToJourney?:()=>void};
export const WorkflowContext=createContext<WorkflowContextValue|null>(null);
export function useWorkflow(){return useContext(WorkflowContext);}

// Only the server-issued identity, operation and replay key are retained. The
// business proposal remains on the server in the original outcome record.
export type WorkflowPending=PendingInput;
export type StoredWorkflowPending=PendingRecord;
export const hasWorkflowPending=hasAnyPending;
export async function recoveryFingerprint(values:unknown[]):Promise<string> {const bytes=new TextEncoder().encode(JSON.stringify(values));const hash=await crypto.subtle.digest('SHA-256',bytes);return Array.from(new Uint8Array(hash),b=>b.toString(16).padStart(2,'0')).join('');}
export function recoveryDecimal(value:string):string|null {const match=/^(\d+)(?:\.(\d+))?(?:[eE]([+-]?\d+))?$/.exec(value);if(!match)return null;const exponent=Number(match[3] ?? 0);if(!Number.isSafeInteger(exponent) || Math.abs(exponent)>128)return null;const digits=match[1]+(match[2] ?? '');const point=match[1].length+exponent;const whole=point<=0?'0':point>=digits.length?digits+'0'.repeat(point-digits.length):digits.slice(0,point);const fraction=point<=0?'0'.repeat(-point)+digits:point>=digits.length?'':digits.slice(point);const w=whole.replace(/^0+(?=\d)/,'');const f=fraction.replace(/0+$/,'');return f?`${w}.${f}`:w;}
