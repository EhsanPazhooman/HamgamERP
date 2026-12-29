import {test,afterEach} from 'node:test';
import assert from 'node:assert/strict';
import {webcrypto} from 'node:crypto';
import {JSDOM} from 'jsdom';
const dom=new JSDOM('',{url:'http://localhost'});
globalThis.window=dom.window;globalThis.localStorage=dom.window.localStorage;globalThis.Event=dom.window.Event;
Object.defineProperty(globalThis,'crypto',{value:webcrypto,configurable:true});
const {registerPending,isOperationBlocked,listPending,resolvePending,clearResolved,markAuthenticationRejected,markRecoveryNeeded}=await import('../.test-build/PendingOperationRegistryV2.mjs');
afterEach(()=>localStorage.clear());
const scope={companyId:'c',actorId:'a'};
const add=(operation,target,key,identity=scope)=>registerPending({...identity,operation,target,key,expectedVersion:'v1',contextIdentity:'fingerprint',submittedAt:'2026-01-01T00:00:00Z'});
test('authentication-rejected creation retains the original request in its scope and limits blocking',()=>{
  const record=registerPending({...scope,operation:'CO-create',target:'relationship',key:'original',contextIdentity:'fingerprint',
    createRequest:'{"idempotencyKey":"original"}',submittedAt:'2026-01-01T00:00:00Z'});
  markAuthenticationRejected(scope,record.recordId);
  assert.equal(listPending(scope)[0].state,'AuthenticationRejected');
  assert.equal(listPending(scope)[0].createRequest,record.createRequest);
  for(const other of [{...scope,actorId:'other'},{...scope,companyId:'other'}]){
    assert.deepEqual(listPending(other),[]);
    assert.throws(()=>markRecoveryNeeded(other,record.recordId));
  }
  assert.equal(isOperationBlocked(scope,'CO-create','relationship'),true);
  assert.equal(isOperationBlocked(scope,'CO-create','other-relationship'),false);
  assert.equal(isOperationBlocked(scope,'CO-accept','existing-order',{verifiedTarget:true}),false);
  markRecoveryNeeded(scope,record.recordId);
  markAuthenticationRejected(scope,record.recordId);
  assert.equal(listPending(scope)[0].state,'RecoveryNeeded');
});
test('a legacy creation record stays with its original actor and company',()=>{
  const legacy={...scope,operation:'CO-create',target:'relationship',key:'original',contextIdentity:'fingerprint',submittedAt:'2026-01-01T00:00:00Z'};
  localStorage.setItem('hamgam.workflow.pending.v1',JSON.stringify(legacy));
  assert.deepEqual(listPending({...scope,actorId:'other'}),[]);
  assert.deepEqual(listPending({...scope,companyId:'other'}),[]);
  assert.equal(isOperationBlocked({...scope,companyId:'other'},'CO-create','relationship'),false);
  assert.equal(localStorage.getItem('hamgam.workflow.pending.v1'),JSON.stringify(legacy));
  assert.equal(listPending(scope)[0].key,legacy.key);
  assert.equal(localStorage.getItem('hamgam.workflow.pending.v1'),null);
});
test('acceptance restricts the target and verified dependants and permits independent orders',()=>{
  add('CO-accept','co-1','a');
  assert.equal(isOperationBlocked(scope,'CO-create','relationship'),false);
  assert.equal(isOperationBlocked(scope,'DirectSalesCreate','relationship'),false);
  assert.equal(isOperationBlocked(scope,'CO-accept','co-1',{verifiedTarget:true}),true);
  assert.equal(isOperationBlocked(scope,'DerivedSalesCreate','co-2',{verifiedTarget:true}),false);
  assert.equal(isOperationBlocked(scope,'DerivedSalesCreate','co-2'),true);
  assert.equal(isOperationBlocked(scope,'FulfillmentPlan','so-2',{customerOrderId:'co-1'}),true);
  assert.equal(isOperationBlocked(scope,'FulfillmentPlan','so-2',{customerOrderId:'co-2'}),false);
  assert.equal(isOperationBlocked(scope,'StockDeparture','ful-2',{customerOrderId:null}),false);
  assert.equal(isOperationBlocked(scope,'StockDeparture','ful-2'),true);
  assert.equal(isOperationBlocked(scope,'RelationshipLifecycle','relationship'),true);
  assert.equal(isOperationBlocked(scope,'CFG-04','SAL-04'),true);
});
test('multiple pending records, company and actor scope, and shared stock conflicts',()=>{
  const first=add('CO-accept','co-1','a');const second=add('CO-accept','co-2','b');
  add('StockDeparture','ful-1','x');
  assert.equal(isOperationBlocked(scope,'StockDeparture','other',{customerOrderId:'co-3'}),true);
  assert.equal(isOperationBlocked(scope,'CO-create','relationship'),false);
  assert.equal(isOperationBlocked({...scope,actorId:'other'},'CO-accept','co-1',{verifiedTarget:true}),false);
  assert.equal(isOperationBlocked({...scope,companyId:'other'},'CO-accept','co-1',{verifiedTarget:true}),false);
  assert.throws(()=>add('CO-accept','co-2','another'));
  resolvePending(scope,first.recordId);clearResolved(scope,first.recordId);
  assert.deepEqual(listPending(scope).map(x=>x.target).sort(),['co-2','ful-1']);
  assert.ok(listPending(scope).some(x=>x.recordId===second.recordId));
});
