import {quantityValue} from './departure-client';
import {text,type destinationStates,type DestinationTransport} from './destination-client';
import type {PendingRecord} from './PendingOperationRegistryV2';
import {recoveryFingerprint} from './workflow';

type Ref<T>={companyId:string;objectType:T;id:string};
export type DeliveryInput={expectedVersion:string;receiver:string;occurredAt:string};
type Line={id:string;productId:string;productName:string|null;uom:string;allocated:string;departed:string;undeparted:string;
  delivered:string;fulfilled:string;remainingCommitment:string;predictedFulfilled:string|null;predictedRemaining:string|null};
export type DeliveryWorkspace={reference:Ref<'Fulfillment'>;number:string;version:string;state:keyof typeof destinationStates;salesOrder:Ref<'SalesOrder'>;
  salesOrderNumber:string;hasOrigin:boolean;originNumber:string|null;customerName:string|null;warehouseName:string|null;
  destinationStatus:string;destination:{context:string;locality:string;fullAddress:string}|null;recordedAt:string|null;protectedDestination:boolean;
  blockers:string[];lines:Line[];prediction:{state:'Completed';documentCount:1}|null;
  outcome:{delivery:Ref<'Delivery'>;document:Ref<'DeliveryDocument'>;documentNumber:string;receiver:string;occurredAt:string;actorId:string}|null};

export const deliveryMessages:Record<string,string>={
  Unauthorized:'مجوز ثبت تحویل موفق در دسترس نیست.',
  NotFound:'اجرای انتخاب‌شده یافت نشد.',
  NotInProgress:'اجرا باید در حال انجام باشد.',
  DepartureIncomplete:'خروج فیزیکی همهٔ ردیف‌ها باید تکمیل شود.',
  DestinationUnavailable:'مقصد معتبر تحویل در دسترس نیست.',
  AlreadyDelivered:'تحویل موفق این اجرا قبلاً ثبت شده است.',
  FinalSalesOrder:'سفارش فروش نهایی شده است.',
  InvalidReceiver:'نام دریافت‌کننده را حداکثر در ۲۰۰ نویسه و بدون نویسهٔ کنترلی وارد کنید.',
  InvalidOccurrence:'تاریخ و ساعت معتبر وارد کنید. زمان وقوع نمی‌تواند در آینده باشد.',
  InvalidInput:'اطلاعات تحویل معتبر نیست.',
  StaleConflict:'اطلاعات اجرا تغییر کرده است. با اطلاعات تازه دوباره بازبینی کنید.',
  BusinessPrecondition:'شرایط ثبت تحویل برقرار نیست. اطلاعات به‌روز اجرا را بررسی کنید.',
  UnknownOutcome:'نتیجهٔ ثبت هنوز مشخص نیست. نتیجهٔ همان درخواست را بازیابی کنید.',
};

export function validReceiver(value:string):boolean {
  return value.trim().length>0 && value.length<=200 && !/[\u0000-\u001f\u007f-\u009f]/.test(value);
}
const path=(id:string)=>'/candidate/checkpoint/fulfillments/'+encodeURIComponent(id);
const post=(payload:object):RequestInit=>({method:'POST',headers:{'Content-Type':'application/json'},cache:'no-store',body:JSON.stringify(payload)});
const instant=(value:unknown)=>typeof value==='string' && Number.isFinite(Date.parse(value))?new Date(value).toISOString():null;
const quantity=(value:unknown):value is string=>typeof value==='string' && /^\d+(\.\d{1,28})?$/.test(value);
const ref=(value:Ref<string>|undefined,company:string,type:string)=>value?.companyId===company && value.objectType===type && text(value.id);

export class DeliveryReadError extends Error {
  constructor(readonly code:string){super(deliveryMessages[code] ?? 'خواندن اطلاعات تحویل در دسترس نیست.');}
}

