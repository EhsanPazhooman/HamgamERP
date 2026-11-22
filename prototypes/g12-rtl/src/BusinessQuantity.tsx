// Localize the textual decimal without converting through a binary float.
// Its original scale, including trailing zeroes, remains visible.
export function BusinessQuantity({value}:{value:string|null}) {
  if(value===null)return <span>نامشخص</span>;
  const match=/^(-?)(\d+)(?:\.(\d+))?$/.exec(value);
  if(!match)return <bdi>{value}</bdi>;
  const digits='۰۱۲۳۴۵۶۷۸۹';
  const localize=(s:string)=>s.replace(/[0-9]/g,d=>digits[Number(d)]);
  const whole=match[2].replace(/\B(?=(\d{3})+(?!\d))/g,'٬');
  const display=(match[1]?'−':'')+localize(whole)+(match[3]===undefined?'':'٫'+localize(match[3]));
  return <bdi title={value}>{display}</bdi>;
}
