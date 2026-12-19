import { useEffect, useRef, useState } from 'react';
import { BellRing, Search, Sparkles } from 'lucide-react';
import { type Actor, type Api, type Citation, citationPath, label, path, retryId, time, useAction } from './api';
import { type MajorIncident, type MajorCandidate, type MajorDetail, type Diagnosis, type PublicUpdate, type RecoveryRun, activeRecovery } from './MajorTypes';
import { specialistServices } from './Operations';
import { AuditTrail } from './RecoveryWorkflows';
import { Empty, Meta, Notice, Panel, Refresh, Status, Title } from './ui';

type Action=ReturnType<typeof useAction>;

export function PublicIncidentUpdates({api}:{api:Api}) {
  const [updates,setUpdates]=useState<PublicUpdate[]>([]),task=useAction();
  async function refresh(){setUpdates(await api<PublicUpdate[]>('/major-incidents/public'));}
  useEffect(()=>{void task.run(refresh);},[]);
  return <><Title eyebrow="Service status" title="Service updates" description="Read published communications about major incidents and service recovery."><Refresh disabled={task.busy} onClick={()=>void task.run(refresh)}/></Title><Notice {...task}/>
    {updates.length?<div className="ops-stack">{updates.map(update=><Panel key={update.id} title={label(update.service)} extra={<Status value={update.status}/>}><p>{update.message}</p><small className="muted">Published {time(update.publishedAt)} · {update.id}</small></Panel>)}</div>:<Panel><Empty title="No major incident updates">Published service communications will appear here.</Empty></Panel>}
  </>;
}

export function MajorIncidents({actor,api}:{actor:Actor;api:Api}) {
  const services=specialistServices(actor),[service,setService]=useState(services[0]??'');
  return <><Title eyebrow="Operations" title="Major incidents" description="Coordinate critical incidents, communicate service impact and oversee verified recovery.">
    <label className="inline">Service <select aria-label="Major incident service" value={service} onChange={e=>setService(e.target.value)}>{services.map(s=><option key={s} value={s}>{label(s)}</option>)}</select></label>
  </Title>{service&&<MajorPage actor={actor} api={api} service={service} key={service}/>}</>;
}

function MajorPage({actor,api,service}:{actor:Actor;api:Api;service:string}) {
  const [items,setItems]=useState<MajorIncident[]>([]),[candidates,setCandidates]=useState<MajorCandidate[]>([]),[detail,setDetail]=useState<MajorDetail|null>(null),[creating,setCreating]=useState(false),[query,setQuery]=useState(''),[lookup,setLookup]=useState('');
  const task=useAction();
  async function open(id:string){
    try { const response=await api<MajorDetail>(path('/major-incidents',id));if(response.item.service!==service)throw new Error('Select the service for this major incident.');setDetail(response); }
    catch(error){setDetail(null);throw error;}
  }
  async function refresh(id?:string){
    const [records,available]=await Promise.all([api<MajorIncident[]>('/major-incidents?service='+service),api<MajorCandidate[]>('/major-incidents/candidates?service='+service)]);
    setItems(records);setCandidates(available);if(id)await open(id);
  }
  useEffect(()=>{void task.run(()=>refresh());},[]);
  const selected=detail?.item,monitoring=detail?.workflows.some(r=>activeRecovery(r.state));
  useEffect(()=>{
    if(!monitoring||!selected)return;
    const timer=window.setInterval(()=>void task.run(()=>refresh(selected.id)),2000);
    return()=>window.clearInterval(timer);
  },[selected?.id,monitoring]);
  const filtered=items.filter(item=>(item.title+' '+item.id+' '+item.state).toLowerCase().includes(query.toLowerCase()));
  return <><Notice {...task}/><div className="row-between ops-toolbar">
    {actor.isMajorCommander?<button className="button primary" disabled={task.busy} onClick={()=>setCreating(!creating)}>{creating?'Close declaration':'Declare major incident'}</button>:<span className="muted">Assigned specialist incidents</span>}
    <Refresh disabled={task.busy} onClick={()=>void task.run(()=>refresh(selected?.id))}/>
  </div>{creating&&<DeclareForm api={api} service={service} candidates={candidates} task={task} created={async id=>{setCreating(false);await refresh(id);}}/>}
  <div className="two-column ops-grid"><Panel title="Major incident register" extra={<span className="count">{items.length}</span>}>
    <div className="search-field"><Search size={16}/><input aria-label="Search major incidents" value={query} onChange={e=>setQuery(e.target.value)} placeholder="Search incident or state"/></div>
    {filtered.length?<div className="queue-list">{filtered.map(item=><button key={item.id} aria-label={'Open major '+item.id} disabled={task.busy} className={'queue-item '+(selected?.id===item.id?'selected':'')} onClick={()=>void task.run(()=>open(item.id))}>
      <span className="row-between"><small className="record-id">{item.id}</small><Status value={item.state}/></span><strong>{item.title}</strong><small>r{item.revision} · Declared {time(item.createdAt)}</small>
    </button>)}</div>:<Empty title="No major incidents"/>}
    <form className="inline-form" onSubmit={e=>{e.preventDefault();void task.run(()=>open(lookup.trim()));}}><label>Major incident ID<input required value={lookup} maxLength={64} onChange={e=>setLookup(e.target.value)}/></label><button className="button secondary" disabled={task.busy||!lookup.trim()}>Open</button></form>
  </Panel>{detail?<MajorCase key={detail.item.id+':'+detail.item.revision} actor={actor} api={api} detail={detail} candidates={candidates} task={task} reload={()=>refresh(detail.item.id)}/>:<Panel><Empty title="Select a major incident">Review linked incidents, communications and recovery workflows.</Empty></Panel>}</div></>;
}

