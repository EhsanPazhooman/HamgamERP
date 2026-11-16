import {test} from 'node:test';
import assert from 'node:assert/strict';
import {OrderReadClient} from '../.test-build/order-read-client.mjs';
const ref=(objectType,id)=>({companyId:'c',objectType,id});
const customer={ref:ref('CustomerOrder','co'),version:'v1',facts:{businessNumber:'CO',relationship:ref('CustomerRelationship','rel'),state:'Open',lines:[]}};
const sales={ref:ref('SalesOrder','so'),version:'v2',facts:{businessNumber:'SO',relationship:ref('CustomerRelationship','rel'),source:ref('CustomerOrder','co'),state:'Draft',lines:[{lineId:'l',sourceLineId:'cl',productId:'p',quantity:{amount:'1.25',uom:'kg'}}]}};
test('read client validates scoped typed identities, facts and owner versions',async()=>{
  const seen=[]; const client=new OrderReadClient(async(path,init)=>{seen.push([path,init]); return Response.json(path.includes('customer-orders')?customer:sales);},'c');
  assert.equal((await client.customer('co')).value.version,'v1'); assert.equal((await client.sales('so')).value.facts.lines[0].quantity.amount,'1.25');
  assert.deepEqual(seen.map(x=>x[0]),['/candidate/customer-orders/co','/candidate/sales-orders/so']); assert.equal(seen[0][1].headers,undefined);
  const foreign=new OrderReadClient(async()=>Response.json({...customer,ref:{...customer.ref,companyId:'other'}}),'c'); assert.equal((await foreign.customer('co')).code,'TechnicalFailure');
  const missing=new OrderReadClient(async()=>Response.json({...customer,version:''}),'c'); assert.equal((await missing.customer('co')).code,'TechnicalFailure');
  const unpriced=new OrderReadClient(async()=>Response.json({...sales,facts:{...sales.facts,state:'Committed'}}),'c'); assert.equal((await unpriced.sales('so')).code,'TechnicalFailure');
});
test('read client distinguishes unauthenticated, forbidden, missing and unavailable',async()=>{
  for(const [status,code] of [[401,'Unauthorized'],[403,'Forbidden'],[404,'NotFound'],[503,'TechnicalFailure']]) {
    const client=new OrderReadClient(async()=>new Response('{}',{status}),'c'); assert.equal((await client.customer('co')).code,code);
  }
  const ctrl=new AbortController();ctrl.abort();const client=new OrderReadClient(async()=>{throw new DOMException('cancel','AbortError');},'c'); await assert.rejects(()=>client.sales('so',ctrl.signal),{name:'AbortError'});
});
