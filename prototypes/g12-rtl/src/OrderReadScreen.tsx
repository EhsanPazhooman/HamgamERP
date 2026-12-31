import {ShellIcon, HamgamLogo} from './ShellVisuals';
import {FinancialTotals} from './AcceptancePricing';
import {CustomerMaster} from './CustomerMaster';
import {ProductSalesPrices} from './ProductSalesPrices';
import {ProductBundles} from './ProductBundles';
import {FormulaBuilder} from './FormulaBuilder';
import {GroupedItemReview} from './BundleItems';
import {PricingLines} from './SalesOrderPricing';
import { useEffect, useRef, useState, type FormEvent } from 'react';
import type { CustomerOrderFacts, DeliveryDocumentResult, OrderReadResult, OrderView, SalesOrderFacts } from './order-read-client';
import {CheckpointCommands, CheckpointHttpCommands, type CheckpointCommandService} from './CheckpointCommands';
import {ReservationWorkspace} from './ReservationWorkspace';
import {FulfillmentProgress} from './FulfillmentProgress';
import {ShipmentWorkspace} from './ShipmentWorkspace';
import {DirectSalesWorkspace} from './DirectSalesWorkspace';
import {CustomerRejection} from './CustomerRejection';
import {RelationshipLifecycle} from './RelationshipLifecycle';
import {SalesTermination} from './SalesTermination';
import {SalesFinalization} from './SalesFinalization';
import {WorkflowContext,hasWorkflowPending,type Workflow} from './workflow';
import {listPending,isOperationBlocked,type PendingScope} from './PendingOperationRegistryV2';
import {PendingOperationsPanel} from './PendingOperationsPanel';
import {WorkflowPolicy} from './WorkflowPolicy';
import {WorkflowDecisions} from './WorkflowDecisions';
import {SalesAttention} from './SalesAttention';
import {WarehouseAttention} from './WarehouseAttention';
import {ManagementStages} from './ManagementStages';
import {DeliveryAttention} from './DeliveryAttention';
import {OperationsAttention} from './OperationsAttention';
import {BusinessTime} from './BusinessTime';
import {DeliveryDocumentWorkspace,type DocumentTarget} from './DeliveryDocumentWorkspace';
import {OrderReferenceSelector} from './OrderReferenceSelector';
import {HelpCenter} from './HelpCenter';

export interface OrderReadService {
  capabilities?:readonly string[];
  companyId?:string;
  customer(id:string,signal?:AbortSignal):Promise<OrderReadResult<CustomerOrderFacts>>;
  customerByNumber?(number:string,signal?:AbortSignal):Promise<OrderReadResult<CustomerOrderFacts>>;
  sales(id:string,signal?:AbortSignal):Promise<OrderReadResult<SalesOrderFacts>>;
  document?(id:string,signal?:AbortSignal):Promise<DeliveryDocumentResult>;
  documentByNumber?(number:string,signal?:AbortSignal):Promise<DeliveryDocumentResult>;
  commands?:CheckpointCommandService;
  commandTransport?:(path:string,init:RequestInit)=>Promise<Response>;
}
type ErrorCode = 'Unauthorized'|'Forbidden'|'NotFound'|'InvalidInput'|'TechnicalFailure';
const messages:Record<ErrorCode,string> = {Unauthorized:'هویت معتبر نیست.',Forbidden:'دسترسی به این سفارش مجاز نیست.',NotFound:'سفارش یافت نشد.',InvalidInput:'شناسهٔ سفارش را وارد کنید.',TechnicalFailure:'خواندن سفارش در حال حاضر در دسترس نیست.'};
const code=(value:string)=><bdi dir="ltr" className="code">{value}</bdi>;

