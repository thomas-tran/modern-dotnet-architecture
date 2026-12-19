import { useEffect,useMemo,useState } from 'react';
import { createRoot } from 'react-dom/client';
import { Activity, ArrowRight, BellRing, BookOpen, Boxes, BriefcaseBusiness, ChevronDown, ClipboardList, Headphones, LayoutDashboard, LifeBuoy, LogOut, Menu, Search, Settings2, ShieldCheck, Sparkles, Ticket, Wifi, X } from 'lucide-react';
import { type Actor,type Api,type Incident,type Alert,type Equipment,type PlanSummary,createApi,demoActor,isStaff,personas,label,time,useAction } from './api';
import { Incidents } from './Incidents';
import { EquipmentPage } from './Equipment';
import { Articles,Knowledge } from './Knowledge';
import { OnCall,Payroll } from './Payroll';
import { Onboarding } from './Onboarding';
import { Cmdb, Problems, Changes, specialistServices } from './Operations';
import { MajorIncidents, PublicIncidentUpdates } from './MajorIncidents';
import { RecoveryQueue } from './RecoveryWorkflows';
import { AnalyticsDashboard, SlaPolicies } from './Analytics';
import { BusinessCalendars } from './Calendars';
import { Integrations } from './Integrations';
import { Discovery,EnterpriseInventory,enterpriseAccess } from './Inventory';
import { Paging } from './Paging';
import { Automation } from './Automation';
import { PilotQualification,pilotAccess } from './PilotQualification';
import { Empty,Metric,Notice,Panel,Refresh,Shortcut,Status,Title } from './ui';
import './styles.css';

