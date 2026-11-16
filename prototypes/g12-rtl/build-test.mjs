import { build } from 'esbuild-wasm';
await build({entryPoints:['src/order-read-client.ts'],bundle:true,platform:'node',outfile:'.test-build/order-read-client.mjs',format:'esm',target:'node24'});
await build({entryPoints:['src/App.tsx'],bundle:true,platform:'node',packages:'external',outfile:'.test-build/App.mjs',format:'esm',target:'node24',jsx:'automatic'});
await build({entryPoints:['src/fixture-client.ts'],bundle:true,platform:'node',packages:'external',outfile:'.test-build/fixture-client.mjs',format:'esm',target:'node24'});
await build({entryPoints:['src/candidate-mapping.ts'],bundle:true,platform:'node',packages:'external',outfile:'.test-build/candidate-mapping.mjs',format:'esm',target:'node24'});
await build({entryPoints:['src/test-http-plan-client.ts'],bundle:true,platform:'node',packages:'external',outfile:'.test-build/test-http-plan-client.mjs',format:'esm',target:'node24'});
await build({entryPoints:['src/test-http-operational-client.ts'],bundle:true,platform:'node',packages:'external',outfile:'.test-build/test-http-operational-client.mjs',format:'esm',target:'node24'});
await build({entryPoints:['src/test-http-demo-entry.tsx'],bundle:true,platform:'browser',outfile:'.test-build/test-http-demo.js',format:'esm',target:'es2022',jsx:'automatic'});
await build({entryPoints:['src/test-order-read-entry.tsx'],bundle:true,platform:'browser',outfile:'.test-build/test-order-read.js',format:'esm',target:'es2022',jsx:'automatic'});
