import { useEffect, useRef, useState } from 'react';
import { AlertTriangle, BookOpen, ChevronRight, Clock, FilePlus2, ListFilter, Search, Sparkles } from 'lucide-react';
import { type Actor, type Api, type Incident, type IncidentDetail, type Draft, type Citation, ApiError, incidentPath, label, time, retryId, useAction } from './api';
import { Empty, Meta, Metric, Notice, Panel, Refresh, Status, Title } from './ui';

export function ReportForm({api, onCreated, initial='vpn', close, busy=false}: {api:Api;onCreated:(id:string)=>Promise<void>;initial?:string;close:()=>void;busy?:boolean}) {
  const [service,setService]=useState(initial), [impact,setImpact]=useState('individual'), [symptoms,setSymptoms]=useState('');
  const pending=useRef<{fingerprint:string;id:string}|null>(null), task=useAction();
  return <Panel title="Report an issue" extra={<button className="text-button" onClick={close} disabled={task.busy}>Close</button>}>
    <Notice {...task}/><form className="form" onSubmit={e=>{e.preventDefault();void task.run(async()=>{
      const body={service,impact,symptoms:symptoms.trim()};
      const item=await api<Incident>('/desk/incidents','POST',{id:retryId(pending,body),...body});
      pending.current=null; await onCreated(item.id);
    });}}>
      <div className="form-grid"><label>Service<select value={service} onChange={e=>setService(e.target.value)}><option value="vpn">VPN</option><option value="payroll">Payroll</option></select></label>
      <label>Impact<select value={impact} onChange={e=>setImpact(e.target.value)}><option value="individual">One person</option><option value="multiple">Multiple people</option><option value="organisation">Organisation-wide</option></select></label></div>
      <label>Describe the issue<textarea required maxLength={1000} value={symptoms} onChange={e=>setSymptoms(e.target.value)} placeholder="What happened, and what have you already tried?" rows={4}/></label>
      <button className="button primary" disabled={busy || task.busy || !symptoms.trim()} type="submit"><FilePlus2 size={17}/> File incident</button>
    </form>
  </Panel>;
}

