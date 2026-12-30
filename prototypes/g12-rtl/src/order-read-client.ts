import type {AcceptedPricing} from './AcceptancePricing';
import type {BundleSnapshot} from './BundleItems';
import {latinDigits,savedMoney} from './sales-money';
// Scoped SAL-02/SAL-09 read transport. Not registered by the prototype or a production entry point.
export type OrderReadRef = Readonly<{companyId:string;objectType:'CustomerOrder'|'SalesOrder'|'CustomerRelationship'|'Fulfillment'|'Delivery'|'DeliveryDocument';id:string}>;
export type OrderQuantity = Readonly<{amount:string;uom:string}>;
export type CustomerOrderFacts = Readonly<{businessNumber:string;relationship:OrderReadRef;state:'Open'|'Accepted'|'Rejected';notes?:string|null;pricing?:AcceptedPricing|null;lines:ReadonlyArray<{lineId:string;productId:string;quantity:OrderQuantity;bundle?:BundleSnapshot|null}>}>;
export type SalesOrderFacts = Readonly<{businessNumber:string;relationship:OrderReadRef;state:'Draft'|'Committed'|'Cancelled'|'Closed';source?:OrderReadRef|null;finalization?:Readonly<{state:'Cancelled'|'Closed';actorId:string;at:string;reason?:string|null}>|null;lines:ReadonlyArray<{lineId:string;sourceLineId?:string|null;productId:string;quantity:OrderQuantity;price?:Readonly<{amount:string;currency:string}>|null;lineAmount?:Readonly<{amount:string;currency:string}>|null}>;orderTotal?:Readonly<{amount:string;currency:string}>|null;grossTotal?:Readonly<{amount:string;currency:string}>|null;discount?:Readonly<{amount:string;currency:string}>|null;netTotal?:Readonly<{amount:string;currency:string}>|null;commitment?:Readonly<{actorId:string;at:string;partyKind:'Person'|'Company';partyId:string;lines:ReadonlyArray<{lineId:string;sourceLineId?:string|null;productId:string;productKind:'Good'|'Service';quantity:OrderQuantity;price:Readonly<{amount:string;currency:string}>}>}>}>;
export type OrderView<T> = Readonly<{ref:OrderReadRef;version:string;facts:T}>;
export type OrderReadResult<T> = {kind:'success';value:OrderView<T>} | {kind:'failure';code:'Unauthorized'|'Forbidden'|'NotFound'|'InvalidInput'|'TechnicalFailure'};
export type DeliveryDocumentFacts = Readonly<{document:OrderReadRef;businessNumber:string;delivery:OrderReadRef;fulfillment:OrderReadRef;receiver:string;actorId:string;occurredAt:string;destinationSnapshotBase64:string;salesOrderId?:string;customerOrderId?:string|null;salesOrderNumber?:string;customerOrderNumber?:string|null;customerAcceptance?:{actorId:string;occurredAt:string}|null;commitment?:{actorId:string;occurredAt:string};departures?:ReadonlyArray<{id:string;lineId:string;actorId:string;occurredAt:string;quantity:OrderQuantity}>|null;lines:ReadonlyArray<{fulfillmentLineId:string;salesOrderLineId:string;customerOrderLineId?:string|null;productId?:string;quantity:OrderQuantity}>}>;
export type DeliveryDocumentResult = {kind:'success';value:DeliveryDocumentFacts} | {kind:'failure';code:'Unauthorized'|'Forbidden'|'NotFound'|'InvalidInput'|'TechnicalFailure'};

