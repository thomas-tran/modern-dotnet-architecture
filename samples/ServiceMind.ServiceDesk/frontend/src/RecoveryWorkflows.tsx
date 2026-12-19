import { useEffect, useState } from 'react';
import { Search } from 'lucide-react';
import { type Actor, type Api, type Activity, label, path, time, useAction } from './api';
import { specialistServices } from './Operations';
import { Empty, Meta, Notice, Panel, Refresh, Status, Title } from './ui';
import { type RecoveryDetail, activeRecovery } from './MajorTypes';

type Action=ReturnType<typeof useAction>;
type QueueRow={id:string;majorId:string;title:string;state:string;revision:number;requester:string;createdAt:number};

export function AuditTrail({activity}:{activity:Activity[]}) {
  return <section className="inset"><h3>Audit history</h3><ol className="timeline">
    {activity.map(entry=><li key={entry.revision}><span className="timeline-dot"/><div>
      <strong>{label(entry.action)}</strong><small>{entry.actor} · {time(entry.at)} · r{entry.revision}</small><p>{entry.detail}</p>
    </div></li>)}
  </ol></section>;
}

export function RecoveryQueue({actor,api}:{actor:Actor;api:Api}) {
  const services=specialistServices(actor),[service,setService]=useState(services[0]??'');
  return <><Title eyebrow="Operations" title="Recovery workflows" description="Review approved automation, monitor requester confirmations and inspect durable outcomes.">
    <label className="inline">Service <select aria-label="Recovery service" value={service} onChange={e=>setService(e.target.value)}>{services.map(s=><option key={s} value={s}>{label(s)}</option>)}</select></label>
  </Title>{service&&<RecoveryQueuePage key={service} actor={actor} api={api} service={service}/>}</>;
}

function RecoveryQueuePage({actor,api,service}:{actor:Actor;api:Api;service:string}) {
  const [rows,setRows]=useState<QueueRow[]>([]),[detail,setDetail]=useState<RecoveryDetail|null>(null),[query,setQuery]=useState(''),[lookup,setLookup]=useState('');
  const task=useAction();
  async function open(id:string) {
    try {
      const response=await api<RecoveryDetail>(path('/recovery-workflows',id));
      if(response.major.service!==service)throw new Error('Select the service for this recovery workflow.');
      setDetail(response);
    } catch(error){setDetail(null);throw error;}
  }
  async function refresh(id?:string) {
    setRows(await api<QueueRow[]>('/recovery-workflows?service='+service));
    if(id)await open(id);
  }
  useEffect(()=>{void task.run(()=>refresh());},[]);
  const selected=detail?.run;
  useEffect(()=>{
    if(!selected||!activeRecovery(selected.state))return;
    const timer=window.setInterval(()=>void task.run(()=>refresh(selected.id)),2000);
    return()=>window.clearInterval(timer);
  },[selected?.id,selected?.state]);
  const filtered=rows.filter(row=>(row.title+' '+row.state+' '+row.id).toLowerCase().includes(query.toLowerCase()));
  return <><Notice {...task}/><div className="two-column ops-grid">
    <Panel title="Workflow queue" extra={<Refresh disabled={task.busy} onClick={()=>void task.run(()=>refresh(selected?.id))}/>}>
      <div className="search-field"><Search size={16}/><input aria-label="Search workflows" placeholder="Search incident or workflow ID" value={query} onChange={e=>setQuery(e.target.value)}/></div>
      {filtered.length?<div className="queue-list">{filtered.map(row=><button key={row.id} disabled={task.busy} aria-label={'Open recovery '+row.id} className={'queue-item '+(selected?.id===row.id?'selected':'')} onClick={()=>void task.run(()=>open(row.id))}>
        <span className="row-between"><small className="record-id">{row.id}</small><Status value={row.state}/></span><strong>{row.title}</strong><small>Requested {time(row.createdAt)} · r{row.revision}</small>
      </button>)}</div>:<Empty title="No recovery workflows"/>}
      <form className="inline-form" onSubmit={e=>{e.preventDefault();void task.run(()=>open(lookup.trim()));}}><label>Workflow ID<input value={lookup} required maxLength={64} onChange={e=>setLookup(e.target.value)}/></label><button className="button secondary" disabled={task.busy||!lookup.trim()}>Open</button></form>
    </Panel>
    {detail?<RecoveryRunPanel key={detail.run.id+':'+detail.run.revision} detail={detail} actor={actor} api={api} task={task} refresh={()=>refresh(detail.run.id)}/>:<Panel><Empty title="Select a recovery workflow">Review the approved scope and the recorded execution steps.</Empty></Panel>}
  </div></>;
}

