// Explicitly bundled only for the isolated fixture host; not referenced by the prototype entry.
import { createRoot } from 'react-dom/client';
import { App } from './App';
import { TestHttpOperationalClient } from './test-http-operational-client';
import './styles.css';
const client=new TestHttpOperationalClient({kind:'test-only',baseUrl:window.location.origin,company:'fixture-company',salesOrderId:'so-1',customerOrderId:'co-1',
  reservedFulfillmentId:'ful-1',fulfillmentLineId:'line-1',salesOrderLineId:'so-line',warehouseId:'wh-1',uom:'kg',occurrence:()=>new Date().toISOString()});
let key=0;
createRoot(document.getElementById('root')!).render(<App client={client} company="fixture-company" createIdempotencyKey={()=>`test-http-key-${++key}`} />);
