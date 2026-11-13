import { build } from 'esbuild-wasm';
await build({entryPoints:['src/App.tsx'],bundle:true,platform:'node',packages:'external',outfile:'.test-build/App.mjs',format:'esm',target:'node24',jsx:'automatic'});
