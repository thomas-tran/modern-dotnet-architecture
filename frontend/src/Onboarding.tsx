import { useEffect,useRef,useState } from 'react';
import { ClipboardList, RefreshCw } from 'lucide-react';
import { type Actor,type Api,type Plan,type PlanSummary,planPath,headersFor,label,time,decisionKey,useAction,ApiError } from './api';
import { Empty,Meta,Notice,Panel,Refresh,Status,Title } from './ui';

export function Onboarding({actor,api}:{actor:Actor;api:Api}) {
  const [rows,setRows]=useState<PlanSummary[]>([]),[selected,setSelected]=useState<Plan|null>(null),[id,setId]=useState(''),[ticket,setTicket]=useState(''),[lookup,setLookup]=useState('');
  const task=useAction();
  async function refresh(id?:string){if(!actor.isAgent)setRows(await api<PlanSummary[]>('/plans'));if(id){try{setSelected(await api<Plan>(planPath(id)));}catch(e){setSelected(null);task.setError(e instanceof Error?e.message:'Plan unavailable.');throw e;}}}
  useEffect(()=>{if(!actor.isAgent)void task.run(()=>refresh());},[]);
  return <><Title eyebrow="Service catalogue" title="Onboarding" description="Track access, training, temporary database and workspace fulfilment in one plan.">{!actor.isAgent&&<Refresh disabled={task.busy} onClick={()=>void task.run(()=>refresh(selected?.id))}/>}</Title><Notice {...task}/>
    {actor.isEmployee&&<Panel title="New onboarding request"><form className="form" onSubmit={e=>{e.preventDefault();void task.run(async()=>{const created=await api<Plan>('/plans','POST',{id:id.trim(),ticket:ticket.trim()});setId('');setTicket('');await refresh(created.id);});}}><div className="form-grid"><label>Plan ID<input required pattern="[a-zA-Z0-9\-]{1,64}" maxLength={64} value={id} onChange={e=>setId(e.target.value)} placeholder="P12"/></label><label>Onboarding request<textarea rows={3} required maxLength={1000} value={ticket} onChange={e=>setTicket(e.target.value)} placeholder="Describe the access and workspace required."/></label></div><button className="button primary" disabled={task.busy}>Submit onboarding request</button></form></Panel>}
    <div className="two-column"><Panel title="Plans"><form className="inline-form simple" onSubmit={e=>{e.preventDefault();void task.run(()=>refresh(lookup.trim()));}}><input aria-label="Open plan ID" placeholder="Enter plan ID" value={lookup} onChange={e=>setLookup(e.target.value)} required maxLength={64}/><button className="button secondary" disabled={task.busy}>Open plan</button></form>
    {!actor.isAgent&&(rows.length?rows.map(row=><button key={row.id} className={'queue-item '+(selected?.id===row.id?'selected':'')} disabled={task.busy} onClick={()=>void task.run(()=>refresh(row.id))} aria-label={'Open plan '+row.id}><span className="row-between"><strong>{row.id}</strong><Status value={row.state}/></span><small>Revision {row.revision} · {row.owner}</small></button>):<Empty title="No plans"/>)}</Panel>
      {selected?<PlanDetail key={selected.id} actor={actor} api={api} plan={selected} refresh={()=>refresh(selected.id)} clear={()=>setSelected(null)}/>:<Panel><Empty title="Select an onboarding plan">Open a visible plan or enter an authorised plan identifier.</Empty></Panel>}</div>
      {actor.profile==='demo'&&actor.isOperator&&<Controls api={api}/>}
  </>;
}