// The existing orders workspace can be supplied with isolated read services. No operational fixture is consulted.
export function OrderReadScreen({reads,onLogout}:{reads:OrderReadService;onLogout?:()=>void}) {
  const [page,setPage]=useState<'home'|'journey'|'sales'|'operations'|'warehouse'|'delivery'|'management'|'settings'|'customers'|'products'|'bundles'|'formulas'|'lookup'|'help'>(window.location.hash==='#help'?'help':'home');
  const [approvalSelection,setApprovalSelection]=useState<{salesOrderId:string}|null>(null);
  const [helpChapter,setHelpChapter]=useState(0);
  const [actor,setActor]=useState('');
  const openHelp=(chapter:number)=>{setHelpChapter(chapter);setPage('help');setMenuOpen(false);window.history.replaceState(null,'',window.location.pathname+'#help');};
  const [collapsed,setCollapsed]=useState(false); const [menuOpen,setMenuOpen]=useState(false);
  useEffect(()=>{window.history.replaceState(null,'',window.location.pathname+(page==='help'?'#help':''));},[page]);
  const has=(...grants:string[])=>!reads.capabilities || grants.some(grant=>reads.capabilities!.includes(grant));
  const visible=(id:string)=>id==='home' || id==='help' || (id==='customers' && !!reads.capabilities?.includes('customer-master-read')) || ((id==='products' || id==='bundles' || id==='formulas') && !!reads.capabilities?.includes('product-price-read')) || (id==='journey' && has('create','accept','derive','commit','plan','destination','depart','deliver')) || (id==='sales' && has('visibility-sales-attention','visibility-sales-orders','direct-create','direct-maintain','reject','relationship-read','sales-terminate','sales-cancel','sales-close')) || (id==='operations' && has('visibility-operations-attention','plan','fulfillment-cancel')) || (id==='warehouse' && has('visibility-warehouse-attention','reservation-read','reservation-create','reservation-release')) || (id==='delivery' && has('visibility-delivery-attention','shipment-read','shipment-record','deliver','document-read')) || (id==='management' && has('visibility-management-page')) || (id==='settings' && has('workflow-policy-read','workflow-policy-manage','workflow-applicability','workflow-history','workflow-record','workflow-revoke')) || (id==='lookup' && has('customer-read','sales-read','document-read','visibility-sales-attention','visibility-sales-orders','visibility-delivery-attention'));
  const [customerId,setCustomerId]=useState(''); const [salesId,setSalesId]=useState('');
  const [lookupType,setLookupType]=useState(''); const [businessNumber,setBusinessNumber]=useState('');
  const [documentTarget,setDocumentTarget]=useState<DocumentTarget|null>(null);
  const openDocument=(id:string)=>{if(has('document-read')){setDocumentTarget({id});setLookupType('DeliveryDocument');setPage('lookup');}};
  const [customer,setCustomer]=useState<OrderView<CustomerOrderFacts>|null>(null);
  const [sales,setSales]=useState<OrderView<SalesOrderFacts>|null>(null);
  const [loading,setLoading]=useState(false); const [error,setError]=useState<ErrorCode|null>(null);
  const [authorizedCommands,setAuthorizedCommands]=useState<CheckpointCommandService|undefined>(undefined);
  const [directDraft,setDirectDraft]=useState<{id:string;version:string}|null>(null);
  const [planningEntry,setPlanningEntry]=useState<{id?:string}>();
  const [departureEntry,setDepartureEntry]=useState<{id:string}>();
  const [workflow,setWorkflow]=useState<Workflow>({}); const [uncertainOwner,setUncertainOwner]=useState<string|null>(()=>hasWorkflowPending()?'registry':null);
  const [,refreshPending]=useState(0);
  const recoveryScope=useRef<PendingScope|null>(null);
  const request=useRef<AbortController|null>(null);
  useEffect(()=>()=>request.current?.abort(),[]);
  useEffect(()=>{ let active=true;setAuthorizedCommands(undefined);
    if(!reads.commands && reads.commandTransport) void CheckpointHttpCommands.fromAuthorizedHost(reads.commandTransport).then(value=>{if(active)setAuthorizedCommands(value);});
    return ()=>{active=false;}; },[reads.commands,reads.commandTransport]);
  useEffect(()=>{
    if(!reads.commandTransport)return;
    let active=true;
    const syncPending=()=>{
      if(!active || !recoveryScope.current)return;
      refreshPending(value=>value+1);
      try{
        const unresolved=listPending(recoveryScope.current).length>0;
        setUncertainOwner(current=>unresolved?current ?? 'registry':current==='registry'?null:current);
      }catch{setUncertainOwner('registry');}
    };
    void (async()=>{
      try{
        const response=await reads.commandTransport!('/candidate/checkpoint/capabilities',{method:'GET',cache:'no-store'});
        const value=await response.json();
        if(!active || !response.ok || typeof value.companyId!=='string' || !value.companyId || typeof value.actorId!=='string' || !value.actorId)return;
        recoveryScope.current={companyId:value.companyId,actorId:value.actorId};
        setActor(value.actorId);
        setWorkflow(current=>current.companyId===value.companyId?current:{companyId:value.companyId});
        syncPending();
      }catch{if(active && hasWorkflowPending())setUncertainOwner('registry');}
    })();
    window.addEventListener('hamgam-pending-changed',syncPending);
    window.addEventListener('storage',syncPending);
    return ()=>{
      active=false;
      window.removeEventListener('hamgam-pending-changed',syncPending);
      window.removeEventListener('storage',syncPending);
    };
  },[reads.commandTransport]);
  useEffect(()=>{if(!workflow.customerId){setCustomer(null);return;}let active=true;const abort=new AbortController();
    void reads.customer(workflow.customerId,abort.signal).then(value=>{if(active && value.kind==='success'){setCustomer(value.value);setCustomerId(value.value.ref.id);}}).catch(()=>{});
    return ()=>{active=false;abort.abort();};},[reads,workflow.customerId,workflow.customerVersion]);
  useEffect(()=>{if(!workflow.salesId)return;let active=true;const abort=new AbortController();
    void reads.sales(workflow.salesId,abort.signal).then(value=>{if(active && value.kind==='success'){setSales(value.value);setSalesId(value.value.ref.id);}}).catch(()=>{});
    return ()=>{active=false;abort.abort();};},[reads,workflow.salesId,workflow.salesVersion]);
  async function readCustomer(e:FormEvent) { e.preventDefault(); await loadCustomer(customerId); }
  async function searchByNumber(e:FormEvent) {
    e.preventDefault(); if(lookupType!=='CustomerOrder' || !reads.customerByNumber)return;
    request.current?.abort(); const current=new AbortController();request.current=current;
    setCustomer(null);setSales(null);setDocumentTarget(null);setError(null);setLoading(true);
    try {const result=await reads.customerByNumber(businessNumber.trim(),current.signal);if(current.signal.aborted)return;
      if(result.kind==='failure')setError(result.code);else {setCustomer(result.value);setCustomerId(result.value.ref.id);setWorkflow(old=>({companyId:old.companyId,customerId:result.value.ref.id,customerVersion:result.value.version}));}
    } catch {if(!current.signal.aborted)setError('TechnicalFailure');} finally {if(!current.signal.aborted)setLoading(false);}
  }
  async function loadCustomer(id:string) {
    request.current?.abort(); const current=new AbortController(); request.current=current;
    setCustomer(null);setSales(null);setError(null);setLoading(true);
    try { const result=await reads.customer(id.trim(),current.signal); if(current.signal.aborted)return;
      if(result.kind==='failure')setError(result.code);else {setCustomer(result.value);setWorkflow(current=>current.customerId===result.value.ref.id?{...current,customerVersion:result.value.version}:{companyId:current.companyId,customerId:result.value.ref.id,customerVersion:result.value.version});}
    } catch { if(!current.signal.aborted)setError('TechnicalFailure'); } finally { if(!current.signal.aborted)setLoading(false); }
  }
  async function readSales(e:FormEvent) { e.preventDefault(); await loadSales(salesId); }
  async function loadSales(id:string,independent=false) {
    request.current?.abort(); const current=new AbortController(); request.current=current;
    setSales(null);setError(null);setLoading(true);
    try { const result=await reads.sales(id.trim(),current.signal); if(current.signal.aborted)return;
      if(result.kind==='failure')setError(result.code);
      else if(!independent && customer && result.value.facts.source && (result.value.ref.companyId!==customer.ref.companyId || result.value.facts.source.id!==customer.ref.id || result.value.facts.source.companyId!==customer.ref.companyId || result.value.facts.relationship.id!==customer.facts.relationship.id || result.value.facts.relationship.companyId!==customer.ref.companyId)) setError('TechnicalFailure');
      else { if(independent || !result.value.facts.source)setCustomer(null); setSales(result.value); }
    } catch { if(!current.signal.aborted)setError('TechnicalFailure'); } finally { if(!current.signal.aborted)setLoading(false); }
  }
  const documentWorkspace=reads.document && has('document-read') && <DeliveryDocumentWorkspace send={reads.commandTransport} companyId={reads.companyId ?? workflow.companyId} target={documentTarget} onTarget={setDocumentTarget}
        read={reads.document} readNumber={reads.documentByNumber} typedLookup={page==='lookup'}
        onSales={has('sales-read')?id=>{setDocumentTarget(null);setLookupType('');setSalesId(id);void loadSales(id,true);setPage('lookup');}:undefined}
        onProgress={has('sales-read') && visible('operations')?id=>{setWorkflow(current=>({companyId:current.companyId,salesId:id}));setPage('operations');}:undefined}/>;
  return <WorkflowContext.Provider value={{current:workflow,navigateToJourney:()=>setPage('journey'),update:patch=>setWorkflow(current=>{
    let base=current;
    if(patch.customerId && patch.customerId!==current.customerId) base={companyId:current.companyId,customerId:patch.customerId};
    else if(patch.salesId && patch.salesId!==current.salesId) base={companyId:current.companyId,customerId:current.customerId,customerVersion:current.customerVersion,salesId:patch.salesId};
    else if(patch.fulfillmentId && patch.fulfillmentId!==current.fulfillmentId) base={companyId:current.companyId,customerId:current.customerId,customerVersion:current.customerVersion,salesId:current.salesId,salesVersion:current.salesVersion};
    return {...base,...patch};
  }),uncertain:uncertainOwner,blocks:(operation,target,deps)=>{const scope=recoveryScope.current;if(!scope)return true;try{return listPending(scope).length?isOperationBlocked(scope,operation,target,deps):!!uncertainOwner;}catch{return true;}},setUncertain:owner=>{try{setUncertainOwner(recoveryScope.current && listPending(recoveryScope.current).length?'registry':owner);}catch{setUncertainOwner('registry');}}}}><div className={`shell product-shell${collapsed?' sidebar-collapsed':''}`} dir="rtl" onKeyDown={e=>{if(e.key==='Escape' && menuOpen){setMenuOpen(false);window.document.getElementById('mobile-menu-toggle')?.focus();}}}><a className="skip" href="#main">رفتن به محتوای اصلی</a><aside id="primary-navigation" className={`sidebar${menuOpen?' mobile-open':''}`} aria-label="ناوبری اصلی"><div className="brand"><span className="brand-mark"><HamgamLogo/></span><div className="brand-copy"><strong>همگام</strong><small>مدیریت یکپارچه کسب‌وکار</small></div></div><nav aria-label="بخش‌های سامانه"><ol>{([
    ['home','خانه','⌂'],['journey','مسیر سفارش','◇'],['sales','فروش و سفارش‌ها','▤'],['operations','عملیات و اجرا','◫'],['warehouse','انبار و رزرو','▦'],['delivery','تحویل و سند','▣'],['management','مدیریت','◈'],['customers','اطلاعات مشتریان','▤'],['products','اطلاعات پایه کالا','▧'],['bundles','پکیج‌های کالا','▧'],['formulas','فرمول‌ساز','▧'],['settings','تنظیمات و سیاست‌ها','⚙'],['lookup','خواندن اطلاعات','⌕'],['help','راهنما','؟']
  ] as const).filter(([id])=>visible(id)).map(([id,label])=><li key={id}>{({home:'اصلی',sales:'عملیات و فروش',management:'مدیریت و اطلاعات پایه',settings:'سامانه و پشتیبانی'} as Record<string,string>)[id] && <p className="sidebar-label">{({home:'اصلی',sales:'عملیات و فروش',management:'مدیریت و اطلاعات پایه',settings:'سامانه و پشتیبانی'} as Record<string,string>)[id]}</p>}<button type="button" title={label} aria-current={page===id?'page':undefined} onClick={()=>{setPage(id);setMenuOpen(false);window.history.replaceState(null,'',window.location.pathname+(id==='help'?'#help':''));}}><span className="nav-icon" aria-hidden="true"><ShellIcon name={id==='bundles' || id==='formulas'?'products':id}/></span><span className="nav-label">{label}</span></button></li>)}</ol></nav><div className="sidebar-bottom"><span className="sidebar-label">محیط کاری همگام</span><button className="collapse-button" type="button" aria-label={collapsed?'باز کردن نوار کناری':'جمع کردن نوار کناری'} onClick={()=>setCollapsed(!collapsed)}>{collapsed?'‹':'›'} <span className="nav-label">جمع کردن منو</span></button>{onLogout && <button className="collapse-button" type="button" onClick={onLogout} title="خروج از سامانه">↪ <span className="nav-label">خروج از سامانه</span></button>}</div></aside>
    <div className="workspace"><header className="topbar"><div className="topbar-start"><button id="mobile-menu-toggle" className="menu-toggle" type="button" aria-controls="primary-navigation" aria-expanded={menuOpen} aria-label="باز و بسته کردن فهرست" onClick={()=>setMenuOpen(!menuOpen)}>☰</button><nav aria-label="مسیر صفحه"><span>همگام</span><span aria-hidden="true"> / </span><strong>{({home:'خانه',journey:'مسیر سفارش',sales:'فروش و سفارش‌ها',operations:'عملیات و اجرا',warehouse:'انبار و رزرو',delivery:'تحویل و سند',management:'مدیریت',settings:'تنظیمات و سیاست‌ها',customers:'اطلاعات مشتریان',products:'اطلاعات پایه کالا',bundles:'پکیج‌های کالا',formulas:'فرمول‌ساز',lookup:'خواندن اطلاعات',help:'راهنما'} as const)[page]}</strong></nav></div><div className="header-tools">{visible('lookup') && <button className="secondary" type="button" onClick={()=>setPage('lookup')}><ShellIcon name="lookup"/> خواندن سفارش یا سند</button>}<button className="secondary" type="button" onClick={()=>openHelp(({home:0,journey:1,sales:1,operations:7,warehouse:9,delivery:10,management:0,settings:0,customers:0,products:0,bundles:0,formulas:0,lookup:1,help:0} as const)[page])}><ShellIcon name="help"/> راهنمای این بخش</button><div className="company-context"><small>شرکت جاری:</small><strong><bdi dir="ltr">{workflow.companyId ?? reads.companyId ?? '?'}</bdi></strong></div><div className="account-context"><ShellIcon name="user"/><span><strong>حساب کاربری</strong><small><bdi>{actor || 'کاربر احراز هویت‌شده'}</bdi></small></span></div></div></header><main id="main">
      <div className="heading" hidden={page==='home'}><div><p className="eyebrow">فضای کاری همگام</p><h1>{({home:'خانه',journey:'مسیر سفارش تا تحویل',sales:'فروش و سفارش‌ها',operations:'عملیات و اجرا',warehouse:'انبار و رزرو',delivery:'تحویل و سند',management:'مدیریت',settings:'تنظیمات و سیاست‌ها',customers:'اطلاعات مشتریان',products:'اطلاعات پایه کالا',bundles:'پکیج‌های کالا',formulas:'فرمول‌ساز',lookup:'خواندن اطلاعات',help:'راهنما'} as const)[page]}</h1><p>دسترسی به اطلاعات و عملیات در محدودهٔ شرکت جاری</p></div><div className="heading-actions">{page!=='help' && <button type="button" className="secondary" onClick={()=>openHelp(({home:0,journey:1,sales:1,operations:7,warehouse:9,delivery:10,management:0,settings:0,customers:0,products:0,bundles:0,formulas:0,lookup:1} as const)[page])}>؟ راهنمای این بخش</button>}{visible('lookup') && <button type="button" className="secondary quick-search" onClick={()=>setPage('lookup')}>⌕ &nbsp; خواندن سفارش یا سند</button>}{onLogout && <button type="button" className="logout-button" onClick={onLogout}>خروج از سامانه</button>}</div></div>
      {reads.commandTransport && <PendingOperationsPanel send={reads.commandTransport} onSelect={operation=>setPage(['DirectSalesCreate','DirectSalesMaintain','CO-reject','RelationshipLifecycle','SAL-13','SAL-14','SAL-15'].includes(operation)?'sales':operation==='FulfillmentCancel'?'operations':['ReservationCreate','ReservationRelease','ReservationPolicy'].includes(operation)?'warehouse':operation==='ShipmentRecord'?'delivery':['WF-01','WF-02','CFG-04'].includes(operation)?'settings':'journey')} />}
      {page==='customers' && reads.commandTransport && workflow.companyId && <CustomerMaster key={workflow.companyId} send={reads.commandTransport} companyId={workflow.companyId} grants={reads.capabilities ?? []}/>}
      {page==='products' && reads.commandTransport && workflow.companyId && <ProductSalesPrices send={reads.commandTransport} companyId={workflow.companyId} grants={reads.capabilities ?? []}/>}
      {page==='bundles' && reads.commandTransport && workflow.companyId && <ProductBundles key={workflow.companyId} send={reads.commandTransport} companyId={workflow.companyId} grants={reads.capabilities ?? []}/>}
      {page==='formulas' && reads.commandTransport && workflow.companyId && <FormulaBuilder key={workflow.companyId} send={reads.commandTransport} companyId={workflow.companyId} grants={reads.capabilities ?? []}/>}
      {page==='help' && <HelpCenter key={helpChapter} initialChapter={helpChapter} />}
      <section hidden={page!=='home'} className="home-view"><div className="welcome-panel"><div><p className="eyebrow">فضای کاری همگام</p><h2>به همگام خوش آمدید</h2><p>فروش و عملیات را از ثبت سفارش تا تحویل، در یک مسیر یکپارچه مدیریت کنید.</p>{visible('journey') && <button type="button" className="button" onClick={()=>setPage('journey')}>رفتن به مسیر سفارش <span aria-hidden="true">←</span></button>}</div><div className="welcome-emblem" aria-hidden="true"><HamgamLogo/></div></div><div className="dashboard-heading"><h2 className="section-title">فضاهای کاری</h2><p>بخش موردنظر خود را برای شروع انتخاب کنید.</p></div><div className="home-links">{([['sales','فروش و سفارش‌ها','ثبت و بررسی سفارش‌های مشتری و فروش','▤'],['operations','عملیات و اجرا','برنامه‌ریزی و پیگیری اجرای سفارش‌ها','◫'],['warehouse','انبار و رزرو','بررسی موجودی و رزرو کالا','▦'],['delivery','تحویل و سند','پیگیری تحویل و مشاهده سند مرتبط','▣'],['management','مدیریت','مرور وضعیت و گلوگاه‌های عملیاتی','◈'],['customers','اطلاعات مشتریان','ثبت و مدیریت اطلاعات مشتریان',''],['products','اطلاعات پایه کالا','مدیریت کالاها، واحد اندازه‌گیری و قیمت فروش',''],['settings','تنظیمات و سیاست‌ها','مشاهده سیاست‌ها و تصمیم‌های تأیید','⚙']] as const).filter(([id])=>visible(id)).map(([id,title,description])=><button type="button" className="home-link" key={id} onClick={()=>setPage(id)}><span className="home-link-icon" aria-hidden="true"><ShellIcon name={id}/></span><span><strong>{title}</strong><small>{description}</small><span className="home-link-action">ورود به بخش <span aria-hidden="true">←</span></span></span></button>)}</div>{visible('journey') && <div className="dashboard-guide"><div><h2>راهنمای مسیر: از سفارش تا تحویل</h2><p>هر اقدام جداگانه بررسی و به انتخاب شما ثبت می‌شود.</p></div><ol><li><strong>سفارش مشتری</strong><small>ثبت درخواست و اقلام</small></li><li><strong>تعهد فروش</strong><small>تأیید شرایط و زمان‌بندی</small></li><li><strong>برنامه‌ریزی و خروج</strong><small>تخصیص موجودی و ارسال</small></li><li><strong>تحویل و سند</strong><small>تحویل نهایی و ثبت سند</small></li></ol><button type="button" className="dashboard-guide-link" onClick={()=>setPage('journey')}>مشاهده مسیر ←</button></div>}</section>
      <div hidden={page!=='sales'} className="workspace-section">{reads.commandTransport && <SalesAttention send={reads.commandTransport} onJourney={()=>setPage('journey')} onDocument={openDocument} />}{reads.commandTransport && <DirectSalesWorkspace send={reads.commandTransport} onDraft={(id,version)=>setDirectDraft({id,version})} />}{reads.commandTransport && <CustomerRejection send={reads.commandTransport} />}{reads.commandTransport && <RelationshipLifecycle send={reads.commandTransport} />}{reads.commandTransport && <SalesTermination send={reads.commandTransport} />}{reads.commandTransport && <SalesFinalization send={reads.commandTransport} />}</div>
      <div hidden={page!=='operations'} className="workspace-section">{reads.commandTransport && <OperationsAttention send={reads.commandTransport} onJourney={()=>setPage('journey')} onDocument={openDocument} />}{reads.commandTransport && <FulfillmentProgress send={reads.commandTransport} onPlan={id=>{setPlanningEntry({id});setPage('journey');}} onDeparture={id=>{setDepartureEntry({id});setPage('journey');}} onDocument={openDocument} />}</div>
      <div hidden={page!=='warehouse'} className="workspace-section">{reads.commandTransport && <WarehouseAttention send={reads.commandTransport} />}{reads.commandTransport && <ReservationWorkspace send={reads.commandTransport} />}</div>
      {page==='delivery' && documentWorkspace}
      <div hidden={page!=='delivery'} className="workspace-section">{reads.commandTransport && <DeliveryAttention send={reads.commandTransport} onDocument={openDocument} />}{reads.commandTransport && <ShipmentWorkspace send={reads.commandTransport} />}</div>
      <div hidden={page!=='management'} className="workspace-section">{reads.commandTransport && <ManagementStages send={reads.commandTransport} onDocument={openDocument} />}</div>
      <div hidden={page!=='settings'} className="workspace-section">{reads.commandTransport && <WorkflowPolicy send={reads.commandTransport} />}{reads.commandTransport && <WorkflowDecisions send={reads.commandTransport} selection={approvalSelection}/>}</div>
      <section hidden={page!=='journey'} className="card journey-panel" aria-label="مسیر سفارش"><p className="muted">هر اقدام به انتخاب و تأیید شما نیاز دارد؛ وضعیت و نتیجه از داده‌های ثبت‌شده دریافت می‌شود.</p><CheckpointCommands journeyVisible={page==='journey'} planningEntry={planningEntry} departureEntry={departureEntry} onOpenOperations={()=>setPage('operations')} send={reads.commandTransport} commands={reads.commands ?? authorizedCommands} directDraft={directDraft} onOpenDocument={has('document-read')?openDocument:undefined} onOpenSales={id=>{setLookupType('');setSalesId(id);void loadSales(id,true);setPage('lookup');}} onOpenApproval={id=>{setApprovalSelection({salesOrderId:id});setPage('settings');}} /></section>
      <section hidden={page!=='lookup'} className="card primary lookup-panel" aria-label="خواندن سفارش‌ها"><p className="muted">برای مشاهده اطلاعات، نوع و شماره را انتخاب کنید یا از فهرست سفارش‌های مجاز استفاده کنید.</p>
        {(reads.customerByNumber || reads.documentByNumber) && <form onSubmit={searchByNumber} aria-label="جست‌وجوی شماره سند"><h2>جست‌وجو با شماره</h2><label htmlFor="business-type">نوع مرجع</label><select id="business-type" required value={lookupType} onChange={e=>setLookupType(e.target.value)}><option value="">انتخاب نوع</option>{reads.customerByNumber && <option value="CustomerOrder">سفارش مشتری</option>}{reads.documentByNumber && has('document-read') && <option value="DeliveryDocument">سند تحویل</option>}</select>{lookupType!=='DeliveryDocument' && reads.customerByNumber && <><label htmlFor="business-number">شماره سفارش مشتری</label><div className="form-row"><input id="business-number" required dir="ltr" value={businessNumber} onChange={e=>setBusinessNumber(e.target.value)}/><button className="button" disabled={loading}>جست‌وجو</button></div><p className="hint">جست‌وجو در سفارش‌های مشتری شرکت جاری انجام می‌شود.</p></>}</form>}
        {lookupType!=='DeliveryDocument' && <>{reads.commandTransport && <><h2>انتخاب سفارش بر اساس نوع</h2><OrderReferenceSelector send={reads.commandTransport} type="CustomerOrder" onSelect={item=>{setCustomerId(item.objectId);void loadCustomer(item.objectId);}}/><OrderReferenceSelector send={reads.commandTransport} type="SalesOrder" onSelect={item=>{setSalesId(item.objectId);void loadSales(item.objectId,true);}}/></>}
        <form onSubmit={readCustomer}><label htmlFor="read-customer-id">شناسهٔ سفارش مشتری</label><div className="form-row"><input id="read-customer-id" dir="ltr" value={customerId} onChange={e=>setCustomerId(e.target.value)} /><button className="button" disabled={loading}>خواندن سفارش مشتری</button></div></form>
        {loading && <p role="status">در حال خواندن اطلاعات…</p>}{error && <p role="alert">{messages[error]}</p>}
        {!customer && !sales && !loading && !error && <p>شناسه‌ای برای نمایش انتخاب نشده است.</p>}
        {customer && <section aria-label="نتیجهٔ سفارش مشتری"><h2>سفارش مشتری</h2><dl className="facts"><div><dt>شناسه</dt><dd>{code(customer.ref.id)}</dd></div><div><dt>شرکت</dt><dd>{code(customer.ref.companyId)}</dd></div><div><dt>نسخه</dt><dd>{code(customer.version)}</dd></div><div><dt>شماره</dt><dd>{code(customer.facts.businessNumber)}</dd></div><div><dt>وضعیت</dt><dd>{code(customer.facts.state)}</dd></div><div><dt>رابطهٔ مشتری</dt><dd>{code(customer.facts.relationship.id)}</dd></div><div><dt>توضیحات</dt><dd className="order-notes">{customer.facts.notes ?? "—"}</dd></div></dl>
          {customer.facts.lines.length===0 ? <p>این سفارش خطی ندارد.</p> : <GroupedItemReview items={customer.facts.lines.map(line=>({id:line.lineId,name:line.productId,amount:line.quantity.amount,uom:line.quantity.uom,bundle:line.bundle}))}/>}
          {customer.facts.pricing && <FinancialTotals gross={customer.facts.pricing.grossTotal} discount={customer.facts.pricing.discount} net={customer.facts.pricing.netTotal}/>}
        </section>}
        <form onSubmit={readSales}><label htmlFor="read-sales-id">شناسهٔ سفارش فروش</label><div className="form-row"><input id="read-sales-id" dir="ltr" value={salesId} onChange={e=>setSalesId(e.target.value)} /><button className="button" disabled={loading}>خواندن سفارش فروش</button></div></form>
        {sales && <section aria-label="نتیجهٔ سفارش فروش"><h2>سفارش فروش</h2>{sales.ref.companyId===recoveryScope.current?.companyId && <button type="button" onClick={()=>setWorkflow(current=>current.companyId!==sales.ref.companyId?current:current.salesId===sales.ref.id?{...current,salesVersion:sales.version}:{companyId:current.companyId,...(sales.facts.source?.id===current.customerId?{customerId:current.customerId,customerVersion:current.customerVersion}:{}),salesId:sales.ref.id,salesVersion:sales.version})}>{'\u0627\u0646\u062a\u062e\u0627\u0628 \u0633\u0641\u0627\u0631\u0634 \u0628\u0631\u0627\u06cc \u0639\u0645\u0644\u06cc\u0627\u062a'}</button>}<dl className="facts"><div><dt>شناسه</dt><dd>{code(sales.ref.id)}</dd></div><div><dt>شرکت</dt><dd>{code(sales.ref.companyId)}</dd></div><div><dt>نسخه</dt><dd>{code(sales.version)}</dd></div><div><dt>شماره</dt><dd>{code(sales.facts.businessNumber)}</dd></div><div><dt>وضعیت</dt><dd>{code(sales.facts.state)}</dd></div><div><dt>منبع</dt><dd>{sales.facts.source ? code(sales.facts.source.id) : 'مستقیم'}</dd></div></dl><PricingLines order={sales}/>
          {sales.facts.commitment && <section aria-label="تعهد ثبت‌شده"><h3>تعهد ثبت‌شده</h3><dl className="facts"><div><dt>ثبت‌کننده</dt><dd>{code(sales.facts.commitment.actorId)}</dd></div><div><dt>زمان ثبت</dt><dd>{<BusinessTime value={sales.facts.commitment.at}/>}</dd></div><div><dt>طرف ثبت‌شده</dt><dd>{code(sales.facts.commitment.partyId)} · {sales.facts.commitment.partyKind==='Person'?'شخص':'شرکت'}</dd></div></dl><ul>{sales.facts.commitment.lines.map(l=><li key={l.lineId}>{code(l.lineId)} · {code(l.productId)} · {l.productKind==='Good'?'کالا':'خدمت'} · {code(l.quantity.amount)} {code(l.quantity.uom)} · {code(l.price.amount)} {code(l.price.currency)}</li>)}</ul></section>}
          {sales.facts.finalization && <section aria-label="تصمیم نهایی سفارش"><h3>تصمیم نهایی</h3><p>{sales.facts.finalization.state==='Cancelled'?'لغو':'بستن'} · عامل {code(sales.facts.finalization.actorId)} · زمان {<BusinessTime value={sales.facts.finalization.at}/>}{sales.facts.finalization.reason && <> · علت {sales.facts.finalization.reason}</>}</p></section>}
        </section>}
        </>}
      </section>
      {page==='lookup' && lookupType==='DeliveryDocument' && documentWorkspace}
      </main></div></div></WorkflowContext.Provider>;
}