export function Incidents({actor,api,initialService,autoReport=false}: {actor:Actor;api:Api;initialService?:string;autoReport?:boolean}) {
  const staff=actor.deskQueues.length>0;
  const [items,setItems]=useState<Incident[]>([]), [selected,setSelected]=useState<IncidentDetail|null>(null), [report,setReport]=useState(autoReport);
  const [search,setSearch]=useState(''),[status,setStatus]=useState('active'),[queue,setQueue]=useState('all');
  const task=useAction();
  async function load(id?:string) {
    const rows=await api<Incident[]>('/desk/incidents');
    setItems(rows);
    if (id && rows.some(i=>i.id===id)) {
      try { setSelected(await api<IncidentDetail>(incidentPath(id))); }
      catch(e) { setSelected(null); throw e; }
    } else setSelected(null);
  }
  useEffect(()=>{void task.run(()=>load());},[]);
  const active=items.filter(i=>i.state!=='verified'), now=Math.floor(Date.now()/1000);
  const filtered=items.filter(i=>(status==='all'||(status==='active'?i.state!=='verified':i.state===status)) && (queue==='all'||i.queue===queue)
    && (i.symptoms+' '+i.id+' '+i.service+' '+i.owner).toLowerCase().includes(search.toLowerCase()))
    .sort((a,b)=>a.priority.localeCompare(b.priority)||a.responseDue-b.responseDue||b.openedAt-a.openedAt);
  const current=selected?.incident;
  const handles=Boolean(current&&actor.deskQueues.includes(current.queue));
  async function afterChange(id:string) { await task.run(()=>load(id)); }
  return <>
    <Title eyebrow={staff?'Analyst workspace':'Employee portal'} title={staff?'Incident queue':'My incidents'} description={staff?'Prioritize active work, triage and hand off within your assigned queues.':'Report service issues and follow their progress to recovery.'}>
      <Refresh onClick={()=>void task.run(()=>load(current?.id))} disabled={task.busy}/>{actor.isEmployee&&<button className="button primary" onClick={()=>setReport(!report)}><FilePlus2 size={16}/> Report issue</button>}
    </Title>
    <Notice {...task}/>
    {staff&&<div className="metrics"><Metric label="Active incidents" value={active.length} caption="Cases in your permitted queues"/>
      <Metric label="Critical priority" value={active.filter(i=>i.priority==='p1').length} caption="P1 requires immediate attention" tone="critical"/>
      <Metric label="Response overdue" value={active.filter(i=>!i.respondedAt&&i.responseDue<now).length} caption="Unacknowledged beyond target"/>
      <Metric label="Awaiting confirmation" value={active.filter(i=>i.state==='awaiting-confirmation').length} caption="Waiting for the requester"/></div>}
    {report&&actor.isEmployee&&<ReportForm api={api} initial={initialService} busy={task.busy} close={()=>setReport(false)} onCreated={async id=>{setReport(false);setStatus('all');await afterChange(id);}}/>}
    <div className={staff?'workbench':'two-column'}>
      <Panel title={staff?'Assigned incidents':'Your cases'} className="queue-panel" extra={<span className="count">{filtered.length}</span>}>
        <div className="search-field"><Search size={16}/><input aria-label="Search incidents" placeholder="Search ID or symptoms" value={search} onChange={e=>setSearch(e.target.value)}/></div>
        <div className="filters"><ListFilter size={15}/><select aria-label="Filter by status" value={status} onChange={e=>setStatus(e.target.value)}><option value="active">Active</option><option value="all">All states</option><option value="open">Open</option><option value="awaiting-confirmation">Awaiting confirmation</option><option value="verified">Recovery confirmed</option></select>
          {staff&&<select aria-label="Filter by queue" value={queue} onChange={e=>setQueue(e.target.value)}><option value="all">All queues</option>{actor.deskQueues.map(q=><option key={q} value={q}>{label(q)}</option>)}</select>}</div>
        {filtered.length ? <div className="queue-list">{filtered.map(item=><button type="button" key={item.id} className={'queue-item '+(current?.id===item.id?'selected':'')} onClick={()=>void task.run(async()=>{setSelected(null);setSelected(await api<IncidentDetail>(incidentPath(item.id)));})} disabled={task.busy} aria-label={'Open incident '+item.id}>
          <span className="row-between"><span className="record-id">{item.id}</span><Status value={item.priority}/></span>
          <strong>{item.symptoms}</strong><span className="queue-meta">{label(item.service)} · {label(item.queue)}</span>
          <span className="row-between"><Status value={item.state}/><small className={item.responseDue<now&&!item.respondedAt?'overdue':''}><Clock size={12}/> {item.respondedAt?'Acknowledged':time(item.responseDue)}</small></span>
        </button>)}</div>:<Empty title="No matching incidents">{task.busy?'Loading cases…':'Change your filters or refresh the list.'}</Empty>}
      </Panel>
      {current&&selected ? <IncidentCase key={current.id+':'+current.revision} actor={actor} api={api} detail={selected} task={task} afterChange={load} hide={()=>setSelected(null)}/>
        : <Panel className="case-empty"><Empty title="Select an incident">Choose a case to see its timeline, response target and available actions.</Empty></Panel>}
      {staff&&<div className="evidence-column">{current&&handles&&current.state==='open'?<Copilot key={current.id+':'+current.revision} api={api} incident={current} hideIncident={()=>setSelected(null)}/>
        : <Panel title="Analyst copilot"><Empty title="Select an open case">Cited guidance appears for a case in your permitted queue.</Empty></Panel>}
      <Panel title="Knowledge"><p className="muted">Search published guidance across services.</p><a href="#knowledge" className="button secondary"><BookOpen size={16}/> Search knowledge <ChevronRight size={15}/></a></Panel></div>}
    </div>
  </>;
}