type Route = 'home'|'incidents'|'equipment'|'knowledge'|'payroll'|'oncall'|'articles'|'onboarding'|'problems'|'changes'|'cmdb'|'major'|'recovery'|'service-updates'|'analytics'|'sla'|'calendars'|'integrations'|'inventory'|'discovery'|'paging'|'automation'|'pilot';
function currentRoute(){const hash=location.hash.slice(1)||'home';const [route,query='']=hash.split('?');return {route:route as Route, query:new URLSearchParams(query)};}
function useRoute(){const [state,setState]=useState(currentRoute);useEffect(()=>{const change=()=>setState(currentRoute());window.addEventListener('hashchange',change);return()=>window.removeEventListener('hashchange',change);},[]);return state;}
function App(){
  const [actor,setActor]=useState<Actor|null>(null),[sessionError,setSessionError]=useState(''),[ready,setReady]=useState(false);
  useEffect(()=>{const expire=()=>setActor(current=>current?{...current,authenticated:false}:current);window.addEventListener('servicemind:session-expired',expire);return()=>window.removeEventListener('servicemind:session-expired',expire);},[]);
  useEffect(()=>{fetch('/session',{cache:'no-store',credentials:'same-origin'}).then(async r=>{if(!r.ok)throw new Error('Could not load your ServiceMind session.');const data=await r.json();if(data.profile==='demo'){const stored=sessionStorage.getItem('servicemind.workspace.actor')??'maya';setActor(demoActor(personas.some(p=>p[0]===stored)?stored:'maya'));}else setActor({...data,deskQueues:data.deskQueues??[],onCallQueues:data.onCallQueues??[]});}).catch(e=>setSessionError(e.message)).finally(()=>setReady(true));},[]);
  if(!ready)return <div className="loading-screen"><div className="brand"><Brand/>ServiceMind</div><p>Loading your workspace…</p></div>;
  if(!actor||!actor.authenticated)return <main className="signin-screen"><div className="signin-card"><div className="brand"><Brand/>ServiceMind</div><ShieldCheck size={40} className="accent"/><h1>Sign in to ServiceMind</h1><p>{sessionError||'Access your organisation’s service workspace with your verified identity.'}</p>{actor?.browser&&<a href="/signin" className="button primary full">Sign in with Microsoft <ArrowRight size={16}/></a>}{!actor?.browser&&!sessionError&&<p>This environment requires a verified API access token.</p>}</div></main>;
  return <Workspace key={actor.id} actor={actor} change={id=>{sessionStorage.setItem('servicemind.workspace.actor',id);location.hash='home';setActor(demoActor(id));}}/>;
}
function Brand(){return <span className="brand-mark"><LifeBuoy size={22} strokeWidth={2.4}/></span>;}
function Workspace({actor,change}:{actor:Actor;change:(id:string)=>void}){
  const api=useMemo(()=>createApi(actor),[actor]),{route,query}=useRoute(),[mobile,setMobile]=useState(false),[error,setError]=useState('');
  const staff=isStaff(actor), canPlans=!actor.deskOnly&&(actor.isEmployee||actor.isReviewer||actor.isOperator||actor.isTrainer||actor.isAgent);
  const nav=[
    {key:'home',name:staff?'Overview':'My overview',icon:LayoutDashboard,show:!actor.isAnalyticsViewer||actor.deskQueues.length>0||actor.isEmployee},
    {key:'analytics',name:actor.isAnalyticsViewer?'Enterprise analytics':actor.deskQueues.length?'Queue analytics':'My service levels',icon:Activity,show:!actor.isAgent&&(actor.isAnalyticsViewer||actor.deskQueues.length>0||actor.isEmployee)},
    {key:'sla',name:'SLA policies',icon:Settings2,show:specialistServices(actor).length>0},
    {key:'calendars',name:'Business calendars',icon:Settings2,show:specialistServices(actor).length>0},
    {key:'automation',name:'Automation studio',icon:Sparkles,show:specialistServices(actor).length>0},
    {key:'pilot',name:'Pilot qualification',icon:ShieldCheck,show:pilotAccess(actor)},
    {key:'integrations',name:'Integrations & remediation',icon:ShieldCheck,show:specialistServices(actor).length>0},
    {key:'incidents',name:actor.deskQueues.length?'Incident queue':'My incidents',icon:Ticket,show:!actor.isAgent&&(actor.isEmployee||actor.deskQueues.length>0)},
    {key:'major',name:'Major incidents',icon:BellRing,show:specialistServices(actor).length>0},
    {key:'recovery',name:'Recovery workflows',icon:Settings2,show:specialistServices(actor).length>0},
    {key:'problems',name:'Problem management',icon:Search,show:specialistServices(actor).length>0},
    {key:'changes',name:'Change management',icon:ClipboardList,show:specialistServices(actor).length>0},
    {key:'inventory',name:'Enterprise inventory',icon:Boxes,show:enterpriseAccess(actor)},
    {key:'discovery',name:'Automated discovery',icon:Search,show:specialistServices(actor).length>0},
    {key:'paging',name:'Paging delivery',icon:BellRing,show:actor.onCallQueues.length>0},
    {key:'cmdb',name:'Configuration items',icon:Boxes,show:specialistServices(actor).length>0},
    {key:'equipment',name:'Equipment requests',icon:Headphones,show:!actor.isAgent&&(actor.isEmployee||actor.isReviewer||actor.isOperator)},
    {key:'knowledge',name:'Knowledge base',icon:BookOpen,show:!actor.isAgent},
    {key:'payroll',name:'Payroll status',icon:Activity,show:!actor.isAgent},
    {key:'service-updates',name:'Service updates',icon:Activity,show:!actor.isAgent},
    {key:'onboarding',name:'Onboarding',icon:BriefcaseBusiness,show:canPlans},
    {key:'oncall',name:'On-call inbox',icon:BellRing,show:actor.onCallQueues.length>0},
    {key:'articles',name:'Article publishing',icon:Settings2,show:actor.isKnowledgePublisher}
  ].filter(item=>item.show);
  const active=nav.some(n=>n.key===route)?route:nav[0].key;
  useEffect(()=>{setMobile(false);},[active]);
  async function signout(){try{const r=await fetch('/signout',{method:'POST',credentials:'same-origin',headers:actor.csrf?{'X-CSRF-Token':actor.csrf}:{}});if(!r.ok)throw new Error('Could not end the browser session.');location.reload();}catch(e){setError((e as Error).message);}}
  let page;
  switch(active){
    case 'incidents':page=<Incidents actor={actor} api={api} initialService={query.get('report')==='payroll'?'payroll':'vpn'} autoReport={query.has('report')}/>;break;
    case 'equipment':page=<EquipmentPage actor={actor} api={api}/>;break;
    case 'knowledge':page=<Knowledge api={api} query={query.get('q')??''}/>;break;
    case 'payroll':page=<Payroll actor={actor} api={api}/>;break;
    case 'oncall':page=<OnCall api={api}/>;break;
    case 'articles':page=<Articles actor={actor} api={api}/>;break;
    case 'onboarding':page=<Onboarding actor={actor} api={api}/>;break;
    case 'problems':page=<Problems actor={actor} api={api}/>;break;
    case 'changes':page=<Changes actor={actor} api={api}/>;break;
    case 'cmdb':page=<Cmdb actor={actor} api={api}/>;break;
    case 'major':page=<MajorIncidents actor={actor} api={api}/>;break;
    case 'recovery':page=<RecoveryQueue actor={actor} api={api}/>;break;
    case 'service-updates':page=<PublicIncidentUpdates api={api}/>;break;
    case 'analytics':page=<AnalyticsDashboard actor={actor} api={api}/>;break;
    case 'sla':page=<SlaPolicies actor={actor} api={api}/>;break;
    case 'calendars':page=<BusinessCalendars actor={actor} api={api}/>;break;
    case 'integrations':page=<Integrations actor={actor} api={api}/>;break;
    case 'automation':page=<Automation actor={actor} api={api}/>;break;
    case 'pilot':page=<PilotQualification actor={actor} api={api}/>;break;
    case 'inventory':page=<EnterpriseInventory api={api}/>;break;
    case 'discovery':page=<Discovery actor={actor} api={api}/>;break;
    case 'paging':page=<Paging api={api}/>;break;
    default:page=<Overview actor={actor} api={api} staff={staff} canPlans={Boolean(canPlans)}/>;
  }
  const initials=actor.name?.split(/[\s·-]+/).filter(Boolean).slice(0,2).map(s=>s[0]).join('').toUpperCase()||'SM';
  return <div className="shell"><a className="skip" href="#main-content" onClick={event=>{event.preventDefault();document.getElementById('main-content')?.focus();}}>Skip to content</a>
    <aside className={'navigation '+(mobile?'visible':'')}>
      <a href="#home" className="brand"><Brand/><span>ServiceMind<small>Service workspace</small></span></a>
      <div className="nav-section">{staff?'WORKSPACE':'SELF SERVICE'}</div>
      <nav aria-label="Workspace navigation">{nav.map(item=>{const Icon=item.icon;return <a key={item.key} href={'#'+item.key} aria-current={active===item.key?'page':undefined} className={active===item.key?'nav-link selected':'nav-link'}><Icon size={19} strokeWidth={1.8}/><span>{item.name}</span>{active===item.key&&<span className="nav-indicator"/>}</a>;})}</nav>
      <div className="nav-footer">{actor.profile==='demo'&&<a href="/index.html" className="legacy-link"><Boxes size={17}/> Companion labs <ArrowRight size={13}/></a>}<div className="workspace-label"><span className="avatar">{initials}</span><span><strong>{actor.name?.split('·')[0].trim()||'Signed-in user'}</strong><small>{staff?'Service operations':actor.isAgent?'Delegated assistant':'Employee portal'}</small></span></div></div>
    </aside>{mobile&&<button className="overlay" aria-label="Close navigation" onClick={()=>setMobile(false)}/>}
    <div className="main-shell"><header className="topbar"><button className="mobile-toggle" aria-label={mobile?'Close menu':'Open menu'} aria-expanded={mobile} onClick={()=>setMobile(!mobile)}>{mobile?<X/>:<Menu/>}</button><div className="breadcrumbs"><span>Workspace</span><span>/</span><strong>{nav.find(n=>n.key===active)?.name}</strong></div><div className="top-actions">{actor.profile==='demo'?<label className="demo-select"><span>Demo account</span><select aria-label="Demo account" value={actor.id} onChange={e=>change(e.target.value)}>{personas.map(([id,name])=><option value={id} key={id}>{name}</option>)}</select><ChevronDown size={14}/></label>:<><span className="signed-user">{actor.name||'Signed in'}</span>{actor.csrf&&<button className="button secondary" onClick={()=>void signout()}><LogOut size={16}/> Sign out</button>}</>}</div></header>
      <main id="main-content" tabIndex={-1} className="content"><Notice error={error}/><div key={active+':'+query.toString()}>{page}</div><footer className="footer">ServiceMind <span>·</span> {actor.profile==='demo'?'Local companion environment':'Organisation service workspace'}</footer></main></div></div>;
}

