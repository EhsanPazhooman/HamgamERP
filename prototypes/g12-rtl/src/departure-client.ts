import {fulfillmentPath,text,validDestination,destinationStates,type Destination,type DestinationTransport,type FulfillmentChoice} from './destination-client';
import {positiveQuantity} from './quantity-input';
import {recoveryDecimal,recoveryFingerprint} from './workflow';
import type {PendingRecord} from './PendingOperationRegistryV2';

export type DepartureBlocker={code:string;message:string};
export type DepartureReservation={id:string;remaining:string;createdAt:string};
export type DepartureLine={
  id:string;productId:string;productName:string|null;uom:string;allocated:string;departed:string;remaining:string;
  onHand:string|null;otherReserved:string|null;maximum:string|null;eligible:boolean;reservations:DepartureReservation[];
};
export type DepartureWorkspace={
  reference:FulfillmentChoice['reference'];number:string;version:string;state:keyof typeof destinationStates;
  salesOrderId:string;salesOrderNumber:string;hasOrigin:boolean;originNumber:string|null;warehouseId:string;warehouseName:string|null;
  destinationStatus:'Missing'|'Recorded'|'Unavailable';destination:Destination|null;recordedAt:string|null;
  policy:'Optional'|'Required';blockers:DepartureBlocker[];lines:DepartureLine[];
  history:{id:string;lineId:string;amount:string;occurredAt:string;reserved:string}[];
};
export type DepartureEvidence={
  fulfillment:string;line:string;version:string;warehouse:string;amount:string;uom:string;occurrence:string;
  mapping:{id:string;amount:string;uom:string}[];
};
export type DepartureEffect={
  expectedRemaining:string;expectedOnHand:string;expectedState:'InProgress';firstDeparture:boolean;reserved:string;unreserved:string;
};
export type DepartureFact={
  id:string;fulfillmentId:string;lineId:string;warehouseId:string;actorId:string;version:string;occurredAt:string;
  quantity:{amount:string;uom:string};reservations:{reservationId:string;amount:string;uom:string}[];replayed:boolean;
};

const date=(value:string)=>new Date(value);
const instant=(value:unknown)=>text(value) && Number.isFinite(date(value).getTime())?date(value).toISOString():null;
const canonical=(value:unknown)=>typeof value==='string'?recoveryDecimal(value):null;
const decimal=(value:unknown):value is string=>canonical(value)!==null;
const blockers=(value:unknown):value is DepartureBlocker[]=>Array.isArray(value) && value.every(x=>text(x?.code) && text(x.message));
const scale=10n**28n;
export function quantityValue(amount:string):bigint {
  const [whole,fraction='']=(recoveryDecimal(amount) ?? amount).split('.');
  return BigInt(whole)*scale+BigInt(fraction.padEnd(28,'0'));
}
export function quantityText(amount:bigint):string {
  const fraction=(amount%scale).toString().padStart(28,'0').replace(/0+$/,'');
  return (amount/scale).toString()+(fraction?'.'+fraction:'');
}

export function remainingReservationCapacity(line:DepartureLine, amount:string, reserved:bigint, required:boolean) {
  const requested=quantityValue(amount);
  const own=line.reservations.reduce((sum,reservation)=>sum+quantityValue(reservation.remaining),0n);
  return reserved<=requested && (!required || reserved===requested) &&
    own-reserved<=quantityValue(line.remaining)-requested && line.onHand!==null && line.otherReserved!==null &&
    own+quantityValue(line.otherReserved)-reserved<=quantityValue(line.onHand)-requested;
}

export function maxReservationInput(line:DepartureLine):Record<string,string> {
  let left=quantityValue(line.maximum ?? '0');
  return Object.fromEntries(line.reservations.map(reservation=>{
    const available=quantityValue(reservation.remaining);
    const consume=available<left?available:left;
    left-=consume;
    return [reservation.id,consume===0n?'':quantityText(consume)];
  }));
}

