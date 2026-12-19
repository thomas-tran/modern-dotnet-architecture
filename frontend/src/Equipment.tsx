import { useEffect,useRef,useState } from 'react';
import { Headphones, PackageCheck, Search } from 'lucide-react';
import { type Actor,type Api,type Equipment,type Catalogue,decisionKey,equipmentPath,retryId,useAction,time } from './api';
import { Empty,Meta,Notice,Panel,Refresh,Status,Title } from './ui';

export function EquipmentPage({actor,api}: {actor:Actor;api:Api}) {
  const [catalogue,setCatalogue]=useState<Catalogue|null>(null),[items,setItems]=useState<Equipment[]>([]),[selected,setSelected]=useState<Equipment|null>(null);
  const [model,setModel]=useState(''),[search,setSearch]=useState(''),[filter,setFilter]=useState('all');
  const pending=useRef<{fingerprint:string;id:string}|null>(null), task=useAction();
  async function refresh(id?:string) {
    const rows=await api<Equipment[]>('/equipment/requests');setItems(rows);
    if(id&&rows.some(r=>r.id===id))setSelected(await api<Equipment>(equipmentPath(id)));else setSelected(null);
  }
  useEffect(()=>{void task.run(async()=>{const data=await api<Catalogue>('/equipment/catalogue');setCatalogue(data);setModel(data.models[0]?.code??'');await refresh();});},[]);
  const filtered=items.filter(x=>(filter==='all'||x.state===filter)&&(x.modelName+' '+x.id+' '+x.owner).toLowerCase().includes(search.toLowerCase()));
  return <><Title eyebrow="Service catalogue" title="Equipment requests" description="Request a headset, review exact terms, and track delivery through receipt."><Refresh disabled={task.busy} onClick={()=>void task.run(()=>refresh(selected?.id))}/></Title><Notice {...task}/>
    {actor.isEmployee&&catalogue&&<Panel className="catalogue-card" title="Request equipment"><div className="catalogue-item"><div className="service-icon"><Headphones size={28}/></div><div><h3>Headset</h3><p className="muted">Review and delivery confirmation required.</p></div><form className="inline-form" onSubmit={e=>{e.preventDefault();void task.run(async()=>{const body={model};const row=await api<Equipment>('/equipment/requests','POST',{id:retryId(pending,body),...body});pending.current=null;setFilter('all');await refresh(row.id);},'Request submitted.');}}><label>Model<select value={model} onChange={e=>setModel(e.target.value)}>{catalogue.models.map(m=><option value={m.code} key={m.code}>{m.name}</option>)}</select></label><button className="button primary" disabled={task.busy||!model}>Submit request</button></form></div></Panel>}
    <div className="two-column"><Panel title="Requests" extra={<span className="count">{filtered.length}</span>}><div className="search-field"><Search size={16}/><input aria-label="Search equipment requests" placeholder="Search requests" value={search} onChange={e=>setSearch(e.target.value)}/></div>
      <select aria-label="Equipment state" value={filter} onChange={e=>setFilter(e.target.value)}><option value="all">All states</option><option value="pending-review">Awaiting review</option><option value="pending-dispatch">Awaiting dispatch</option><option value="dispatched">Dispatched</option><option value="received">Received</option><option value="declined">Declined</option></select>
      {filtered.length?<div className="queue-list">{filtered.map(x=><button className={'queue-item '+(selected?.id===x.id?'selected':'')} key={x.id} disabled={task.busy} aria-label={'Open equipment '+x.id} onClick={()=>void task.run(async()=>{setSelected(null);setSelected(await api<Equipment>(equipmentPath(x.id)));})}><span className="row-between"><small className="record-id">{x.id}</small><Status value={x.state}/></span><strong>{x.modelName}</strong><small>{x.owner} · revision {x.revision}</small></button>)}</div>:<Empty title="No equipment requests"/>}</Panel>
    {selected&&catalogue?<EquipmentDetail key={selected.id+':'+selected.revision+':'+selected.state} actor={actor} api={api} item={selected} catalogue={catalogue} onChange={()=>refresh(selected.id)}/>:<Panel><Empty title="Select a request">Review the requested model, approval and delivery evidence here.</Empty></Panel>}</div></>;
}