function CandidateList({candidates,selected,setSelected,disabled}:{candidates:MajorCandidate[];selected:string[];setSelected:(ids:string[])=>void;disabled:boolean}) {
  return <div className="ops-evidence-list">{candidates.map(candidate=><label className="evidence-option" key={candidate.id}>
    <input type="checkbox" checked={selected.includes(candidate.id)} disabled={disabled||(!selected.includes(candidate.id)&&selected.length>=20)} onChange={e=>setSelected(e.target.checked?[...selected,candidate.id]:selected.filter(id=>id!==candidate.id))}/>
    <span><strong>{candidate.symptoms}</strong><small>{candidate.id} · r{candidate.revision}</small></span><Status value={candidate.priority}/>
  </label>)}{!candidates.length&&<Empty title="No available incidents"/>}</div>;
}

function DeclareForm({api,service,candidates,task,created}:{api:Api;service:string;candidates:MajorCandidate[];task:Action;created:(id:string)=>Promise<void>}) {
  const [title,setTitle]=useState(''),[selected,setSelected]=useState<string[]>([]),pending=useRef<{fingerprint:string;id:string}|null>(null);
  const incidents=candidates.filter(c=>selected.includes(c.id)),critical=incidents.some(c=>c.priority==='p1');
  return <Panel title="Declare from incident evidence"><form className="form" onSubmit={e=>{e.preventDefault();void task.run(async()=>{
    const body={service,title:title.trim(),incidents:incidents.map(i=>({id:i.id,revision:i.revision}))};
    const item=await api<MajorIncident>('/major-incidents','POST',{id:retryId(pending,body),...body});pending.current=null;await created(item.id);
  },'Major incident declared.');}}><label>Major incident title<input required disabled={task.busy} value={title} maxLength={160} onChange={e=>setTitle(e.target.value)}/></label>
    <p className="muted">Select related open incidents, including at least one critical P1 case assigned to this queue.</p><CandidateList candidates={candidates} selected={selected} setSelected={setSelected} disabled={task.busy}/>
    <button className="button primary" disabled={task.busy||!critical||!title.trim()}>Declare incident ({incidents.length})</button>
  </form></Panel>;
}

