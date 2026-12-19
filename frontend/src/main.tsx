import { useEffect,useMemo,useState } from 'react';
import { createRoot } from 'react-dom/client';
import { ArrowRight, Boxes, BriefcaseBusiness, ChevronDown, ClipboardList, LayoutDashboard, LifeBuoy, LogOut, Menu, ShieldCheck, X } from 'lucide-react';
import { type Actor,type Api,type PlanSummary,createApi,demoActor,isStaff,personas,useAction } from './api';
import { Onboarding } from './Onboarding';
import { Empty,Metric,Notice,Panel,Refresh,Shortcut,Status,Title } from './ui';
import './styles.css';

type Route = 'home'|'onboarding';
function currentRoute(){const hash=location.hash.slice(1)||'home';const [route,query='']=hash.split('?');return {route:route as Route, query:new URLSearchParams(query)};}
function useRoute(){const [state,setState]=useState(currentRoute);useEffect(()=>{const change=()=>setState(currentRoute());window.addEventListener('hashchange',change);return()=>window.removeEventListener('hashchange',change);},[]);return state;}
function App(){
  const [actor,setActor]=useState<Actor|null>(null),[sessionError,setSessionError]=useState(''),[ready,setReady]=useState(false);
  useEffect(()=>{const expire=()=>setActor(current=>current?{...current,authenticated:false}:current);window.addEventListener('servicemind:session-expired',expire);return()=>window.removeEventListener('servicemind:session-expired',expire);},[]);
  useEffect(()=>{fetch('/session',{cache:'no-store',credentials:'same-origin'}).then(async r=>{if(!r.ok)throw new Error('Could not load your ServiceMind session.');const data=await r.json();if(data.profile==='demo'){const stored=sessionStorage.getItem('servicemind.workspace.actor')??'maya';setActor(demoActor(personas.some(p=>p[0]===stored)?stored:'maya'));}else setActor(data);}).catch(e=>setSessionError(e.message)).finally(()=>setReady(true));},[]);
  if(!ready)return <div className="loading-screen"><div className="brand"><Brand/>ServiceMind</div><p>Loading your workspace…</p></div>;
  if(!actor||!actor.authenticated)return <main className="signin-screen"><div className="signin-card"><div className="brand"><Brand/>ServiceMind</div><ShieldCheck size={40} className="accent"/><h1>Sign in to ServiceMind</h1><p>{sessionError||'Access your organisation’s onboarding workspace with your verified identity.'}</p>{actor?.browser&&<a href="/signin" className="button primary full">Sign in with Microsoft <ArrowRight size={16}/></a>}{!actor?.browser&&!sessionError&&<p>This environment requires a verified API access token.</p>}</div></main>;
  return <Workspace key={actor.id} actor={actor} change={id=>{sessionStorage.setItem('servicemind.workspace.actor',id);location.hash='home';setActor(demoActor(id));}}/>;
}
function Brand(){return <span className="brand-mark"><LifeBuoy size={22} strokeWidth={2.4}/></span>;}
function Workspace({actor,change}:{actor:Actor;change:(id:string)=>void}){
  const api=useMemo(()=>createApi(actor),[actor]),{route,query}=useRoute(),[mobile,setMobile]=useState(false),[error,setError]=useState('');
  const staff=isStaff(actor), canPlans=Boolean(actor.isEmployee||actor.isReviewer||actor.isOperator||actor.isTrainer||actor.isAgent);
  const nav=[
    {key:'home',name:staff?'Overview':'My overview',icon:LayoutDashboard,show:true},
    {key:'onboarding',name:'Onboarding',icon:BriefcaseBusiness,show:canPlans}
  ].filter(item=>item.show);
  const active=nav.some(n=>n.key===route)?route:nav[0].key;
  useEffect(()=>{setMobile(false);},[active]);
  async function signout(){try{const r=await fetch('/signout',{method:'POST',credentials:'same-origin',headers:actor.csrf?{'X-CSRF-Token':actor.csrf}:{}});if(!r.ok)throw new Error('Could not end the browser session.');location.reload();}catch(e){setError((e as Error).message);}}
  const page=active==='onboarding'?<Onboarding actor={actor} api={api}/>:<Overview actor={actor} api={api} staff={staff} canPlans={canPlans}/>;
  const initials=actor.name?.split(/[\s·-]+/).filter(Boolean).slice(0,2).map(s=>s[0]).join('').toUpperCase()||'SM';
  return <div className="shell"><a className="skip" href="#main-content" onClick={event=>{event.preventDefault();document.getElementById('main-content')?.focus();}}>Skip to content</a>
    <aside className={'navigation '+(mobile?'visible':'')}>
      <a href="#home" className="brand"><Brand/><span>ServiceMind<small>Onboarding workspace</small></span></a>
      <div className="nav-section">{staff?'WORKSPACE':'SELF SERVICE'}</div>
      <nav aria-label="Workspace navigation">{nav.map(item=>{const Icon=item.icon;return <a key={item.key} href={'#'+item.key} aria-current={active===item.key?'page':undefined} className={active===item.key?'nav-link selected':'nav-link'}><Icon size={19} strokeWidth={1.8}/><span>{item.name}</span>{active===item.key&&<span className="nav-indicator"/>}</a>;})}</nav>
      <div className="nav-footer">{actor.profile==='demo'&&<a href="/index.html" className="legacy-link"><Boxes size={17}/> Companion labs <ArrowRight size={13}/></a>}<div className="workspace-label"><span className="avatar">{initials}</span><span><strong>{actor.name?.split('·')[0].trim()||'Signed-in user'}</strong><small>{staff?'Onboarding operations':actor.isAgent?'Delegated assistant':'Employee portal'}</small></span></div></div>
    </aside>{mobile&&<button className="overlay" aria-label="Close navigation" onClick={()=>setMobile(false)}/>}
    <div className="main-shell"><header className="topbar"><button className="mobile-toggle" aria-label={mobile?'Close menu':'Open menu'} aria-expanded={mobile} onClick={()=>setMobile(!mobile)}>{mobile?<X/>:<Menu/>}</button><div className="breadcrumbs"><span>Workspace</span><span>/</span><strong>{nav.find(n=>n.key===active)?.name}</strong></div><div className="top-actions">{actor.profile==='demo'?<label className="demo-select"><span>Demo account</span><select aria-label="Demo account" value={actor.id} onChange={e=>change(e.target.value)}>{personas.map(([id,name])=><option value={id} key={id}>{name}</option>)}</select><ChevronDown size={14}/></label>:<><span className="signed-user">{actor.name||'Signed in'}</span>{actor.csrf&&<button className="button secondary" onClick={()=>void signout()}><LogOut size={16}/> Sign out</button>}</>}</div></header>
      <main id="main-content" tabIndex={-1} className="content"><Notice error={error}/><div key={active+':'+query.toString()}>{page}</div><footer className="footer">ServiceMind <span>·</span> {actor.profile==='demo'?'Local companion environment':'Organisation onboarding workspace'}</footer></main></div></div>;
}

