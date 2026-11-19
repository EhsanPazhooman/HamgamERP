// Scoped SAL-02/SAL-09 read transport. Not registered by the prototype or a production entry point.
export type OrderReadRef = Readonly<{companyId:string;objectType:'CustomerOrder'|'SalesOrder'|'CustomerRelationship';id:string}>;
export type OrderQuantity = Readonly<{amount:string;uom:string}>;
export type CustomerOrderFacts = Readonly<{businessNumber:string;relationship:OrderReadRef;state:'Open'|'Accepted'|'Rejected';lines:ReadonlyArray<{lineId:string;productId:string;quantity:OrderQuantity}>}>;
export type SalesOrderFacts = Readonly<{businessNumber:string;relationship:OrderReadRef;state:'Draft'|'Committed';source?:OrderReadRef|null;lines:ReadonlyArray<{lineId:string;sourceLineId?:string|null;productId:string;quantity:OrderQuantity;price?:Readonly<{amount:string;currency:string}>}>;commitment?:Readonly<{actorId:string;at:string;partyKind:'Person'|'Company';partyId:string;lines:ReadonlyArray<{lineId:string;sourceLineId?:string|null;productId:string;productKind:'Good'|'Service';quantity:OrderQuantity;price:Readonly<{amount:string;currency:string}>}>}>}>;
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
    if(r.kind==='success' && (!['Open','Accepted','Rejected'].includes(r.value.facts.state) || typeof r.value.facts.businessNumber!=='string' || !r.value.facts.businessNumber.trim() || !this.ref(r.value.facts.relationship,'CustomerRelationship') || !this.lines(r.value.facts.lines) || new Set(r.value.facts.lines.map(l=>l.lineId)).size!==r.value.facts.lines.length)) return {kind:'failure',code:'TechnicalFailure'};
    return r;
  }
  async sales(id:string,signal?:AbortSignal):Promise<OrderReadResult<SalesOrderFacts>> {
    const r=await this.get<SalesOrderFacts>(`/candidate/sales-orders/${encodeURIComponent(id)}`,id,'SalesOrder',signal);
    if(r.kind==='success') {
      const f=r.value.facts; const derived=f.source!=null;
      if(!['Draft','Committed'].includes(f.state) || typeof f.businessNumber!=='string' || !f.businessNumber.trim() || !this.ref(f.relationship,'CustomerRelationship') ||
        (derived && !this.ref(f.source!,'CustomerOrder')) || !this.lines(f.lines) || (derived && f.lines.length===0) ||
        (f.state==='Committed' && f.lines.length===0) || new Set(f.lines.map(l=>l.lineId)).size!==f.lines.length ||
        (derived && new Set(f.lines.map(l=>l.sourceLineId)).size!==f.lines.length) ||
        f.lines.some(l=>(derived ? !l.sourceLineId : l.sourceLineId!=null) || (f.state==='Committed' && !l.price) ||
          (l.price!==undefined && (!l.price || typeof l.price.amount!=='string' || !/^(0|[1-9]\d*)(\.\d+)?$/.test(l.price.amount) || !l.price.currency)))) return {kind:'failure',code:'TechnicalFailure'};
      const c=f.commitment;
      if(f.state==='Draft' && c!=null) return {kind:'failure',code:'TechnicalFailure'};
      if(f.state==='Committed' && (!c || !c.actorId || !c.at || !['Person','Company'].includes(c.partyKind) || !c.partyId || !Array.isArray(c.lines) ||
        c.lines.length!==f.lines.length || c.lines.some(l=>!l) || new Set(c.lines.map(l=>l.lineId)).size!==c.lines.length ||
        f.lines.some(l=>!c.lines.some(h=>h.lineId===l.lineId && (h.sourceLineId??null)===(l.sourceLineId??null) && h.productId===l.productId &&
          ['Good','Service'].includes(h.productKind) && h.quantity?.amount===l.quantity.amount && h.quantity?.uom===l.quantity.uom && h.price?.amount===l.price?.amount && h.price?.currency===l.price?.currency)) ||
        new Set(c.lines.map(l=>l.price?.currency)).size!==1)) return {kind:'failure',code:'TechnicalFailure'};
    }
    return r;
  }
  private ref(r:OrderReadRef,type:OrderReadRef['objectType']):boolean { return !!r && r.companyId===this.expectedCompany && r.objectType===type && typeof r.id==='string' && !!r.id.trim(); }
  private lines(lines:ReadonlyArray<{lineId:string;productId:string;quantity:OrderQuantity}>):boolean { return Array.isArray(lines) && lines.every(l=>!!l && !!l.lineId && !!l.productId && !!l.quantity && typeof l.quantity.amount==='string' && /^(0|[1-9]\d*)(\.\d+)?$/.test(l.quantity.amount) && !!l.quantity.uom); }
}
