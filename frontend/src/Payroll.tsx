import {useEffect,useRef,useState} from 'react';
import { BellRing, RefreshCw, ShieldCheck } from 'lucide-react';
import {type Actor,type Api,type PayrollLookup,type PayrollUpdate,type Alert,incidentPath,label,time,path,retryId,useAction} from './api';
import {Empty,Notice,Panel,Refresh,Status,Title} from './ui';

export function Payroll({actor,api}:{actor:Actor;api:Api}) {
  const [lookup,setLookup]=useState<PayrollLookup|null>(null),[updates,setUpdates]=useState<PayrollUpdate[]>([]),[status,setStatus]=useState('outage'),[message,setMessage]=useState('');
  const task=useAction(), pending=useRef<{fingerprint:string;id:string}|null>(null);
  const canPublish=actor.deskQueues.includes('payroll-support');
  async function refresh(){if(canPublish)setUpdates(await api<PayrollUpdate[]>('/desk/payroll/updates'));}
  useEffect(()=>{if(canPublish)void task.run(refresh);},[]);
  const version=Math.max(0,...updates.map(x=>x.version??0));
  return <><Title eyebrow="Service status" title="Payroll status" description="Check confirmed public updates or report a separate incident."><button className="button primary" disabled={task.busy} onClick={()=>void task.run(async()=>{setLookup(null);setLookup(await api<PayrollLookup>('/desk/payroll/lookups','POST',{id:crypto.randomUUID()}));})}><RefreshCw size={16}/> Check status</button>{actor.isEmployee&&<a href="#incidents?report=payroll" className="button secondary">Report payroll issue</a>}</Title><Notice {...task}/>
    <Panel className="service-status"><div className="service-icon"><ShieldCheck size={28}/></div>{lookup?<><Status value={lookup.status}/><h2>{lookup.message}</h2><small>Checked {time(lookup.checkedAt)}{lookup.version?' · publication '+lookup.version:''}</small></>:<Empty title="Check the latest status">ServiceMind shows the last confirmed public update.</Empty>}</Panel>
    {canPublish&&<div className="two-column admin-grid"><Panel title="Draft public update"><form className="form" onSubmit={e=>{e.preventDefault();void task.run(async()=>{const body={status,message:message.trim()};await api('/desk/payroll/updates','POST',{id:retryId(pending,body),...body});pending.current=null;setMessage('');await refresh();});}}><label>Confirmed status<select value={status} onChange={e=>setStatus(e.target.value)}><option value="outage">Confirmed outage</option><option value="restored">Restored</option></select></label><label>Public message<textarea rows={4} required maxLength={500} value={message} onChange={e=>setMessage(e.target.value)}/></label><button className="button primary" disabled={task.busy||!message.trim()}>Save draft</button></form></Panel>
    <Panel title="Publication history" extra={<Refresh disabled={task.busy} onClick={()=>void task.run(refresh)}/>}>{updates.length?updates.map(item=><div key={item.id} className="revision-row"><div className="row-between"><Status value={item.status}/><small>{item.version?'Publication '+item.version:'Draft'}</small></div><p>{item.message}</p>{!item.version&&<button className="button primary" disabled={task.busy} onClick={()=>void task.run(async()=>{await api(path('/desk/payroll/updates',item.id)+'/publication','POST',{expectedVersion:version});await refresh();})}>Publish this draft</button>}</div>):<Empty title="No status updates"/>}</Panel></div>}</>;
}

export function OnCall({api}:{api:Api}) {
  const [alerts,setAlerts]=useState<Alert[]>([]),task=useAction();
  async function refresh(){setAlerts(await api<Alert[]>('/desk/on-call'));}
  useEffect(()=>{void task.run(refresh);},[]);
  return <><Title eyebrow="Incident response" title="On-call inbox" description="Acknowledge alerts for your assigned on-call queues."><a href="#paging" className="button secondary">Paging delivery</a><Refresh disabled={task.busy} onClick={()=>void task.run(refresh)}/></Title><Notice {...task}/><Panel title="Pending alerts" extra={<span className="count">{alerts.length}</span>}>{alerts.length?alerts.map(alert=><div className="alert-row" key={alert.incidentId}><span className="alert-icon"><BellRing size={22}/></span><div><strong>{alert.incidentId}</strong><p>{label(alert.queue)} · Raised {time(alert.raisedAt)}</p></div><button className="button primary" disabled={task.busy} onClick={()=>void task.run(async()=>{await api(incidentPath(alert.incidentId)+'/actions','POST',{expectedRevision:alert.revision,action:'acknowledge-alert'});await refresh();},'Alert acknowledged.')}>Acknowledge alert</button></div>):<Empty title="No pending alerts">Alerts will appear here when escalated to your on-call queue.</Empty>}</Panel></>;
}
