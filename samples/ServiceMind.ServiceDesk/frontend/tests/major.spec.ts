import { expect,test,type APIRequestContext,type Page } from '@playwright/test';
import { randomUUID } from 'node:crypto';

const unique=(prefix:string)=>prefix+'-'+randomUUID().slice(0,8);
const commander='network-commander',reviewer='network-recovery-reviewer';
async function call(request:APIRequestContext,actor:string,method:string,route:string,data?:unknown,status=200){
  const response=await request.fetch('/api'+route,{method,headers:{'X-Demo-Actor':actor},data});
  expect(response.status(),`${method} ${route} ${actor}: ${await response.text()}`).toBe(status);
  return response.json();
}
async function account(page:Page,actor:string){await page.goto('/workspace/index.html');await page.getByLabel('Demo account').selectOption(actor);await expect(page.getByLabel('Demo account')).toHaveValue(actor);}
async function nav(page:Page,name:string){const link=page.getByRole('navigation').getByRole('link',{name,exact:true});const href=await link.getAttribute('href');await link.click();await expect(page.locator('nav a[aria-current="page"]')).toHaveAttribute('href',href!);}
async function incident(request:APIRequestContext,owner:string,service:string,impact:string,symptoms:string){
  const id=unique('major-incident');await call(request,owner,'POST','/desk/incidents',{id,service,impact,symptoms},201);
  return call(request,'desk-analyst','POST',`/desk/incidents/${id}/actions`,{expectedRevision:1,action:'handoff',queue:service==='vpn'?'network-support':'payroll-support',note:'Specialist investigation.'});
}
async function openMajor(page:Page,id:string){await page.getByRole('button',{name:'Open major '+id,exact:true}).click();await expect(page.locator('.case-head .record-id')).toHaveText(id);}
async function openRun(page:Page,id:string){await page.getByRole('button',{name:'Open recovery '+id,exact:true}).click();await expect(page.locator('.case-head .record-id')).toHaveText(id);}

