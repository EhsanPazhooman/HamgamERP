import React, {useMemo, useState} from 'react';
import manual from '../../../docs/user-guide/راهنمای-کاربری-همگام.md';
import './help.css';

type Chapter = {title:string; body:string[]};
const lines=manual.replace(/\r/g,'').split('\n');
const chapters:Chapter[]=[];
for(const line of lines){
  if(/^##\s+/.test(line)) chapters.push({title:line.replace(/^##\s+/,''),body:[]});
  else if(chapters.length) chapters[chapters.length-1].body.push(line);
}
if(chapters[0]?.title==='فهرست') chapters.shift();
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
  const [selected,setSelected]=useState(initialChapter);const [query,setQuery]=useState('');
  const matches=useMemo(()=>{const q=normalize(query.trim());return chapters.map((chapter,index)=>({chapter,index})).filter(({chapter})=>!q || normalize(chapter.title+' '+chapter.body.join(' ')).includes(q));},[query]);
  const shown=matches.find(x=>x.index===selected) ?? matches[0];
  return <section className="help-center" aria-label="راهنمای کاربری"><div className="card help-intro"><h2>راهنمای کاربری همگام</h2><p>موضوع موردنظر را انتخاب کنید یا واژه‌ای مانند «سفارش»، «رزرو» یا «تحویل» را جست‌وجو کنید.</p><label htmlFor="help-search">جست‌وجو در راهنما</label><input id="help-search" type="search" value={query} onChange={e=>setQuery(e.target.value)} placeholder="موضوع یا واژه را بنویسید" /></div><div className="help-layout"><nav className="card help-chapters" aria-label="فصل‌های راهنما"><h2>فصل‌ها</h2>{matches.length===0?<p role="status">موضوعی پیدا نشد. واژهٔ دیگری را امتحان کنید.</p>:<ol>{matches.map(({chapter,index})=><li key={index}><button type="button" aria-current={shown?.index===index?'page':undefined} onClick={()=>setSelected(index)}>{chapter.title}</button></li>)}</ol>}</nav>{shown && <article className="card help-article"><h2>{shown.chapter.title}</h2><Body lines={shown.chapter.body}/><nav aria-label="فصل‌های مرتبط" className="help-related">{shown.index>0 && <button type="button" className="secondary" onClick={()=>{setQuery('');setSelected(shown.index-1);}}>فصل پیش: {chapters[shown.index-1].title}</button>} {shown.index<chapters.length-1 && <button type="button" className="secondary" onClick={()=>{setQuery('');setSelected(shown.index+1);}}>فصل بعد: {chapters[shown.index+1].title}</button>}</nav></article>}</div></section>;
}
