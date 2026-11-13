// TEST-ONLY, in-process contract harness. No listener, Host, production security or owner binding.
// Application callbacks are injected; this layer intentionally contains no ERP business rules.
export async function exerciseCandidate({ operation, trustedContext, pathId, headers = {}, call }) {
  const fixtureHeader = {'x-hamgam-fixture':'TEST-ONLY-NON-AUTHORITATIVE'};
  if (!trustedContext?.company || !trustedContext?.actor) return {status:401,headers:fixtureHeader,body:{code:'Unauthorized',message:'Context unavailable'}};
  if (!pathId || operation.parameters.some(p=>p.required && p.in==='header' && !headers[p.name]))
    return {status:400,headers:fixtureHeader,body:{code:'InvalidInput',message:'Required candidate input missing'}};
  let result;
  try { result=await call(trustedContext); } catch { return {status:503,headers:fixtureHeader,body:{code:'UnknownOutcome',message:'Outcome unknown'}}; }
  if (result?.code === 'UnknownOutcome') return {status:503,headers:fixtureHeader,body:{code:'UnknownOutcome',message:'Outcome unknown'}};
  if (!result || result.kind!=='success') {
    const code=result?.code ?? 'UnknownOutcome';
    const status=({Unauthorized:403,NotFound:404,InvalidInput:400,BusinessPrecondition:409,BusinessRuleViolation:409,StaleConflict:409,IdempotencyConflict:409,InProgress:409,TechnicalFailure:500,UnknownOutcome:503})[code] ?? 503;
    return {status,headers:fixtureHeader,body:{code,message:'Candidate semantic failure'}};
  }
  const resource=result.resource;
  if (!resource?.ref || resource.ref.companyId!==trustedContext.company || !resource.version || !resource.ref.id || (operation['x-result-matches-target'] && resource.ref.id!==pathId))
    return {status:503,headers:fixtureHeader,body:{code:'UnknownOutcome',message:'Invalid authoritative outcome'}};
  const body=operation['x-operation-kind']==='material-command' ? {resource:structuredClone(resource),replayed:!!result.replayed} : structuredClone(resource);
  return {status:200,headers:fixtureHeader,body};
}
