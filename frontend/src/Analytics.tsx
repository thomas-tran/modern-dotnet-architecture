import { useEffect, useState } from 'react';
import { Activity, BarChart3, Sparkles } from 'lucide-react';
import { type Actor, type Api, label, time, useAction } from './api';
import { specialistServices } from './Operations';
import type { Calendar } from './Calendars';
import { Empty, Meta, Metric, Notice, Panel, Refresh, Status, Title } from './ui';

type Metrics={total:number;active:number;critical:number;responseMet:number;responseBreached:number;responseOverdue:number;resolutionMet:number;resolutionBreached:number;resolutionOverdue:number;verified:number};
type Dashboard={scope:string;service:string;since:number;asOf:number;summary:Metrics;groups:{service:string;queue:string;metrics:Metrics}[];trend:{day:number;opened:number;verified:number}[];timing:{kind:string;samples:number;p50Seconds:number;p95Seconds:number}[];operations:{module:string;service:string;state:string;count:number}[]};
type Prediction={id:string;service:string;priority:string;resolutionDue:number;probability:number|null;band:string;atRisk:number;explanation:string};
type Insights={model:string;trainingSince:number;trainingCutoff:number;asOf:number;totalActive:number;examined:number;scored:number;overdue:number;high:number;abstained:number;groups:{service:string;priority:string;examined:number;scored:number;high:number;moderate:number;low:number;overdue:number;abstained:number;historicalSamples:number}[];watchlist:Prediction[];evaluation:{maturedSample:number;evaluated:number;abstained:number;brierScore:number|null;observedBreachRate:number|null;description:string};explanation:string};
type Policy={service:string;priority:string;version:number;responseSeconds:number;resolutionSeconds:number;publisher?:string;publishedAt?:number;rationale:string;calendarVersion?:number|null};
type PolicySet={current:Policy[];history:Policy[]};
const count=(value:number)=>value.toLocaleString();
const percent=(value:number|null|undefined)=>value==null?'—':`${(value*100).toFixed(1)}%`;
const compliance=(met:number,breached:number)=>met+breached?percent(met/(met+breached)):'—';

function duration(seconds:number|null|undefined){
  if(seconds==null)return '—';
  const days=Math.floor(seconds/86400),hours=Math.floor((seconds%86400)/3600),minutes=Math.floor((seconds%3600)/60),remainder=seconds%60;
  return [days?`${days}d`:'',hours?`${hours}h`:'',minutes?`${minutes}m`:'',remainder||!seconds?`${remainder}s`:''].filter(Boolean).join(' ');
}
const scopeTitle:Record<string,string>={enterprise:'Enterprise analytics',queue:'Queue analytics',mine:'My service levels'};

export function AnalyticsDashboard({actor,api}:{actor:Actor;api:Api}) {
  const scopes=[...(actor.isAnalyticsViewer?['enterprise']:[]),...(actor.deskQueues.length?['queue']:[]),...(actor.isEmployee?['mine']:[])];
  const [scope,setScope]=useState(scopes[0]??'mine'),[service,setService]=useState(''),[days,setDays]=useState(30);
  const services=scope==='queue'&&!actor.deskQueues.includes('service-desk')?specialistServices(actor):['vpn','payroll'];
  function changeScope(value:string){setScope(value);setService('');}
  return <><Title eyebrow="Service performance" title={scopeTitle[scope]} description="Monitor incident service levels, demand and recovery outcomes for your permitted scope.">
    <div className="analytics-filters"><label>Dashboard<select aria-label="Analytics scope" value={scope} onChange={e=>changeScope(e.target.value)}>{scopes.map(s=><option key={s} value={s}>{scopeTitle[s]}</option>)}</select></label>
      <label>Service<select aria-label="Analytics service" value={service} onChange={e=>setService(e.target.value)}><option value="">All permitted services</option>{services.map(s=><option key={s} value={s}>{label(s)}</option>)}</select></label>
      <label>Period<select aria-label="Analytics period" value={days} onChange={e=>setDays(Number(e.target.value))}>{[7,30,90].map(d=><option key={d} value={d}>Last {d} days</option>)}</select></label>
    </div>
  </Title><DashboardPage key={`${scope}:${service}:${days}`} api={api} scope={scope} service={service} days={days}/></>;
}

