import {useEffect,useState} from 'react';
import {type Actor,type Api,label,time,useAction} from './api';
import {Empty,Meta,Metric,Notice,Panel,Refresh,Status,Title} from './ui';

type Evidence={gate:string;version:number;reference:string;digest:string;outcome:string;observedAt:number;summary:string;recorder:string;recordedAt:number;reviewDecision?:string;reviewer?:string;reviewNote?:string;reviewedAt?:number};
type Gate={gate:{id:string;name:string;requirement:string};current?:Evidence;state:string;history:Evidence[]};
type Qualification={profile:string;deployment:string;release:string;configured:boolean;passed:number;total:number;status:string;gates:Gate[]};

export function pilotAccess(actor:Actor){
  return (actor.isAutomationManager||actor.isAutomationReviewer)&&actor.deskQueues.includes('network-support')&&actor.deskQueues.includes('payroll-support');
}

export function PilotQualification({actor,api}:{actor:Actor;api:Api}){
  const task=useAction(),[report,setReport]=useState<Qualification|null>(null),[selected,setSelected]=useState('azure-deployment');
  async function refresh(){setReport(await api<Qualification>('/automation/pilot-qualification'));}
  useEffect(()=>{void task.run(refresh);},[]);
  const gate=report?.gates.find(item=>item.gate.id===selected);
  return <><Title eyebrow="Release assurance" title="Pilot qualification" description="Review deployment-bound evidence for identity, providers, capacity and disaster recovery."><Refresh disabled={task.busy} onClick={()=>void task.run(refresh)}/></Title>
    <Notice {...task}/>{report?<><div className="metrics analytics-metrics"><Metric label="Release assessment" value={label(report.status)} caption={report.profile==='production'?'Independent evidence decisions':'Local rehearsal environment'}/><Metric label="Passed gates" value={report.passed+' / '+report.total} caption="Independently accepted passing observations"/><Metric label="Awaiting review" value={report.gates.filter(g=>g.state==='pending-review').length} caption="Current submitted evidence"/><Metric label="Open gates" value={report.total-report.passed} caption="Required before release review"/></div>
    <Panel title="Deployment provenance"><Meta fields={[[ "Profile",label(report.profile)],["Deployment",report.deployment||'Unconfigured'],["Immutable release",report.release||'Unconfigured'],["Evidence recording",report.configured?'Enabled':'Configuration required']]}/><p className="muted">{report.profile==='production'?'Review the original test artifacts and provider observations for this exact deployment and release.':'This profile records rehearsal evidence only. Live Azure, Entra and provider qualification must be completed in the production pilot.'}</p></Panel>
    <div className="two-column ops-grid"><Panel title="Qualification gates"><div className="queue-list">{report.gates.map(item=><button key={item.gate.id} className={'queue-item '+(item.gate.id===selected?'selected':'')} onClick={()=>setSelected(item.gate.id)}><span className="row-between"><strong>{item.gate.name}</strong><Status value={item.state}/></span><small>{item.current?'Evidence v'+item.current.version+' · '+time(item.current.observedAt):'Evidence required'}</small></button>)}</div></Panel>
    {gate&&<GatePanel key={gate.gate.id+':'+(gate.current?.version??0)+':'+(gate.current?.reviewDecision??'')} gate={gate} report={report} actor={actor} api={api} task={task} refresh={refresh}/>}</div>
    </>:<Panel><Empty title={task.busy?'Loading pilot evidence':'Pilot evidence unavailable'}/></Panel>}</>;
}

