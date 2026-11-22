// Display a localized calendar while retaining the exact server value for inspection.
export function BusinessTime({value}:{value:string}) {
  const date=new Date(value);
  if(Number.isNaN(date.getTime())) return <bdi>{value}</bdi>;
  const label=new Intl.DateTimeFormat('fa-IR-u-ca-persian',{dateStyle:'medium',timeStyle:'short',timeZoneName:undefined}).format(date);
  return <time dateTime={value} title={value}><bdi>{label}</bdi></time>;
}
