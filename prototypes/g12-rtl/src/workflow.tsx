import {createContext,useContext} from 'react';

// Client navigation context only. Every value comes from an authenticated owner response.
export type Workflow={companyId?:string;customerId?:string;customerVersion?:string;salesId?:string;salesVersion?:string;fulfillmentId?:string;fulfillmentVersion?:string;warehouseId?:string;lineId?:string;uom?:string;reservationId?:string;reservationVersion?:string;departureId?:string;shipmentId?:string;deliveryId?:string;documentId?:string};
export type WorkflowContextValue={current:Workflow;update:(patch:Partial<Workflow>)=>void;uncertain:string|null;setUncertain:(owner:string|null)=>void};
export const WorkflowContext=createContext<WorkflowContextValue|null>(null);
export function useWorkflow(){return useContext(WorkflowContext);}
