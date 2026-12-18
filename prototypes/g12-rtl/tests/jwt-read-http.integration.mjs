import {test} from 'node:test';
import assert from 'node:assert/strict';
import {spawn,spawnSync} from 'node:child_process';
import {fileURLToPath} from 'node:url';
const dll=process.env.HAMGAM_G12_HTTP_TEST_DLL ?? fileURLToPath(new URL('../../../tests/Hamgam.G12ReadHttp.Tests/bin/Debug/net10.0/Hamgam.G12ReadHttp.Tests.dll',import.meta.url));
async function host(t,mode) {
  for(let i=0;i<5;i++) {
    const child=spawn('dotnet',[dll,'--isolated-read-tests'],{env:{...process.env,G12_READ_TEST_MODE:mode},stdio:['ignore','pipe','pipe']});t.after(()=>child.kill());
    const base=await new Promise((ok,fail)=>{let out='',err='';const timer=setTimeout(()=>fail(new Error(err||'host timeout')),10000);child.stderr.on('data',x=>err+=x);child.stdout.on('data',x=>{out+=x;const m=out.match(/READ_TEST_URL=(http:\/\/127\.0\.0\.1:\d+)/);if(m){clearTimeout(timer);ok(m[1]);}});child.on('exit',()=>{clearTimeout(timer);fail(new Error(err||'host exited'));});});
    try {await fetch(`${base}/__probe`);return base;} catch(e) {child.kill();if(e.cause?.message!=='bad port')throw e;}
  } throw Error('No allowed test port');
}
test('missing issuer/audience or non-HTTPS issuer is rejected',()=>{const p=spawnSync('dotnet',[dll,'--verify-jwt-settings'],{encoding:'utf8',timeout:10000});assert.equal(p.status,0,p.stderr);});
test('real JwtBearer validates signed access tokens and rejects invalid tokens before reads',async t=>{
  const base=await host(t,'jwt');const read=token=>fetch(`${base}/candidate/customer-orders/co`,{headers:token?{Authorization:`Bearer ${token}`}:{}});
  assert.equal((await read()).status,401);
  const token=await (await fetch(`${base}/_test/token/valid`)).text();const ok=await read(token);assert.equal(ok.status,200,await (await fetch(`${base}/_test/auth-diagnostic`)).text());const body=await ok.json();assert.equal(body.ref.companyId,'company-a');assert.equal(body.version,'co-version');
  const policy=await fetch(`${base}/_test/dev-command-policy`,{headers:{Authorization:`Bearer ${token}`}});assert.equal(policy.status,200);assert.deepEqual(await policy.json(),{create:true,accept:false});
  assert.equal((await fetch(`${base}/_test/dev-command-policy`)).status,401);
  const unmapped=await (await fetch(`${base}/_test/token/unmapped-sub`)).text();assert.equal((await fetch(`${base}/_test/dev-command-policy`,{headers:{Authorization:`Bearer ${unmapped}`}})).status,401);
  const sales=await fetch(`${base}/candidate/sales-orders/so`,{headers:{Authorization:`Bearer ${token}`}});assert.equal(sales.status,200);
  for(const kind of ['wrong-issuer','wrong-audience','audience-trailing-slash','expired','modified-signature','unsigned','missing-sub','id-token','wrong-type','wrong-client','missing-azp','duplicate-azp']) {
    const candidate=await (await fetch(`${base}/_test/token/${kind}`)).text();assert.equal((await read(candidate)).status,401,kind);
    assert.equal((await fetch(`${base}/_test/dev-command-policy`,{headers:{Authorization:`Bearer ${candidate}`}})).status,401,kind);
  }
  assert.equal((await read('malformed.token')).status,401);
});
for(const [mode,status] of [['jwt-no-actor-binding',503],['jwt-no-instance-binding',503],['jwt-no-membership-binding',503],['jwt-no-policy',503],['jwt-unknown-actor',401],['jwt-inactive-actor',401],['jwt-ambiguous-actor',401],['jwt-inconsistent-actor',401],['jwt-directory-failure',503],['jwt-no-company',401],['jwt-other-membership',401],['jwt-denied',403],['jwt-foreign',404],['jwt-bad-version',503],['jwt-missing-reader',503]]) {
  test(`valid test token remains fail-closed: ${mode}`,async t=>{const base=await host(t,mode),token=await (await fetch(`${base}/_test/token/valid`)).text();const r=await fetch(`${base}/candidate/customer-orders/co`,{headers:{Authorization:`Bearer ${token}`}});assert.equal(r.status,status);assert.doesNotMatch(await r.text(),/company-b|CO-1|private directory/);});
}
for(const [mode,customer,sales] of [['jwt-co-only',200,403],['jwt-so-only',403,200]]) {
  test(`operation permissions are independent: ${mode}`,async t=>{const base=await host(t,mode),token=await (await fetch(`${base}/_test/token/valid`)).text();for(const [path,status] of [['customer-orders/co',customer],['sales-orders/so',sales]]){const r=await fetch(`${base}/candidate/${path}`,{headers:{Authorization:`Bearer ${token}`}});assert.equal(r.status,status);if(status!==200)assert.doesNotMatch(await r.text(),/CO-1|SO-1|company-b/);}});
}