function MajorCase({actor,api,detail,candidates,task,reload}:{actor:Actor;api:Api;detail:MajorDetail;candidates:MajorCandidate[];task:Action;reload:()=>Promise<void>}) {
  const i=detail.item,commander=actor.isMajorCommander&&actor.id===i.commander,[note,setNote]=useState(''),[publicMessage,setPublicMessage]=useState(''),[status,setStatus]=useState(i.state==='active'?'investigating':i.state==='monitoring'?'monitoring':'resolved'),[attach,setAttach]=useState<string[]>([]),[review,setReview]=useState('');
  const active=detail.workflows.some(r=>activeRecovery(r.state)),verified=detail.incidents.filter(l=>l.state==='verified').length,alerts=detail.incidents.filter(l=>l.priority==='p1'&&!l.acknowledgedAt).length;
  async function act(action:string,body:Record<string,unknown>) {await api(path('/major-incidents',i.id)+'/actions','POST',{expectedRevision:i.revision,action,...body});await reload();}
  return <div className="ops-stack"><Panel className="case-panel"><header className="case-head"><span className="record-id">{i.id}</span><Status value={i.state}/><h2>{i.title}</h2></header>
    <Meta fields={[["Commander",i.commander],["Service",label(i.service)],["Revision",i.revision],["Declared",time(i.createdAt)],["Verified recovery",time(i.recoveredAt)],["Verified linked incidents",`${verified} of ${detail.incidents.length+detail.unavailableIncidents}`]]}/>
    <section className="inset"><div className="row-between"><h3>Linked incidents</h3><Status value={alerts>0?'awaiting-on-call':'acknowledged'}/></div>
      {detail.incidents.map(incident=><div key={incident.id} className="dependency-row"><div><strong>{incident.symptoms}</strong><small>{incident.id} · r{incident.revision} · {incident.priority==='p1'?(incident.acknowledgedAt?'On-call acknowledged':'On-call acknowledgement pending'):label(incident.priority)}</small></div><Status value={incident.state}/>{commander&&i.state==='active'&&!active&&detail.incidents.some(other=>other.id!==incident.id&&other.priority==='p1')&&<button className="text-button" disabled={task.busy||!note.trim()} onClick={()=>void task.run(()=>act('unlink',{incidentId:incident.id,note}))}>Remove link</button>}</div>)}
      {detail.unavailableLinks.map(link=><div key={link.id} className="dependency-row"><div><strong>{link.id}</strong><small>Linked r{link.linkedRevision} · Current details outside the queue</small></div>{commander&&i.state==='active'&&!active&&<button className="text-button" disabled={task.busy||!note.trim()} onClick={()=>void task.run(()=>act('unlink',{incidentId:link.id,note}))}>Remove link</button>}</div>)}
    </section>
    {actor.isMajorCommander&&i.state!=='closed'&&<section className="form action-box"><h3>Incident coordination</h3><label>Private coordination note<textarea disabled={task.busy} value={note} maxLength={2000} onChange={e=>setNote(e.target.value)}/></label><div className="actions">
      {commander?<button className="button secondary" disabled={task.busy||!note.trim()} onClick={()=>void task.run(()=>act('note',{note}))}>Record note</button>:['active','monitoring'].includes(i.state)&&<button className="button secondary" disabled={task.busy||!note.trim()} onClick={()=>void task.run(()=>act('take-command',{note}))}>Take command</button>}
      {commander&&i.state==='active'&&!active&&verified===detail.incidents.length&&verified>0&&alerts===0&&detail.unavailableIncidents===0&&<button className="button primary" disabled={task.busy||!note.trim()} onClick={()=>void task.run(()=>act('confirm-recovered',{note}))}>Record verified recovery</button>}
    </div>{commander&&i.state==='active'&&candidates.length>0&&<><h3>Attach related incidents</h3><CandidateList candidates={candidates} selected={attach} setSelected={setAttach} disabled={task.busy}/><button className="button secondary" disabled={task.busy||!note.trim()||!attach.length} onClick={()=>void task.run(()=>act('attach',{note,incidents:candidates.filter(c=>attach.includes(c.id)).map(c=>({id:c.id,revision:c.revision}))}))}>Attach selected incidents</button></>}</section>}
    {commander&&i.state==='recovered'&&<form className="form action-box" onSubmit={e=>{e.preventDefault();void task.run(()=>act('close',{note:review}));}}><label>Post-incident review<textarea disabled={task.busy} value={review} required maxLength={2000} onChange={e=>setReview(e.target.value)} placeholder="Record verified cause, timeline, outcomes and preventive actions."/></label><button className="button primary" disabled={task.busy||!review.trim()||detail.communications[0]?.status!=='resolved'}>Close major incident</button></form>}
    {i.review&&<section className="inset"><h3>Post-incident review</h3><p>{i.review}</p></section>}<AuditTrail activity={detail.activity}/>
  </Panel>
  <Panel title="Service communications"><p className="muted">Publish a service update for signed-in employees. Keep private diagnosis and work notes in the coordination record.</p>
    {commander&&<form className="form" onSubmit={e=>{e.preventDefault();void task.run(()=>act('publish',{status,note:publicMessage}));}}><label>Public status<select disabled={task.busy} value={status} onChange={e=>setStatus(e.target.value)}>{(i.state==='active'?['investigating','identified']:i.state==='monitoring'?['monitoring']:['resolved']).map(s=><option value={s} key={s}>{label(s)}</option>)}</select></label><label>Requester-visible update<textarea disabled={task.busy} value={publicMessage} required maxLength={2000} onChange={e=>setPublicMessage(e.target.value)}/></label><button className="button primary" disabled={task.busy||!publicMessage.trim()}>Publish service update</button></form>}
    {detail.communications.map(update=><div className="dependency-row" key={update.revision}><div><strong>{update.message}</strong><small>Published {time(update.publishedAt)}</small></div><Status value={update.status}/></div>)}
    {!detail.communications.length&&<Empty title="No published communications"/>}
  </Panel>
  <DiagnosisAndRecovery actor={actor} api={api} detail={detail} task={task} reload={reload}/>
  </div>;
}

