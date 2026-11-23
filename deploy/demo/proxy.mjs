// Local demo gateway only. Never expose this loopback listener to a network.
import http from 'node:http';
import {readFile} from 'node:fs/promises';
import {fileURLToPath} from 'node:url';
import path from 'node:path';
const port=Number(process.env.HAMGAM_DEMO_WEB_PORT ?? '4173');
const apiPort=Number(process.env.HAMGAM_DEMO_API_PORT ?? '5088');
if(!Number.isInteger(port) || port<1 || port>65535 || !Number.isInteger(apiPort) || apiPort<1 || apiPort>65535 || port===apiPort)throw Error('Invalid demo port');
const authority=process.env.HAMGAM_DEMO_OIDC_AUTHORITY ?? '';
const clientId=process.env.HAMGAM_DEMO_OIDC_CLIENT_ID ?? '';
const localMode=process.env.HAMGAM_DEMO_AUTH_MODE==='local';
let config=localMode?{mode:'local'}:null;
if(!localMode && authority && clientId){const u=new URL(authority);if(u.username || u.password || u.hash || u.search || u.protocol!=='https:' || clientId!=='hamgam-web')throw Error('OIDC requires an HTTPS authority and the hamgam-web client');config={authority:authority.replace(/\/$/,''),clientId};}
const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'../../prototypes/g12-rtl/dist');
const files=new Map([['/',['index.html','text/html; charset=utf-8']],['/login',['index.html','text/html; charset=utf-8']],['/app',['index.html','text/html; charset=utf-8']],['/app.js',['app.js','text/javascript; charset=utf-8']],['/app.css',['app.css','text/css; charset=utf-8']]]);
http.createServer(async(req,res)=>{
  const host=req.headers.host?.toLowerCase();if(host!==`127.0.0.1:${port}` && host!==`localhost:${port}`){res.writeHead(400).end();return;}
  let url;try{url=new URL(req.url ?? '/',`http://127.0.0.1:${port}`);}catch{res.writeHead(400).end();return;}
  if(url.pathname==='/demo-auth.json' && req.method==='GET'){res.writeHead(config?200:503,{'content-type':'application/json; charset=utf-8','cache-control':'no-store'}).end(JSON.stringify(config ?? {code:'AuthenticationNotConfigured'}));return;}
  if(url.pathname.startsWith('/candidate/') || url.pathname.startsWith('/health/') || url.pathname==='/demo/session'){
    const headers={...req.headers,host:`127.0.0.1:${apiPort}`};delete headers['proxy-authorization'];
    const upstream=http.request({hostname:'127.0.0.1',port:apiPort,path:url.pathname+url.search,method:req.method,headers},response=>{res.writeHead(response.statusCode ?? 502,response.headers);response.pipe(res);});
    upstream.on('error',()=>{if(!res.headersSent)res.writeHead(503,{'cache-control':'no-store'});res.end();});req.on('aborted',()=>upstream.destroy());req.pipe(upstream);return;
  }
  const file=files.get(url.pathname);if(!file || (req.method!=='GET' && req.method!=='HEAD')){res.writeHead(404).end();return;}
  try{const content=await readFile(path.join(root,file[0]));res.writeHead(200,{'content-type':file[1],'cache-control':'no-store','x-content-type-options':'nosniff'});res.end(req.method==='HEAD'?undefined:content);}catch{res.writeHead(503,{'cache-control':'no-store'}).end('Frontend build unavailable');}
}).listen(port,'127.0.0.1',()=>console.log(`Demo gateway listening on http://127.0.0.1:${port}`));
