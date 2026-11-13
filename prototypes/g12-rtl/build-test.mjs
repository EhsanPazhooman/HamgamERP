import { build } from 'esbuild-wasm';
await build({entryPoints:['src/App.tsx'],bundle:true,platform:'node',packages:'external',outfile:'.test-build/App.mjs',format:'esm',target:'node24',jsx:'automatic'});
await build({entryPoints:['src/fixture-client.ts'],bundle:true,platform:'node',packages:'external',outfile:'.test-build/fixture-client.mjs',format:'esm',target:'node24'});
await build({entryPoints:['src/candidate-mapping.ts'],bundle:true,platform:'node',packages:'external',outfile:'.test-build/candidate-mapping.mjs',format:'esm',target:'node24'});
