import { test } from 'node:test';
import assert from 'node:assert/strict';
import { createFixtureClient } from '../.test-build/fixture-client.mjs';

test('fixture boundary enforces company, expected version, replay and request conflict',async()=>{
  const {client}=createFixtureClient(); const read=await client.read('COMP-01'); assert.equal(read.kind,'success');
  assert.equal((await client.read('OTHER')).code,'NotFound');
  const cmd={target:{company:'COMP-01',id:'SO-2087'},expectedVersion:read.value.salesOrder.version,idempotencyKey:'one',action:{type:'plan',amount:40}};
  const first=await client.execute(cmd); assert.equal(first.kind,'success'); assert.equal(first.value.phase,'planned');
  const replay=await client.execute(cmd); assert.equal(replay.replayed,true); assert.deepEqual(replay.value,first.value);
  assert.equal((await client.execute({...cmd,action:{type:'plan',amount:30}})).code,'IdempotencyConflict');
  const stale=await client.execute({target:{company:'COMP-01',id:'FUL-310'},expectedVersion:'old',idempotencyKey:'two',action:{type:'depart',amount:1}});
  assert.equal(stale.code,'StaleConflict'); assert.equal((await client.read('COMP-01')).value.departed,0);
  const departure={target:{company:'COMP-01',id:'FUL-310'},expectedVersion:first.value.fulfillment.version,idempotencyKey:'three',action:{type:'depart',amount:10}};
  assert.equal((await client.execute(departure)).value.departed,10);
  assert.equal((await client.execute(cmd)).value.departed,0); // replay is the recorded result, not a fresh projection
});