function GatePanel({gate,report,actor,api,task,refresh}:{gate:Gate;report:Qualification;actor:Actor;api:Api;task:ReturnType<typeof useAction>;refresh:()=>Promise<void>}){
  const current=gate.current;
  const [reference,setReference]=useState(''),[digest,setDigest]=useState(''),[outcome,setOutcome]=useState('passed'),[observed,setObserved]=useState(new Date(Date.now()-new Date().getTimezoneOffset()*60000).toISOString().slice(0,16)),[summary,setSummary]=useState(''),[note,setNote]=useState('');
  const validated=/^[a-zA-Z0-9-]{1,64}$/.test(reference.trim())&&/^[a-fA-F0-9]{64}$/.test(digest.trim())&&Boolean(summary.trim())&&Number.isFinite(new Date(observed).getTime());
  async function record(){
    await api('/automation/pilot-qualification/evidence','POST',{gate:gate.gate.id,expectedVersion:current?.version??0,reference:reference.trim(),digest:digest.trim(),outcome,observedAt:Math.floor(new Date(observed).getTime()/1000),summary:summary.trim()});
    await refresh();
  }
  async function review(decision:string){
    await api('/automation/pilot-qualification/reviews','POST',{gate:gate.gate.id,expectedVersion:current?.version,decision,note:note.trim()});
    await refresh();
  }
  return <Panel title={gate.gate.name} extra={<Status value={gate.state}/>}>
    <p>{gate.gate.requirement}</p>
    {current?<><Meta fields={[[ "Evidence version",current.version],["Reference",current.reference],["Recorded outcome",label(current.outcome)],["Observed",time(current.observedAt)],["Recorder",current.recorder],["Recorded",time(current.recordedAt)],["SHA-256",<span style={{overflowWrap:'anywhere'}}>{current.digest}</span>]]}/><p>{current.summary}</p>
      {current.reviewDecision&&<section className="inset"><h3>Independent review</h3><Meta fields={[[ "Decision",label(current.reviewDecision)],["Reviewer",current.reviewer],["Reviewed",current.reviewedAt?time(current.reviewedAt):'—']]}/><p>{current.reviewNote}</p></section>}
      {report.configured&&actor.isAutomationReviewer&&current.recorder!==actor.id&&!current.reviewDecision&&<div className="form action-box"><h3>Review the original evidence</h3><label>Review rationale<textarea required maxLength={1000} value={note} onChange={e=>setNote(e.target.value)} disabled={task.busy}/></label><div className="actions"><button className="button primary" disabled={task.busy||!note.trim()} onClick={()=>void task.run(()=>review('accept'),'Evidence review recorded.')}>Accept evidence</button><button className="button secondary" disabled={task.busy||!note.trim()} onClick={()=>void task.run(()=>review('reject'),'Evidence rejected.')}>Reject evidence</button></div></div>}</>:<Empty title="No evidence recorded"/>}
    {report.configured&&actor.isAutomationManager&&<form className="form action-box" onSubmit={e=>{e.preventDefault();void task.run(record,'Evidence submitted for independent review.');}}><h3>Record {current?'new ':' '}observation</h3><p className="muted">Retain the original sanitized test results in your evidence archive. Enter the opaque reference and SHA-256 of that report.</p><div className="form-grid"><label>Evidence reference<input required maxLength={64} value={reference} onChange={e=>setReference(e.target.value)} disabled={task.busy}/></label><label>Observed outcome<select value={outcome} onChange={e=>setOutcome(e.target.value)} disabled={task.busy}><option value="passed">Passed</option><option value="failed">Failed</option><option value="blocked">Blocked</option></select></label><label>Observed local time<input type="datetime-local" required value={observed} onChange={e=>setObserved(e.target.value)} disabled={task.busy}/></label><label>Evidence SHA-256<input required value={digest} maxLength={64} onChange={e=>setDigest(e.target.value)} disabled={task.busy}/></label></div><label>Observation summary<textarea required maxLength={1000} value={summary} onChange={e=>setSummary(e.target.value)} disabled={task.busy}/></label><button className="button primary" disabled={task.busy||!validated}>Submit evidence</button></form>}
    {!!gate.history.length&&<details className="inset"><summary>Evidence history ({gate.history.length})</summary><div className="analytics-table"><table><thead><tr><th>Version</th><th>Reference</th><th>Outcome</th><th>Review</th><th>Observed</th></tr></thead><tbody>{gate.history.map(item=><tr key={item.version}><td>{item.version}</td><td>{item.reference}<small>{item.digest}</small></td><td><Status value={item.outcome}/></td><td>{item.reviewDecision?label(item.reviewDecision):'Pending'}</td><td>{time(item.observedAt)}</td></tr>)}</tbody></table></div></details>}
  </Panel>;
}
