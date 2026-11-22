import {useEffect,useRef} from 'react';
import {getPending,type PendingOperation,type PendingRecord,type PendingScope} from './PendingOperationRegistryV2';

// The panel sends only a record ID. Each owning workspace re-reads and checks
// its own authenticated scope before selecting a recovery target.
export function usePendingSelection(scope:PendingScope|null,operations:readonly PendingOperation[],select:(record:PendingRecord)=>boolean,focusId:string) {
  const callback=useRef(select);callback.current=select;const key=operations.join('|');
  useEffect(()=>{if(!scope)return;function onSelect(event:Event){const id=(event as CustomEvent<unknown>).detail;if(typeof id!=='string')return;try{const item=getPending(scope!,id);if(item && operations.includes(item.operation) && callback.current(item))requestAnimationFrame(()=>document.getElementById(focusId)?.focus());}catch{/* Ambiguous registry contents are never selected. */}}window.addEventListener('hamgam-pending-select',onSelect);return ()=>window.removeEventListener('hamgam-pending-select',onSelect);},[scope,key,focusId]);
}
