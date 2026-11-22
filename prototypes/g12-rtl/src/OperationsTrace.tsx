import {BusinessTime} from './BusinessTime';

type TraceLine={lineId:string;uom:string;reservations:null|{id:string;version:string;original:string;remaining:string;createdAt:string}[];departures:null|{id:string;quantity:string;occurredAt:string}[]};
type Trace={destination:null|{context:string;locality:string;fullAddress:string};destinationFormat:string;shipment:null|{movement:string;carrier:string|null;tracking:string|null;route:string|null;occurredAt:string};delivery:null|{id:string;documentId:string;documentNumber:string;receiver:string;occurredAt:string};lines:TraceLine[]};

export function OperationsTrace({value}:{value:Trace}) {
  return <details className="source-trace"><summary>جزئیات مقصد و سابقه واقعی اجرا</summary>
    {value.destination ? <p>مقصد: {value.destination.context}، {value.destination.locality}، {value.destination.fullAddress}</p> : <p>جزئیات قالب مقصد در دسترس نیست.</p>}
    {value.shipment && <p>ارسال: {value.shipment.movement} · {value.shipment.carrier ?? 'حامل ثبت نشده'} · <bdi>{value.shipment.tracking ?? 'بدون رهگیری'}</bdi> · {value.shipment.route ?? 'مسیر ثبت نشده'} · <BusinessTime value={value.shipment.occurredAt}/></p>}
    {value.delivery && <p>تحویل موفق <bdi>{value.delivery.id}</bdi> · گیرنده: {value.delivery.receiver} · سند <bdi>{value.delivery.documentNumber}</bdi> · <BusinessTime value={value.delivery.occurredAt}/></p>}
    {value.lines.map(line=><section key={line.lineId}><h5>خط <bdi>{line.lineId}</bdi></h5>
      {line.reservations===null ? <p>سابقه رزرو قابل تأیید نیست.</p> : line.reservations.length===0 ? <p>رزروی ثبت نشده است.</p> : <ul>{line.reservations.map(r=><li key={r.id}>رزرو <bdi>{r.id}</bdi> · نسخه <bdi>{r.version}</bdi> · مقدار اولیه {r.original} · باقیمانده {r.remaining} {line.uom} · <BusinessTime value={r.createdAt}/></li>)}</ul>}
      {line.departures===null ? <p>سابقه خروج قابل تأیید نیست.</p> : line.departures.length===0 ? <p>خروجی ثبت نشده است.</p> : <ul>{line.departures.map(d=><li key={d.id}>خروج <bdi>{d.id}</bdi> · {d.quantity} {line.uom} · <BusinessTime value={d.occurredAt}/></li>)}</ul>}
    </section>)}
  </details>;
}