function EquipmentDetail({actor,api,item,catalogue,onChange}: {actor:Actor;api:Api;item:Equipment;catalogue:Catalogue;onChange:()=>Promise<void>}) {
  const [model,setModel]=useState(item.model),[reference,setReference]=useState('');const task=useAction();
  const owner=actor.id===item.owner, waiting=item.state==='pending-review', url=equipmentPath(item.id);
  const step=waiting?0:item.state==='pending-dispatch'?1:item.state==='dispatched'?2:item.state==='received'?3:0;
  async function mutate(route:string, body:unknown, method='POST', key?:string) {await api(url+route,method,body,key);await onChange();}
  return <Panel className="case-panel"><header className="case-head"><span className="record-id">{item.id}</span><Status value={item.state}/><h2>{item.modelName}</h2></header>
    <Meta fields={[['Requester',item.owner],['Reviewer',item.reviewer],['Revision',item.revision],['Requested',time(item.createdAt)]]}/>
    {item.state!=='declined'&&<ol className="steps">{['Requested','Approved','Dispatched','Received'].map((name,index)=><li key={name} className={index<=step?'done':''}><span>{index+1}</span>{name}</li>)}</ol>}
    <Notice {...task}/>
    {owner&&waiting&&<form className="form action-box" onSubmit={e=>{e.preventDefault();void task.run(()=>mutate('/terms',{expectedRevision:item.revision,model},'PUT'));}}><h3>Revise request</h3><label>Headset model<select value={model} onChange={e=>setModel(e.target.value)}>{catalogue.models.map(m=><option value={m.code} key={m.code}>{m.name}</option>)}</select></label><button className="button primary" disabled={task.busy||model===item.model}>Save revision</button></form>}
    {waiting&&actor.isReviewer&&actor.id===item.reviewer&&!owner&&<div className="action-box"><h3>Review requested terms</h3><p>Decide displayed revision {item.revision}. A later revision requires a new review.</p><div className="actions">{['approved','declined'].map(outcome=><button key={outcome} className={'button '+(outcome==='approved'?'primary':'danger')} disabled={task.busy} onClick={()=>void task.run(()=>mutate('/decision',{expectedRevision:item.revision,outcome},'POST',decisionKey(actor,'equipment:'+item.id+':'+item.revision+':'+outcome)))}>{outcome==='approved'?'Approve request':'Decline request'}</button>)}</div></div>}
    {actor.isOperator&&item.state==='pending-dispatch'&&<form className="form action-box" onSubmit={e=>{e.preventDefault();void task.run(()=>mutate('/dispatch',{expectedRevision:item.revision,reference:reference.trim()}));}}><h3>Record manual dispatch</h3><label>Dispatch reference<input value={reference} onChange={e=>setReference(e.target.value)} required maxLength={100}/></label><button className="button primary" disabled={task.busy||!reference.trim()}>Record dispatch</button></form>}
    {owner&&item.state==='dispatched'&&<button className="button primary" disabled={task.busy} onClick={()=>void task.run(()=>mutate('/receipt',{expectedRevision:item.revision}))}><PackageCheck size={18}/> Confirm receipt</button>}
    {(item.decision||item.dispatch)&&<div className="inset"><h3>Decision and fulfilment evidence</h3><Meta fields={[...(item.decision?[['Decision',item.decision.id],['Outcome',item.decision.outcome]] as [string,string][]:[]),...(item.dispatch?[['Dispatch task',item.dispatch.id],['Reference',item.dispatch.reference??'Pending'],['Dispatched',time(item.dispatch.dispatchedAt)],['Received',time(item.dispatch.receivedAt)]] as [string,string][]:[])]}/></div>}
  </Panel>;
}
