import { expect,test,type APIRequestContext,type Page } from '@playwright/test';
import { randomUUID } from 'node:crypto';
const unique=(s:string)=>s+'-'+randomUUID().slice(0,8);
async function call(request:APIRequestContext,actor:string,method:string,route:string,data?:unknown,status=200){
  const response=await request.fetch('/api'+route,{method,headers:{'X-Demo-Actor':actor},data});
  expect(response.status(),method+' '+route+' '+actor+' '+await response.text()).toBe(status);
  return response.json();
}
async function account(page:Page,id:string){await page.goto('/workspace/index.html');await page.getByLabel('Demo account').selectOption(id);await expect(page.getByLabel('Demo account')).toHaveValue(id);}
async function nav(page:Page,name:string){await page.getByRole('navigation').getByRole('link',{name,exact:true}).click();}
const unix=(iso:string)=>Date.parse(iso)/1000;

test('business calendars preserve SLA assignments and handle holidays, weekends and DST',async({page,request})=>{
  const manager='network-sla-manager';
  await account(page,manager);await nav(page,'Business calendars');
  await page.getByLabel('Holiday dates (YYYY-MM-DD, one per line)').fill('2026-12-25');
  await page.getByLabel('Publication rationale').fill('Sydney staffed business hours');
  await page.getByRole('button',{name:'Publish calendar v1'}).click();
  await expect(page.getByRole('button',{name:'Publish calendar v2'})).toBeVisible();
  const preview=async(service:string,version:number,openedAt:number,workingSeconds:number,actor=manager)=>call(request,actor,'GET','/sla/calendars/preview?service='+service+'&version='+version+'&openedAt='+openedAt+'&workingSeconds='+workingSeconds);
  expect((await preview('vpn',1,unix('2026-12-24T23:00:00Z'),3600)).deadline).toBe(unix('2026-12-27T23:00:00Z'));
  expect((await preview('vpn',1,unix('2026-12-24T05:30:00Z'),3600)).deadline).toBe(unix('2026-12-27T22:30:00Z'));
  await call(request,'payroll-analyst','GET','/sla/calendars?service=vpn',undefined,403);
  const calendar={service:'payroll',expectedVersion:0,timeZone:'America/New_York',weekdays:[0],startMinute:60,endMinute:300,holidays:[],rationale:'Sunday maintenance shift'};
  await call(request,'maya','POST','/sla/calendars',calendar,403);await call(request,'payroll-sla-manager','POST','/sla/calendars',calendar,201);
  expect((await preview('payroll',1,unix('2026-03-08T06:00:00Z'),7200,'payroll-sla-manager')).deadline).toBe(unix('2026-03-08T08:00:00Z'));
  expect((await preview('payroll',1,unix('2026-11-01T05:00:00Z'),7200,'payroll-sla-manager')).deadline).toBe(unix('2026-11-01T07:00:00Z'));
  await nav(page,'SLA policies');await page.getByLabel('Policy priority').selectOption('p2');await page.getByLabel('Clock basis').selectOption('1');
  await page.getByLabel('Response target (minutes)').fill('60');await page.getByLabel('Resolution target (minutes)').fill('120');await page.getByLabel('Publication rationale').fill('Business hours for P2');
  await page.getByRole('button',{name:'Publish policy v1'}).click();await expect(page.getByRole('button',{name:'Publish policy v2'})).toBeVisible();
  const incident=await call(request,'maya','POST','/desk/incidents',{id:unique('calendar'),service:'vpn',impact:'multiple',symptoms:'Calendar exercise'},201);
  const assigned=await call(request,'maya','GET','/sla/incidents/'+incident.id);
  expect(assigned.calendarVersion).toBe(1);
  expect(assigned.responseDue).toBe((await preview('vpn',1,incident.openedAt,3600)).deadline);
  expect(assigned.resolutionDue).toBe((await preview('vpn',1,incident.openedAt,7200)).deadline);
  await call(request,manager,'POST','/sla/calendars',{...calendar,service:'vpn',timeZone:'Australia/Sydney',expectedVersion:1,weekdays:[1,2,3,4,5]},201);
  expect(await call(request,'maya','GET','/sla/incidents/'+incident.id)).toEqual(assigned);
  await nav(page,'Business calendars');await expect(page.getByRole('button',{name:'Publish calendar v3'})).toBeVisible();
  await page.screenshot({path:'test-results/business-calendars.png',fullPage:true});
});