function DiagnosisAndRecovery({actor,api,detail,task,reload}:{actor:Actor;api:Api;detail:MajorDetail;task:Action;reload:()=>Promise<void>}) {
  const i=detail.item,[draft,setDraft]=useState<Diagnosis|null>(null),[source,setSource]=useState<Citation|null>(null),[useCitation,setUseCitation]=useState(false),[diagnosis,setDiagnosis]=useState(''),[guidance,setGuidance]=useState('');
  const pending=useRef<{fingerprint:string;id:string}|null>(null),commander=actor.isMajorCommander&&i.commander===actor.id;
  const ready=i.state==='active'&&!detail.workflows.some(r=>activeRecovery(r.state))&&detail.unavailableIncidents===0&&detail.incidents.some(l=>l.state==='open')&&detail.incidents.every(l=>['open','verified'].includes(l.state)&&(!l.isMonitoring||l.state==='verified')&&(l.priority!=='p1'||l.acknowledgedAt));
  async function diagnose(){setDraft(null);setSource(null);setUseCitation(false);setDraft(await api<Diagnosis>(path('/major-incidents',i.id)+`/diagnosis?revision=${i.revision}`));}
  async function openCitation(citation:Citation){try{setSource(await api<Citation>(citationPath(citation)));}catch(error){setDraft(null);setSource(null);setUseCitation(false);throw error;}}
  async function requestRecovery(){
    const citation=useCitation?draft?.citation:undefined;
    const body={majorId:i.id,expectedRevision:i.revision,diagnosis:diagnosis.trim(),guidance:guidance.trim(),articleId:citation?.id??null,articleRevision:citation?.revision??null,targets:detail.incidents.map(l=>({id:l.id,revision:l.revision}))};
    await api<RecoveryRun>('/recovery-workflows','POST',{id:retryId(pending,body),...body});pending.current=null;setDiagnosis('');setGuidance('');await reload();
  }
  return <Panel title="Recovery coordination" extra={<Sparkles size={18} className="accent"/>}><p className="muted">Use linked incident evidence and active knowledge to investigate the cause. The recovery workflow requires a separate reviewer.</p>
    <button className="button secondary" disabled={task.busy} onClick={()=>void task.run(diagnose)}>{draft?'Recheck diagnosis':'Find diagnostic evidence'}</button>
    {draft&&<div className="draft-box"><span className="eyebrow">{label(draft.state)} · {label(draft.engine)}</span><p>{draft.summary}</p><p>{draft.recommendation}</p>{draft.citation&&<div className="citation"><button className="text-button" disabled={task.busy} onClick={()=>void task.run(()=>openCitation(draft.citation!))}>{draft.citation.title} · r{draft.citation.revision}</button></div>}{source&&<p className="muted">Published {time(source.publishedAt)} · {label(source.audience)}</p>}</div>}
    {commander&&i.state==='active'&&!detail.workflows.some(r=>activeRecovery(r.state))&&<form className="form action-box" onSubmit={e=>{e.preventDefault();void task.run(requestRecovery,'Recovery plan saved for independent review.');}}><h3>Request recovery workflow</h3>{!ready&&<p className="warning-text">Acknowledge critical alerts, verify monitoring incidents through managed remediation, and keep employee incidents open or verified in the assigned queue.</p>}
      <label>Verified diagnosis<textarea disabled={task.busy} value={diagnosis} required maxLength={2000} onChange={e=>setDiagnosis(e.target.value)}/></label>
      <label>Requester recovery guidance<textarea disabled={task.busy} value={guidance} required maxLength={1000} onChange={e=>setGuidance(e.target.value)}/></label>
      {draft?.citation&&<label className="evidence-option"><input type="checkbox" disabled={task.busy} checked={useCitation} onChange={e=>setUseCitation(e.target.checked)}/> Include reviewed article revision</label>}
      <button className="button primary" disabled={task.busy||!ready||!diagnosis.trim()||!guidance.trim()}>Request recovery approval</button>
    </form>}
    <section className="inset"><h3>Recovery runs</h3>{detail.workflows.length?detail.workflows.map(run=><div key={run.id} className="dependency-row"><BellRing size={16}/><div><strong>{run.id}</strong><small>r{run.revision} · {run.outcome??label(run.state)}</small></div><Status value={run.state}/></div>):<Empty title="No recovery workflows"/>}<a className="button secondary" href="#recovery">Open recovery workflows</a></section>
  </Panel>;
}