export const departureMessages:Record<string,string>={
  Unauthorized:'مجوز ثبت یا خواندن خروج کالا در دسترس نیست.',
  InvalidInput:'اطلاعات خروج معتبر نیست. مقدار و زمان وقوع را بررسی کنید.',
  NotFound:'اجرا، ردیف یا موجودی مبدأ قابل تأیید نیست. اطلاعات را دوباره بخوانید.',
  StaleConflict:'اجرا پس از بازبینی تغییر کرده است. اطلاعات تازه را بازبینی کنید.',
  WarehouseMismatch:'انبار مبدأ تغییر کرده است. اطلاعات تازه را بازبینی کنید.',
  InsufficientStock:'موجودی فیزیکی کافی نیست. وضعیت موجودی را دوباره بخوانید.',
  ReservationConflict:'شرایط رزرو تغییر کرده یا مقدار مصرف رزرو معتبر نیست.',
  InvalidFulfillmentState:'وضعیت فعلی اجرا اجازهٔ خروج نمی‌دهد.',
  DestinationUnavailable:'پیش از اولین خروج، مقصد معتبر تحویل را ثبت کنید.',
  InvalidOccurrence:'زمان وقوع معتبر وارد کنید. زمان خروج نمی‌تواند در آینده باشد.',
  OverDeparture:'مقدار خروج از باقیماندهٔ ردیف بیشتر است.',
  BusinessPrecondition:'ثبت خروج در شرایط فعلی مجاز نیست. اطلاعات اجرا و موجودی را دوباره بررسی کنید.',
  InProgress:'درخواست هنوز در حال بررسی است. نتیجه را دوباره بخوانید.',
  IdempotencyConflict:'تطابق با درخواست اصلی تأیید نشد. درخواست معلق حفظ شد.',
  TechnicalFailure:'خدمت موقتاً در دسترس نیست. درخواست معلق حفظ شد.',
  UnknownOutcome:'نتیجهٔ ثبت خروج مشخص نیست. ابتدا نتیجهٔ همان درخواست را بازیابی کنید.'
};
export class DepartureReadError extends Error {}

export async function readDepartureWorkspace(send:DestinationTransport,company:string,id:string,signal:AbortSignal):Promise<DepartureWorkspace> {
  const response=await send(fulfillmentPath(id)+'/departure-workspace',{method:'GET',cache:'no-store',signal});
  if(!response.ok)throw new DepartureReadError(response.status===401 || response.status===403?departureMessages.Unauthorized:
    response.status===404?departureMessages.NotFound:'خواندن وضعیت اجرا و موجودی موقتاً در دسترس نیست.');
  const view=await response.json() as DepartureWorkspace;
  if(view?.reference?.companyId!==company || view.reference.objectType!=='Fulfillment' || view.reference.id!==id ||
    !text(view.number) || !text(view.version) || !text(view.salesOrderId) || !text(view.salesOrderNumber) || !text(view.warehouseId) ||
    !Object.hasOwn(destinationStates,view.state) || !['Optional','Required'].includes(view.policy) || !blockers(view.blockers) ||
    !['Missing','Recorded','Unavailable'].includes(view.destinationStatus) ||
    (view.destinationStatus==='Recorded'? !view.destination || !validDestination(view.destination):view.destination!==null) ||
    (view.recordedAt!==null && !instant(view.recordedAt)) ||
    !Array.isArray(view.lines) || !view.lines.length || view.lines.some(line=>
      !text(line?.id) || !text(line.productId) || !text(line.uom) || ![line.allocated,line.departed,line.remaining].every(decimal) ||
      ![line.onHand,line.otherReserved,line.maximum].every(value=>value===null || decimal(value)) ||
      typeof line.eligible!=='boolean' || (line.eligible && !positiveQuantity(line.maximum ?? '')) ||
      !Array.isArray(line.reservations) || line.reservations.some(x=>!text(x?.id) || !decimal(x.remaining) || !instant(x.createdAt))) ||
    new Set(view.lines.map(line=>line.id)).size!==view.lines.length ||
    !Array.isArray(view.history) || view.history.some(x=>!text(x?.id) || !view.lines.some(line=>line.id===x.lineId) ||
      !decimal(x.amount) || !decimal(x.reserved) || !instant(x.occurredAt)))throw Error('Invalid departure workspace');
  return view;
}

export async function departureFingerprint(x:DepartureEvidence):Promise<string> {
  const amount=canonical(x?.amount), time=instant(x?.occurrence);
  if(!x || !text(x.fulfillment) || !text(x.line) || !text(x.version) || !text(x.warehouse) || !text(x.uom) ||
    !amount || !time || !Array.isArray(x.mapping))throw Error('Invalid departure request');
  const mapping=x.mapping.map(m=>{
    const n=canonical(m?.amount);
    if(!text(m?.id) || !text(m.uom) || !n)throw Error('Invalid reservation mapping');
    return [m.id,n,m.uom];
  });
  return recoveryFingerprint([x.fulfillment,x.line,x.version,x.warehouse,amount,x.uom,time,mapping]);
}

