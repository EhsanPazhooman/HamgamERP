import {recoveryDecimal,recoveryFingerprint} from './workflow';

export type PlanEvidence={source:string;version:string;warehouse:string;lines:{id:string;source:string;amount:string;uom:string}[];destinationContext:null;destinationAddress:null};
export async function planFingerprint(value:PlanEvidence):Promise<string>{
  if(!value || !value.source || !value.version || !value.warehouse || !Array.isArray(value.lines) || !value.lines.length || value.destinationContext!==null || value.destinationAddress!==null)throw Error('Invalid plan evidence');
  const lines=value.lines.map(x=>{const n=typeof x.amount==='string'?recoveryDecimal(x.amount):null;if(!x.id || !x.source || !x.uom || !n)throw Error('Invalid plan line');return [x.id,x.source,n,x.uom];});
  return recoveryFingerprint([value.source,value.version,value.warehouse,lines,null,null]);
}
