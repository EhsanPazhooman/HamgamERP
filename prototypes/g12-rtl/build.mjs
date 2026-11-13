import { build } from 'esbuild-wasm';
import { mkdir, readFile, writeFile } from 'node:fs/promises';
await mkdir('dist', {recursive:true});
await build({entryPoints:['src/main.tsx'],bundle:true,outfile:'dist/app.js',format:'esm',target:'es2022',loader:{'.css':'css'},jsx:'automatic'});
const html=await readFile('index.html','utf8');
await writeFile('dist/index.html',html.replace('<script type="module" src="/src/main.tsx"></script>','<script type="module" src="/app.js"></script><link rel="stylesheet" href="/app.css">'));
console.log('Built isolated prototype in dist/.');
