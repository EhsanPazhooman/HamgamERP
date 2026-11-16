// Scoped SAL-02/SAL-09 read transport. Not registered by the prototype or a production entry point.
export type OrderReadRef = Readonly<{companyId:string;objectType:'CustomerOrder'|'SalesOrder'|'CustomerRelationship';id:string}>;
export type OrderQuantity = Readonly<{amount:string;uom:string}>;
export type CustomerOrderFacts = Readonly<{businessNumber:string;relationship:OrderReadRef;state:'Open'|'Accepted'|'Rejected';lines:ReadonlyArray<{lineId:string;productId:string;quantity:OrderQuantity}>}>;
export type SalesOrderFacts = Readonly<{businessNumber:string;relationship:OrderReadRef;state:'Draft'|'Committed';source:OrderReadRef;lines:ReadonlyArray<{lineId:string;sourceLineId:string;productId:string;quantity:OrderQuantity;price?:Readonly<{amount:string;currency:string}>}>}>;
export type OrderView<T> = Readonly<{ref:OrderReadRef;version:string;facts:T}>;
export type OrderReadResult<T> = {kind:'success';value:OrderView<T>} | {kind:'failure';code:'Unauthorized'|'Forbidden'|'NotFound'|'InvalidInput'|'TechnicalFailure'};

// The caller supplies transport and an already server-established company for response validation;
// it is never sent as proof of identity. No auth provider or production endpoint is chosen here.
export class OrderReadClient {
  constructor(private readonly send:(path:string,init:RequestInit)=>Promise<Response>,private readonly expectedCompany:string) {}
  private async get<T>(path:string,id:string,type:'CustomerOrder'|'SalesOrder',signal?:AbortSignal):Promise<OrderReadResult<T>> {
    if(!id || !this.expectedCompany) return {kind:'failure',code:'InvalidInput'};
    try {
      const r=await this.send(path,{method:'GET',signal});
      if(!r.ok) return {kind:'failure',code:r.status===401?'Unauthorized':r.status===403?'Forbidden':r.status===404?'NotFound':r.status===400?'InvalidInput':'TechnicalFailure'};
      if(r.status!==200) return {kind:'failure',code:'TechnicalFailure'};
      const v=await r.json() as OrderView<T>;
      if(!v || v.ref?.companyId!==this.expectedCompany || v.ref.objectType!==type || v.ref.id!==id || typeof v.version!=='string' || !v.version.trim() || !v.facts || typeof v.facts!=='object') return {kind:'failure',code:'TechnicalFailure'};
      return {kind:'success',value:v};
    } catch(e) { if(signal?.aborted) throw e; return {kind:'failure',code:'TechnicalFailure'}; }
  }
  async customer(id:string,signal?:AbortSignal):Promise<OrderReadResult<CustomerOrderFacts>> {
    const r=await this.get<CustomerOrderFacts>(`/candidate/customer-orders/${encodeURIComponent(id)}`,id,'CustomerOrder',signal);
    if(r.kind==='success' && (!['Open','Accepted','Rejected'].includes(r.value.facts.state) || !this.ref(r.value.facts.relationship,'CustomerRelationship') || !this.lines(r.value.facts.lines))) return {kind:'failure',code:'TechnicalFailure'};
    return r;
  }
  async sales(id:string,signal?:AbortSignal):Promise<OrderReadResult<SalesOrderFacts>> {
    const r=await this.get<SalesOrderFacts>(`/candidate/sales-orders/${encodeURIComponent(id)}`,id,'SalesOrder',signal);
    if(r.kind==='success' && (!['Draft','Committed'].includes(r.value.facts.state) || !this.ref(r.value.facts.relationship,'CustomerRelationship') || !this.ref(r.value.facts.source,'CustomerOrder') || !this.lines(r.value.facts.lines) || r.value.facts.lines.some(l=>!l.sourceLineId || (r.value.facts.state==='Committed' && !l.price) || (l.price!==undefined && (!l.price || typeof l.price.amount!=='string' || !/^(0|[1-9]\d*)(\.\d+)?$/.test(l.price.amount) || !l.price.currency))))) return {kind:'failure',code:'TechnicalFailure'};
    return r;
  }
  private ref(r:OrderReadRef,type:OrderReadRef['objectType']):boolean { return !!r && r.companyId===this.expectedCompany && r.objectType===type && !!r.id; }
  private lines(lines:ReadonlyArray<{lineId:string;productId:string;quantity:OrderQuantity}>):boolean { return Array.isArray(lines) && lines.every(l=>!!l && !!l.lineId && !!l.productId && !!l.quantity && typeof l.quantity.amount==='string' && /^(0|[1-9]\d*)(\.\d+)?$/.test(l.quantity.amount) && !!l.quantity.uom); }
}
