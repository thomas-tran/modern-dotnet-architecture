import { useEffect,useState } from 'react';
import { type Actor,type Api,label,time,useAction } from './api';
import { specialistServices } from './Operations';
import { Empty,Meta,Notice,Panel,Refresh,Title } from './ui';

export type Calendar={service:string;version:number;timeZone:string;weekdays:number[];startMinute:number;endMinute:number;holidays:string[];publisher:string;publishedAt:number;rationale:string};
const weekdays=['Sun','Mon','Tue','Wed','Thu','Fri','Sat'];
const localTime=(minutes:number)=>String(Math.floor(minutes/60)).padStart(2,'0')+':'+String(minutes%60).padStart(2,'0');
const minute=(value:string)=>{const [h,m]=value.split(':').map(Number);return h*60+m;};

export function BusinessCalendars({actor,api}:{actor:Actor;api:Api}) {
  const services=specialistServices(actor),[service,setService]=useState(services[0]??'');
  return <><Title eyebrow="Service governance" title="Business calendars" description="Define working hours, local holidays and time zones. Published versions can be assigned to new SLA policies."><label>Service<select value={service} onChange={e=>setService(e.target.value)}>{services.map(s=><option key={s} value={s}>{label(s)}</option>)}</select></label></Title>
    {service&&<CalendarPage key={service} service={service} actor={actor} api={api}/>}</>;
}
function CalendarPage({service,actor,api}:{service:string;actor:Actor;api:Api}){
  const [versions,setVersions]=useState<Calendar[]>([]),task=useAction();
  async function refresh(){setVersions(await api<Calendar[]>('/sla/calendars?service='+service));}
  useEffect(()=>{void task.run(refresh);},[]);
  return <><Notice {...task}/><Panel title="Calendar versions" extra={<Refresh disabled={task.busy} onClick={()=>void task.run(refresh)}/>}><div className="analytics-table"><table><thead><tr><th>Version</th><th>Time zone</th><th>Working days</th><th>Hours</th><th>Holidays</th><th>Published</th></tr></thead><tbody>{versions.map(v=><tr key={v.version}><td>v{v.version}</td><td>{v.timeZone}</td><td>{v.weekdays.map(d=>weekdays[d]).join(', ')}</td><td>{localTime(v.startMinute)} – {localTime(v.endMinute)}</td><td>{v.holidays.join(', ')||'None'}</td><td>{v.publisher}<small className="muted"> · {time(v.publishedAt)} · {v.rationale}</small></td></tr>)}</tbody></table></div>{!versions.length&&<Empty title="No published calendar">Elapsed-time targets are available on the SLA policies page.</Empty>}</Panel>
    {actor.isSlaManager&&<CalendarEditor key={versions[0]?.version??0} api={api} service={service} latest={versions[0]} refresh={refresh} task={task}/>}
    {versions.length>0&&<CalendarPreview key={versions[0].version} api={api} service={service} versions={versions}/>}</>;
}
function CalendarEditor({api,service,latest,refresh,task}:{api:Api;service:string;latest?:Calendar;refresh:()=>Promise<void>;task:ReturnType<typeof useAction>}){
  const [zone,setZone]=useState(latest?.timeZone??'Australia/Sydney'),[days,setDays]=useState(latest?.weekdays??[1,2,3,4,5]),[start,setStart]=useState(localTime(latest?.startMinute??540)),[end,setEnd]=useState(localTime(latest?.endMinute??1020)),[holidays,setHolidays]=useState(latest?.holidays.join('\n')??''),[rationale,setRationale]=useState('');
  return <Panel title="Publish working calendar"><form className="form" onSubmit={e=>{e.preventDefault();void task.run(async()=>{
    await api('/sla/calendars','POST',{service,expectedVersion:latest?.version??0,timeZone:zone.trim(),weekdays:days,startMinute:minute(start),endMinute:minute(end),holidays:holidays.split(/\s+/).filter(Boolean),rationale:rationale.trim()});await refresh();
  },'Calendar version published.');}}><fieldset disabled={task.busy} className="form calendar-fieldset"><label>IANA time zone<input required maxLength={100} value={zone} onChange={e=>setZone(e.target.value)}/></label><div><h3>Working weekdays</h3><div className="calendar-days">{weekdays.map((day,index)=><label key={day}><input type="checkbox" checked={days.includes(index)} onChange={e=>setDays(current=>e.target.checked?[...current,index]:current.filter(d=>d!==index))}/>{day}</label>)}</div></div><div className="form-grid"><label>Opening time<input required type="time" value={start} onChange={e=>setStart(e.target.value)}/></label><label>Closing time (HH:MM)<input required pattern="([01][0-9]|2[0-3]):[0-5][0-9]|24:00" value={end} onChange={e=>setEnd(e.target.value)}/></label></div><label>Holiday dates (YYYY-MM-DD, one per line)<textarea rows={4} value={holidays} onChange={e=>setHolidays(e.target.value)}/></label><label>Publication rationale<textarea required maxLength={1000} value={rationale} onChange={e=>setRationale(e.target.value)}/></label><button className="button primary" disabled={!days.length||minute(end)<=minute(start)||!rationale.trim()}>Publish calendar v{(latest?.version??0)+1}</button></fieldset></form></Panel>;
}
function CalendarPreview({api,service,versions}:{api:Api;service:string;versions:Calendar[]}){
  const [version,setVersion]=useState(versions[0].version),[opened,setOpened]=useState(new Date().toISOString().slice(0,16)),[minutes,setMinutes]=useState(60),[result,setResult]=useState<{deadline:number;timeZone:string;version:number}|null>(null),task=useAction();
  return <Panel title="Preview a deadline"><Notice {...task}/><form className="form" onSubmit={e=>{e.preventDefault();void task.run(async()=>setResult(await api('/sla/calendars/preview?service='+service+'&version='+version+'&openedAt='+Math.floor(new Date(opened+'Z').getTime()/1000)+'&workingSeconds='+Math.round(minutes*60))));}}><div className="form-grid"><label>Calendar version<select value={version} onChange={e=>{setVersion(Number(e.target.value));setResult(null);}}>{versions.map(v=><option key={v.version} value={v.version}>v{v.version} · {v.timeZone}</option>)}</select></label><label>Opened at (UTC)<input required type="datetime-local" value={opened} onChange={e=>{setOpened(e.target.value);setResult(null);}}/></label><label>Working duration (minutes)<input required type="number" min={1} max={43200} value={minutes} onChange={e=>{setMinutes(Number(e.target.value));setResult(null);}}/></label></div><button className="button secondary" disabled={task.busy}>Calculate deadline</button></form>{result&&<div className="inset"><Meta fields={[[ "Deadline (UTC)",new Date(result.deadline*1000).toISOString() ],["Local deadline",new Date(result.deadline*1000).toLocaleString(undefined,{timeZone:result.timeZone,dateStyle:'medium',timeStyle:'short'})],["Calendar",result.timeZone+' · v'+result.version]]}/></div>}</Panel>;
}
