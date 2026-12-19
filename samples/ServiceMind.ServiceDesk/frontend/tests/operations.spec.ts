import { expect, test, type APIRequestContext, type Page } from '@playwright/test';
import { randomUUID } from 'node:crypto';

const unique=(name:string)=>name+'-'+randomUUID().slice(0,8);
const net='network-analyst', review='network-change-reviewer';

async function call(request:APIRequestContext,actor:string,method:string,route:string,data?:unknown,status=200){
  const response=await request.fetch('/api'+route,{method,headers:{'X-Demo-Actor':actor},data});
  expect(response.status(),`${method} ${route} (${actor}): ${await response.text()}`).toBe(status);
  return response.json();
}
async function account(page:Page,actor:string){await page.goto('/workspace/index.html');await page.getByLabel('Demo account').selectOption(actor);await expect(page.getByLabel('Demo account')).toHaveValue(actor);}
async function nav(page:Page,name:string){const link=page.getByRole('navigation').getByRole('link',{name,exact:true});const href=await link.getAttribute('href');await link.click();await expect(page.locator('nav a[aria-current="page"]')).toHaveAttribute('href',href!);}
async function open(page:Page,id:string){await page.getByRole('button',{name:'Open '+id,exact:true}).click();await expect(page.locator('.case-head .record-id')).toHaveText(id);}
async function screenshot(page:Page,name:string){await page.evaluate(()=>window.scrollTo(0,0));await page.waitForFunction(()=>window.scrollY===0);await page.screenshot({path:'test-results/'+name+'.png',fullPage:true});}
async function seedIncident(request:APIRequestContext,service:string,queue:string,symptoms:string){const id=unique('incident');await call(request,'maya','POST','/desk/incidents',{id,service,impact:'multiple',symptoms},201);return call(request,'desk-analyst','POST',`/desk/incidents/${id}/actions`,{expectedRevision:1,action:'handoff',queue,note:'Specialist investigation.'});}

