import {recoveryDecimal,recoveryFingerprint} from './workflow';

export type PlanEvidence={source:string;version:string;warehouse:string;lines:{id:string;source:string;amount:string;uom:string}[];destinationContext:null;destinationAddress:null};
const text=(value:unknown):value is string=>typeof value==='string' && value.trim().length>0;
export async function planFingerprint(value:PlanEvidence):Promise<string>{
  if(!value || !text(value.source) || !text(value.version) || !text(value.warehouse) || !Array.isArray(value.lines) || !value.lines.length || value.destinationContext!==null || value.destinationAddress!==null)throw Error('Invalid plan evidence');
  const lines=value.lines.map(x=>{const n=typeof x?.amount==='string'?recoveryDecimal(x.amount):null;if(!text(x?.id) || !text(x.source) || !text(x.uom) || !n || n==='0')throw Error('Invalid plan line');return [x.id,x.source,n,x.uom];});
  return recoveryFingerprint([value.source,value.version,value.warehouse,lines,null,null]);
}
