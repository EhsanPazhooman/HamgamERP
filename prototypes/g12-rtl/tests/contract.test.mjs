import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { fileURLToPath } from 'node:url';
import { fromCandidateRef, fromCandidateError, fromCandidateCommand, quantityFromPresentation } from '../.test-build/candidate-mapping.mjs';
import SwaggerParser from '@apidevtools/swagger-parser';
import { exerciseCandidate } from '../contract/harness.mjs';
const spec=JSON.parse(await readFile(new URL('../contract/candidate.openapi.json',import.meta.url),'utf8'));
const schemas=spec.components.schemas;
const operations=Object.entries(spec.paths).flatMap(([path,methods])=>Object.entries(methods).map(([method,op])=>({path,method,op})));
const resolve=name=>schemas[name];
test('candidate passes independent OpenAPI structural validation',async()=>{
  const validated=await SwaggerParser.validate(structuredClone(spec)); assert.equal(validated.openapi,'3.0.3');
});
test('checkpoint delivery OpenAPI describes the implemented routes and distinguishes review, replay and closure',async()=>{
  const file=new URL(spec.externalDocs.url, new URL('../contract/candidate.openapi.json',import.meta.url));
  const checkpoint=await SwaggerParser.validate(fileURLToPath(file));
  const host=await readFile(new URL('../../../src/Host/Hamgam.ApiHost/Program.cs',import.meta.url),'utf8');
  for(const [path,pathItem] of Object.entries(checkpoint.paths)) {
    const method=pathItem.get?'Get':'Post';
    assert.ok(host.includes(`Map${method}("${path}"`),path);
  }
  const operations=checkpoint.paths;
  const base='/candidate/checkpoint/fulfillments/{id}';
  assert.equal(Object.keys(operations).length,10);
  assert.equal(operations['/candidate/delivery-documents'].get.parameters.find(x=>x.name==='limit').schema.maximum,25);
  assert.equal(operations['/candidate/delivery-documents/by-number'].get.parameters[0].name,'number');
  assert.deepEqual(operations[base+'/delivery-review'].post.requestBody.content['application/json'].schema.required,
    ['expectedVersion','receiver','occurredAt']);
  const resolved=operations[base+'/close-delivery-key'].post.responses['200'].content['application/json'].schema.oneOf;
  assert.deepEqual(resolved[1].properties.code.enum,['NotApplied']);
  assert.ok(resolved[0].allOf[1].required.includes('originalRequest'));
});
test('checkpoint acceptance binding preserves exact request and terminal closure semantics',async()=>{
  const contract=await SwaggerParser.validate(fileURLToPath(new URL('../contract/checkpoint-acceptance.openapi.yaml',import.meta.url)));
  const host=await readFile(new URL('../../../src/Host/Hamgam.ApiHost/Program.cs',import.meta.url),'utf8');
  for(const [path,item] of Object.entries(contract.paths)){
    assert.ok(host.includes(`MapPost("${path}"`));
    assert.deepEqual(item.post.requestBody.content['application/json'].schema.required,['expectedVersion','idempotencyKey']);
    assert.ok(item.post.responses['409'].content['application/json'].schema.properties.code.enum.includes('NotApplied'));
  }
});
test('Product sales price contract retires overrides and keeps exact captured price semantics',async()=>{
  const contract=await SwaggerParser.validate(fileURLToPath(new URL('../contract/checkpoint-product-pricing.openapi.yaml',import.meta.url)));
  assert.equal(contract.paths['/candidate/checkpoint/sales-orders/{id}/line-price-correlated'].post.deprecated,true);
  assert.equal(contract.paths['/candidate/checkpoint/sales-orders/{id}/line-price'].post.deprecated,true);
  assert.deepEqual(contract.components.schemas.SalesLineInput.required,['lineId','productId','amount','uom']);
  assert.equal(contract.components.schemas.SalesLineInput.properties.price,undefined);
  assert.ok(contract.paths['/candidate/checkpoint/customer-orders/{id}/derive-sales-order'].post.responses['422']);
  assert.equal(contract.components.schemas.Product.properties.salesUnitPrice.properties.currency.enum[0],'IRR');
  assert.ok(contract.paths['/candidate/products'].post.requestBody.content['application/json'].schema.required.includes('uom'));
  assert.ok(contract.paths['/candidate/products'].post.requestBody.content['application/json'].schema.required.includes('code'));
  assert.ok(contract.paths['/candidate/products'].post.requestBody.content['application/json'].schema.required.includes('displayName'));
  assert.deepEqual(contract.paths['/candidate/products/{id}/details'].post.requestBody.content['application/json'].schema.required,['expectedVersion','displayName','code']);
  assert.ok(contract.paths['/candidate/products/{id}/details'].post.responses['409']);
  assert.ok(contract.paths['/candidate/products/{id}/code'].post.responses['409']);
  assert.ok(contract.components.schemas.Product.required.includes('code'));
  assert.ok(contract.paths['/candidate/products/{id}/uom'].post.responses['409']);
  assert.equal(contract.components.schemas.Product.properties.uom.nullable,true);
});
function valid(schema,value){
  if(schema.$ref) return valid(resolve(schema.$ref.split('/').at(-1)),value);
  if(schema.enum && !schema.enum.includes(value)) return false;
  if(schema.type==='string') return typeof value==='string' && (!schema.minLength || value.length>=schema.minLength) && (!schema.pattern || new RegExp(schema.pattern).test(value));
  if(schema.type==='boolean') return typeof value==='boolean';
  if(schema.type==='array') return Array.isArray(value) && (schema.minItems===undefined || value.length>=schema.minItems) && value.every(x=>valid(schema.items,x));
  if(schema.type==='object') return !!value && typeof value==='object' && !Array.isArray(value) && (schema.required??[]).every(k=>Object.hasOwn(value,k)) && Object.entries(value).every(([k,v])=>schema.properties?.[k] ? valid(schema.properties[k],v) : schema.additionalProperties!==false);
  return true;
}
test('candidate has valid scoped paths, resolved schema references and explicit semantic obligations',()=>{
  assert.equal(spec.openapi,'3.0.3'); assert.match(spec.info.title,/NOT APPROVED FOR PRODUCTION/); assert.equal(operations.length,20);
  assert.equal(new Set(operations.map(x=>x.op.operationId)).size,operations.length);
  for(const {path,method,op} of operations){
    assert.match(path,/^\/candidate\//); assert.ok(['get','post','patch'].includes(method));
    if(op.operationId!=='SAL-01') assert.ok(op.parameters.some(p=>p.in==='path' && p.name==='id' && p.required)); assert.ok(op.responses['200']);
    assert.ok(op.responses['503']); assert.match(op.description,/trusted server context/); assert.ok(resolve(op['x-result-schema']));
    if(op['x-operation-kind']==='material-command') assert.ok(op.parameters.some(p=>p.in==='header' && p.name==='Idempotency-Key' && p.required));
    if(method!=='get' && op.operationId!=='SAL-01') assert.ok(op.parameters.some(p=>p.in==='header' && p.name==='If-Match' && p.required));
  }
  const walk=x=>{if(!x || typeof x!=='object')return; if(x.$ref)assert.ok(resolve(x.$ref.split('/').at(-1)),x.$ref); for(const v of Object.values(x))walk(v);}; walk(spec);
});
test('contract preserves provenance, exact quantity and immutable historical document shape',()=>{
  const r={companyId:'c',objectType:'Delivery',id:'d'}; assert.deepEqual(fromCandidateRef(r,'c','Delivery'),{company:'c',id:'d'});
  assert.throws(()=>fromCandidateRef(r,'other','Delivery')); assert.throws(()=>fromCandidateRef(r,'c','Document'));
  assert.deepEqual(quantityFromPresentation(10,'kg'),{amount:'10',uom:'kg'}); assert.throws(()=>quantityFromPresentation(0.1,'kg'));
  const line={fulfillmentLineId:'l',salesOrderLineId:'so-line',quantity:{amount:'1.25',uom:'kg'}};
  const document={businessNumber:'doc-number',delivery:r,fulfillment:{companyId:'c',objectType:'Fulfillment',id:'f'},receiver:'receiver',actorId:'actor',occurredAt:'2026-01-01T00:00:00Z',lines:[line],historicalDestination:'opaque-owner-snapshot'};
  assert.equal(valid(schemas.Document,document),true); assert.equal(valid(schemas.Document,{...document,lines:[{...line,quantity:{amount:1.25,uom:'kg'}}]}),false);
  assert.equal(valid(schemas.Document,{...document,delivery:undefined}),false);
});
test('unknown outcome remains failure; original replay stays original',()=>{
  for(const code of ['Unauthorized','NotFound','BusinessPrecondition','BusinessRuleViolation','StaleConflict','IdempotencyConflict','InProgress','TechnicalFailure','UnknownOutcome']){
    assert.equal(valid(schemas.Error,{code,message:'safe'}),true); const result=fromCandidateError({code,message:'safe'}); assert.equal(result.kind,'failure'); assert.equal(result.code,code);
  }
  const historical=Object.freeze({version:'owner-v2',receiver:'original'}); const replay=fromCandidateCommand({resource:historical,replayed:true});
  assert.equal(replay.kind,'success'); assert.equal(replay.replayed,true); assert.equal(replay.value.receiver,'original');
});
test('candidate version and semantic errors align with existing .NET action contracts',async()=>{
  const base=new URL('../../../src/Application/Hamgam.Application/',import.meta.url);
  const sales=await readFile(new URL('Sales/CommitSalesOrder.cs',base),'utf8');
  const departure=await readFile(new URL('Inventory/RecordStockDeparture.cs',base),'utf8');
  const delivery=await readFile(new URL('Fulfillment/RecordSuccessfulDelivery.cs',base),'utf8');
  for(const file of [sales,departure,delivery]) { assert.match(file,/StaleConflict/); assert.match(file,/IdempotencyConflict/); assert.match(file,/UnknownOutcome/); assert.match(file,/Replayed/); assert.match(file,/Version/); }
  assert.match(sales,/OpaqueValue/); assert.match(departure,/Company/); assert.match(delivery,/Document/);
});
test('test-only harness rejects missing headers, foreign Company and uncertain outcomes',async()=>{
  const operation=operations.find(x=>x.op.operationId==='SAL-10').op; const trustedContext={company:'c',actor:'actor'};
  let calls=0; const resource={ref:{companyId:'c',objectType:'SalesOrder',id:'so'},version:'v2',facts:{state:'Committed'}};
  const call=async()=>{calls++;return {kind:'success',resource,replayed:false};};
  const input={operation,trustedContext,pathId:'so',headers:{'If-Match':'v1','Idempotency-Key':'key'},call};
  assert.equal((await exerciseCandidate({...input,headers:{'If-Match':'v1'}})).status,400); assert.equal(calls,0);
  const result=await exerciseCandidate(input); assert.equal(result.status,200); assert.match(result.headers['x-hamgam-fixture'],/TEST-ONLY/); assert.equal(result.body.resource.version,'v2');
  assert.equal((await exerciseCandidate({...input,trustedContext:{company:'other',actor:'a'}})).body.code,'UnknownOutcome');
  assert.equal((await exerciseCandidate({...input,call:async()=>({kind:'failure',code:'UnknownOutcome'})})).status,503);
  assert.equal((await exerciseCandidate({...input,call:async()=>({kind:'success',code:'UnknownOutcome',resource})})).status,503);
  assert.equal((await exerciseCandidate({...input,call:async()=>{throw new Error('unknown');}})).body.code,'UnknownOutcome');
});
test('test-only read clones owner historical facts rather than consulting current master values',async()=>{
  const operation=operations.find(x=>x.op.operationId==='DOC-01').op;
  const facts={businessNumber:'n',delivery:{companyId:'c',objectType:'Delivery',id:'d'},fulfillment:{companyId:'c',objectType:'Fulfillment',id:'f'},receiver:'original',lines:[],historicalDestination:'historical'};
  const resource={ref:{companyId:'c',objectType:'Document',id:'doc'},version:'v1',facts};
  const result=await exerciseCandidate({operation,trustedContext:{company:'c',actor:'a'},pathId:'doc',call:async()=>({kind:'success',resource})});
  assert.equal(result.status,200); facts.receiver='changed'; assert.equal(result.body.facts.receiver,'original');
});