// The caller supplies transport and an already server-established company for response validation;
// it is never sent as proof of identity. No auth provider or production endpoint is chosen here.
export class OrderReadClient {
  constructor(private readonly send:(path:string,init:RequestInit)=>Promise<Response>,private readonly expectedCompany:string) {}
  async customerByNumber(number:string,signal?:AbortSignal):Promise<OrderReadResult<CustomerOrderFacts>> {
    const query=number.trim(); if(!query || !this.expectedCompany) return {kind:'failure',code:'InvalidInput'};
    try {
      const response=await this.send(`/candidate/customer-orders/by-number?${new URLSearchParams({number:query})}`,{method:'GET',signal,cache:'no-store'});
      if(!response.ok) return {kind:'failure',code:response.status===401?'Unauthorized':response.status===403?'Forbidden':response.status===404?'NotFound':response.status===400?'InvalidInput':'TechnicalFailure'};
      const value=await response.json() as OrderView<CustomerOrderFacts>;
      if(!value || value.ref?.companyId!==this.expectedCompany || value.ref.objectType!=='CustomerOrder' || !value.ref.id || typeof value.facts?.businessNumber!=='string' || !value.facts.businessNumber) return {kind:'failure',code:'TechnicalFailure'};
      const verified=await this.customer(value.ref.id,signal);
      return verified.kind==='success' && verified.value.facts.businessNumber!==value.facts.businessNumber ? {kind:'failure',code:'TechnicalFailure'} : verified;
    } catch(e) { if(signal?.aborted) throw e; return {kind:'failure',code:'TechnicalFailure'}; }
  }
  private async get<T>(path:string,id:string,type:'CustomerOrder'|'SalesOrder',signal?:AbortSignal):Promise<OrderReadResult<T>> {
    if(!id || !this.expectedCompany) return {kind:'failure',code:'InvalidInput'};
    try {
      const r=await this.send(path,{method:'GET',signal,cache:'no-store'});
      if(!r.ok) return {kind:'failure',code:r.status===401?'Unauthorized':r.status===403?'Forbidden':r.status===404?'NotFound':r.status===400?'InvalidInput':'TechnicalFailure'};
      if(r.status!==200) return {kind:'failure',code:'TechnicalFailure'};
      const v=await r.json() as OrderView<T>;
      if(!v || v.ref?.companyId!==this.expectedCompany || v.ref.objectType!==type || v.ref.id!==id || typeof v.version!=='string' || !v.version.trim() || !v.facts || typeof v.facts!=='object') return {kind:'failure',code:'TechnicalFailure'};
      return {kind:'success',value:v};
    } catch(e) { if(signal?.aborted) throw e; return {kind:'failure',code:'TechnicalFailure'}; }
  }
  async customer(id:string,signal?:AbortSignal):Promise<OrderReadResult<CustomerOrderFacts>> {
    const r=await this.get<CustomerOrderFacts>(`/candidate/customer-orders/${encodeURIComponent(id)}`,id,'CustomerOrder',signal);
    if(r.kind==='success' && ((r.value.facts.notes!=null && typeof r.value.facts.notes!=='string') || !['Open','Accepted','Rejected'].includes(r.value.facts.state) || typeof r.value.facts.businessNumber!=='string' || !r.value.facts.businessNumber.trim() || !this.ref(r.value.facts.relationship,'CustomerRelationship') || !this.lines(r.value.facts.lines) || new Set(r.value.facts.lines.map(l=>l.lineId)).size!==r.value.facts.lines.length)) return {kind:'failure',code:'TechnicalFailure'};
    if(r.kind==='success') {
      const groups=new Map<string,BundleSnapshot>();
      for(const {bundle} of r.value.facts.lines) {
        if(bundle==null)continue;
        if(![bundle.groupId,bundle.code,bundle.name].every(value=>typeof value==='string' && value.trim()))
          return {kind:'failure',code:'TechnicalFailure'};
        const previous=groups.get(bundle.groupId);
        if(previous && (previous.code!==bundle.code || previous.name!==bundle.name))return {kind:'failure',code:'TechnicalFailure'};
        groups.set(bundle.groupId,bundle);
      }
    }
    return r;
  }
  async salesByNumber(number:string,signal?:AbortSignal):Promise<OrderReadResult<SalesOrderFacts>> {
    const query=latinDigits(number.trim());
    if(!query || !this.expectedCompany)return {kind:'failure',code:'InvalidInput'};
    try {
      const response=await this.send(`/candidate/sales-orders/by-number?${new URLSearchParams({number:query})}`,{method:'GET',cache:'no-store',signal});
      if(!response.ok)return {kind:'failure',code:response.status===401?'Unauthorized':response.status===403?'Forbidden':response.status===404?'NotFound':response.status===400?'InvalidInput':'TechnicalFailure'};
      const value=await response.json() as OrderView<SalesOrderFacts>;
      if(!this.ref(value?.ref,'SalesOrder') || typeof value.facts?.businessNumber!=='string' || !value.facts.businessNumber)
        return {kind:'failure',code:'TechnicalFailure'};
      const current=await this.sales(value.ref.id,signal);
      return current.kind==='success' && current.value.facts.businessNumber!==value.facts.businessNumber?{kind:'failure',code:'TechnicalFailure'}:current;
    } catch(error) {if(signal?.aborted)throw error;return {kind:'failure',code:'TechnicalFailure'};}
  }
  async sales(id:string,signal?:AbortSignal):Promise<OrderReadResult<SalesOrderFacts>> {
    const r=await this.get<SalesOrderFacts>(`/candidate/sales-orders/${encodeURIComponent(id)}`,id,'SalesOrder',signal);
    if(r.kind==='success') {
      const f=r.value.facts; const derived=f.source!=null;
      if(!['Draft','Committed','Cancelled','Closed'].includes(f.state) || typeof f.businessNumber!=='string' || !f.businessNumber.trim() || !this.ref(f.relationship,'CustomerRelationship') ||
        (derived && !this.ref(f.source!,'CustomerOrder')) || !this.lines(f.lines) || (derived && f.lines.length===0) ||
        (f.state!=='Draft' && f.lines.length===0) || new Set(f.lines.map(l=>l.lineId)).size!==f.lines.length ||
        (derived && new Set(f.lines.map(l=>l.sourceLineId)).size!==f.lines.length) ||
        f.lines.some(l=>(derived ? !l.sourceLineId : l.sourceLineId!=null) || (f.state!=='Draft' && !l.price) ||
          (l.price!=null && !savedMoney(l.price)))) return {kind:'failure',code:'TechnicalFailure'};
      const c=f.commitment;
      if((f.state==='Cancelled' || f.state==='Closed') ? (!f.finalization || f.finalization.state!==f.state || !f.finalization.actorId || !f.finalization.at || (f.state==='Cancelled' && !f.finalization.reason)) : f.finalization!=null) return {kind:'failure',code:'TechnicalFailure'};
      if(f.state==='Draft' && c!=null) return {kind:'failure',code:'TechnicalFailure'};
      if(f.state!=='Draft' && (!c || !c.actorId || !c.at || !['Person','Company'].includes(c.partyKind) || !c.partyId || !Array.isArray(c.lines) ||
        c.lines.length!==f.lines.length || c.lines.some(l=>!l) || new Set(c.lines.map(l=>l.lineId)).size!==c.lines.length ||
        f.lines.some(l=>!c.lines.some(h=>h.lineId===l.lineId && (h.sourceLineId??null)===(l.sourceLineId??null) && h.productId===l.productId &&
          ['Good','Service'].includes(h.productKind) && h.quantity?.amount===l.quantity.amount && h.quantity?.uom===l.quantity.uom && h.price?.amount===l.price?.amount && h.price?.currency===l.price?.currency)) ||
        new Set(c.lines.map(l=>l.price?.currency)).size!==1)) return {kind:'failure',code:'TechnicalFailure'};
    }
    return r;
  }
  async document(id:string,signal?:AbortSignal):Promise<DeliveryDocumentResult> {
    return this.readDocument(id,false,signal);
  }
  async documentByNumber(number:string,signal?:AbortSignal):Promise<DeliveryDocumentResult> {
    return this.readDocument(latinDigits(number.trim()),true,signal);
  }
  private async readDocument(value:string,byNumber:boolean,signal?:AbortSignal):Promise<DeliveryDocumentResult> {
    if(!value || !this.expectedCompany) return {kind:'failure',code:'InvalidInput'};
    try {
      const path=byNumber?`/candidate/delivery-documents/by-number?${new URLSearchParams({number:value})}`:`/candidate/delivery-documents/${encodeURIComponent(value)}`;
      const r=await this.send(path,{method:'GET',signal,cache:'no-store'});
      if(!r.ok) return {kind:'failure',code:r.status===401?'Unauthorized':r.status===403?'Forbidden':r.status===404?'NotFound':r.status===400?'InvalidInput':'TechnicalFailure'};
      if(r.status!==200) return {kind:'failure',code:'TechnicalFailure'};
      const d=await r.json() as DeliveryDocumentFacts;
      if(!d || !this.ref(d.document,'DeliveryDocument') || (byNumber?d.businessNumber!==value:d.document.id!==value) || !this.ref(d.delivery,'Delivery') || !this.ref(d.fulfillment,'Fulfillment') ||
        typeof d.businessNumber!=='string' || !d.businessNumber.trim() || typeof d.receiver!=='string' || !d.receiver.trim() || typeof d.actorId!=='string' || !d.actorId.trim() ||
        typeof d.occurredAt!=='string' || !d.occurredAt.trim() || typeof d.destinationSnapshotBase64!=='string' || !d.destinationSnapshotBase64 || !/^(?:[A-Za-z0-9+/]{4})*(?:[A-Za-z0-9+/]{2}==|[A-Za-z0-9+/]{3}=)?$/.test(d.destinationSnapshotBase64) ||
        !Array.isArray(d.lines) || d.lines.length===0 || d.lines.some(l=>!l || typeof l.fulfillmentLineId!=='string' || !l.fulfillmentLineId || typeof l.salesOrderLineId!=='string' || !l.salesOrderLineId || !l.quantity || typeof l.quantity.amount!=='string' || !/^(0|[1-9]\d*)(\.\d+)?$/.test(l.quantity.amount) || !/[1-9]/.test(l.quantity.amount) || !l.quantity.uom) ||
        new Set(d.lines.map(l=>l.fulfillmentLineId)).size!==d.lines.length || new Set(d.lines.map(l=>l.salesOrderLineId)).size!==d.lines.length) return {kind:'failure',code:'TechnicalFailure'};
      return {kind:'success',value:d};
    } catch(e) { if(signal?.aborted) throw e; return {kind:'failure',code:'TechnicalFailure'}; }
  }
  private ref(r:OrderReadRef,type:OrderReadRef['objectType']):boolean { return !!r && r.companyId===this.expectedCompany && r.objectType===type && typeof r.id==='string' && !!r.id.trim(); }
  private lines(lines:ReadonlyArray<{lineId:string;productId:string;quantity:OrderQuantity}>):boolean { return Array.isArray(lines) && lines.every(l=>!!l && !!l.lineId && !!l.productId && !!l.quantity && typeof l.quantity.amount==='string' && /^(0|[1-9]\d*)(\.\d+)?$/.test(l.quantity.amount) && !!l.quantity.uom); }
}
