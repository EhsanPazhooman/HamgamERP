import {test} from 'node:test';
import assert from 'node:assert/strict';
import {spawn,spawnSync} from 'node:child_process';
import {fileURLToPath} from 'node:url';
import {readFile} from 'node:fs/promises';
import {OrderReadClient} from '../.test-build/order-read-client.mjs';
const dll=process.env.HAMGAM_G12_HTTP_TEST_DLL ?? fileURLToPath(new URL('../../../tests/Hamgam.G12ReadHttp.Tests/bin/Debug/net10.0/Hamgam.G12ReadHttp.Tests.dll',import.meta.url));
const openapi=JSON.parse(await readFile(new URL('../contract/candidate.openapi.json',import.meta.url),'utf8'));
test('both Application read adapters propagate cancellation',()=>{const p=spawnSync('dotnet',[dll,'--verify-cancellation'],{encoding:'utf8',timeout:10000});assert.equal(p.status,0,p.stderr);});
test('default MVC discovery does not expose these controllers',()=>{const p=spawnSync('dotnet',[dll,'--verify-disabled'],{encoding:'utf8',timeout:10000});assert.equal(p.status,0,p.stderr);});
test('checkpoint commands fail closed without trusted context',()=>{const p=spawnSync('dotnet',[dll,'--verify-command-guard'],{encoding:'utf8',timeout:10000});assert.equal(p.status,0,p.stderr);});
test('departure requests require an explicit occurrence offset and unavailable bindings fail closed',()=>{
  const result=spawnSync('dotnet',[dll,'--verify-departure-contract'],{encoding:'utf8',timeout:10000});
  assert.equal(result.status,0,result.stderr);
});
test('delivery checkpoint request bindings require an explicit occurrence offset and absent services fail closed',()=>{
  const result=spawnSync('dotnet',[dll,'--verify-delivery-contract'],{encoding:'utf8',timeout:10000});
  assert.equal(result.status,0,result.stderr);
});
test('command security binds validated identity to explicit per-action policy',()=>{const p=spawnSync('dotnet',[dll,'--verify-command-security'],{encoding:'utf8',timeout:10000});assert.equal(p.status,0,p.stderr);});
test('development identity mapping rejects ambiguous, foreign and production use',()=>{const p=spawnSync('dotnet',[dll,'--verify-dev-mapping'],{encoding:'utf8',timeout:10000});assert.equal(p.status,0,p.stderr);});
test('security and instance EF metadata and cancellation require no database',()=>{const p=spawnSync('dotnet',[dll,'--verify-security-models'],{encoding:'utf8',timeout:10000});assert.equal(p.status,0,p.stderr);});
for(const [mode,status] of [['material',200],['material-foreign',404],['material-invalid',503],['material-version',503]]) {
  test(`Customer owner material restoration: ${mode}`,async t=>{const base=await host(t,mode);const r=await fetch(`${base}/candidate/customer-orders/co`);assert.equal(r.status,status);if(status===200){const v=await r.json();assert.equal(v.version,'co-version');assert.equal(v.facts.state,'Accepted');assert.equal(v.facts.lines[0].lineId,'line');}});
}
function check(s,v) { if(s.$ref) return check(openapi.components.schemas[s.$ref.split('/').at(-1)],v); if(s.enum && !s.enum.includes(v)) return false; if(s.type==='string') return typeof v==='string' && (!s.minLength || v.length>=s.minLength) && (!s.pattern || new RegExp(s.pattern).test(v)); if(s.type==='array') return Array.isArray(v) && v.every(x=>check(s.items,x)); if(s.type==='object') return !!v && typeof v==='object' && !Array.isArray(v) && (s.required??[]).every(k=>Object.hasOwn(v,k)) && Object.entries(v).every(([k,x])=>s.properties?.[k] ? check(s.properties[k],x) : s.additionalProperties!==false); return false; }
async function host(t,mode) {
  for(let attempt=0;attempt<5;attempt++) {
  const child=spawn('dotnet',[dll,'--isolated-read-tests'],{env:{...process.env,G12_READ_TEST_MODE:mode},stdio:['ignore','pipe','pipe']});t.after(()=>child.kill());
  const base=await new Promise((ok,fail)=>{let out='',err='';const timer=setTimeout(()=>fail(new Error(err||'host timeout')),10000);child.stderr.on('data',x=>err+=x);child.stdout.on('data',x=>{out+=x;const m=out.match(/READ_TEST_URL=(http:\/\/127\.0\.0\.1:\d+)/);if(m){clearTimeout(timer);ok(m[1]);}});child.on('exit',()=>{clearTimeout(timer);fail(new Error(err||'host exited'));});});
  try { await fetch(`${base}/__probe`); return base; } catch(e) { child.kill(); if(e.cause?.message!=='bad port') throw e; }
  }
  throw new Error('Could not obtain a browser-allowed loopback port');
}
test('committed Sales read returns historical facts and passes the read contract',async t=>{
  const base=await host(t,'committed');const response=await fetch(`${base}/candidate/sales-orders/so`);assert.equal(response.status,200);
  const body=await response.json();assert.equal(body.facts.state,'Committed');assert.equal(body.facts.commitment.actorId,'actor');
  assert.equal(body.facts.commitment.partyId,'party');assert.equal(body.facts.commitment.lines[0].productKind,'Good');
  assert.ok(check(openapi.paths['/candidate/sales-orders/{id}'].get.responses['200'].content['application/json'].schema,body));
  const client=new OrderReadClient((path,init)=>fetch(base+path,init),'company-a');assert.equal((await client.sales('so')).kind,'success');
});
test('direct Sales read omits source provenance without fabricating a Customer Order',async t=>{
  const base=await host(t,'direct');const response=await fetch(`${base}/candidate/sales-orders/so`);assert.equal(response.status,200);
  const body=await response.json();assert.equal(body.facts.state,'Draft');assert.equal(Object.hasOwn(body.facts,'source'),false);assert.deepEqual(body.facts.lines,[]);
  assert.ok(check(openapi.paths['/candidate/sales-orders/{id}'].get.responses['200'].content['application/json'].schema,body));
  const client=new OrderReadClient((path,init)=>fetch(base+path,init),'company-a');assert.equal((await client.sales('so')).kind,'success');
});
test('document read returns linked historical material only for an authorized same-company result',async t=>{
  const base=await host(t,'valid'); const client=new OrderReadClient((path,init)=>fetch(base+path,init),'company-a');
  const result=await client.document('doc'); assert.equal(result.kind,'success');
  assert.equal(result.value.businessNumber,'DOC-1'); assert.equal(result.value.delivery.id,'delivery');
  assert.equal(result.value.fulfillment.id,'fulfillment'); assert.equal(result.value.destinationSnapshotBase64,'AQI=');
  assert.equal(result.value.lines[0].salesOrderLineId,'sales-line'); assert.equal((await client.document('missing')).code,'NotFound');
});
for(const [mode,code] of [['denied','Forbidden'],['missing-authorizer','TechnicalFailure'],['foreign','NotFound']]) {
  test(`document read fails closed: ${mode}`,async t=>{const base=await host(t,mode);const client=new OrderReadClient((p,i)=>fetch(base+p,i),'company-a');assert.equal((await client.document('doc')).code,code);});
}
for(const [type,path,id] of [['customer','customer-orders','co'],['sales','sales-orders','so']]) {
  test(`${type} read controller maps real Application result and candidate schema`,async t=>{
    const base=await host(t,'valid'), client=new OrderReadClient((path,init)=>fetch(base+path,init),'company-a');
    const r=await client[type](id);assert.equal(r.kind,'success');assert.equal(r.value.version,type==='customer'?'co-version':'so-version');
    const response=await fetch(`${base}/candidate/${path}/${id}`,{headers:{'X-Company':'company-b','X-Actor':'attacker'}});const body=await response.json();
    assert.equal(body.ref.companyId,'company-a');assert.ok(check(openapi.paths[`/candidate/${path}/{id}`].get.responses['200'].content['application/json'].schema,body));
    assert.equal((await client[type]('missing')).code,'NotFound');
  });
  for(const [mode,code,status] of [['missing-identity','TechnicalFailure',503],['missing-mapper','TechnicalFailure',503],['missing-authorizer','TechnicalFailure',503],['invalid-identity','Unauthorized',401],['invalid-principal','Unauthorized',401],['missing-actor','Unauthorized',401],['missing-company','Unauthorized',401],['identity-unavailable','TechnicalFailure',503],['identity-throw','TechnicalFailure',503],['authorizer-throw','TechnicalFailure',503],['policy-unavailable','TechnicalFailure',503],['denied','Forbidden',403],['missing-reader','TechnicalFailure',503],['foreign','NotFound',404],['wrong-id','NotFound',404],['bad-version','TechnicalFailure',503],['null-version','TechnicalFailure',503],['null-order','TechnicalFailure',503],['throw','TechnicalFailure',503]]) {
    test(`${type} read fails closed: ${mode}`,async t=>{const base=await host(t,mode), client=new OrderReadClient((p,i)=>fetch(base+p,i),'company-a');assert.equal((await client[type](id)).code,code);const raw=await fetch(`${base}/candidate/${path}/${id}`);assert.equal(raw.status,status);assert.doesNotMatch(await raw.text(),/private/);});
  }
}