function IncidentCase({actor,api,detail,task,afterChange,hide}: {actor:Actor;api:Api;detail:IncidentDetail;task:ReturnType<typeof useAction>;afterChange:(id:string)=>Promise<void>;hide:()=>void}) {
  const i=detail.incident, handles=actor.deskQueues.includes(i.queue), owner=actor.id===i.owner;
  const monitoring=i.owner.startsWith('monitor:');
  const [action,setAction]=useState('triage'), [note,setNote]=useState('');
  const destinations=['service-desk',i.service==='vpn'?'network-support':'payroll-support'].filter(q=>q!==i.queue);
  const [destination,setDestination]=useState(destinations[0]??'');
  async function apply(chosen:string) {
    try { await api(incidentPath(i.id)+'/actions','POST',{expectedRevision:i.revision,action:chosen,note:note.trim(),queue:destination}); }
    catch(e) { if(e instanceof ApiError&&[403,404].includes(e.status)) hide(); throw e; }
    if(chosen==='handoff'&&!actor.deskQueues.includes(destination)&&!owner) hide();
    await afterChange(i.id);
  }
  return <section className="panel case-panel">
    <header className="case-head"><span className="record-id">{i.id} · {label(i.service)}</span><Status value={i.state}/><h2>{i.symptoms}</h2><div className="inline"><Status value={i.priority}/><span className="muted">{label(i.queue)}</span></div></header>
    <Meta fields={[[monitoring?'Monitoring connector':'Requester',monitoring?i.owner.slice(8):i.owner],['Impact',label(i.impact)],['Opened',time(i.openedAt)],['Original response due',time(i.responseDue)],['First acknowledged',time(i.respondedAt)],['Revision',i.revision]]}/>
    {detail.sla&&<section className="inset"><h3>Service level targets</h3><Meta fields={[["Original resolution due",time(detail.sla.resolutionDue)],["Assigned policy",`${detail.sla.originalPriority.toUpperCase()} · v${detail.sla.policyVersion}`],["Clock basis",detail.sla.calendarVersion?"Business calendar v"+detail.sla.calendarVersion:"Elapsed time"],["Response target",<Status value={detail.sla.responseStatus}/>],["Resolution target",<Status value={detail.sla.resolutionStatus}/>]]}/></section>}
    {i.publicResolution&&<div className="resolution"><strong>{i.state==='verified'?'Verified resolution':'Proposed resolution'}</strong><p>{i.publicResolution}</p></div>}
    {handles&&i.state==='open'&&<form className="form action-box" onSubmit={e=>{e.preventDefault();void task.run(()=>apply(action));}}>
      <h3>Take action</h3><div className="segmented">{[['triage','Triage'],['handoff','Hand off'],...(i.priority==='p1'?[]:[['escalate','Escalate']]),...(monitoring?[]:[['propose-fix','Resolve']])].map(([key,name])=><button type="button" disabled={task.busy} className={action===key?'active':''} key={key} onClick={()=>{setAction(key);setNote('');}}>{name}</button>)}</div>
      {action==='handoff'&&<label>Destination queue<select disabled={task.busy} value={destination} onChange={e=>setDestination(e.target.value)}>{destinations.map(q=><option key={q} value={q}>{label(q)}</option>)}</select></label>}
      <label>{action==='propose-fix'?'Resolution visible to the requester':'Private note'}<textarea disabled={task.busy} rows={3} required maxLength={1000} value={note} onChange={e=>setNote(e.target.value)} placeholder={action==='propose-fix'?'Describe the steps to confirm recovery.':'Record your findings or handoff reason.'}/></label>
      {action==='escalate'&&<p className="warning-text"><AlertTriangle size={15}/> Escalation creates an on-call alert.</p>}
      <button className="button primary" type="submit" disabled={task.busy||!note.trim()}>{({triage:'Acknowledge and triage',handoff:'Hand off incident',escalate:'Escalate to critical','propose-fix':'Propose resolution'})[action]}</button>
    </form>}
    {monitoring&&handles&&i.state!=='verified'&&<p><a href="#integrations">Review managed remediation</a></p>}
    {owner&&i.state==='awaiting-confirmation' &&<button className="button primary" disabled={task.busy} onClick={()=>void task.run(()=>apply('verify'))}>Confirm recovery</button>}
    {detail.activity&&<section className="inset"><h3>Private activity</h3><ol className="timeline">{detail.activity.map(entry=><li key={entry.revision}><span className="timeline-dot"/><div><strong>{label(entry.action)}</strong><small>{entry.actor} · {time(entry.at)}</small><p>{entry.detail}</p></div></li>)}</ol></section>}
  </section>;
}

function Copilot({api,incident,hideIncident}: {api:Api;incident:Incident;hideIncident:()=>void}) {
  const [audience,setAudience]=useState('operator'),[draft,setDraft]=useState<Draft|null>(null),[source,setSource]=useState<Citation|null>(null);
  const task=useAction();
  const url=incidentPath(incident.id)+'/copilot';
  async function generate() {
    setDraft(null);setSource(null);
    try { setDraft(await api<Draft>(url,'POST',{expectedRevision:incident.revision,audience})); }
    catch(e) { if(e instanceof ApiError&&[403,404].includes(e.status)) hideIncident(); throw e; }
  }
  return <Panel className="copilot-panel" title="Analyst copilot" extra={<Sparkles size={19} className="accent"/>}>
    <p className="muted">Draft from current published evidence. Review every recommendation before taking action.</p>
    <label>Draft audience<select value={audience} onChange={e=>{setAudience(e.target.value);setDraft(null);setSource(null);}}><option value="operator">Internal review</option><option value="requester">Requester guidance</option></select></label>
    <button className="button primary full" disabled={task.busy} onClick={()=>void task.run(generate)}><Sparkles size={16}/> {task.busy?'Checking evidence…':'Draft from evidence'}</button>
    <Notice {...task}/>
    {draft&&<div className="draft-box"><span className="eyebrow">{draft.id?'Human review required':'No matching evidence'}</span><p>{draft.recommendation??draft.message}</p>{draft.citation&&<div className="citation"><BookOpen size={16}/><button className="text-button" onClick={()=>void task.run(async()=>{setSource(null);const item=draft.citation!;try{setSource(await api<Citation>('/knowledge/articles/'+encodeURIComponent(item.id)+'/revisions/'+item.revision));}catch(e){setDraft(null);throw e;}})}>{draft.citation.title} · r{draft.citation.revision}</button></div>}{source&&<p className="muted">{source.guidance}</p>}
      {draft.id&&<button className="button secondary" disabled={task.busy} onClick={()=>void task.run(async()=>{const id=draft.id;setDraft(null);setSource(null);setDraft(await api<Draft>(url+'/'+encodeURIComponent(id!)));})}>Recheck draft</button>}
    </div>}
  </Panel>;
}