test('analyst workspace correlates incidents, maintains dependency graph and independently reviews and rolls back a change',async({request,page,context})=>{
  const anchor=await seedIncident(request,'vpn','network-support',unique('Gateway certificate expired'));
  const matching=await seedIncident(request,'vpn','network-support',unique('Gateway certificate expired'));
  const unrelated=await seedIncident(request,'payroll','payroll-support',unique('Gateway certificate expired'));
  const article=unique('guide');await call(request,'oliver','POST','/knowledge/articles',{id:article,expectedRevision:0,service:'vpn',audience:'operator',title:'Gateway certificate renewal',guidance:'Review certificate expiry and verify the rollback plan.'},201);
  await call(request,'oliver','POST',`/knowledge/articles/${article}/revisions/1/publication`);
  await account(page,net);await nav(page,'Configuration items');
  const gateway=unique('Gateway certificate'),portal=unique('Remote access portal');
  await page.getByLabel('Item name').fill(gateway);await page.getByRole('combobox',{name:'Criticality',exact:true}).selectOption('high');await page.getByRole('button',{name:'Register item'}).click();
  await expect(page.locator('.case-head h2')).toHaveText(gateway);const gatewayId=await page.locator('.case-head .record-id').innerText();
  await page.getByLabel('Item name').fill(portal);await page.getByRole('combobox',{name:'Criticality',exact:true}).selectOption('critical');await page.getByRole('button',{name:'Register item'}).click();
  await expect(page.locator('.case-head h2')).toHaveText(portal);const portalId=await page.locator('.case-head .record-id').innerText();
  await page.getByRole('combobox',{name:'Dependency',exact:true}).selectOption(gatewayId);await page.getByRole('button',{name:'Add dependency'}).click();await expect(page.getByText('Dependency added',{exact:true})).toBeVisible();
  await open(page,gatewayId);await expect(page.getByRole('heading',{name:'Dependency impact'})).toBeVisible();await expect(page.locator('.dependency-row strong').getByText(portal,{exact:true})).toBeVisible();
  await page.getByRole('button',{name:'Find cited guidance'}).click();await expect(page.getByText('Gateway certificate renewal · r1',{exact:true})).toBeVisible();
  await screenshot(page,'cmdb-workspace');
  await call(request,net,'POST',`/cmdb/items/${gatewayId}/dependencies`,{expectedRevision:1,dependencyId:portalId,add:true},409);
  await call(request,'payroll-analyst','GET',`/cmdb/items/${gatewayId}`,undefined,404);
  await call(request,'other-network-analyst','GET',`/cmdb/items/${gatewayId}`,undefined,404);
  await call(request,'maya','GET','/cmdb/items?service=vpn',undefined,403);
  await nav(page,'Problem management');await page.getByRole('combobox',{name:'Anchor incident',exact:true}).selectOption(anchor.id);await page.getByRole('button',{name:'Find related incidents'}).click();
  await expect(page.getByText(new RegExp(matching.id+'.*Shared terms:.*certificate'))).toBeVisible();await expect(page.getByText(unrelated.symptoms,{exact:true})).toHaveCount(0);
  await page.getByRole('checkbox',{name:new RegExp(matching.symptoms)}).check();
  const problemTitle=unique('Gateway certificate failures');await page.getByLabel('Problem title').fill(problemTitle);await page.getByRole('button',{name:'Open problem (2)'}).click();
  await expect(page.locator('.case-head h2')).toHaveText(problemTitle);const problemId=await page.locator('.case-head .record-id').innerText();
  await page.getByLabel('Verified root cause').fill('Certificate expiry confirmed in gateway logs.');await page.getByLabel('Workaround').fill('Use the approved backup gateway.');await page.getByRole('button',{name:'Record known error'}).click();
  await expect(page.locator('.case-head .badge')).toHaveText('Known error');await page.getByRole('button',{name:'Find cited guidance'}).click();await expect(page.getByText('Gateway certificate renewal · r1',{exact:true})).toBeVisible();
  await screenshot(page,'problem-workspace');
  await call(request,'oliver','DELETE',`/knowledge/articles/${article}/revisions/1/publication`);await page.getByRole('button',{name:'Recheck evidence'}).click();await expect(page.getByText('No matching evidence',{exact:true})).toBeVisible();
  await call(request,'payroll-analyst','GET',`/problems/${problemId}`,undefined,404);
  await nav(page,'Change management');await page.getByRole('button',{name:'New change'}).click();await page.getByRole('combobox',{name:'Configuration item',exact:true}).selectOption(gatewayId);await page.getByRole('combobox',{name:'Related problem (optional)',exact:true}).selectOption(problemId);
  const title=unique('Renew gateway certificate');await page.getByLabel('Change title').fill(title);await page.getByLabel('Implementation plan').fill('Replace certificate and verify VPN sign in.');await page.getByLabel('Rollback plan').fill('Restore previous certificate and confirm access.');await page.getByRole('button',{name:'Create draft'}).click();
  await expect(page.locator('.case-head h2')).toHaveText(title);const changeId=await page.locator('.case-head .record-id').innerText();
  await page.getByRole('button',{name:'Submit for review'}).click();await expect(page.locator('.case-head .badge')).toHaveText('Awaiting review');
  const reviewer=await context.newPage();await account(reviewer,review);await nav(reviewer,'Change management');await open(reviewer,changeId);
  await call(request,net,'POST',`/changes/${changeId}/actions`,{expectedRevision:2,action:'approve',note:'Self approval'},403);
  await call(request,'payroll-change-reviewer','GET',`/changes/${changeId}`,undefined,404);
  await call(request,net,'PUT',`/cmdb/items/${gatewayId}`,{expectedRevision:1,name:gateway,criticality:'critical',state:'active'});
  await reviewer.getByLabel('Action evidence').fill('Reviewed manual plan and rollback.');await reviewer.getByRole('button',{name:'Approve change'}).click();await expect(reviewer.getByRole('alert')).toContainText('changed');
  await page.getByRole('button',{name:'Refresh',exact:true}).click();await expect(page.getByText(/Configuration evidence changed/)).toBeVisible();await page.getByRole('button',{name:'Revise terms'}).click();await page.getByRole('button',{name:'Save revision'}).click();await expect(page.locator('.case-head .badge')).toHaveText('Draft');
  await page.getByRole('button',{name:'Submit for review'}).click();await expect(page.locator('.case-head .badge')).toHaveText('Awaiting review');
  await reviewer.getByRole('button',{name:'Refresh',exact:true}).click();await expect(reviewer.locator('dl').getByText('Revision',{exact:true}).locator('..').locator('dd')).toHaveText('4');await reviewer.getByLabel('Action evidence').fill('Reviewed current impact and maintenance window.');await reviewer.getByRole('button',{name:'Approve change'}).click();await expect(reviewer.locator('.case-head .badge')).toHaveText('Approved');
  await screenshot(reviewer,'change-workspace');
  await page.getByRole('button',{name:'Refresh',exact:true}).click();await expect(page.locator('.case-head .badge')).toHaveText('Approved');await page.getByLabel('Action evidence').fill('Operations team began approved manual work.');await page.getByRole('button',{name:'Record implementation start'}).click();await expect(page.locator('.case-head .badge')).toHaveText('Implementing');
  await page.getByLabel('Action evidence').fill('Restored the previous certificate and confirmed connection.');await page.getByRole('button',{name:'Record verified rollback'}).click();await expect(page.locator('.case-head .badge')).toHaveText('Rolled back');
  const saved=await call(request,net,'GET',`/changes/${changeId}`);expect(saved.versions).toHaveLength(7);expect(saved.versions[0].terms.state).toBe('rolled-back');
  await nav(page,'Problem management');await open(page,problemId);await page.getByLabel('Resolution evidence').fill('Replacement certificate independently tested after rollback investigation.');await page.getByRole('button',{name:'Resolve problem'}).click();await expect(page.locator('.case-head .badge')).toHaveText('Resolved');
  await account(page,'maya');await expect(page.getByRole('navigation').getByRole('link',{name:'Change management'})).toHaveCount(0);
});

