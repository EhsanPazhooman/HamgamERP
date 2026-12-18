import {recoveryDecimal} from './workflow';

const maxDecimal=79228162514264337593543950335n;
export const latinDigits=(value:string)=>value.replace(/[۰-۹٠-٩]/g,d=>String(d.charCodeAt(0)%16));

export function canonicalMoney(value:string):string|null {
  const negative=value.startsWith('-');
  const absolute=recoveryDecimal(value.replace(/^[+-]/,''));
  if(absolute===null)return null;
  const [whole,fraction='']=absolute.split('.');
  if(fraction.length>28 || whole.length>29 || BigInt(whole+fraction)>maxDecimal)return null;
  return negative && absolute!=='0'?'-'+absolute:absolute;
}

export function inputMoney(value:string):string|null {
  const input=latinDigits(value.trim()).replace('٫','.').replace(/^−/,'-');
  if(!/^[+-]?(?:(?:\d+|\d{1,3}(?:,\d{3})+|\d{1,3}(?:٬\d{3})+)(?:\.\d+)?|\.\d+)$/.test(input))return null;
  return canonicalMoney(input.replace(/[٬,]/g,'').replace(/^([+-]?)\./,(_,sign:string)=>sign+'0.'));
}

export function savedMoney(price:{amount:string;currency:string}|null|undefined) {
  if(!price || typeof price.amount!=='string' || typeof price.currency!=='string' || !price.currency.trim())return null;
  const amount=canonicalMoney(price.amount);
  return amount===null?null:{amount,currency:price.currency};
}

function parts(value:string) {
  const [whole,fraction='']=value.split('.');
  return {bits:BigInt(whole+fraction),scale:fraction.length};
}

function decimal(bits:bigint,scale:number):string {
  const digits=(bits<0n?-bits:bits).toString().padStart(scale+1,'0');
  const fraction=scale?digits.slice(-scale).replace(/0+$/,''):'';
  return (bits<0n?'-':'')+(scale?digits.slice(0,-scale):digits)+(fraction?'.'+fraction:'');
}

export function lineAmount(quantity:string,price:string) {
  const left=parts(quantity),right=parts(price);
  return decimal(left.bits*right.bits,left.scale+right.scale);
}

export function sumLineAmounts(values:string[]) {
  const amounts=values.map(parts);
  const scale=amounts.reduce((max,item)=>Math.max(max,item.scale),0);
  return decimal(amounts.reduce((total,item)=>total+item.bits*10n**BigInt(scale-item.scale),0n),scale);
}
