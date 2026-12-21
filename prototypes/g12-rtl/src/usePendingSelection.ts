import {useEffect,useRef,useState} from 'react';
import {getPending,listPending,type PendingOperation,type PendingRecord,type PendingScope} from './PendingOperationRegistryV2';

export function matchingPending(records:readonly PendingRecord[],scope:PendingScope|null,operation:PendingOperation,target:string|undefined|null) {
  if(!scope || !target)return undefined;
  return records.find(record=>record.companyId===scope.companyId && record.actorId===scope.actorId && record.operation===operation && record.target===target);
}

export function useScopedPending(scope:PendingScope|null):PendingRecord[] {
  const [records,setRecords]=useState<PendingRecord[]>([]);
  useEffect(()=>{
    function refresh(){try{setRecords(scope?listPending(scope):[]);}catch{setRecords([]);}}
    refresh();
    window.addEventListener('hamgam-pending-changed',refresh);
    window.addEventListener('storage',refresh);
    return ()=>{window.removeEventListener('hamgam-pending-changed',refresh);window.removeEventListener('storage',refresh);};
  },[scope]);
  return records;
}

let requestedRecord:string|undefined;
export function requestPendingSelection(recordId:string) {
  requestedRecord=recordId;
  window.dispatchEvent(new CustomEvent('hamgam-pending-select',{detail:recordId}));
}

// The panel sends only a record ID. Each owning workspace re-reads and checks
// its own authenticated scope before selecting a recovery target.
export function usePendingSelection(scope:PendingScope|null,operations:readonly PendingOperation[],select:(record:PendingRecord)=>boolean,focusId:string) {
  const callback=useRef(select);callback.current=select;const key=operations.join('|');
  useEffect(()=>{
    if(!scope)return;
    function selectRecord(id:unknown) {
      if(typeof id!=='string')return;
      try {
        const item=getPending(scope!,id);
        if(item && operations.includes(item.operation) && callback.current(item)){
          if(requestedRecord===id)requestedRecord=undefined;
          window.requestAnimationFrame?.(()=>document.getElementById(focusId)?.focus());
        }
      }catch{/* Ambiguous registry contents are never selected. */}
    }
    const onSelect=(event:Event)=>selectRecord((event as CustomEvent<unknown>).detail);
    window.addEventListener('hamgam-pending-select',onSelect);
    selectRecord(requestedRecord);
    return ()=>window.removeEventListener('hamgam-pending-select',onSelect);
  },[scope,key,focusId]);
}