function DashboardPage({api,scope,service,days}:{api:Api;scope:string;service:string;days:number}) {
  const [dashboard,setDashboard]=useState<Dashboard|null>(null),[insights,setInsights]=useState<Insights|null>(null),task=useAction();
  async function refresh(){
    const query=`?scope=${scope}&days=${days}${service?'&service='+encodeURIComponent(service):''}`;
    const [snapshot,prediction]=await Promise.all([api<Dashboard>('/analytics/dashboard'+query),scope==='mine'?Promise.resolve(null):api<Insights>('/analytics/predictions'+query)]);
    setDashboard(snapshot);setInsights(prediction);
  }
  useEffect(()=>{void task.run(refresh);},[]);
  const s=dashboard?.summary;
  return <><div className="row-between ops-toolbar"><p className="muted">{dashboard?`Opened cohort · ${time(dashboard.since)} to ${time(dashboard.asOf)}`:'Loading service performance…'}</p><Refresh disabled={task.busy} onClick={()=>void task.run(refresh)}/></div><Notice {...task}/>
  {s&&dashboard?<>
    <div className="metrics analytics-metrics">
      <Metric label="Incidents opened" value={count(s.total)} caption={`${count(s.active)} active · ${count(s.critical)} critical`}/>
      <Metric label="Response SLA met" value={compliance(s.responseMet,s.responseBreached)} caption={`${count(s.responseMet)} met · ${count(s.responseBreached)} breached`} tone={s.responseBreached?'critical':''}/>
      <Metric label="Resolution SLA met" value={compliance(s.resolutionMet,s.resolutionBreached)} caption={`${count(s.resolutionMet)} met · ${count(s.resolutionBreached)} breached`} tone={s.resolutionBreached?'critical':''}/>
      <Metric label="Open resolution breaches" value={count(s.resolutionOverdue)} caption={`${count(s.responseOverdue)} response targets overdue`} tone={s.resolutionOverdue?'critical':''}/>
    </div>
    <div className="analytics-grid">
      <TrendPanel trend={dashboard.trend} days={days}/>
      <Panel title="Acknowledgement and recovery" extra={<Activity size={18} className="accent"/>}><div className="analytics-timing">
        {['response','resolution'].map(kind=>{const row=dashboard.timing.find(t=>t.kind===kind);return <section className="timing-row" key={kind}><h3>{kind==='response'?'Time to first acknowledgement':'Time to verified recovery'}</h3><Meta fields={[["Median",duration(row?.p50Seconds)],["95th percentile",duration(row?.p95Seconds)],["Completed measurements",count(row?.samples??0)]]}/></section>;})}
      </div><p className="muted">SLA percentages use completed or overdue targets. Pending targets still within their deadlines are excluded.</p></Panel>
    </div>
    <Panel title="Service and queue performance"><div className="analytics-table"><table><thead><tr><th>Service</th><th>Queue</th><th>Opened</th><th>Active</th><th>Response met</th><th>Resolution met</th><th>Resolution overdue</th></tr></thead><tbody>{dashboard.groups.map(g=><tr key={g.service+g.queue}><td>{label(g.service)}</td><td>{label(g.queue)}</td><td>{count(g.metrics.total)}</td><td>{count(g.metrics.active)}</td><td>{compliance(g.metrics.responseMet,g.metrics.responseBreached)}</td><td>{compliance(g.metrics.resolutionMet,g.metrics.resolutionBreached)}</td><td>{count(g.metrics.resolutionOverdue)}</td></tr>)}</tbody></table>{!dashboard.groups.length&&<Empty title="No incidents in this cohort"/>}</div></Panel>
    {dashboard.operations.length>0&&<Panel title="Operational workload"><p className="muted">Current states of records opened during the selected period. Configuration inventory is a current snapshot; onboarding counts records updated during the period.</p><div className="analytics-table"><table><thead><tr><th>Module</th><th>Service</th><th>Status</th><th>Records</th></tr></thead><tbody>{dashboard.operations.map(row=><tr key={row.module+row.service+row.state}><td>{label(row.module)}</td><td>{label(row.service)}</td><td><Status value={row.state}/></td><td>{count(row.count)}</td></tr>)}</tbody></table></div></Panel>}
    {insights&&<PredictionPanel data={insights}/>}
  </>:<Panel><Empty title={task.busy?'Loading dashboard':'No dashboard data'}/></Panel>}</>;
}