function Overview({actor,api,staff,canPlans}:{actor:Actor;api:Api;staff:boolean;canPlans:boolean}){
  const [incidents,setIncidents]=useState<Incident[]>([]),[equipment,setEquipment]=useState<Equipment[]>([]),[plans,setPlans]=useState<PlanSummary[]>([]),[alerts,setAlerts]=useState<Alert[]>([]),[search,setSearch]=useState('');
  const task=useAction();
  async function refresh(){
    const [desk,items,onboarding,oncall]=await Promise.all([
      (actor.isEmployee||actor.deskQueues.length)?api<Incident[]>('/desk/incidents'):Promise.resolve([]),
      (actor.isEmployee||actor.isReviewer||actor.isOperator)?api<Equipment[]>('/equipment/requests'):Promise.resolve([]),
      canPlans&&!actor.isAgent?api<PlanSummary[]>('/plans'):Promise.resolve([]),
      actor.onCallQueues.length?api<Alert[]>('/desk/on-call'):Promise.resolve([])
    ]);
    setIncidents(desk);setEquipment(items);setPlans(onboarding);setAlerts(oncall);
  }
  useEffect(()=>{void task.run(refresh);},[]);
  const open=incidents.filter(x=>x.state!=='verified'),waiting=equipment.filter(x=>!['received','declined'].includes(x.state));
  const name=actor.name?.split('·')[0].trim()||'there';
  return <><Notice {...task}/>
    {!staff&&actor.isEmployee?<><section className="welcome"><div className="welcome-main"><span className="eyebrow">EMPLOYEE SERVICE PORTAL</span><h1>How can we help, {name}?</h1><p>Find trusted answers, report an issue or request the equipment and access you need.</p><form className="hero-search" onSubmit={event=>{event.preventDefault();location.hash='knowledge?q='+encodeURIComponent(search.trim());}}><Search size={21}/><input aria-label="Search knowledge" value={search} onChange={e=>setSearch(e.target.value)} placeholder="Search VPN, payroll and service guidance" required maxLength={200}/><button className="button primary" disabled={!search.trim()}>Search</button></form></div><div className="hero-illustration" aria-hidden="true"><span className="orb outer"/><span className="orb inner"/><div className="hero-tile"><LifeBuoy size={58} strokeWidth={1.25}/><span>Support</span></div><div className="hero-mini one"><ShieldCheck size={22}/></div><div className="hero-mini two"><Ticket size={22}/></div></div></section>
      <section className="section-block"><div className="section-head"><h2>How can we help?</h2><small>Popular services</small></div><div className="shortcuts"><Shortcut title="Report an issue" description="Get help with VPN or payroll" href="#incidents?report=vpn" icon={<Wifi size={23}/>}/><Shortcut title="Request equipment" description="Order a headset and track delivery" href="#equipment" icon={<Headphones size={23}/>}/><Shortcut title="Check payroll status" description="View confirmed service updates" href="#payroll" icon={<Activity size={23}/>}/>{canPlans&&<Shortcut title="Request onboarding" description="Access, workspace and training" href="#onboarding" icon={<BriefcaseBusiness size={23}/>}/>}</div></section></>
    :<Title eyebrow={staff?'OPERATIONS OVERVIEW':'DELEGATED ACCESS'} title={staff?'Service operations':'Assistant workspace'} description={staff?'Monitor assigned work, service requests and critical alerts.':'Open an authorised onboarding plan using its identifier.'}><Refresh disabled={task.busy} onClick={()=>void task.run(refresh)}/></Title>}
    {!actor.isAgent&&<div className="metrics"><Metric label={staff?'Open incidents':'Open issues'} value={open.length} caption="Awaiting service or confirmation"/><Metric label={staff?'Critical incidents':'Awaiting delivery'} value={staff?open.filter(i=>i.priority==='p1').length:waiting.length} caption={staff?'Priority P1':'Active equipment requests'} tone={staff?'critical':''}/><Metric label={staff?'Equipment awaiting action':'Recovery confirmed'} value={staff?waiting.length:incidents.filter(x=>x.state==='verified').length} caption={staff?'Open service catalogue work':'Resolved incidents'}/><Metric label={staff?'Pending alerts':'Onboarding plans'} value={staff?alerts.length:plans.length} caption={staff?'In assigned on-call queues':'Visible to your account'}/></div>}
    {staff&&<div className="shortcuts">{actor.deskQueues.length>0&&<Shortcut title="Work incident queue" description="Triage by priority and response target" icon={<Ticket size={23}/>} href="#incidents"/>}{actor.onCallQueues.length>0&&<Shortcut title="On-call inbox" description="Acknowledge critical escalations" icon={<BellRing size={23}/>} href="#oncall"/>}{actor.isKnowledgePublisher&&<Shortcut title="Publish knowledge" description="Manage approved article revisions" icon={<BookOpen size={23}/>} href="#articles"/>}{(actor.isReviewer||actor.isOperator)&&<Shortcut title="Equipment approvals" description="Review and fulfil requests" icon={<Headphones size={23}/>} href="#equipment"/>}</div>}
    {actor.isAgent&&canPlans&&<Shortcut title="Open delegated onboarding plan" description="Inspect only progress you are permitted to read" icon={<ClipboardList size={23}/>} href="#onboarding"/>}
    {!actor.isAgent&&<div className="overview-grid"><Panel title={staff?'Recent permitted incidents':'My recent activity'} extra={<Refresh disabled={task.busy} onClick={()=>void task.run(refresh)}/>}>
      {incidents.length||equipment.length||plans.length?<div className="recent-list">{incidents.slice(0,4).map(i=><a href="#incidents" key={i.id}><Ticket size={18}/><span><strong>{i.symptoms}</strong><small>{i.id} · {label(i.service)} · {time(i.openedAt)}</small></span><Status value={i.state}/></a>)}{equipment.slice(0,3).map(e=><a href="#equipment" key={e.id}><Headphones size={18}/><span><strong>{e.modelName}</strong><small>{e.id} · Equipment</small></span><Status value={e.state}/></a>)}{plans.slice(0,2).map(p=><a href="#onboarding" key={p.id}><BriefcaseBusiness size={18}/><span><strong>Onboarding {p.id}</strong><small>Revision {p.revision}</small></span><Status value={p.state}/></a>)}</div>:<Empty title="No activity yet">Your permitted requests will be shown here.</Empty>}</Panel>
      <Panel title="Useful resources"><div className="resource-item"><div className="service-icon"><BookOpen size={20}/></div><div><strong>Knowledge base</strong><p>Find published articles with exact source revisions.</p><a href="#knowledge" className="text-button">Browse knowledge <ArrowRight size={14}/></a></div></div><div className="resource-item"><div className="service-icon"><Activity size={20}/></div><div><strong>Payroll status</strong><p>Check the last confirmed public update.</p><a href="#payroll" className="text-button">Check service status <ArrowRight size={14}/></a></div></div>{staff&&<div className="resource-item"><div className="service-icon"><Sparkles size={20}/></div><div><strong>Cited analyst assistance</strong><p>Draft from current evidence in an open incident.</p></div></div>}</Panel></div>}
  </>;
}

createRoot(document.getElementById('root')!).render(<App/>);

