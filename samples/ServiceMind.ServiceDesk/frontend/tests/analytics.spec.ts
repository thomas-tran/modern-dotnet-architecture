import { expect,test,type APIRequestContext,type Page } from '@playwright/test';
import { randomUUID } from 'node:crypto';
const unique=(prefix:string)=>prefix+'-'+randomUUID().slice(0,8);

async function call(request:APIRequestContext,actor:string,method:string,route:string,data?:unknown,status=200){
  const response=await request.fetch('/api'+route,{method,headers:{'X-Demo-Actor':actor},data});
  expect(response.status(),`${method} ${route} ${actor}: ${await response.text()}`).toBe(status);
  return response.json();
}
async function account(page:Page,actor:string){await page.goto('/workspace/index.html');await page.getByLabel('Demo account').selectOption(actor);await expect(page.getByLabel('Demo account')).toHaveValue(actor);}
async function nav(page:Page,name:string){const link=page.getByRole('navigation').getByRole('link',{name,exact:true});const href=await link.getAttribute('href');await link.click();await expect(page.locator('nav a[aria-current="page"]')).toHaveAttribute('href',href!);}
async function report(request:APIRequestContext,owner:string,service:string,impact:string){
  const id=unique('sla');return call(request,owner,'POST','/desk/incidents',{id,service,impact,symptoms:unique('Service level exercise')},201);
}

test('SLA manager publishes versioned policy, existing targets survive changes and dashboards enforce role scope',async({page,request,context})=>{
  const prior=await report(request,'maya','vpn','organisation');
  const before=await call(request,'maya','GET',`/sla/incidents/${prior.id}`);expect(before.policyVersion).toBe(0);expect(before.responseDue-prior.openedAt).toBe(900);
  const manager='network-sla-manager';await account(page,manager);await nav(page,'SLA policies');
  await expect(page.getByRole('heading',{name:'Current service targets'})).toBeVisible();
  await page.getByLabel('Response target (minutes)').fill('2');await page.getByLabel('Resolution target (minutes)').fill('60');await page.getByLabel('Publication rationale').fill('Controlled service-level agreement for newly opened critical VPN incidents.');
  await page.getByRole('button',{name:'Publish policy v1'}).click();await expect(page.getByRole('button',{name:'Publish policy v2'})).toBeVisible();
  await expect(page.getByText('Controlled service-level agreement for newly opened critical VPN incidents.',{exact:true})).toBeVisible();
  const policy={service:'vpn',priority:'p1',expectedVersion:0,responseSeconds:120,resolutionSeconds:3600,rationale:'Duplicate or unauthorized publication'};
  await call(request,manager,'POST','/sla/policies',policy,409);await call(request,'network-analyst','POST','/sla/policies',policy,403);await call(request,'payroll-sla-manager','POST','/sla/policies',policy,403);
  const current=await report(request,'daniel','vpn','organisation'),after=await call(request,'daniel','GET',`/sla/incidents/${current.id}`);
  expect(after.policyVersion).toBe(1);expect(after.responseDue-current.openedAt).toBe(120);expect(after.resolutionDue-current.openedAt).toBe(3600);
  expect(await call(request,'maya','GET',`/sla/incidents/${prior.id}`)).toEqual(before);
  const escalated=await report(request,'maya','vpn','individual');const base=await call(request,'maya','GET',`/sla/incidents/${escalated.id}`);
  await call(request,'desk-analyst','POST',`/desk/incidents/${escalated.id}/actions`,{expectedRevision:1,action:'handoff',queue:'network-support',note:'Escalation investigation.'});
  await call(request,'network-analyst','POST',`/desk/incidents/${escalated.id}/actions`,{expectedRevision:2,action:'escalate',note:'Impact expanded.'});
  expect(await call(request,'network-analyst','GET',`/sla/incidents/${escalated.id}`)).toEqual(base);expect(base.originalPriority).toBe('p3');
  await call(request,'desk-analyst','GET',`/sla/incidents/${escalated.id}`,undefined,404);
  await call(request,'payroll-analyst','GET',`/sla/incidents/${escalated.id}`,undefined,404);
  const executive=await context.newPage();await account(executive,'executive-analytics');await expect(executive.getByRole('heading',{name:'Enterprise analytics'})).toBeVisible();
  await expect(executive.getByRole('heading',{name:'Service and queue performance'})).toBeVisible();await expect(executive.getByRole('heading',{name:'Predictive recovery insights'})).toBeVisible();
  const tenant=await call(request,'executive-analytics','GET','/analytics/dashboard?scope=enterprise&days=30');expect(tenant.summary.total).toBe(3);
  const isolated=await call(request,'other-analytics','GET','/analytics/dashboard?scope=enterprise&days=30');expect(isolated.summary.total).toBe(0);
  await call(request,'executive-analytics','GET',`/desk/incidents/${prior.id}`,undefined,404);
  await call(request,'maya','GET','/analytics/dashboard?scope=enterprise&days=30',undefined,403);
  await call(request,'network-analyst','GET','/analytics/dashboard?scope=enterprise&days=30',undefined,403);
  const queue=await call(request,'network-analyst','GET','/analytics/dashboard?scope=queue&days=30');expect(queue.summary.total).toBe(1);expect(queue.groups.every((g:any)=>g.queue==='network-support')).toBe(true);
  await call(request,'payroll-analyst','GET','/analytics/dashboard?scope=queue&service=vpn&days=30',undefined,403);
  const own=await call(request,'maya','GET','/analytics/dashboard?scope=mine&days=30');expect(own.summary.total).toBe(2);expect(own.operations).toHaveLength(0);
  await call(request,'maya','GET','/analytics/predictions?scope=mine&days=30',undefined,403);
  const insights=await call(request,'executive-analytics','GET','/analytics/predictions?scope=enterprise&days=30');expect(insights.scored).toBe(0);expect(insights.abstained).toBe(3);expect(insights.watchlist).toHaveLength(0);expect(insights.evaluation.brierScore).toBeNull();
  await expect(executive.getByText('Insufficient evidence',{exact:true})).toBeVisible();
  await executive.evaluate(()=>window.scrollTo(0,0));await executive.screenshot({path:'test-results/analytics-workspace.png',fullPage:true});
  await nav(page,'Queue analytics');await expect(page.getByRole('heading',{name:'Queue analytics'})).toBeVisible();await expect(page.getByRole('heading',{name:'Predictive recovery insights'})).toBeVisible();
  await account(page,'maya');await nav(page,'My service levels');await expect(page.getByRole('heading',{name:'My service levels'})).toBeVisible();await expect(page.getByRole('heading',{name:'Service and queue performance'})).toBeVisible();await expect(page.getByRole('heading',{name:'Predictive recovery insights'})).toHaveCount(0);
  await nav(page,'My incidents');await page.getByRole('button',{name:'Open incident '+prior.id,exact:true}).click();await expect(page.getByRole('heading',{name:'Service level targets'})).toBeVisible();await expect(page.getByText('P1 · v0',{exact:true})).toBeVisible();
});

test('analytics and SLA governance adapt to the mobile workspace',async({page})=>{
  await page.setViewportSize({width:390,height:844});await account(page,'network-sla-manager');
  for(const name of ['Queue analytics','SLA policies']){
    await page.getByRole('button',{name:'Open menu'}).click();await nav(page,name);
    await expect(page.getByRole('heading',{name,level:1})).toBeVisible();
    await expect(page.getByRole('heading',{name:name==='Queue analytics'?'Service and queue performance':'Current service targets'})).toBeVisible();
    expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBeTruthy();
  }
});
