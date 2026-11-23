// Optional public-client browser login for an explicitly configured demo realm.
// OIDC uses PKCE; the opt-in loopback Development login sends credentials to
// the local Host only. Local demo tokens use tab-scoped sessionStorage; OIDC tokens stay in memory. The Host enforces grants.
type Settings={authority:string;clientId:string};
type Metadata={issuer:string;authorization_endpoint:string;token_endpoint:string};
type Pending={state:string;verifier:string;authority:string;redirectUri:string};
const pendingKey='hamgam.demo.oidc.pending.v1';
const localSessionKey='hamgam.demo.local.session.v1';
let accessToken:string|null=null;
let expiresAt=0;
let initialization:Promise<boolean>|null=null;
function random(bytes:number):string {const value=new Uint8Array(bytes);crypto.getRandomValues(value);return b64(value);}
function b64(value:Uint8Array):string {let s='';for(const byte of value)s+=String.fromCharCode(byte);return btoa(s).replace(/=/g,'').replace(/\+/g,'-').replace(/\//g,'_');}
function validHttps(value:string):URL {const url=new URL(value);if(url.protocol!=='https:' || url.username || url.password || url.search || url.hash)throw Error('Invalid authority');return url;}
async function settings():Promise<Settings> {
  const response=await fetch('/demo-auth.json',{cache:'no-store',credentials:'same-origin'});if(!response.ok)throw Error('Demo authentication is not configured');
  const body=await response.json() as Settings;const url=validHttps(body.authority);if(body.clientId!=='hamgam-web' || url.toString().replace(/\/$/,'')!==body.authority.replace(/\/$/,''))throw Error('Invalid authentication configuration');
  return {authority:body.authority.replace(/\/$/,''),clientId:body.clientId};
}
async function discovery(config:Settings):Promise<Metadata> {
  const response=await fetch(`${config.authority}/.well-known/openid-configuration`,{cache:'no-store'});if(!response.ok)throw Error('Identity service unavailable');const value=await response.json() as Metadata;
  const root=validHttps(config.authority);if(value.issuer!==config.authority || validHttps(value.authorization_endpoint).origin!==root.origin || validHttps(value.token_endpoint).origin!==root.origin)throw Error('Identity metadata mismatch');return value;
}
export async function demoLoginMode():Promise<'local'|'oidc'|null> {
  try {const response=await fetch('/demo-auth.json',{cache:'no-store',credentials:'same-origin'});if(!response.ok)return null;const body=await response.json();if(body?.mode==='local')return 'local';await settings();return 'oidc';}catch{return null;}
}
export async function demoPasswordLogin(username:string,password:string):Promise<void> {
  if(await demoLoginMode()!=='local' || !username || !password)throw Error('Demo login unavailable');
  const response=await fetch('/demo/session',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username,password}),cache:'no-store',credentials:'same-origin'});if(!response.ok)throw Error('Authentication failed');
  const token=await response.json() as {access_token?:unknown;token_type?:unknown;expires_in?:unknown};
  if(typeof token.access_token!=='string' || !token.access_token || typeof token.token_type!=='string' || token.token_type.toLowerCase()!=='bearer' || typeof token.expires_in!=='number' || !Number.isFinite(token.expires_in) || token.expires_in<=0)throw Error('Invalid identity response');
  accessToken=token.access_token;expiresAt=Date.now()+Math.max(0,token.expires_in-10)*1000;
  try {sessionStorage.setItem(localSessionKey,JSON.stringify({accessToken,expiresAt}));} catch {/* A blocked browser store leaves the session in memory. */}
}
export async function beginDemoLogin():Promise<void> {
  const config=await settings();const metadata=await discovery(config);const verifier=random(48),state=random(32),redirectUri=`${location.origin}/`;
  const digest=await crypto.subtle.digest('SHA-256',new TextEncoder().encode(verifier));
  const pending:Pending={state,verifier,authority:config.authority,redirectUri};sessionStorage.setItem(pendingKey,JSON.stringify(pending));
  const url=new URL(metadata.authorization_endpoint);url.searchParams.set('client_id',config.clientId);url.searchParams.set('redirect_uri',redirectUri);url.searchParams.set('response_type','code');url.searchParams.set('scope','openid');url.searchParams.set('state',state);url.searchParams.set('code_challenge_method','S256');url.searchParams.set('code_challenge',b64(new Uint8Array(digest)));location.assign(url.toString());
}
async function finishLogin():Promise<boolean> {
  const url=new URL(location.href);const code=url.searchParams.get('code'),state=url.searchParams.get('state'),error=url.searchParams.get('error');
  if(!code && !error)return accessToken!==null && Date.now()<expiresAt;
  // Remove authorization response parameters before network requests or rendering.
  history.replaceState(null,'',url.pathname+url.hash);
  const raw=sessionStorage.getItem(pendingKey);sessionStorage.removeItem(pendingKey);if(error || !raw || !code || !state)throw Error('Authentication not completed');
  const pending=JSON.parse(raw) as Pending;const config=await settings();if(pending.state!==state || pending.authority!==config.authority || pending.redirectUri!==`${location.origin}/` || !pending.verifier)throw Error('Authentication state mismatch');
  const metadata=await discovery(config);const form=new URLSearchParams({grant_type:'authorization_code',client_id:config.clientId,code,redirect_uri:pending.redirectUri,code_verifier:pending.verifier});
  const response=await fetch(metadata.token_endpoint,{method:'POST',headers:{'Content-Type':'application/x-www-form-urlencoded'},body:form,cache:'no-store'});if(!response.ok)throw Error('Authentication exchange failed');
  const token=await response.json() as {access_token?:unknown;token_type?:unknown;expires_in?:unknown};
  if(typeof token.access_token!=='string' || !token.access_token || typeof token.token_type!=='string' || token.token_type.toLowerCase()!=='bearer' || typeof token.expires_in!=='number' || !Number.isFinite(token.expires_in) || token.expires_in<=0)throw Error('Invalid identity response');
  accessToken=token.access_token;expiresAt=Date.now()+Math.max(0,token.expires_in-10)*1000;return Date.now()<expiresAt;
}
export function finishDemoLogin():Promise<boolean> {initialization ??=finishLogin();return initialization;}
export async function getDemoAccessToken():Promise<string|null> {
  await finishDemoLogin();
  if(!accessToken && await demoLoginMode()==='local')try {const raw=sessionStorage.getItem(localSessionKey);if(raw){const saved=JSON.parse(raw) as {accessToken?:unknown;expiresAt?:unknown};if(typeof saved.accessToken==='string' && saved.accessToken && typeof saved.expiresAt==='number' && Number.isFinite(saved.expiresAt) && saved.expiresAt>Date.now()){accessToken=saved.accessToken;expiresAt=saved.expiresAt;}else sessionStorage.removeItem(localSessionKey);}}catch{/* An unreadable store must not establish a session. */}
  if(accessToken && Date.now()<expiresAt)return accessToken;
  accessToken=null;expiresAt=0;try{sessionStorage.removeItem(localSessionKey);}catch{}return null;
}
export function clearDemoAccessToken():void {accessToken=null;expiresAt=0;initialization=null;try{sessionStorage.removeItem(pendingKey);sessionStorage.removeItem(localSessionKey);}catch{}}