test('payroll scope, change schedule, stale revisions and independent completion are enforced by the API',async({request})=>{
  const actor='payroll-analyst',approver='payroll-change-reviewer';
  const ci=unique('payroll-ci'),change=unique('payroll-change'),second=unique('payroll-change');
  await call(request,actor,'POST','/cmdb/items',{id:ci,service:'payroll',name:'Payroll API',kind:'application',criticality:'high'},201);
  await call(request,net,'GET',`/cmdb/items/${ci}`,undefined,404);
  const now=Math.floor(Date.now()/1000),terms={title:'Deploy payroll fix',plan:'Manually deploy verified build.',rollback:'Restore the last known good build.',windowStart:now-10,windowEnd:now+3600};
  await call(request,actor,'POST','/changes',{id:change,ciId:ci,terms},201);
  const action=(id:string,who:string,revision:number,action:string,status=200)=>call(request,who,'POST',`/changes/${id}/actions`,{expectedRevision:revision,action,note:'Verified decision and outcome.'},status);
  await action(change,actor,1,'submit');await action(change,actor,2,'approve',403);await action(change,approver,1,'approve',409);await action(change,approver,2,'approve');
  await call(request,actor,'POST','/changes',{id:second,ciId:ci,terms},201);await action(second,actor,1,'submit');await action(second,approver,2,'approve',409);
  await action(change,actor,3,'start');await action(change,actor,4,'complete');await action(second,approver,2,'approve');await action(second,actor,3,'cancel');
  await call(request,'assistant','GET','/changes?service=payroll',undefined,403);
  const result=await call(request,actor,'GET',`/changes/${change}`);expect(result.item.state).toBe('completed');expect(result.versions).toHaveLength(5);
});

test('specialist operations navigation and forms fit a mobile viewport',async({page})=>{
  await page.setViewportSize({width:390,height:844});await account(page,net);
  for(const name of ['Configuration items','Problem management','Change management']){
    await page.getByRole('button',{name:'Open menu'}).click();await nav(page,name);
    await expect(page.getByRole('heading',{name,level:1})).toBeVisible();
    if(name==='Change management')await page.getByRole('button',{name:'New change'}).click();
    expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBeTruthy();
  }
});