test('workload event replay, critical acknowledgement, independent approval and verified remediation',async({page,request})=>{
  const target=unique('remediation-gateway'),operator='network-remediation-operator',reviewer='network-remediation-reviewer';
  await call(request,operator,'POST','/cmdb/items',{id:target,service:'vpn',name:'Managed VPN target',kind:'infrastructure',criticality:'high'},201);
  const event={eventId:unique('alert'),service:'vpn',targetId:target,severity:'critical',summary:'VPN gateway failed health probe'};
  await call(request,'maya','POST','/integrations/monitoring/events',event,403);
  await call(request,'payroll-monitor','POST','/integrations/monitoring/events',event,403);
  const received=await call(request,'vpn-monitor','POST','/integrations/monitoring/events',event,201);
  expect(await call(request,'vpn-monitor','POST','/integrations/monitoring/events',event)).toEqual(received);
  await call(request,'vpn-monitor','POST','/integrations/monitoring/events',{...event,summary:'Altered'},409);
  const incident=received.incidentId,route='/integrations/remediations';
  await call(request,operator,'POST','/desk/incidents/'+incident+'/actions',{expectedRevision:1,action:'triage',note:'Confirmed monitoring incident'});
  let a=await call(request,operator,'GET',route+'/assessment/'+incident);expect(a.ready).toBe(false);
  await call(request,'network-on-call','POST','/desk/incidents/'+incident+'/actions',{expectedRevision:2,action:'acknowledge-alert'});
  a=await call(request,operator,'GET',route+'/assessment/'+incident);expect(a.ready).toBe(true);
  await call(request,'payroll-analyst','GET',route+'/assessment/'+incident,undefined,404);
  await account(page,operator);await nav(page,'Integrations & remediation');
  await page.getByRole('button',{name:new RegExp(event.summary)}).click();
  await page.getByLabel('Remediation rationale').fill('Restart approved gateway after investigation.');
  await page.getByRole('button',{name:'Request remediation'}).click();
  await expect(page.getByRole('heading',{name:'Operation detail'})).toBeVisible();
  const runs=await call(request,operator,'GET',route+'?service=vpn'),run=runs.find((r:any)=>r.incidentId===incident);
  expect(run.state).toBe('pending-review');
  const approval={expectedRevision:run.revision,action:'approve',note:'Reviewed target and impact'};
  await call(request,operator,'POST',route+'/'+run.id+'/actions',approval,403);
  await call(request,'payroll-remediation-reviewer','GET',route+'/'+run.id,undefined,404);
  await call(request,'other-network-analyst','GET',route+'/'+run.id,undefined,404);
  await account(page,reviewer);await nav(page,'Integrations & remediation');
  await page.getByRole('button',{name:new RegExp(run.id)}).click();
  await expect(page.getByRole('heading',{name:'Approved-scope dependency impact'})).toBeVisible();
  await page.getByLabel('Review or reconciliation note').fill('Independent CMDB and incident review');
  await page.getByRole('button',{name:'Approve remediation'}).click();
  await expect.poll(async()=>{const d=await call(request,reviewer,'GET',route+'/'+run.id);return d.item.state;},{timeout:15000}).toBe('completed');
  const result=await call(request,reviewer,'GET',route+'/'+run.id);
  expect(result.dispatchSealed).toBe(true);expect(result.item.attempts).toBe(1);expect(result.item.providerReference).toBe('sim-'+run.operation);expect(result.item.verifiedAt).toBeTruthy();
  const closed=await call(request,operator,'GET','/desk/incidents/'+incident);
  expect(closed.incident.state).toBe('verified');expect(closed.activity.filter((v:any)=>v.action==='remediation-verified')).toHaveLength(1);
  await expect(page.getByText('Provider reported healthy service for the approved operation.',{exact:true}).first()).toBeVisible({timeout:10000});
  await expect(page.getByText('Status lookup only',{exact:true})).toBeVisible();
  await page.evaluate(()=>window.scrollTo(0,0));await page.screenshot({path:'test-results/remediation-workspace.png',fullPage:true});
  await page.setViewportSize({width:390,height:844});
  expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBeTruthy();
});

test('payroll remediation rejects stale assessment, duplicate active target and employee incident remediation',async({request})=>{
  const service='payroll',operator='payroll-remediation-operator',reviewer='payroll-remediation-reviewer',target=unique('payroll-worker'),route='/integrations/remediations';
  await call(request,operator,'POST','/cmdb/items',{id:target,service,name:'Payroll worker',kind:'infrastructure',criticality:'medium'},201);
  const inbound={service,targetId:target,severity:'degraded',eventId:unique('payroll-alert'),summary:'Payroll worker health probe degraded'};
  const first=await call(request,'payroll-monitor','POST','/integrations/monitoring/events',inbound,201);
  const second=await call(request,'payroll-monitor','POST','/integrations/monitoring/events',{...inbound,eventId:unique('payroll-alert')},201);
  for(const receipt of [first,second])await call(request,operator,'POST','/desk/incidents/'+receipt.incidentId+'/actions',{expectedRevision:1,action:'triage',note:'Probe evidence verified.'});
  const build=async(incidentId:string)=>{const a=await call(request,operator,'GET',route+'/assessment/'+incidentId);return {id:unique('run'),incidentId,incidentRevision:a.incident.revision,targetRevision:a.target.revision,graphFingerprint:a.impact.fingerprint,rationale:'Recycle approved payroll worker.'};};
  const pending=await call(request,operator,'POST',route,await build(first.incidentId),201);
  await call(request,operator,'POST',route,await build(second.incidentId),409);
  await call(request,operator,'PUT','/cmdb/items/'+target,{expectedRevision:1,name:'Payroll worker updated',criticality:'high',state:'active'});
  await call(request,reviewer,'POST',route+'/'+pending.id+'/actions',{expectedRevision:1,action:'approve',note:'Stale assessment'},409);
  await call(request,operator,'POST',route+'/'+pending.id+'/actions',{expectedRevision:1,action:'cancel',note:'Reassess changed configuration'});
  const fresh=await call(request,operator,'POST',route,await build(first.incidentId),201);
  expect(fresh.recipe).toBe('recycle-payroll-worker');
  await call(request,reviewer,'POST',route+'/'+fresh.id+'/actions',{expectedRevision:1,action:'approve',note:'Fresh evidence reviewed'});
  await expect.poll(async()=> (await call(request,reviewer,'GET',route+'/'+fresh.id)).item.state,{timeout:15000}).toBe('completed');
  const employee=await call(request,'maya','POST','/desk/incidents',{id:unique('employee-payroll'),service,impact:'multiple',symptoms:'Employee payroll issue'},201);
  await call(request,'desk-analyst','POST','/desk/incidents/'+employee.id+'/actions',{expectedRevision:1,action:'handoff',queue:'payroll-support',note:'Payroll triage'});
  await call(request,operator,'GET',route+'/assessment/'+employee.id,undefined,404);
});
