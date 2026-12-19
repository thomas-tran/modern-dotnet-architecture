import { DatabaseSync } from 'node:sqlite';
import { existsSync } from 'node:fs';
import { basename, resolve } from 'node:path';

const filename=resolve(process.argv[2]??'');
if(basename(filename)!=='application.db'||!existsSync(filename))throw new Error('Supply a freshly initialized local demo application.db.');
const db=new DatabaseSync(filename);
try {
  if(db.prepare('SELECT COUNT(*) AS count FROM desk_incidents').get().count!==0||db.prepare('SELECT COUNT(*) AS count FROM sla_policy_versions').get().count!==0)
    throw new Error('The synthetic analytics fixture requires an empty demo incident and policy history.');
  const incident=db.prepare(`INSERT INTO desk_incidents(tenant,id,owner_id,service,symptoms,impact,priority,queue,state,revision,opened_at,response_due,responded_at,public_resolution,verified_at)
    VALUES (?,?,?,?,?,?,?,?,?,?,?,?,?,?,?)`);
  const assignment=db.prepare('INSERT INTO incident_sla VALUES (?,?,?,?,?,?)');
  const activity=db.prepare('INSERT INTO desk_incident_activity VALUES (?,?,?,?,?,?,?)');
  const alert=db.prepare('INSERT INTO desk_on_call_alerts VALUES (?,?,?,?,?,?)');
  const tenant='inventory',now=Math.floor(Date.now()/1000),training=1200,holdout=120,active=24;
  const policies=[{priority:'p1',impact:'organisation',response:900,resolution:14400},{priority:'p2',impact:'multiple',response:14400,resolution:86400},{priority:'p3',impact:'individual',response:86400,resolution:259200}];
  const symptoms={vpn:['Remote access connection interrupted','VPN authentication timeout','Remote network connection unstable'],payroll:['Payroll submission unavailable','Payroll processing delay','Payroll portal access issue']};
  db.exec('PRAGMA foreign_keys=ON; BEGIN IMMEDIATE;');
  try {
    for(let index=0;index<training+holdout+active;index++){
      const service=index%2===0?'vpn':'payroll',queue=service==='vpn'?'network-support':'payroll-support',policy=policies[Math.floor(index/2)%3];
      const recent=index>=training+holdout,history=index<training,open=recent||(history&&index%37===0);
      const opened=now-(history?(21+index%29)*86400:recent?(1200+(index%5)*600):5*86400);
      const seed=(index*73+Math.floor(index/6)*19)%100,late=seed<(service==='vpn'?25:75);
      const elapsed=Math.floor(policy.resolution*(late?1.1+(seed%20)/100:0.35+(seed%50)/100));
      const responseDelay=Math.floor(policy.response*(seed%9===0?1.1:0.5));
      const responded=recent&&seed%2===0?null:opened+Math.min(responseDelay,now-opened-60);
      const verified=open?null:opened+elapsed,id=`analytics-sample-${String(index+1).padStart(4,'0')}`;
      const owner=recent?(index%2===0?'maya':'daniel'):'analytics-synthetic-owner';
      const resolution='The requester confirmed that the tested service path recovered.';
      const historyRows=[[owner,'reported','Synthetic incident recorded.',opened],['desk-analyst','handoff','Assigned to the specialist queue.',opened+60]];
      const responder=service==='vpn'?'network-on-call':'payroll-on-call',ack=policy.priority==='p1'&&responded!==null?responded-1:null;
      if(ack!==null)historyRows.push([responder,'acknowledge-alert','Critical alert acknowledged.',ack]);
      if(responded!==null)historyRows.push([service==='vpn'?'network-analyst':'payroll-analyst','triage','Synthetic first response recorded.',responded]);
      if(verified!==null)historyRows.push([service==='vpn'?'network-analyst':'payroll-analyst','propose-fix',resolution,verified-1],[owner,'verify','Requester confirmed recovery.',verified]);
      incident.run(tenant,id,owner,service,`${symptoms[service][Math.floor(index/6)%3]} (synthetic fixture)`,policy.impact,policy.priority,queue,open?'open':'verified',historyRows.length,
        opened,opened+policy.response,responded,verified===null?null:resolution,verified);
      assignment.run(tenant,id,policy.priority,0,opened+policy.response,opened+policy.resolution);
      historyRows.forEach(([actor,action,detail,at],position)=>activity.run(tenant,id,position+1,actor,action,detail,at));
      if(policy.priority==='p1')alert.run(tenant,id,responder,opened,ack,ack===null?null:responder);
    }
    db.exec('COMMIT');
  }catch(error){db.exec('ROLLBACK');throw error;}
  console.log(JSON.stringify({synthetic:true,training,holdout,recentActive:active,total:training+holdout+active}));
}finally{db.close();}
