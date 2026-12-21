import {useEffect,useState} from 'react';
import {OrderReadClient} from './order-read-client';
import {readDestination} from './destination-client';

// undefined means the source relationship is not established by an authorized read.
// null means the owner confirmed a direct Sales Order.
export function useOrderSource(send:((path:string,init:RequestInit)=>Promise<Response>)|undefined,companyId:string|undefined,salesId:string|undefined):string|null|undefined {
  const [evidence,setEvidence]=useState<{companyId:string;id:string;send:typeof send;source:string|null}>();
  useEffect(()=>{
    if(!send || !companyId || !salesId)return;
    const abort=new AbortController();
    void new OrderReadClient(send,companyId).sales(salesId,abort.signal).then(result=>{
      if(!abort.signal.aborted && result.kind==='success')setEvidence({companyId,id:salesId,send,source:result.value.facts.source?.id ?? null});
    }).catch(()=>{});
    return ()=>abort.abort();
  },[send,companyId,salesId]);
  return evidence && evidence.companyId===companyId && evidence.id===salesId && evidence.send===send?evidence.source:undefined;
}

export function useExecutionSource(send:((path:string,init:RequestInit)=>Promise<Response>)|undefined,companyId:string|undefined,fulfillmentId:string|undefined):string|null|undefined {
  const [link,setLink]=useState<{companyId:string;id:string;salesId:string;send:typeof send}>();
  useEffect(()=>{
    if(!send || !companyId || !fulfillmentId)return;
    const abort=new AbortController();
    void readDestination(send,companyId,fulfillmentId,abort.signal).then(result=>{
      if(!abort.signal.aborted)setLink({companyId,id:fulfillmentId,salesId:result.salesOrderId,send});
    }).catch(()=>{});
    return ()=>abort.abort();
  },[send,companyId,fulfillmentId]);
  return useOrderSource(send,companyId,link && link.companyId===companyId && link.id===fulfillmentId && link.send===send?link.salesId:undefined);
}