function PlanDetail({actor,api,plan,refresh,clear}:{actor:Actor;api:Api;plan:Plan;refresh:()=>Promise<void>;clear:()=>void}) {
  const [days,setDays]=useState(plan.days??plan.candidate?.days??3),[reuse,setReuse]=useState(Boolean(plan.reuseDatabase)),[ledger,setLedger]=useState<unknown>(null);
  const [challenge,setChallenge]=useState<{nonce:string;expiresAt:number}|null>(null),[presentation,setPresentation]=useState('');
  const [stream,setStream]=useState<Plan|null>(null),streamRef=useRef<AbortController|null>(null),[watching,setWatching]=useState(false);
  const task=useAction(),url=planPath(plan.id), owner=actor.id===plan.owner,draft=['draft','pending-review'].includes(plan.state);
  const shown=stream&&stream.revision===plan.revision?{...plan,...stream,tasks:stream.tasks.map(t=>({...plan.tasks.find(x=>x.kind===t.kind),...t}))}:plan;
  useEffect(()=>{setDays(plan.days??plan.candidate?.days??3);setReuse(Boolean(plan.reuseDatabase));setStream(null);setLedger(null);setChallenge(null);setPresentation('');},[plan.revision,plan.state]);
  useEffect(()=>()=>{streamRef.current?.abort();},[]);
  async function mutate(route:string,body?:unknown,method='POST',key?:string) {
    streamRef.current?.abort();setStream(null);
    try {await api(url+route,method,body,key);await refresh();}catch(e){if(e instanceof ApiError&&[403,404].includes(e.status))clear();throw e;}
  }
  async function watch() {
    if(streamRef.current){streamRef.current.abort();return;}
    const controller=new AbortController();streamRef.current=controller;setWatching(true);
    try{
      const response=await fetch('/api'+url+'/progress',{headers:headersFor(actor),signal:controller.signal});
      if(!response.ok||!response.body)throw new Error('Progress is unavailable to this caller.');
      const reader=response.body.getReader();const decoder=new TextDecoder();let buffer='';
      try{while(!controller.signal.aborted){const {value,done}=await reader.read();if(done)break;buffer+=decoder.decode(value,{stream:true});const frames=buffer.split('\n\n');buffer=frames.pop()??'';for(const frame of frames){if(frame.startsWith('data: '))setStream(JSON.parse(frame.slice(6)) as Plan);}}}
      finally{await reader.cancel().catch(()=>{});reader.releaseLock();}
    }catch(e){if(!controller.signal.aborted){setStream(null);task.setError(e instanceof Error?e.message:'Progress unavailable.');}}
    finally{if(streamRef.current===controller){streamRef.current=null;setWatching(false);if(actor.isAgent&&!controller.signal.aborted)clear();}}
  }
  async function evidence(){
    const result=await api<{nonce:string;expiresAt:number}>(url+'/evidence/challenge','POST');
    if(actor.profile==='demo'){const proof=await api<{presentation:string}>(url+'/evidence/present','POST',{nonce:result.nonce});await mutate('/evidence/verify',{nonce:result.nonce,presentation:proof.presentation});}else setChallenge(result);
  }
  return <Panel className="case-panel"><header className="case-head"><span className="record-id">{plan.id}</span><Status value={shown.progress}/><h2>Onboarding plan</h2><p>{plan.ticket}</p></header>
    <Meta fields={[['Revision',shown.revision],['Duration',plan.days?plan.days+' days':'Pending'],['Approval',plan.decision?'Recorded':'Pending'],['Training evidence',plan.trainingCurrent?'Verified':'Awaiting completion']]}/>
    <Notice {...task}/>
    {plan.candidate&&draft&&<div className="draft-box"><strong>Intake recommendation</strong><p>{plan.candidate.explanation}</p><small>Source · {plan.candidate.source}</small></div>}
    {owner&&draft&&<form className="form action-box" onSubmit={e=>{e.preventDefault();void task.run(()=>mutate('/terms',{expectedRevision:plan.revision,days,reuseDatabase:reuse},'PUT'));}}><label>Database duration in days<input type="number" min={1} max={7} required value={days} onChange={e=>setDays(Number(e.target.value))}/></label>{actor.profile==='demo'&&actor.id==='maya'&&<label className="check"><input type="checkbox" checked={reuse} onChange={e=>setReuse(e.target.checked)}/> Reuse existing database</label>}<button className="button primary" disabled={task.busy}>Confirm terms for review</button></form>}
    <div className="actions">
      {actor.isReviewer&&plan.state==='pending-review'&&<button className="button primary" disabled={task.busy} onClick={()=>void task.run(()=>mutate('/approval',{expectedRevision:plan.revision},'POST',decisionKey(actor,'plan:'+plan.id+':'+plan.revision)))}>Approve displayed revision</button>}
      {owner&&plan.state!=='cancelled'&&<button className="button danger" disabled={task.busy} onClick={()=>{if(window.confirm('Cancel this onboarding plan?'))void task.run(()=>mutate('/cancellation',{expectedRevision:plan.revision}));}}>Cancel plan</button>}
      {owner&&(actor.profile==='production'||actor.id==='maya')&&<button className="button secondary" disabled={task.busy} onClick={()=>void task.run(()=>mutate('/grant',{enabled:!plan.assistantGrant}))}>{plan.assistantGrant?'Revoke assistant read':'Grant assistant read'}</button>}
      {owner&&plan.contractor&&plan.revision>0&&plan.state!=='cancelled'&&<button className="button secondary" disabled={task.busy} onClick={()=>void task.run(evidence)}>{actor.profile==='demo'?'Present course completion':'Create verification challenge'}</button>}
      {actor.isTrainer&&!plan.contractor&&plan.state==='approved'&&!plan.trainingCurrent&&plan.tasks.some(t=>t.kind==='training'&&t.state==='ready')&&<button className="button secondary" disabled={task.busy} onClick={()=>void task.run(()=>mutate('/training'))}>Record course completion</button>}
      {!draft&&<button className="button secondary" onClick={()=>void watch()}>{watching?'Stop watching':'Watch progress'}</button>}
      <button className="button secondary" disabled={task.busy} onClick={()=>void task.run(async()=>{streamRef.current?.abort();await refresh();})}><RefreshCw size={15}/> Refresh plan</button>
    </div>
    {challenge&&<form className="form action-box" onSubmit={e=>{e.preventDefault();void task.run(async()=>{await mutate('/evidence/verify',{nonce:challenge.nonce,presentation:presentation.trim()});setChallenge(null);setPresentation('');});}}><h3>Verify course completion</h3><p>Challenge {challenge.nonce} · audience {actor.evidenceAudience} · expires {time(challenge.expiresAt)}</p><label>Presentation<textarea required maxLength={16000} value={presentation} onChange={e=>setPresentation(e.target.value)}/></label><button className="button primary" disabled={task.busy}>Verify presentation</button></form>}
    <div className="inset"><h3>Fulfilment tasks</h3>{shown.tasks.length?shown.tasks.map(t=><div className="task-row" key={t.kind}><ClipboardList size={18}/><div><strong>{label(t.kind)}</strong>{t.detail&&<p>{t.detail}</p>}{t.reference&&<small>{t.reference}</small>}</div><Status value={t.state}/></div>):<Empty title="Tasks appear after approval"/>}</div>
    {!actor.isAgent&&[['Timeline',plan.timeline],['Task activity',plan.activity],['Notifications',plan.notifications]].map(([name,entries])=><div className="inset" key={name as string}><h3>{name as string}</h3>{(entries as Plan['timeline'])?.map((entry,index)=><div key={index} className="history-row"><small>{time(entry.time)}</small><p>{entry.detail}</p></div>)}</div>)}
    {actor.isOperator&&<div className="inset"><h3>Operator evidence</h3><div className="actions"><button className="button secondary" onClick={()=>void task.run(async()=>setLedger(await api('/operator'+url+'/ledger')))}>Inspect ledger</button>{actor.profile==='demo'&&plan.tasks.some(t=>t.kind==='database'&&t.state==='ready'&&t.attributable)&&<button className="button secondary" disabled={task.busy} onClick={()=>void task.run(async()=>{await api('/operator'+url+'/expire-database','POST');await refresh();})}>Expire temporary database</button>}</div>{ledger!=null&&<pre>{JSON.stringify(ledger,null,2)}</pre>}</div>}
  </Panel>;
}

function Controls({api}:{api:Api}) {
  const fields={pauseRelay:'Pause relay',pauseTimeline:'Pause timeline',pauseProvider:'Pause provider',loseNextReply:'Lose next reply',pauseAfterLostReply:'Pause after lost reply'};
  const [controls,setControls]=useState<Record<string,boolean>>({});const task=useAction();
  useEffect(()=>{void task.run(async()=>setControls(await api('/operator/controls')));},[]);
  return <Panel title="Demo delivery controls"><Notice {...task}/><form className="form" onSubmit={e=>{e.preventDefault();void task.run(async()=>{await api('/operator/controls','PUT',controls);setControls(await api('/operator/controls'));},'Controls saved.');}}>
    {Object.entries(fields).map(([key,name])=><label className="check" key={key}><input type="checkbox" checked={Boolean(controls[key])} onChange={e=>setControls(c=>({...c,[key]:e.target.checked}))}/>{name}</label>)}<button className="button primary" disabled={task.busy}>Apply controls</button></form></Panel>;
}
