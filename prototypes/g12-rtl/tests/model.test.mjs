import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { initialFixture, simulate } from '../src/model.ts';

test('explicit plan and partial/full departure never automatically deliver', () => {
  let f = initialFixture();
  assert.equal(simulate(f,{type:'plan',amount:101}).ok,false);
  let r = simulate(f,{type:'plan',amount:40}); assert.equal(r.ok,true); f=r.value;
  assert.equal(f.phase,'planned'); assert.equal(f.delivered,0);
  assert.equal(simulate({...f,destinationReady:false},{type:'depart',amount:20}).ok,false);
  r=simulate(f,{type:'depart',amount:20}); assert.equal(r.ok,true); f=r.value;
  assert.equal(f.phase,'in-progress'); assert.equal(f.delivered,0);
  assert.equal(simulate(f,{type:'deliver',receiver:'مریم'}).ok,false);
  r=simulate(f,{type:'depart',amount:20}); assert.equal(r.ok,true); f=r.value;
  assert.equal(f.phase,'in-progress'); assert.equal(f.delivered,0);
  assert.equal(simulate(f,{type:'deliver',receiver:''}).ok,false);
  r=simulate(f,{type:'deliver',receiver:'مریم'}); assert.equal(r.ok,true);
  assert.equal(r.value.phase,'completed'); assert.equal(r.value.delivered,40);
});
test('HTML and CSS provide RTL, visible focus, responsive and isolated identifier rules', async () => {
  const html=await readFile(new URL('../index.html',import.meta.url),'utf8');
  const css=await readFile(new URL('../src/styles.css',import.meta.url),'utf8');
  const app=await readFile(new URL('../src/App.tsx',import.meta.url),'utf8');
  assert.match(html,/lang="fa" dir="rtl"/); assert.match(css,/:focus-visible/); assert.match(css,/@media\(max-width:480px\)/);
  assert.match(css,/unicode-bidi:isolate/); assert.match(app,/dir="ltr"/); assert.match(app,/'alert'/); assert.match(app,/نتیجه نامشخص/);
});
