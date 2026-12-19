import { useEffect,useState } from 'react';
import { Plug, ShieldCheck } from 'lucide-react';
import { type Actor,type Api,type Activity,type Incident,createApi,demoActor,label,path,time,useAction } from './api';
import { specialistServices } from './Operations';
import { ProposalSummary,type ProposalDetail } from './Automation';
import { Empty,Meta,Notice,Panel,Refresh,Status,Title } from './ui';

type Target={id:string;name:string;state:string;revision:number;criticality:string};
type MonitoringEvent={eventId:string;connector:string;targetId:string;targetName:string;severity:string;summary:string;incidentId:string;incidentRevision:number;incidentState:string;receivedAt:number;signalCode:string};
type Assessment={incident:Incident;target:Target;impact:{risk:string;fingerprint:string;affected:Target[];restrictedCount?:number;crossService?:boolean};recipe:string;available:boolean;ready:boolean;explanation:string;signalCode:string;recipes:{id:string;name:string;description:string;verification:string;available:boolean;requiresProposal:boolean}[]};
type Run={id:string;incidentId:string;targetId:string;targetRevision:number;incidentRevision:number;graphFingerprint:string;risk:string;recipe:string;operation:string;requesterId:string;rationale:string;state:string;revision:number;reviewerId?:string;approvedUntil?:number;providerReference?:string;outcome?:string;verifiedAt?:number;attempts:number;createdAt:number};
type RunDetail={item:Run;activity:Activity[];current:boolean;dispatchSealed:boolean;proposalId?:string;assessment?:Assessment};
const prefix='/integrations/remediations';
const activeStates=['approved','executing','uncertain','verifying'];

