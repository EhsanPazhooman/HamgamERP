import { createServer } from 'node:http';
import { readFile } from 'node:fs/promises';
const files = new Map([['/',['index.html','text/html; charset=utf-8']],['/login',['index.html','text/html; charset=utf-8']],['/app',['index.html','text/html; charset=utf-8']],['/app.js',['app.js','text/javascript; charset=utf-8']],['/app.css',['app.css','text/css; charset=utf-8']]]);
const port = Number(process.env.PROTOTYPE_PORT ?? 4173);
if (!Number.isInteger(port) || port < 1 || port > 65535) throw new Error('Invalid prototype port');
createServer(async (request,response) => { const file=files.get(new URL(request.url ?? '/', 'http://localhost').pathname); if(!file){response.writeHead(404).end('Not found');return;} try { const content=await readFile(new URL(`./dist/${file[0]}`,import.meta.url)); response.writeHead(200,{'content-type':file[1]}).end(content); } catch { response.writeHead(500).end('Build unavailable'); } }).listen(port,'127.0.0.1',()=>console.log(`Prototype: http://127.0.0.1:${port}`));
