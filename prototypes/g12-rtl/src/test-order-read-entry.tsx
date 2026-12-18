// Explicitly isolated test entry: no production transport or identity provider is configured.
import {createRoot} from 'react-dom/client';
import {App} from './App';
import {OrderReadClient} from './order-read-client';
import './styles.css';
const reads=new OrderReadClient((path,init)=>fetch(path,init),'company-a');
createRoot(document.getElementById('root')!).render(<><p className="prototype-banner">TEST-ONLY · محیط خواندن آزمایشی</p><App orderReads={reads} /></>);