export function RecoveryRunPanel({detail,actor,api,task,refresh}:{detail:RecoveryDetail;actor:Actor;api:Api;task:Action;refresh:()=>Promise<void>}) {
  const run=detail.run,[note,setNote]=useState('');
  const independent=actor.isRecoveryReviewer&&actor.id!==run.requester&&actor.id!==detail.major.commander;
  const canCancel=(actor.isMajorCommander&&actor.id===detail.major.commander)||independent;
  const actions:[string,string][]=[];
  if(independent&&run.state==='pending-review')actions.push(['approve','Approve recovery'],['decline','Decline recovery']);
  if(canCancel&&['pending-review','approved'].includes(run.state))actions.push(['cancel','Cancel recovery']);
  async function decide(action:string){await api(path('/recovery-workflows',run.id)+'/actions','POST',{expectedRevision:run.revision,action,note});await refresh();}
  const approved=Boolean(run.reviewer&&run.approvedUntil),recorded=run.state==='awaiting-confirmation'||run.state==='completed'||detail.activity.some(a=>a.action==='guidance-recorded');
  return <Panel className="case-panel"><header className="case-head"><span className="record-id">{run.id}</span><Status value={run.state}/><h2>{detail.major.title}</h2></header>
    <ol className="steps recovery-steps">{[['Approved',approved],['Guidance recorded',recorded],['Recovery verified',run.state==='completed']].map(([name,done],i)=><li key={String(name)} className={done?'done':''}><span>{i+1}</span>{name}</li>)}</ol>
    <Meta fields={[["Major incident",run.majorId],["Major revision",run.majorRevision],["Workflow revision",run.revision],["Requested by",run.requester],["Independent reviewer",run.reviewer??'Pending'],["Execution approval expires",time(run.approvedUntil)]]}/>
    <section className="inset"><h3>Verified diagnosis</h3><p>{run.diagnosis}</p><h3>Approved requester guidance</h3><p>{run.guidance}</p>{run.articleId&&<p className="muted">Knowledge citation {run.articleId} · r{run.articleRevision}</p>}</section>
    <section className="inset"><h3>Exact target revisions</h3>{detail.targets.map(target=><div key={target.id} className="dependency-row"><div><strong>{target.id}</strong><small>r{target.expectedRevision} · {label(target.initialState)}</small></div></div>)}</section>
    {run.state==='pending-review'&&!detail.reviewCurrent&&<div className="notice warning" role="alert">Incident or article evidence changed. Cancel or decline and request a fresh workflow.</div>}
    {run.outcome&&<div className="resolution"><strong>Outcome</strong><p>{run.outcome}</p></div>}
    {actions.length>0&&<section className="form action-box"><h3>Review recovery plan</h3><label>Review or cancellation evidence<textarea value={note} disabled={task.busy} onChange={e=>setNote(e.target.value)} maxLength={1000}/></label><div className="actions">{actions.map(([action,title])=><button key={action} className={'button '+(action==='approve'?'primary':'danger')} disabled={task.busy||!note.trim()||(action==='approve'&&!detail.reviewCurrent)} onClick={()=>void task.run(()=>decide(action))}>{title}</button>)}</div></section>}
    <AuditTrail activity={detail.activity}/>
  </Panel>;
}