function body(input:DepartureEvidence) {
  return {
    expectedVersion:input.version,lineId:input.line,warehouseId:input.warehouse,amount:input.amount,uom:input.uom,
    occurredAt:input.occurrence,reservations:input.mapping.map(x=>({reservationId:x.id,amount:x.amount,uom:x.uom}))
  };
}
async function post(send:DestinationTransport,id:string,path:string,data:object) {
  const response=await send(fulfillmentPath(id)+path,{method:'POST',headers:{'Content-Type':'application/json'},
    cache:'no-store',signal:AbortSignal.timeout(20_000),body:JSON.stringify(data)});
  return {response,value:await response.json().catch(()=>null),trace:response.headers.get('X-Correlation-ID')};
}

export async function reviewDeparture(send:DestinationTransport,input:DepartureEvidence) {
  const {response,value}=await post(send,input.fulfillment,'/departure-readiness',body(input));
  if(!response.ok)throw new DepartureReadError(response.status>=500?'بازبینی خروج موقتاً در دسترس نیست.':
    departureMessages[value?.code] ?? 'بازبینی خروج قابل تأیید نیست.');
  if(value?.advisory!==true || value.fulfillmentId!==input.fulfillment || value.lineId!==input.line ||
    !blockers(value.blockers) || typeof value.canProceed!=='boolean')throw Error('Invalid departure review');
  if(!value.canProceed)return {blockers:value.blockers as DepartureBlocker[]};
  if(value.currentVersion!==input.version || value.warehouseId!==input.warehouse || value.uom!==input.uom ||
    value.expectedState!=='InProgress' || typeof value.firstDeparture!=='boolean' ||
    ![value.expectedRemaining,value.expectedOnHand,value.reserved,value.unreserved].every(decimal))throw Error('Invalid departure preview');
  return {effect:{expectedRemaining:value.expectedRemaining,expectedOnHand:value.expectedOnHand,expectedState:value.expectedState,
    firstDeparture:value.firstDeparture,reserved:value.reserved,unreserved:value.unreserved} as DepartureEffect};
}

export async function savedDeparture(saved:PendingRecord):Promise<DepartureEvidence|null> {
  if(!saved.departureRequest)return null;
  const input=JSON.parse(saved.departureRequest) as DepartureEvidence;
  if(input.fulfillment!==saved.target || input.version!==saved.expectedVersion || await departureFingerprint(input)!==saved.contextIdentity)
    throw Error('Invalid saved departure request');
  return input;
}

export async function departureCommand(send:DestinationTransport,saved:PendingRecord,mode:'submit'|'read'|'close',input?:DepartureEvidence) {
  if(mode==='submit' && (!input || input.fulfillment!==saved.target || input.version!==saved.expectedVersion ||
    await departureFingerprint(input)!==saved.contextIdentity))throw Error('Invalid departure submission');
  const {response,value,trace}=await post(send,saved.target,mode==='submit'?'/departures':mode==='close'?'/close-departure-key':'/recover-departure-key',
    {idempotencyKey:saved.key,...(mode==='submit' && input?body(input):{})});
  if((mode!=='submit' && response.ok || mode==='submit' && response.status===409) && value?.code==='NotApplied')
    return {kind:'closed' as const};
  if(!response.ok)return {kind:'failure' as const,status:response.status,code:typeof value?.code==='string'?value.code:'UnknownOutcome',trace};
  const original=mode==='submit'?input:value?.originalRequest as DepartureEvidence|undefined;
  const fact=(mode==='submit'?value:value?.departure) as DepartureFact;
  // Older receipts carry the mapping in originalRequest. The current material response returns it as well.
  const actualMapping=fact?.reservations ?? (mode!=='submit' && original?.mapping?.map(x=>({reservationId:x.id,amount:x.amount,uom:x.uom})));
  if(!original || original.fulfillment!==saved.target || original.version!==saved.expectedVersion ||
    await departureFingerprint(original)!==saved.contextIdentity || !fact || !text(fact.id) || !text(fact.version) ||
    typeof fact.replayed!=='boolean' || (mode!=='submit' && (value.replayed!==true || !fact.replayed)) ||
    fact.fulfillmentId!==saved.target || fact.actorId!==saved.actorId || fact.lineId!==original.line ||
    fact.warehouseId!==original.warehouse || fact.quantity?.uom!==original.uom ||
    canonical(fact.quantity?.amount)!==canonical(original.amount) || instant(fact.occurredAt)!==instant(original.occurrence) ||
    !Array.isArray(actualMapping) || actualMapping.length!==original.mapping.length || actualMapping.some((x,i)=>
      x?.reservationId!==original.mapping[i].id || canonical(x.amount)!==canonical(original.mapping[i].amount) || x.uom!==original.mapping[i].uom))
    throw Error('Invalid departure outcome');
  return {kind:'success' as const,fact:{...fact,reservations:actualMapping}};
}