export function Integrations({actor,api}:{actor:Actor;api:Api}){
  const services=specialistServices(actor),[service,setService]=useState(services[0]??'');
  return <><Title eyebrow="Service operations" title="Integrations & remediation" description="Review authenticated monitoring events, assess managed targets and track independently approved remediation operations."><label>Service<select aria-label="Integration service" value={service} onChange={e=>setService(e.target.value)}>{services.map(s=><option key={s} value={s}>{label(s)}</option>)}</select></label></Title>
    {service&&<IntegrationPage key={service} actor={actor} api={api} service={service}/>}</>;
}
function IntegrationPage({actor,api,service}:{actor:Actor;api:Api;service:string}){
  const [events,setEvents]=useState<MonitoringEvent[]>([]),[runs,setRuns]=useState<Run[]>([]),[targets,setTargets]=useState<Target[]>([]),[assessment,setAssessment]=useState<Assessment|null>(null),[detail,setDetail]=useState<RunDetail|null>(null),task=useAction();
  async function refresh(){
    const [e,r,t]=await Promise.all([api<MonitoringEvent[]>('/integrations/monitoring/events?service='+service),api<Run[]>(prefix+'?service='+service),actor.profile==='demo'?api<{items:Target[]}>('/cmdb/items?service='+service):Promise.resolve({items:[]})]);
    setEvents(e);setRuns(r);setTargets(t.items.filter(i=>i.state==='active'));
  }
  async function openRun(id:string){
    try {
      const result=await api<RunDetail>(path(prefix,id));
      const evidence=result.current?await api<Assessment>(path(prefix+'/assessment',result.item.incidentId)):undefined;
      const current=result.current&&evidence?.incident.revision===result.item.incidentRevision&&evidence?.target.revision===result.item.targetRevision&&evidence?.impact.fingerprint===result.item.graphFingerprint;
      setDetail({...result,current,assessment:current?evidence:undefined});setAssessment(null);
    } catch(error){setDetail(null);throw error;}
  }
  async function openEvent(id:string){setAssessment(await api<Assessment>(path(prefix+'/assessment',id)));setDetail(null);}
  useEffect(()=>{void task.run(refresh);},[]);
  useEffect(()=>{
    if(!detail||!activeStates.includes(detail.item.state)||task.busy)return;
    const timer=window.setTimeout(()=>void task.run(async()=>{await openRun(detail.item.id);await refresh();}),2500);
    return()=>window.clearTimeout(timer);
  },[detail,task.busy]);
  return <><Notice {...task}/><div className="row-between ops-toolbar"><p className="muted">Monitoring events and operations are scoped to your specialist queue.</p><Refresh disabled={task.busy} onClick={()=>void task.run(async()=>{await refresh();if(detail)await openRun(detail.item.id);else if(assessment)await openEvent(assessment.incident.id);})}/></div>
    {actor.profile==='demo'&&<SimulateAlert actor={actor} service={service} targets={targets} task={task} after={async id=>{await refresh();await openEvent(id);}}/>}
    <div className="analytics-grid"><Panel title="Monitoring events" extra={<Plug size={18} className="accent"/>}>{events.length?<div className="queue-list">{events.map(event=><button key={event.incidentId} className={'queue-item '+(assessment?.incident.id===event.incidentId?'selected':'')} disabled={task.busy} onClick={()=>void task.run(()=>openEvent(event.incidentId))}><span className="row-between"><small>{event.eventId}</small><Status value={event.severity}/></span><strong>{event.summary}</strong><small>{event.targetName} · {label(event.incidentState)} · {time(event.receivedAt)}</small></button>)}</div>:<Empty title="No monitoring events"/>}</Panel>
    <Panel title="Remediation operations" extra={<ShieldCheck size={18} className="accent"/>}>{runs.length?<div className="queue-list">{runs.map(run=><button key={run.id} disabled={task.busy} className={'queue-item '+(detail?.item.id===run.id?'selected':'')} onClick={()=>void task.run(()=>openRun(run.id))}><span className="row-between"><small className="record-id">{run.id}</small><Status value={run.state}/></span><strong>{label(run.recipe)}</strong><small>{run.targetId} · r{run.revision}</small></button>)}</div>:<Empty title="No remediation operations"/>}</Panel></div>
    {assessment&&<AssessmentPanel key={assessment.incident.id+':'+assessment.incident.revision+':'+assessment.target.revision+':'+assessment.impact.fingerprint} actor={actor} api={api} data={assessment} task={task} created={async id=>{await refresh();await openRun(id);}}/>}
    {detail&&<RunPanel key={detail.item.id} actor={actor} api={api} detail={detail} task={task} changed={async()=>{await openRun(detail.item.id);await refresh();}}/>}
  </>;
}
function SimulateAlert({actor,service,targets,task,after}:{actor:Actor;service:string;targets:Target[];task:ReturnType<typeof useAction>;after:(id:string)=>Promise<void>}){
  const [target,setTarget]=useState(''),[severity,setSeverity]=useState('degraded'),[summary,setSummary]=useState(''),[signal,setSignal]=useState('general-health'),[eventId,setEventId]=useState(()=>crypto.randomUUID());
  return <Panel title="Demo monitoring connector"><p className="muted">Submit a synthetic alert through the local workload identity. The production connector uses a signed application token.</p><form className="form" onSubmit={e=>{e.preventDefault();void task.run(async()=>{
    const connector=createApi({...demoActor(service==='vpn'?'vpn-monitor':'payroll-monitor'),profile:actor.profile});
    const event=await connector<{incidentId:string}>('/integrations/monitoring/events','POST',{eventId,service,targetId:target,severity,summary:summary.trim(),signalCode:signal});
    await after(event.incidentId);setEventId(crypto.randomUUID());setSummary('');
  },'Monitoring event accepted.');}}><div className="form-grid"><label>Managed target<select required value={target} disabled={task.busy} onChange={e=>setTarget(e.target.value)}><option value="">Select a configuration item</option>{targets.map(t=><option key={t.id} value={t.id}>{t.name}</option>)}</select></label><label>Severity<select value={severity} disabled={task.busy} onChange={e=>setSeverity(e.target.value)}><option value="degraded">Degraded</option><option value="critical">Critical</option></select></label></div><label>Monitoring signal<select value={signal} disabled={task.busy} onChange={e=>setSignal(e.target.value)}><option value="general-health">General service health</option><option value={service==='vpn'?'vpn-auth-health':'payroll-status-health'}>{service==='vpn'?'VPN authentication health':'Payroll status health'}</option></select></label><label>Alert summary<input required maxLength={1000} disabled={task.busy} value={summary} onChange={e=>setSummary(e.target.value)}/></label><button className="button primary" disabled={task.busy||!target||!summary.trim()}>Simulate monitoring event</button>{!targets.length&&<a href="#cmdb">Register a managed target in the CMDB</a>}</form></Panel>;
}
function AssessmentPanel({actor,api,data,task,created}:{actor:Actor;api:Api;data:Assessment;task:ReturnType<typeof useAction>;created:(id:string)=>Promise<void>}){
  const [rationale,setRationale]=useState(''),[id]=useState(()=>crypto.randomUUID()),[proposal,setProposal]=useState<ProposalDetail|null>(null);
  const advanced=data.signalCode!=='general-health';
  return <Panel title="Remediation assessment"><Meta fields={[[ "Incident",data.incident.id ],["Incident revision",data.incident.revision],["Target",data.target.name],["Target revision",data.target.revision],["Monitoring signal",label(data.signalCode)],["Permitted recipe",advanced?"Governed proposal required":label(data.recipe)],["Risk",<Status value={data.impact.risk}/>],["Provider",data.available?'Configured for target':'Unavailable'],["Readiness",data.explanation]]}/><p><a href="#incidents">Open incident queue</a>{actor.onCallQueues.length>0&&<> · <a href="#oncall">On-call acknowledgement</a></>}</p>
    <h3>Affected configuration items</h3>{data.impact.restrictedCount? <p className="muted">{data.impact.restrictedCount} affected item(s) in restricted queues.</p>:null}<ul>{data.impact.affected.map(t=><li key={t.id}>{t.name} · {label(t.criticality)} · r{t.revision}</li>)}</ul>
    {advanced&&<section className="inset"><h3>Eligible recipe catalog</h3><div className="queue-list">{data.recipes.map(r=><div className="dependency-row" key={r.id}><div><strong>{r.name}</strong><small>{r.description}</small></div><Status value={r.available?'ready':'blocked'}/></div>)}</div>{actor.isRemediationOperator&&data.ready&&<button className="button primary" disabled={task.busy} onClick={()=>void task.run(async()=>{
      const made=await api<{id:string}>('/automation/proposals','POST',{id:crypto.randomUUID(),incidentId:data.incident.id,expectedIncidentRevision:data.incident.revision});
      setProposal(await api<ProposalDetail>(path('/automation/proposals',made.id)));
    })}>Generate governed proposal</button>}{proposal&&<ProposalSummary proposal={proposal}/>}</section>}
    {actor.isRemediationOperator&&data.available&&data.ready&&(!advanced||(proposal?.current&&!proposal.linkedRun))&&<form className="form action-box" onSubmit={e=>{e.preventDefault();void task.run(async()=>{
      const run=await api<Run>(prefix,'POST',{id,incidentId:data.incident.id,incidentRevision:data.incident.revision,targetRevision:data.target.revision,graphFingerprint:data.impact.fingerprint,rationale:rationale.trim(),proposalId:advanced?proposal?.item.id:null});
      await created(run.id);
    },'Remediation submitted for independent review.');}}><label>Remediation rationale<textarea required maxLength={1000} disabled={task.busy} value={rationale} onChange={e=>setRationale(e.target.value)}/></label><button className="button primary" disabled={task.busy||!rationale.trim()}>Request remediation</button></form>}
  </Panel>;
}
function RunPanel({actor,api,detail,task,changed}:{actor:Actor;api:Api;detail:RunDetail;task:ReturnType<typeof useAction>;changed:()=>Promise<void>}){
  const run=detail.item,[note,setNote]=useState('');
  const reviewer=actor.isRemediationReviewer&&run.requesterId!==actor.id,requester=actor.isRemediationOperator&&run.requesterId===actor.id;
  const actions=[...(reviewer&&run.state==='pending-review'?[...(detail.current&&detail.assessment?.available&&detail.assessment?.ready?['approve']:[]),'decline']:[]),...((requester||reviewer)&&['pending-review','approved'].includes(run.state)?['cancel']:[]),...((requester||reviewer)&&run.state==='needs-attention'?['reconcile']:[])];
  return <Panel title="Operation detail" extra={<Status value={run.state}/>}><Meta fields={[[ "Operation",run.operation ],["Incident",run.incidentId],["Approved incident revision",run.incidentRevision],["Target",run.targetId],["Target revision",run.targetRevision],["Recipe",label(run.recipe)],["Automation proposal",detail.proposalId??"Manual catalog request"],["Risk",<Status value={run.risk}/>],["Graph fingerprint",<span className="record-id">{run.graphFingerprint}</span>],["Requested by",run.requesterId],["Rationale",run.rationale],["Reviewed by",run.reviewerId??'Pending'],["Approval expires",time(run.approvedUntil)],["Provider attempts",run.attempts],["Dispatch restriction",detail.dispatchSealed?"Status lookup only":"Current grant and evidence required"],["Provider reference",run.providerReference??'Pending'],["Verified at",time(run.verifiedAt)],["Evidence",run.state==='completed'?'Verified':detail.current?'Current':'Changed'],["Outcome",run.outcome??'Awaiting review']]}/>
    {detail.assessment&&<section className="inset"><h3>Approved-scope dependency impact</h3><ul>{detail.assessment.impact.affected.map(item=><li key={item.id}>{item.name} · {label(item.criticality)} · r{item.revision}</li>)}</ul><p className="muted">{detail.assessment.explanation}</p></section>}{actions.length>0&&<div className="form action-box"><label>Review or reconciliation note<textarea required maxLength={1000} disabled={task.busy} value={note} onChange={e=>setNote(e.target.value)}/></label><div className="actions">{actions.map(action=><button key={action} className={'button '+(action==='approve'?'primary':'secondary')} disabled={task.busy||!note.trim()} onClick={()=>void task.run(async()=>{
      await api(path(prefix,run.id)+'/actions','POST',{expectedRevision:run.revision,action,note:note.trim()});setNote('');await changed();
    })}>{label(action)} remediation</button>)}</div></div>}
    <section className="inset"><h3>Execution audit</h3><ol className="timeline">{detail.activity.map(a=><li key={a.revision}><span className="timeline-dot"/><div><strong>{label(a.action)}</strong><small>{a.actor} · {time(a.at)} · r{a.revision}</small><p>{a.detail}</p></div></li>)}</ol></section>
  </Panel>;
}
