import { build } from 'esbuild-wasm';
import { mkdir, readFile, writeFile, cp } from 'node:fs/promises';
await mkdir('dist', {recursive:true});
await build({entryPoints:['src/main.tsx'],bundle:true,outfile:'dist/app.js',format:'esm',target:'es2022',loader:{'.css':'css','.md':'text'},jsx:'automatic'});
await cp('../../docs/user-guide/images','dist/help-images',{recursive:true,force:true}).catch(error=>{if(error.code!=='ENOENT')throw error;});
const html=await readFile('index.html','utf8');
await writeFile('dist/index.html',html.replace('<script type="module" src="/src/main.tsx"></script>','<script type="module" src="/app.js"></script><link rel="stylesheet" href="/app.css">'));
console.log('Built isolated prototype in dist/.');
