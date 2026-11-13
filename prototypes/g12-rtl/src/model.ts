// Presentation-only contracts and local fixture. No HTTP, persistence or security binding.
export type Phase = 'unplanned' | 'planned' | 'in-progress' | 'completed';
export type DemoState = 'ready' | 'loading' | 'empty' | 'forbidden' | 'not-found' | 'stale' | 'technical' | 'unknown';
export type Ref = { company: string; id: string; version: string };
export type MaterialCommand = { target: Ref; expectedVersion: string; idempotencyKey: string };
export interface Fixture { company: string; customerOrder: Ref; salesOrder: Ref; fulfillment: Ref; delivery: Ref | null; document: Ref | null; historicalDestination: string | null; committed: number; allocated: number; departed: number; delivered: number; stock: number; destinationReady: boolean; receiver: string; phase: Phase; }
export const initialFixture = (): Fixture => ({ company: 'COMP-01', customerOrder: { company:'COMP-01', id:'CO-1042', version:'co-v1' }, salesOrder: { company:'COMP-01', id:'SO-2087', version:'so-v3' }, fulfillment: { company:'COMP-01', id:'FUL-310', version:'ful-v1' }, delivery: null, document: null, historicalDestination:null, committed: 100, allocated: 0, departed: 0, delivered: 0, stock: 100, destinationReady: true, receiver: '', phase: 'unplanned' });
export type Action = { type:'plan'; amount:number } | { type:'depart'; amount:number } | { type:'deliver'; receiver:string };
export type Outcome = { ok:true; value:Fixture } | { ok:false; message:string };
export function simulate(f: Fixture, action: Action): Outcome {
  if (action.type === 'plan') {
    if (f.phase !== 'unplanned' || !Number.isFinite(action.amount) || action.amount <= 0 || action.amount > f.committed) return {ok:false,message:'مقدار برنامه باید مثبت و در ظرفیت تعهد باشد.'};
    return {ok:true,value:{...f,allocated:action.amount,phase:'planned',fulfillment:{...f.fulfillment,version:'ful-v2'}}};
  }
  if (action.type === 'depart') {
    if ((f.phase !== 'planned' && f.phase !== 'in-progress') || !f.destinationReady || !Number.isFinite(action.amount) || action.amount <= 0 || action.amount > f.allocated-f.departed || action.amount > f.stock) return {ok:false,message:'خروج ممکن نیست؛ مقصد، موجودی و باقیماندهٔ خط را بررسی کنید.'};
    return {ok:true,value:{...f,departed:f.departed+action.amount,stock:f.stock-action.amount,phase:'in-progress',fulfillment:{...f.fulfillment,version:`ful-v${f.departed ? 4 : 3}`}}};
  }
  if (f.phase !== 'in-progress' || f.departed !== f.allocated || !action.receiver.trim()) return {ok:false,message:'تحویل به خروج کامل و نام دریافت‌کننده نیاز دارد.'};
  return {ok:true,value:{...f,delivered:f.allocated,receiver:action.receiver.trim(),phase:'completed',delivery:{company:f.company,id:'DEL-520',version:'delivery-v1'},document:{company:f.company,id:'DOC-412',version:'doc-v1'},historicalDestination:'محتوای آزمایشی تأییدشده توسط مالک نمایشی',fulfillment:{...f.fulfillment,version:'ful-v5'}}};
}
