import React, {useMemo, useState} from 'react';
import manual from '../../../docs/user-guide/راهنمای-کاربری-همگام.md';
import './help.css';

type Chapter = {title:string; body:string[]; children:Chapter[]};
const chapters:Chapter[]=[];
let current:Chapter|undefined;
for(const line of manual.replace(/\r/g,'').split('\n')){
  if(/^##\s+/.test(line)) {current={title:line.replace(/^##\s+/,''),body:[],children:[]};chapters.push(current);}
  else if(/^###\s+/.test(line) && chapters.length){current={title:line.replace(/^###\s+/,''),body:[],children:[]};chapters[chapters.length-1].children.push(current);}
  else current?.body.push(line);
}
const pages=chapters.flatMap(chapter=>[chapter,...chapter.children]);
const normalize=(s:string)=>s.toLocaleLowerCase('fa').replace(/[ي]/g,'ی').replace(/[ك]/g,'ک');
function inline(value:string):React.ReactNode[] {
  const tokens=value.split(/(\*\*[^*]+\*\*|`[^`]+`|\[[^\]]+\]\([^)]+\))/g);
  return tokens.map((token,i)=>{
    if(token.startsWith('**') && token.endsWith('**'))return <strong key={i}>{token.slice(2,-2)}</strong>;
    if(token.startsWith('`') && token.endsWith('`'))return <bdi key={i}>{token.slice(1,-1)}</bdi>;
    const link=token.match(/^\[([^\]]+)\]\(([^)]+)\)$/);
    if(link){const target=link[2];return target.startsWith('https://')?<a key={i} href={target} target="_blank" rel="noreferrer">{link[1]}</a>:<span key={i}>{link[1]}</span>;}
    return token;
  });
}
function Body({lines}:{lines:string[]}) {
  const output:React.ReactNode[]=[];
  let list:{ordered:boolean;items:string[]}|null=null;
  function flush(){if(!list)return;const current=list;output.push(current.ordered?<ol key={output.length}>{current.items.map((item,i)=><li key={i}>{inline(item)}</li>)}</ol>:<ul key={output.length}>{current.items.map((item,i)=><li key={i}>{inline(item)}</li>)}</ul>);list=null;}
  for(const raw of lines){
    const line=raw.trim();if(!line){flush();continue;}
    const item=line.match(/^(?:([-*])\s+|([0-9\u06f0-\u06f9]+)[.)]\s+)(.*)$/);
    if(item){const ordered=!!item[2];if(list && list.ordered!==ordered)flush();if(!list)list={ordered,items:[]};list.items.push(item[3]);continue;}
    flush();
    if(line.startsWith('|')){if(!/^\|[\s:|-]+\|?$/.test(line)) output.push(<p className="help-table-row" key={output.length}>{line.split('|').filter(Boolean).map((cell,i)=><span key={i}>{inline(cell.trim())}</span>)}</p>);continue;}
    const heading=line.match(/^(#{3,4})\s+(.+)$/);if(heading){output.push(heading[1].length===3?<h3 key={output.length}>{inline(heading[2])}</h3>:<h4 key={output.length}>{inline(heading[2])}</h4>);continue;}
    const img=line.match(/^!\[([^\]]*)\]\((images\/[^)]+)\)/);if(img){output.push(<figure key={output.length}><img src={'/help-images/'+encodeURIComponent(img[2].slice(7))} alt={img[1]}/><figcaption>{img[1]}</figcaption></figure>);continue;}
    if(/^\|?\s*:?-{3,}/.test(line) || /^<\/?(?:div|details|summary)\b/.test(line) || line==='---')continue;
    output.push(<p key={output.length}>{inline(line.replace(/^>\s*/,''))}</p>);
  }
  flush();return <>{output}</>;
}
export function HelpCenter({initialChapter=0}:{initialChapter?:number}){
  const [selected,setSelected]=useState(Math.min(initialChapter,pages.length-1));
  const [expanded,setExpanded]=useState(true);
  const [query,setQuery]=useState('');
  const matches=useMemo(()=>{const q=normalize(query.trim());return pages.filter(page=>q && normalize(page.title+' '+page.body.join(' ')).includes(q));},[query]);
  const shown=pages[selected] ?? pages[0];
  const open=(page:Chapter)=>{setSelected(pages.indexOf(page));if(chapters[1].children.includes(page))setExpanded(true);};
  return <section className="help-center" dir="rtl" aria-label="راهنمای کاربری"><div className="card help-intro"><h2>راهنمای کاربری همگام</h2><p>موضوع موردنظر را انتخاب کنید یا واژه‌ای مانند «سفارش»، «رزرو» یا «تحویل» را جست‌وجو کنید.</p><label htmlFor="help-search">جست‌وجو در راهنما</label><input id="help-search" type="search" value={query} onChange={e=>setQuery(e.target.value)} placeholder="موضوع یا واژه را بنویسید" />
  {query.trim() && <nav aria-label="نتایج جست‌وجوی راهنما">{matches.length===0?<p role="status">موضوعی پیدا نشد. واژهٔ دیگری را امتحان کنید.</p>:<ul>{matches.map(page=><li key={page.title}><button type="button" onClick={()=>open(page)}>{chapters[1].children.includes(page)?'۲. مسیر سفارش — ':''}{page.title}</button></li>)}</ul>}</nav>}</div>
  <div className="help-layout"><nav className="card help-chapters" aria-label="فصل‌های راهنما"><h2>فصل‌ها</h2><ol>{chapters.map(chapter=><li key={chapter.title}><button type="button" aria-current={shown===chapter?'page':undefined} onClick={()=>open(chapter)}>{chapter.title}</button>{chapter.children.length>0 && <><button type="button" aria-expanded={expanded} aria-controls="help-journey-sections" onClick={()=>setExpanded(!expanded)}>{expanded?'بستن زیربخش‌های مسیر سفارش':'نمایش زیربخش‌های مسیر سفارش'}</button><ol id="help-journey-sections" hidden={!expanded}>{chapter.children.map(child=><li key={child.title}><button type="button" aria-current={shown===child?'page':undefined} onClick={()=>open(child)}>{child.title}</button></li>)}</ol></>}</li>)}</ol></nav>
  <article className="card help-article"><h2>{shown.title}</h2><Body lines={shown.body}/><nav aria-label="فصل‌های مرتبط" className="help-related">{selected>0 && <button type="button" className="secondary" onClick={()=>open(pages[selected-1])}>پیش: {pages[selected-1].title}</button>} {selected<pages.length-1 && <button type="button" className="secondary" onClick={()=>open(pages[selected+1])}>بعد: {pages[selected+1].title}</button>}</nav></article></div></section>;
}
