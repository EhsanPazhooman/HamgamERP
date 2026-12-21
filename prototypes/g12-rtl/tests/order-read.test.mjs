import {test} from 'node:test';
import assert from 'node:assert/strict';
import {OrderReadClient} from '../.test-build/order-read-client.mjs';
const ref=(objectType,id)=>({companyId:'c',objectType,id});
const customer={ref:ref('CustomerOrder','co'),version:'v1',facts:{businessNumber:'CO',relationship:ref('CustomerRelationship','rel'),state:'Open',lines:[]}};
const sales={ref:ref('SalesOrder','so'),version:'v2',facts:{businessNumber:'SO',relationship:ref('CustomerRelationship','rel'),source:ref('CustomerOrder','co'),state:'Draft',lines:[{lineId:'l',sourceLineId:'cl',productId:'p',quantity:{amount:'1.25',uom:'kg'}}]}};
test('customer number lookup uses the owner route and validates the scoped detail',async()=>{
  const issued={...customer,facts:{...customer.facts,businessNumber:'CO-000001'}};const paths=[];
  const client=new OrderReadClient(async path=>{paths.push(path);return Response.json(issued);},'c');
  assert.equal((await client.customerByNumber('co-۱')).kind,'success');
  assert.match(paths[0],/^\/candidate\/customer-orders\/by-number\?number=/);assert.equal(paths[1],'/candidate/customer-orders/co');
  const foreign=new OrderReadClient(async()=>Response.json({...issued,ref:{...issued.ref,companyId:'other'}}),'c');assert.equal((await foreign.customerByNumber('CO-1')).code,'TechnicalFailure');
  const denied=new OrderReadClient(async()=>new Response('',{status:403}),'c');assert.equal((await denied.customerByNumber('CO-1')).code,'Forbidden');
  const mismatch=new OrderReadClient(async path=>Response.json(path.includes('by-number')?issued:{...issued,facts:{...issued.facts,businessNumber:'CO-000002'}}),'c');assert.equal((await mismatch.customerByNumber('CO-1')).code,'TechnicalFailure');
});
test('read client validates scoped typed identities, facts and owner versions',async()=>{
  const seen=[]; const client=new OrderReadClient(async(path,init)=>{seen.push([path,init]); return Response.json(path.includes('customer-orders')?customer:sales);},'c');
  assert.equal((await client.customer('co')).value.version,'v1'); assert.equal((await client.sales('so')).value.facts.lines[0].quantity.amount,'1.25');
  assert.deepEqual(seen.map(x=>x[0]),['/candidate/customer-orders/co','/candidate/sales-orders/so']); assert.equal(seen[0][1].headers,undefined);
  const foreign=new OrderReadClient(async()=>Response.json({...customer,ref:{...customer.ref,companyId:'other'}}),'c'); assert.equal((await foreign.customer('co')).code,'TechnicalFailure');
  const missing=new OrderReadClient(async()=>Response.json({...customer,version:''}),'c'); assert.equal((await missing.customer('co')).code,'TechnicalFailure');
  const noNumber=new OrderReadClient(async()=>Response.json({...customer,facts:{...customer.facts,businessNumber:' '}}),'c'); assert.equal((await noNumber.customer('co')).code,'TechnicalFailure');
  const line={lineId:'l',productId:'p',quantity:{amount:'1',uom:'kg'}};
  const duplicate=new OrderReadClient(async()=>Response.json({...customer,facts:{...customer.facts,lines:[line,line]}}),'c'); assert.equal((await duplicate.customer('co')).code,'TechnicalFailure');
  const unpriced=new OrderReadClient(async()=>Response.json({...sales,facts:{...sales.facts,state:'Committed'}}),'c'); assert.equal((await unpriced.sales('so')).code,'TechnicalFailure');
});
test('read client distinguishes unauthenticated, forbidden, missing and unavailable',async()=>{
  for(const [status,code] of [[401,'Unauthorized'],[403,'Forbidden'],[404,'NotFound'],[503,'TechnicalFailure']]) {
    const client=new OrderReadClient(async()=>new Response('{}',{status}),'c'); assert.equal((await client.customer('co')).code,code);
  }
  const ctrl=new AbortController();ctrl.abort();const client=new OrderReadClient(async()=>{throw new DOMException('cancel','AbortError');},'c'); await assert.rejects(()=>client.sales('so',ctrl.signal),{name:'AbortError'});
});
test('direct and derived source provenance cannot be fabricated or mixed',async()=>{
  const direct={...sales,facts:{...sales.facts,source:null,lines:[{lineId:'l',productId:'p',quantity:{amount:'1',uom:'kg'}}]}};
  const read=async value=>(await new OrderReadClient(async()=>Response.json(value),'c').sales('so'));
  assert.equal((await read(direct)).kind,'success');
  assert.equal((await read({...direct,facts:{...direct.facts,lines:[{...direct.facts.lines[0],sourceLineId:'fake'}]}})).code,'TechnicalFailure');
  assert.equal((await read({...sales,facts:{...sales.facts,lines:[{...sales.facts.lines[0],sourceLineId:null}]}})).code,'TechnicalFailure');
  assert.equal((await read({...sales,facts:{...sales.facts,lines:[]}})).code,'TechnicalFailure');
});
test('committed order requires its consistent historical snapshot',async()=>{
  const line={...sales.facts.lines[0],price:{amount:'12',currency:'IRR'}};
  const committed={...sales,facts:{...sales.facts,state:'Committed',lines:[line],commitment:{actorId:'actor',at:'2026-01-01T00:00:00Z',partyKind:'Person',partyId:'party',lines:[{...line,productKind:'Good'}]}}};
  const read=async value=>(await new OrderReadClient(async()=>Response.json(value),'c').sales('so'));
  assert.equal((await read(committed)).kind,'success');
  assert.equal((await read({...committed,facts:{...committed.facts,commitment:undefined}})).code,'TechnicalFailure');
  assert.equal((await read({...committed,facts:{...committed.facts,commitment:{...committed.facts.commitment,lines:[{...committed.facts.commitment.lines[0],productId:'other'}]}}})).code,'TechnicalFailure');
});
test('delivery document read preserves scope and actual historical references',async()=>{
  const document={document:ref('DeliveryDocument','doc'),businessNumber:'DOC-1',delivery:ref('Delivery','d'),fulfillment:ref('Fulfillment','f'),receiver:'receiver',actorId:'a',occurredAt:'2026-01-01T00:00:00Z',destinationSnapshotBase64:'AQI=',lines:[{fulfillmentLineId:'l',salesOrderLineId:'sl',quantity:{amount:'2',uom:'kg'}}]};
  const read=async value=>(await new OrderReadClient(async()=>Response.json(value),'c').document('doc'));
  assert.equal((await read(document)).kind,'success');
  assert.equal((await read({...document,delivery:{...document.delivery,companyId:'other'}})).code,'TechnicalFailure');
  assert.equal((await read({...document,lines:[]})).code,'TechnicalFailure');
  assert.equal((await read({...document,businessNumber:''})).code,'TechnicalFailure');
  const paths=[];
  const client=new OrderReadClient(async path=>{paths.push(path);return Response.json(document);},'c');
  assert.equal((await client.documentByNumber('DOC-1')).kind,'success');
  assert.equal(paths[0],'/candidate/delivery-documents/by-number?number=DOC-1');
  assert.equal((await client.documentByNumber('DOC-2')).code,'TechnicalFailure');
});