test('major incident communication, cited diagnosis, independent recovery approval and all-requester verification',async({request,page,context})=>{
  const first=await incident(request,'maya','vpn','organisation',unique('Tunnel authentication key outage'));
  const second=await incident(request,'daniel','vpn','multiple',unique('Tunnel authentication key failure'));
  const title=unique('VPN tunnel authentication key outage'),article=unique('major-guide');
  await call(request,'oliver','POST','/knowledge/articles',{id:article,expectedRevision:0,service:'vpn',audience:'operator',title:'Tunnel authentication key diagnosis',guidance:'Confirm authentication key rotation and test the approved secondary connection.'},201);
  await call(request,'oliver','POST',`/knowledge/articles/${article}/revisions/1/publication`);
  await account(page,commander);await nav(page,'Major incidents');await page.getByRole('button',{name:'Declare major incident'}).click();
  await page.getByLabel('Major incident title').fill(title);await page.getByRole('checkbox',{name:new RegExp(first.symptoms)}).check();await page.getByRole('checkbox',{name:new RegExp(second.symptoms)}).check();
  await page.getByRole('button',{name:'Declare incident (2)'}).click();await expect(page.locator('.case-head h2')).toHaveText(title);
  const id=await page.locator('.case-head .record-id').innerText(),url='/major-incidents/'+id;
  await page.getByLabel('Private coordination note').fill('PRIVATE-MAJOR-EVIDENCE');await page.getByRole('button',{name:'Record note'}).click();await expect(page.getByText('PRIVATE-MAJOR-EVIDENCE',{exact:true})).toBeVisible();
  await page.getByLabel('Requester-visible update').fill('VPN service is disrupted. The support team is investigating.');await page.getByRole('button',{name:'Publish service update'}).click();
  await expect(page.getByText('VPN service is disrupted. The support team is investigating.',{exact:true})).toBeVisible();
  const employee=await context.newPage();await account(employee,'maya');await nav(employee,'Service updates');
  await expect(employee.getByText('VPN service is disrupted. The support team is investigating.',{exact:true})).toBeVisible();await expect(employee.getByText('PRIVATE-MAJOR-EVIDENCE',{exact:true})).toHaveCount(0);
  await call(request,'maya','GET',url,undefined,403);await call(request,'payroll-commander','GET',url,undefined,404);await call(request,'other-network-analyst','GET',url,undefined,404);
  await page.getByLabel('Verified diagnosis').fill('Authentication key rotation confirmed in tunnel logs.');await page.getByLabel('Requester recovery guidance').fill('Reconnect through the approved secondary gateway.');await expect(page.getByRole('button',{name:'Request recovery approval'})).toBeDisabled();
  await call(request,'network-on-call','POST',`/desk/incidents/${first.id}/actions`,{expectedRevision:first.revision,action:'acknowledge-alert'});
  await page.getByRole('button',{name:'Refresh',exact:true}).click();await expect(page.getByText(/On-call acknowledged/)).toBeVisible();
  await page.getByRole('button',{name:'Find diagnostic evidence'}).click();await expect(page.getByRole('button',{name:'Tunnel authentication key diagnosis · r1'})).toBeVisible();
  await page.getByRole('button',{name:'Tunnel authentication key diagnosis · r1'}).click();await expect(page.getByText(/Published.*Internal support/)).toBeVisible();
  await page.getByRole('checkbox',{name:'Include reviewed article revision'}).check();await page.getByRole('button',{name:'Request recovery approval'}).click();
  await expect(page.getByText('Awaiting review',{exact:true})).toBeVisible();
  let major=await call(request,commander,'GET',url);const stale=major.workflows.find((r:any)=>r.state==='pending-review');
  await call(request,'oliver','DELETE',`/knowledge/articles/${article}/revisions/1/publication`);
  await call(request,reviewer,'POST',`/recovery-workflows/${stale.id}/actions`,{expectedRevision:1,action:'approve',note:'Stale article.'},409);
  await call(request,reviewer,'POST',`/recovery-workflows/${stale.id}/actions`,{expectedRevision:1,action:'decline',note:'Article withdrawn.'});
  await page.getByRole('button',{name:'Refresh',exact:true}).click();await page.getByRole('button',{name:'Recheck diagnosis'}).click();await expect(page.getByText(/No active knowledge matches/)).toBeVisible();
  await page.getByLabel('Verified diagnosis').fill('Authentication key and secondary gateway verified manually.');await page.getByLabel('Requester recovery guidance').fill('Reconnect through the approved secondary gateway.');await page.getByRole('button',{name:'Request recovery approval'}).click();await expect(page.getByText('Awaiting review',{exact:true})).toBeVisible();
  major=await call(request,commander,'GET',url);const run=major.workflows.find((r:any)=>r.state==='pending-review'),runUrl='/recovery-workflows/'+run.id;
  await call(request,commander,'POST',runUrl+'/actions',{expectedRevision:1,action:'approve',note:'Self approval'},403);
  await call(request,'network-change-reviewer','POST',runUrl+'/actions',{expectedRevision:1,action:'approve',note:'Wrong reviewer role'},403);
  await call(request,'payroll-recovery-reviewer','GET',runUrl,undefined,404);await call(request,'assistant','GET',runUrl,undefined,403);
  const reviewPage=await context.newPage();await account(reviewPage,reviewer);await nav(reviewPage,'Recovery workflows');await openRun(reviewPage,run.id);
  await reviewPage.getByLabel('Review or cancellation evidence').fill('Verified incident revisions, evidence and safe requester guidance.');await reviewPage.getByRole('button',{name:'Approve recovery'}).click();
  await expect(reviewPage.locator('.case-head .badge')).toHaveText('Awaiting confirmation',{timeout:15000});
  await expect(page.locator('.case-head .badge')).toHaveText('Monitoring',{timeout:15000});
  await page.getByLabel('Requester-visible update').fill('VPN access is recovering. Please reconnect and confirm.');await page.getByRole('button',{name:'Publish service update'}).click();
  const mayaView=await call(request,'maya','GET',`/desk/incidents/${first.id}`);const danielView=await call(request,'daniel','GET',`/desk/incidents/${second.id}`);
  expect(mayaView.incident.state).toBe('awaiting-confirmation');expect(danielView.incident.state).toBe('awaiting-confirmation');
  await nav(employee,'My incidents');await employee.getByRole('button',{name:'Open incident '+first.id,exact:true}).click();await employee.getByRole('button',{name:'Confirm recovery'}).click();await expect(employee.locator('.case-head').getByText('Recovery confirmed',{exact:true})).toBeVisible();
  const interim=await call(request,reviewer,'GET',runUrl);expect(interim.run.state).toBe('awaiting-confirmation');
  await call(request,'daniel','POST',`/desk/incidents/${second.id}/actions`,{expectedRevision:danielView.incident.revision,action:'verify'});
  await expect(reviewPage.locator('.case-head .badge')).toHaveText('Completed',{timeout:15000});await expect(page.locator('.case-head .badge')).toHaveText('Recovered',{timeout:15000});
  await reviewPage.evaluate(()=>window.scrollTo(0,0));await reviewPage.screenshot({path:'test-results/recovery-workspace.png',fullPage:true});
  await page.getByLabel('Requester-visible update').fill('VPN service recovery has been confirmed.');await page.getByRole('button',{name:'Publish service update'}).click();
  await page.getByLabel('Post-incident review').fill('Authentication key rotation caused the outage. Both requesters verified restoration. Introduce key lifecycle monitoring.');
  await page.getByRole('button',{name:'Close major incident'}).click();await expect(page.locator('.case-head .badge')).toHaveText('Closed');
  await page.evaluate(()=>window.scrollTo(0,0));await page.screenshot({path:'test-results/major-incident-workspace.png',fullPage:true});
  const final=await call(request,commander,'GET',`/desk/incidents/${first.id}`);expect(final.activity.filter((a:any)=>a.actor==='workflow:'+run.id)).toHaveLength(1);
  await nav(employee,'Service updates');await expect(employee.getByText('VPN service recovery has been confirmed.',{exact:true})).toBeVisible();
  await expect(employee.getByText('Authentication key rotation caused the outage.',{exact:false})).toHaveCount(0);
});