export async function readDelivery(send:DestinationTransport,company:string,id:string,signal:AbortSignal,input?:DeliveryInput):Promise<DeliveryWorkspace> {
  const response=await send(path(id)+(input?'/delivery-review':'/delivery-workspace'),
    {...(input?post(input):{method:'GET',cache:'no-store' as const}),signal});
  const view=await response.json().catch(()=>null) as DeliveryWorkspace|null;
  if(!response.ok)throw new DeliveryReadError((view as {code?:string}|null)?.code ?? (response.status===403?'Unauthorized':'Unavailable'));
  if(!view || !ref(view.reference,company,'Fulfillment') || view.reference.id!==id ||
    !text(view.number) || !text(view.salesOrderNumber) || !ref(view.salesOrder,company,'SalesOrder') || !text(view.version) ||
    !['Planned','InProgress','Completed','Cancelled'].includes(view.state) ||
    !Array.isArray(view.blockers) || view.blockers.some(x=>!text(x)) || !Array.isArray(view.lines) || !view.lines.length ||
    view.lines.some(x=>!text(x?.id) || !text(x.productId) || !text(x.uom) ||
      ![x.allocated,x.departed,x.undeparted,x.delivered,x.fulfilled,x.remainingCommitment].every(quantity)) ||
    (view.destinationStatus==='Recorded' && (!text(view.destination?.context) || !text(view.destination?.locality) || !text(view.destination?.fullAddress))) ||
    (view.recordedAt && !instant(view.recordedAt)) || (view.state==='Completed')!==!!view.outcome ||
    (view.outcome && (!ref(view.outcome.delivery,company,'Delivery') || !ref(view.outcome.document,company,'DeliveryDocument') ||
      !text(view.outcome.documentNumber) || !text(view.outcome.receiver) || !instant(view.outcome.occurredAt) || !text(view.outcome.actorId))) ||
    (input && (view.version!==input.expectedVersion || (!view.blockers.length && (!view.prediction || view.prediction.state!=='Completed' ||
      view.prediction.documentCount!==1 || view.lines.some(x=>!quantity(x.predictedFulfilled) || !quantity(x.predictedRemaining)))))))
    throw new DeliveryReadError('Unavailable');
  return view;
}

export function deliveryFingerprint(id:string,input:DeliveryInput){
  return recoveryFingerprint([id,input.expectedVersion,input.receiver,input.occurredAt]);
}

export async function storedDelivery(saved:PendingRecord):Promise<DeliveryInput|null> {
  if(!saved.deliveryRequest)return null;
  const input=JSON.parse(saved.deliveryRequest) as DeliveryInput;
  if(input.expectedVersion!==saved.expectedVersion || !validReceiver(input.receiver) || instant(input.occurredAt)!==input.occurredAt ||
    await deliveryFingerprint(saved.target,input)!==saved.contextIdentity)throw Error('Invalid stored delivery request');
  return input;
}

const rejected:Record<number,string[]>={400:['InvalidInput'],403:['Unauthorized'],404:['NotFound'],
  409:['StaleConflict'],422:['BusinessPrecondition','InvalidOccurrence','InvalidReceiver']};
export async function deliveryCommand(send:DestinationTransport,saved:PendingRecord,input?:DeliveryInput,close=false){
  const response=await send(path(saved.target)+(input?'/delivery':close?'/close-delivery-key':'/recover-delivery-key'),
    post(input?{...input,idempotencyKey:saved.key}:{idempotencyKey:saved.key}));
  const body=await response.json().catch(()=>null);
  if((!input && response.ok || input && response.status===409) && body?.code==='NotApplied')return {kind:'closed' as const};
  if(response.ok && text(body?.deliveryId) && text(body.documentId) && text(body.number) && text(body.version)){
    const original=body.originalRequest;
    const at=instant(original?.occurrence);
    if(input || (body.replayed===true && body.fulfillmentId===saved.target && body.actorId===saved.actorId &&
      original?.fulfillment===saved.target && original.version===saved.expectedVersion && text(original.receiver) &&
      original.receiver===body.receiver && at && instant(body.occurredAt)===at &&
      await deliveryFingerprint(saved.target,{expectedVersion:original.version,receiver:original.receiver,occurredAt:at})===saved.contextIdentity))
      return {kind:'success' as const,deliveryId:body.deliveryId as string,documentId:body.documentId as string};
  }
  const code=typeof body?.code==='string'?body.code:'UnknownOutcome';
  return {kind:'failure' as const,code,definite:rejected[response.status]?.includes(code) ?? false};
}

export function physicallyReady(line:Line){return quantityValue(line.undeparted)===0n;}