function TrendPanel({trend,days}:{trend:Dashboard['trend'];days:number}) {
  const buckets=new Map<number,{opened:number;verified:number}>(),interval=days===7?86400:7*86400;
  for(const point of trend){const bucket=Math.floor(point.day/interval)*interval,existing=buckets.get(bucket)??{opened:0,verified:0};buckets.set(bucket,{opened:existing.opened+point.opened,verified:existing.verified+point.verified});}
  const maximum=Math.max(1,...Array.from(buckets.values()).map(b=>b.opened));
  return <Panel title="Incident demand and verified recovery" extra={<BarChart3 size={18} className="accent"/>}><div className="trend-legend"><span>■ Opened</span><span>■ Verified</span></div><div className="trend-chart">
    {Array.from(buckets.entries()).map(([day,values])=><div className="trend-row" key={day}><small>{new Date(day*1000).toISOString().slice(0,10)}</small><div className="trend-bars"><meter min={0} max={maximum} value={values.opened} aria-label={`${values.opened} opened`}/><meter className="verified-meter" min={0} max={maximum} value={values.verified} aria-label={`${values.verified} verified`}/></div><span>{count(values.opened)} / {count(values.verified)}</span></div>)}
    {!buckets.size&&<Empty title="No incident demand in this period"/>}
  </div><p className="muted">{days===7?'Daily':'Seven-day UTC bucket'} opened cohorts, with verified recovery outcomes as of the snapshot.</p></Panel>;
}

function PredictionPanel({data}:{data:Insights}) {
  return <Panel title="Predictive recovery insights" extra={<Sparkles size={19} className="accent"/>}><p className="muted">{data.explanation}</p>
    <div className="metrics analytics-metrics"><Metric label="Active examined" value={`${count(data.examined)} / ${count(data.totalActive)}`} caption="Bounded current-case sample"/>
      <Metric label="Risk estimates" value={count(data.scored)} caption={`${count(data.abstained)} abstained`}/><Metric label="High predicted risk" value={count(data.high)} caption="Predicted probability ≥ 65%" tone={data.high?'critical':''}/><Metric label="Already overdue" value={count(data.overdue)} caption="Observed deadline breach" tone={data.overdue?'critical':''}/></div>
    <div className="analytics-table"><table><thead><tr><th>Service</th><th>Original priority</th><th>Historical cases</th><th>High</th><th>Moderate</th><th>Low</th><th>Overdue</th><th>Abstained</th></tr></thead><tbody>{data.groups.map(g=><tr key={g.service+g.priority}><td>{label(g.service)}</td><td><Status value={g.priority}/></td><td>{count(g.historicalSamples)}</td><td>{count(g.high)}</td><td>{count(g.moderate)}</td><td>{count(g.low)}</td><td>{count(g.overdue)}</td><td>{count(g.abstained)}</td></tr>)}</tbody></table>{!data.groups.length&&<Empty title="No active cases to assess"/>}</div>
    <div className="analytics-grid prediction-quality"><section><h3>Time-split quality check</h3><Meta fields={[["Matured holdout sample",count(data.evaluation.maturedSample)],["Evaluated",count(data.evaluation.evaluated)],["Brier score",data.evaluation.brierScore?.toFixed(4)??'Insufficient evidence'],["Observed breach rate",percent(data.evaluation.observedBreachRate)]]}/><p className="muted">{data.evaluation.description}</p></section><section><h3>Model evidence</h3><Meta fields={[["Model",data.model],["Training start",time(data.trainingSince)],["Training cutoff",time(data.trainingCutoff)],["Snapshot",time(data.asOf)]]}/></section></div>
    {data.watchlist.length>0&&<section className="inset"><h3>Assigned queue watchlist</h3><div className="analytics-table"><table><thead><tr><th>Incident</th><th>Service</th><th>Resolution due</th><th>Risk</th><th>Comparable cases at risk</th><th>Assessment</th></tr></thead><tbody>{data.watchlist.map(p=><tr key={p.id}><td className="record-id">{p.id}</td><td>{label(p.service)}</td><td>{time(p.resolutionDue)}</td><td><Status value={p.band}/>{p.probability!=null&&<small> {percent(p.probability)}</small>}</td><td>{p.atRisk}</td><td>{p.explanation}</td></tr>)}</tbody></table></div></section>}
  </Panel>;
}

export function SlaPolicies({actor,api}:{actor:Actor;api:Api}) {
  const services=specialistServices(actor),[service,setService]=useState(services[0]??'');
  return <><Title eyebrow="Service governance" title="SLA policies" description="Review working-calendar and elapsed-time service targets and publish versioned policies for new incidents."><label>Service<select aria-label="SLA service" value={service} onChange={e=>setService(e.target.value)}>{services.map(s=><option key={s} value={s}>{label(s)}</option>)}</select></label></Title>{service&&<PolicyPage key={service} actor={actor} api={api} service={service}/>}</>;
}