test('payroll recovery rejects stale target revisions, duplicate active runs, and unapproved or cancelled work',async({request})=>{
  const p=await incident(request,'maya','payroll','organisation',unique('Payroll processing outage'));
  await call(request,'payroll-on-call','POST',`/desk/incidents/${p.id}/actions`,{expectedRevision:p.revision,action:'acknowledge-alert'});
  const current=await call(request,'payroll-commander','GET',`/desk/incidents/${p.id}`);
  const id=unique('major-payroll'),url='/major-incidents/'+id,actor='payroll-commander',approver='payroll-recovery-reviewer';
  await call(request,actor,'POST','/major-incidents',{id,service:'payroll',title:'Payroll processing outage',incidents:[{id:p.id,revision:current.incident.revision}]},201);
  const runId=unique('recovery'),body={id:runId,majorId:id,expectedRevision:1,diagnosis:'Payroll backend verified recovered.',guidance:'Retry the payroll submission.',targets:[{id:p.id,revision:current.incident.revision}]};
  await call(request,actor,'POST','/recovery-workflows',{...body,targets:[{id:p.id,revision:1}]},409);
  await call(request,actor,'POST','/recovery-workflows',body,201);
  await call(request,actor,'POST','/recovery-workflows',body,200);
  await call(request,actor,'POST','/recovery-workflows',{...body,id:unique('duplicate')},409);
  await call(request,actor,'POST',url+'/actions',{expectedRevision:1,action:'publish',status:'resolved',note:'Too early'},409);
  await call(request,'payroll-analyst','POST',`/desk/incidents/${p.id}/actions`,{expectedRevision:current.incident.revision,action:'triage',note:'New diagnostic observation.'});
  await call(request,approver,'POST',`/recovery-workflows/${runId}/actions`,{expectedRevision:1,action:'approve',note:'Stale target'},409);
  await call(request,actor,'POST',`/recovery-workflows/${runId}/actions`,{expectedRevision:1,action:'cancel',note:'Revision changed.'});
  const final=await call(request,actor,'GET',`/desk/incidents/${p.id}`);expect(final.incident.state).toBe('open');expect(final.activity.some((a:any)=>a.actor.startsWith('workflow:'))).toBe(false);
});

test('major incident, recovery queue and service updates fit mobile navigation',async({page})=>{
  await page.setViewportSize({width:390,height:844});await account(page,commander);
  for(const name of ['Major incidents','Recovery workflows','Service updates']){
    await page.getByRole('button',{name:'Open menu'}).click();await nav(page,name);
    await expect(page.getByRole('heading',{name,level:1})).toBeVisible();
    if(name==='Major incidents')await page.getByRole('button',{name:'Declare major incident',exact:true}).click();
    expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBeTruthy();
  }
});
