import {recoveryDecimal} from './workflow';

export function positiveQuantity(value:string):string|null {
  const input=value.trim().replace(/[۰-۹٠-٩]/g,d=>String(d.charCodeAt(0)%16)).replace('٫','.');
  if(!/^(?:\d+(?:\.\d*)?|\.\d+)$/.test(input))return null;
  const amount=recoveryDecimal(input.replace(/^\./,'0.').replace(/\.$/,''));
  if(!amount || amount==='0')return null;
  const [whole,fraction='']=amount.split('.');
  // Match the exact range of the server's decimal so recovery hashes cannot
  // disagree because parsing rounded a user-entered quantity.
  return fraction.length<=28 && BigInt(whole+fraction)<=79228162514264337593543950335n?amount:null;
}