function PolicyPage({actor,api,service}:{actor:Actor;api:Api;service:string}) {
  const [policies,setPolicies]=useState<PolicySet|null>(null),[priority,setPriority]=useState('p1'),[calendars,setCalendars]=useState<Calendar[]>([]),task=useAction();
  async function refresh(){const [p,c]=await Promise.all([api<PolicySet>('/sla/policies?service='+service),api<Calendar[]>('/sla/calendars?service='+service)]);setPolicies(p);setCalendars(c);}
  useEffect(()=>{void task.run(refresh);},[]);
  const selected=policies?.current.find(p=>p.priority===priority);
  return <><Notice {...task}/><Panel title="Current service targets" extra={<Refresh disabled={task.busy} onClick={()=>void task.run(refresh)}/>}>New incidents receive the latest published targets for their initial priority. Existing incidents retain their assigned deadlines.
    <div className="analytics-table"><table><thead><tr><th>Initial priority</th><th>Policy version</th><th>Response target</th><th>Resolution target</th><th>Clock</th><th>Publisher</th></tr></thead><tbody>{policies?.current.map(p=><tr key={p.priority}><td><Status value={p.priority}/></td><td>v{p.version}</td><td>{duration(p.responseSeconds)}</td><td>{duration(p.resolutionSeconds)}</td><td>{p.calendarVersion?'Calendar v'+p.calendarVersion:'Elapsed'}</td><td>{p.publisher??'Baseline'}</td></tr>)}</tbody></table></div>
  </Panel>{actor.isSlaManager&&selected&&<Panel title="Publish an SLA policy"><label>Initial priority<select aria-label="Policy priority" value={priority} disabled={task.busy} onChange={e=>setPriority(e.target.value)}>{['p1','p2','p3'].map(p=><option key={p} value={p}>{p.toUpperCase()}</option>)}</select></label><PolicyEditor key={selected.priority+':'+selected.version} policy={selected} calendars={calendars} api={api} task={task} refresh={refresh}/></Panel>}
    <Panel title="Policy version history">{policies?.history.length?<div className="analytics-table"><table><thead><tr><th>Priority</th><th>Version</th><th>Response</th><th>Resolution</th><th>Clock</th><th>Published by</th><th>Rationale</th></tr></thead><tbody>{policies.history.map(p=><tr key={p.priority+p.version}><td>{p.priority.toUpperCase()}</td><td>v{p.version}</td><td>{duration(p.responseSeconds)}</td><td>{duration(p.resolutionSeconds)}</td><td>{p.calendarVersion?'Calendar v'+p.calendarVersion:'Elapsed'}</td><td>{p.publisher}<small className="muted"> {time(p.publishedAt)}</small></td><td>{p.rationale}</td></tr>)}</tbody></table></div>:<Empty title="No published policy revisions"/>}</Panel>
  </>;
}

function PolicyEditor({policy,calendars,api,task,refresh}:{policy:Policy;calendars:Calendar[];api:Api;task:ReturnType<typeof useAction>;refresh:()=>Promise<void>}) {
  const [response,setResponse]=useState(String(policy.responseSeconds/60)),[resolution,setResolution]=useState(String(policy.resolutionSeconds/60)),[rationale,setRationale]=useState(''),[calendarVersion,setCalendarVersion]=useState(policy.calendarVersion??0);
  const responseSeconds=Math.round(Number(response)*60),resolutionSeconds=Math.round(Number(resolution)*60);
  return <form className="form action-box" onSubmit={event=>{event.preventDefault();void task.run(async()=>{
    await api<Policy>('/sla/policies','POST',{service:policy.service,priority:policy.priority,expectedVersion:policy.version,responseSeconds,resolutionSeconds,calendarVersion:calendarVersion||null,rationale:rationale.trim()});await refresh();
  },'SLA policy published for new incidents.');}}><div className="form-grid"><label>Response target (minutes)<input type="number" min={1} max={10080} step="any" required disabled={task.busy} value={response} onChange={e=>setResponse(e.target.value)}/></label><label>Resolution target (minutes)<input type="number" min={1} max={43200} step="any" required disabled={task.busy} value={resolution} onChange={e=>setResolution(e.target.value)}/></label></div><label>Clock basis<select aria-label="Clock basis" disabled={task.busy} value={calendarVersion} onChange={e=>setCalendarVersion(Number(e.target.value))}><option value={0}>Elapsed time (24/7)</option>{calendars.map(c=><option key={c.version} value={c.version}>Calendar v{c.version} · {c.timeZone}</option>)}{policy.calendarVersion&&!calendars.some(c=>c.version===policy.calendarVersion)&&<option value={policy.calendarVersion}>Calendar v{policy.calendarVersion}</option>}</select></label><label>Publication rationale<textarea value={rationale} required maxLength={1000} disabled={task.busy} onChange={e=>setRationale(e.target.value)}/></label><button className="button primary" disabled={task.busy||!rationale.trim()||responseSeconds<60||resolutionSeconds<responseSeconds||resolutionSeconds>2592000}>Publish policy v{policy.version+1}</button></form>;
}

