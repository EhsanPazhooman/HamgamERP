import {test,afterEach} from 'node:test';
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {JSDOM} from 'jsdom';
const dom=new JSDOM('<!doctype html><html lang="fa" dir="rtl"><body></body></html>',{url:'http://localhost/app'});
globalThis.window=dom.window;globalThis.document=dom.window.document;Object.defineProperty(globalThis,'navigator',{value:dom.window.navigator,configurable:true});globalThis.HTMLElement=dom.window.HTMLElement;globalThis.IS_REACT_ACT_ENVIRONMENT=true;globalThis.localStorage=dom.window.localStorage;
const React=(await import('react')).default;
const {render,screen,fireEvent,cleanup}=await import('@testing-library/react');
const {App}=await import('../.test-build/App.mjs');
afterEach(()=>{cleanup();window.history.replaceState(null,'','/app');});
test('contextual help opens the relevant chapter, searches the manual and clears its URL on leaving',()=>{
  render(React.createElement(App,{orderReads:{async customer(){throw Error('unexpected');},async sales(){throw Error('unexpected');}}}));
  fireEvent.click(screen.getByRole('button',{name:'انبار و رزرو'}));
  fireEvent.click(screen.getByRole('button',{name:'؟ راهنمای این بخش'}));
  assert.equal(window.location.hash,'#help');
  assert.match(screen.getByRole('article').textContent,/موجودی فیزیکی/);
  fireEvent.change(screen.getByLabelText('جست‌وجو در راهنما'),{target:{value:'دریافت‌کننده'}});
  fireEvent.click(screen.getByRole('navigation',{name:'نتایج جست‌وجوی راهنما'}).querySelector('button'));
assert.match(screen.getByRole('article').textContent,/دریافت‌کننده/);
  fireEvent.click(screen.getByRole('button',{name:'خواندن اطلاعات'}));
  assert.equal(window.location.hash,'');
});


test('three chapters, nine ordered subsections, collapse, selection, traversal and search',()=>{
 window.history.replaceState(null,'','/app#help');render(React.createElement(App,{orderReads:{async customer(){throw Error('unexpected');},async sales(){throw Error('unexpected');}}}));
 const nav=screen.getByRole('navigation',{name:'فصل‌های راهنما'});
 assert.equal(nav.querySelectorAll(':scope > ol > li').length,3);
 const buttons=[...nav.querySelectorAll('#help-journey-sections button')];assert.equal(buttons.length,9);
 const source=readFileSync(new URL('../src/CheckpointCommands.tsx',import.meta.url),'utf8');
 const actions=source.match(/const actions:[^=]+=(\[.*\]);/)[1];
  assert.deepEqual(buttons.filter(b=>!b.textContent.startsWith('۲.۴.')).map(b=>b.textContent.replace(/^۲.[۱-۹]. /,'')),[...actions.matchAll(/\['[^']+','([^']+)'\]/g)].map(m=>m[1]));
 fireEvent.click(screen.getByRole('button',{name:'بستن زیربخش‌های مسیر سفارش'}));assert.ok(nav.querySelector('ol ol').hidden);
 fireEvent.click(screen.getByRole('button',{name:'نمایش زیربخش‌های مسیر سفارش'}));assert.equal(nav.querySelector('ol ol').hidden,false);
 for(const b of buttons){fireEvent.click(b);assert.equal(screen.getByRole('article').querySelector('h2').textContent,b.textContent);assert.equal(b.getAttribute('aria-current'),'page');}
 fireEvent.click(screen.getByRole('button',{name:'بعد: ۱۰. واژه‌نامه'}));assert.match(screen.getByRole('article').textContent,/واحد اندازه‌گیری/);
 fireEvent.click(screen.getByRole('button',{name:'پیش: ۲.۹. ثبت تحویل موفق'}));
 fireEvent.click(screen.getByRole('button',{name:'۱. آشنایی',exact:true}));assert.match(screen.getByRole('article').textContent,/همگام/);
 fireEvent.click(screen.getByRole('button',{name:'۲. مسیر سفارش',exact:true}));assert.match(screen.getByRole('article').textContent,/انتخاب اقدام/);
 fireEvent.change(screen.getByLabelText('جست‌وجو در راهنما'),{target:{value:'قيمت'}});
 const results=screen.getByRole('navigation',{name:'نتایج جست‌وجوی راهنما'});
 const pricing=[...results.querySelectorAll('button')].find(b=>b.textContent.includes('۲.۴.'));assert.ok(pricing);fireEvent.click(pricing);assert.match(screen.getByRole('article').textContent,/ریال ایران/);
 fireEvent.change(screen.getByLabelText('جست‌وجو در راهنما'),{target:{value:'واحد اندازه‌گیری'}});
 fireEvent.click(screen.getByRole('navigation',{name:'نتایج جست‌وجوی راهنما'}).querySelector('button'));assert.match(screen.getByRole('article').textContent,/۱۰. واژه‌نامه/);
 fireEvent.change(screen.getByLabelText('جست‌وجو در راهنما'),{target:{value:'گذرواژه'}});assert.match(screen.getByRole('status').textContent,/موضوعی پیدا نشد/);
 assert.equal(screen.getByRole('region',{name:'راهنمای کاربری'}).getAttribute('dir'),'rtl');
 const manual=readFileSync(new URL('../../../docs/user-guide/راهنمای-کاربری-همگام.md',import.meta.url),'utf8');
 assert.deepEqual([...manual.matchAll(/^## (.+)$/gm)].map(m=>m[1].trim()),['۱. آشنایی','۲. مسیر سفارش','۱۰. واژه‌نامه']);
});
