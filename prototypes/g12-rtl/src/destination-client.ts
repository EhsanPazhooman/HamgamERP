import {recoveryDecimal,recoveryFingerprint} from './workflow';
import type {PendingRecord} from './PendingOperationRegistryV2';

export type Destination={context:string;locality:string;fullAddress:string};
export type DestinationTransport=(path:string,init:RequestInit)=>Promise<Response>;
export type FulfillmentChoice={reference:{id:string;companyId:string;objectType:'Fulfillment'};displayName:string};
export const destinationStates={Planned:'برنامه‌ریزی‌شده',InProgress:'در حال اجرا',Completed:'تکمیل‌شده',Cancelled:'لغوشده'};
export type DestinationWorkspace={
  reference:FulfillmentChoice['reference'];number:string;version:string;state:keyof typeof destinationStates;
  salesOrderId:string;warehouseId:string;destinationStatus:'Missing'|'Recorded'|'Unavailable';destination:Destination|null;
  recordedAt:string|null;canEdit:boolean;canReviewDeparture:boolean;
  lines:{id:string;salesOrderLineId:string;amount:string;uom:string}[];
};
export type DestinationOutcome={destination:Destination;number:string;recordedAt:string;version:string};
export const emptyDestination:Destination={context:'',locality:'',fullAddress:''};
export const text=(value:unknown):value is string=>typeof value==='string' && !!value.trim();
const validField=(value:unknown):value is string=>text(value) && !/[\x00-\x08\x0b\x0c\x0e-\x1f\x7f-\x9f]/.test(value);
export const validDestination=(value:Destination)=>validField(value.context) && validField(value.locality) && validField(value.fullAddress);
const checkpoint='/candidate/checkpoint';
export const fulfillmentPath=(id:string)=>checkpoint+'/fulfillments/'+encodeURIComponent(id);
export const choicePath=checkpoint+'/destination-fulfillments';
const validDate=(value:unknown):value is string=>text(value) && Number.isFinite(Date.parse(value));
export class DestinationReadError extends Error {}

export async function readDestination(send:DestinationTransport,company:string,id:string,signal?:AbortSignal):Promise<DestinationWorkspace>{
  const response=await send(fulfillmentPath(id)+'/destination-workspace',{method:'GET',cache:'no-store',signal});
  if(response.status===401 || response.status===403)throw new DestinationReadError('مجوز خواندن جزئیات این اجرا در دسترس نیست.');
  if(response.status===404)throw new DestinationReadError('اجرای انتخاب‌شده یافت نشد.');
  if(!response.ok)throw new DestinationReadError('خواندن اطلاعات اجرا در دسترس نیست.');
  const view=await response.json() as DestinationWorkspace;
  if(view?.reference?.companyId!==company || view.reference.id!==id || view.reference.objectType!=='Fulfillment' ||
    !text(view.number) || !text(view.version) || !Object.hasOwn(destinationStates,view.state) ||
    !text(view.salesOrderId) || !text(view.warehouseId) || typeof view.canEdit!=='boolean' || typeof view.canReviewDeparture!=='boolean' ||
    !['Missing','Recorded','Unavailable'].includes(view.destinationStatus) ||
    (view.destinationStatus==='Recorded'?!view.destination || !validDestination(view.destination):view.destination!==null) ||
    (view.recordedAt!==null && !validDate(view.recordedAt)) || !Array.isArray(view.lines) || !view.lines.length ||
    view.lines.some(line=>!text(line?.id) || !text(line.salesOrderLineId) || !text(line.uom) ||
      !text(line.amount) || !recoveryDecimal(line.amount) || recoveryDecimal(line.amount)==='0') ||
    new Set(view.lines.map(line=>line.id)).size!==view.lines.length ||
    new Set(view.lines.map(line=>line.salesOrderLineId)).size!==view.lines.length)
    throw new DestinationReadError('جزئیات اجرا قابل تأیید نیست.');
  return view;
}

export const destinationFingerprint=(target:string,version:string,value:Destination)=>
  recoveryFingerprint([target,version,value.context,value.locality,value.fullAddress]);

export async function destinationCommand(send:DestinationTransport,saved:PendingRecord,input?:Destination){
  const path=fulfillmentPath(saved.target)+(input?'/destination-correlated':'/recover-destination-key');
  const response=await send(path,{method:'POST',headers:{'Content-Type':'application/json'},cache:'no-store',
    body:JSON.stringify(input?{...input,expectedVersion:saved.expectedVersion,idempotencyKey:saved.key}:{idempotencyKey:saved.key})});
  const value=await response.json().catch(()=>null);
  if(!response.ok)return {kind:'failure' as const,status:response.status,code:value?.code as unknown};
  const decode=(field:unknown)=>{
    if(!text(field))throw Error();
    return JSON.parse(new TextDecoder('utf-8',{fatal:true}).decode(Uint8Array.from(atob(field),x=>x.charCodeAt(0))));
  };
  const context=decode(value?.destination?.contextBase64), address=decode(value?.destination?.addressBase64);
  const destination:Destination={context:context?.Context,locality:address?.Locality,fullAddress:address?.FullAddress};
  if(value?.id!==saved.target || value.actorId!==saved.actorId || value.expectedVersion!==saved.expectedVersion ||
    !text(value.number) || !text(value.version) || !validDate(value.recordedAt) || typeof value.replayed!=='boolean' || (!input && !value.replayed) ||
    context?.Schema!==1 || address?.Schema!==1 || !validDestination(destination) ||
    await destinationFingerprint(saved.target,value.expectedVersion,destination)!==saved.contextIdentity)throw Error();
  return {kind:'success' as const,outcome:{destination,number:value.number,recordedAt:value.recordedAt,version:value.version} satisfies DestinationOutcome};
}