function Overview({actor,api,staff,canPlans}:{actor:Actor;api:Api;staff:boolean;canPlans:boolean}){
  const [plans,setPlans]=useState<PlanSummary[]>([]);
  const task=useAction();
  async function refresh(){setPlans(canPlans&&!actor.isAgent?await api<PlanSummary[]>('/plans'):[]);}
  useEffect(()=>{void task.run(refresh);},[]);
  const name=actor.name?.split('·')[0].trim()||'there';
  const open=plans.filter(p=>!['cancelled','rejected'].includes(p.state));
  return <><Notice {...task}/>
    {!staff&&actor.isEmployee?<section className="welcome"><div className="welcome-main"><span className="eyebrow">EMPLOYEE ONBOARDING</span><h1>How can we help, {name}?</h1><p>Request the access, workspace, training and temporary database you need, then follow each task to completion.</p></div><div className="hero-illustration" aria-hidden="true"><span className="orb outer"/><span className="orb inner"/><div className="hero-tile"><LifeBuoy size={58} strokeWidth={1.25}/><span>Onboarding</span></div><div className="hero-mini one"><ShieldCheck size={22}/></div><div className="hero-mini two"><ClipboardList size={22}/></div></div></section>
    :<Title eyebrow={staff?'ONBOARDING OVERVIEW':'DELEGATED ACCESS'} title={staff?'Onboarding operations':'Assistant workspace'} description={staff?'Review onboarding plans and follow fulfilment.':'Open an authorised onboarding plan using its identifier.'}><Refresh disabled={task.busy} onClick={()=>void task.run(refresh)}/></Title>}
    {canPlans&&<div className="shortcuts"><Shortcut title={actor.isAgent?'Open delegated onboarding plan':staff?'Review onboarding plans':'Request onboarding'} description={actor.isAgent?'Inspect only progress you are permitted to read':'Access, workspace, training and a temporary database'} href="#onboarding" icon={<BriefcaseBusiness size={23}/>}/></div>}
    {!actor.isAgent&&<div className="metrics"><Metric label="Onboarding plans" value={plans.length} caption="Visible to your account"/><Metric label="In progress" value={open.length} caption="Not cancelled or rejected"/></div>}
    {!actor.isAgent&&<div className="overview-grid"><Panel title={staff?'Recent permitted plans':'My recent activity'} extra={<Refresh disabled={task.busy} onClick={()=>void task.run(refresh)}/>}>
      {plans.length?<div className="recent-list">{plans.slice(0,6).map(p=><a href="#onboarding" key={p.id}><BriefcaseBusiness size={18}/><span><strong>Onboarding {p.id}</strong><small>Revision {p.revision}</small></span><Status value={p.state}/></a>)}</div>:<Empty title="No activity yet">Your permitted onboarding plans will be shown here.</Empty>}</Panel></div>}
  </>;
}

createRoot(document.getElementById('root')!).render(<App/>);
