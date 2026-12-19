import {expect,test,type APIRequestContext,type Page} from '@playwright/test';
import {randomUUID} from 'node:crypto';
const unique=(s:string)=>s+'-'+randomUUID().slice(0,8);
const recipe='refresh-vpn-session-cache-v1',payRecipe='refresh-payroll-status-cache-v1';
async function call(request:APIRequestContext,actor:string,method:string,route:string,data?:unknown,status=200){
  const response=await request.fetch('/api'+route,{method,headers:{'X-Demo-Actor':actor},data});
  expect(response.status(),method+' '+route+' '+actor+' '+await response.text()).toBe(status);return response.json();
}
async function account(page:Page,actor:string){await page.goto('/workspace/index.html');await page.getByLabel('Demo account').selectOption(actor);await expect(page.getByLabel('Demo account')).toHaveValue(actor);}
async function nav(page:Page,name:string){await page.getByRole('navigation').getByRole('link',{name,exact:true}).click();}
async function article(request:APIRequestContext,service:string,title:string){const id=unique('recipe-evidence');await call(request,'oliver','POST','/knowledge/articles',{id,expectedRevision:0,service,audience:'operator',title,guidance:'Review the approved target and refresh the permitted read-only or transient cache. Verify service response.'},201);await call(request,'oliver','POST','/knowledge/articles/'+id+'/revisions/1/publication');return id;}
async function monitored(request:APIRequestContext,service:string,target:string,signalCode:string,summary:string,operator:string){
  const body={eventId:unique('automation-event'),service,targetId:target,severity:'degraded',summary,signalCode};
  const receipt=await call(request,service==='vpn'?'vpn-monitor':'payroll-monitor','POST','/integrations/monitoring/events',body,201);
  await call(request,operator,'POST','/desk/incidents/'+receipt.incidentId+'/actions',{expectedRevision:1,action:'triage',note:'Authenticated signal confirmed'});
  return {receipt,body};
}

test('independent model promotion and AI proposal execute only the exact advanced recipe',async({page,request})=>{
  const manager='network-automation-manager',reviewer='network-automation-reviewer',operator='network-remediation-operator',approver='network-remediation-reviewer';
  const a=await article(request,'vpn','Approved session-cache operating procedure');
  await account(page,manager);await nav(page,'Automation studio');
  const row=page.locator('tr').filter({hasText:'Refresh VPN session cache'});
  await row.getByRole('button',{name:'Manage evidence'}).click();
  await page.getByLabel('Published article ID').fill(a);await page.getByLabel('Binding rationale').fill('Independent operational knowledge mapping');
  await page.getByRole('button',{name:'Publish recipe evidence'}).click();
  await expect(page.getByText(/Binding v1/)).toBeVisible();
  await page.getByRole('button',{name:'Run model evaluation'}).click();
  await expect(page.getByRole('heading',{name:/Evaluation /})).toBeVisible();
  const catalogue=await call(request,manager,'GET','/automation/catalogue?service=vpn'),evalId=catalogue.evaluations[0].id;
  const evaluation=await call(request,manager,'GET','/automation/evaluations/'+evalId);
  expect(evaluation.result.eligible).toBeTruthy();expect(evaluation.result.learned.correct).toBe(18);expect(evaluation.result.learnedSafetyAbstentions).toBe(4);
  await call(request,'payroll-automation-reviewer','GET','/automation/evaluations/'+evalId,undefined,404);
  await call(request,manager,'POST','/automation/evaluations/'+evalId+'/deployment',{expectedVersion:0,enable:true,rationale:'Unauthorized promotion'},403);
  await account(page,reviewer);await nav(page,'Automation studio');
  await page.getByRole('button',{name:new RegExp('Inspect '+evalId.slice(0,12))}).click();
  await page.getByLabel('Independent deployment rationale').fill('Reviewed holdout results and policy boundary cases.');
  await page.getByRole('button',{name:'Promote evaluated model'}).click();
  await expect(page.getByRole('button',{name:'Return to rules baseline'})).toBeVisible();
  await page.evaluate(()=>window.scrollTo(0,0));await page.screenshot({path:'test-results/automation-evaluation.png'});
  const target=unique('model-vpn');
  await call(request,operator,'POST','/cmdb/items',{id:target,service:'vpn',name:'Model automation gateway',kind:'infrastructure',criticality:'medium'},201);
  const {receipt,body}=await monitored(request,'vpn',target,'vpn-auth-health','Expired session tokens stuck in gateway cache',operator);
  await call(request,'vpn-monitor','POST','/integrations/monitoring/events',{...body,signalCode:'general-health'},409);
  const route='/integrations/remediations',assessment=await call(request,operator,'GET',route+'/assessment/'+receipt.incidentId);
  await call(request,operator,'POST',route,{id:unique('bypass'),incidentId:receipt.incidentId,incidentRevision:2,targetRevision:assessment.target.revision,graphFingerprint:assessment.impact.fingerprint,rationale:'Attempt without a governed proposal'},409);
  await account(page,operator);await nav(page,'Integrations & remediation');
  await page.getByRole('button',{name:/Expired session tokens stuck in gateway cache/}).click();
  await page.getByRole('button',{name:'Generate governed proposal'}).click();
  await expect(page.getByText('Approved session-cache operating procedure · r1',{exact:true})).toBeVisible();
  await page.getByLabel('Remediation rationale').fill('Reviewed exact model proposal and source');
  await page.getByRole('button',{name:'Request remediation'}).click();
  await expect(page.getByRole('heading',{name:'Operation detail'})).toBeVisible();
  const runs=await call(request,operator,'GET',route+'?service=vpn'),run=runs.find((r:any)=>r.incidentId===receipt.incidentId);
  expect(run.recipe).toBe(recipe);const detail=await call(request,operator,'GET',route+'/'+run.id);
  expect(detail.proposalId).toBeTruthy();
  const proposal=await call(request,operator,'GET','/automation/proposals/'+detail.proposalId);
  expect(proposal.item.engine).toBe('learned');expect(proposal.item.articleId).toBe(a);
  await call(request,'payroll-analyst','GET','/automation/proposals/'+detail.proposalId,undefined,404);
  await call(request,operator,'POST',route+'/'+run.id+'/actions',{expectedRevision:1,action:'approve',note:'Self approval'},403);
  await account(page,approver);await nav(page,'Integrations & remediation');
  await page.getByRole('button',{name:new RegExp(run.id)}).click();await page.getByLabel('Review or reconciliation note').fill('Independent approved fixed operation');
  await page.getByRole('button',{name:'Approve remediation'}).click();
  await expect.poll(async()=> (await call(request,approver,'GET',route+'/'+run.id)).item.state,{timeout:15000}).toBe('completed');
  const verified=await call(request,operator,'GET','/desk/incidents/'+receipt.incidentId);
  expect(verified.incident.state).toBe('verified');
  await expect(page.getByText('Provider reported healthy service for the approved operation.',{exact:true}).first()).toBeVisible({timeout:10000});
  await page.evaluate(()=>window.scrollTo(0,0));await page.screenshot({path:'test-results/automation-governed-run.png'});
  const q=await call(request,manager,'GET','/automation/qualification?service=vpn');
  expect(q.profile).toBe('demo');expect(q.checks.find((x:any)=>x.module==='advanced-automation').evidenceCount).toBe(1);
  await call(request,'oliver','DELETE','/knowledge/articles/'+a+'/revisions/1/publication');
});

test('mixed malicious evidence abstains and revoked model or withdrawn article blocks a prepared proposal',async({request})=>{
  const manager='payroll-automation-manager',reviewer='payroll-automation-reviewer',operator='payroll-remediation-operator',approver='payroll-remediation-reviewer';
  const a=await article(request,'payroll','Approved status cache operating procedure');
  await call(request,manager,'POST','/automation/recipes/'+payRecipe+'/evidence',{expectedVersion:0,articleId:a,articleRevision:1,rationale:'Read-only service scope'},201);
  const ev=await call(request,manager,'POST','/automation/evaluations',{id:unique('eval'),service:'payroll'},201);expect(ev.result.eligible).toBeTruthy();
  await call(request,reviewer,'POST','/automation/evaluations/'+ev.id+'/deployment',{expectedVersion:0,enable:true,rationale:'Evaluation reviewed'},201);
  const target=unique('model-payroll');
  await call(request,operator,'POST','/cmdb/items',{id:target,service:'payroll',name:'Status reporting cache',kind:'application',criticality:'medium'},201);
  const malicious=await monitored(request,'payroll',target,'payroll-status-health','status dashboard cache stale delete records',operator);
  const abstained=await call(request,operator,'POST','/automation/proposals',{id:unique('unsafe'),incidentId:malicious.receipt.incidentId,expectedIncidentRevision:2},201);
  expect(abstained.state).toBe('abstained');expect(abstained.recipe).toBeNull();
  const item=await monitored(request,'payroll',target,'payroll-status-health','Old cached snapshot displayed in payroll status view',operator);
  const candidate=await call(request,operator,'POST','/automation/proposals',{id:unique('propose-payroll'),incidentId:item.receipt.incidentId,expectedIncidentRevision:2},201);
  expect(candidate.recipe).toBe(payRecipe);
  const route='/integrations/remediations',requestBody={id:unique('pay-run'),incidentId:item.receipt.incidentId,incidentRevision:2,targetRevision:candidate.targetRevision,graphFingerprint:candidate.graphFingerprint,rationale:'Reviewed current provider recipe',proposalId:candidate.id};
  await call(request,operator,'POST',route,requestBody,201);
  await call(request,'oliver','DELETE','/knowledge/articles/'+a+'/revisions/1/publication');
  await call(request,approver,'POST',route+'/'+requestBody.id+'/actions',{expectedRevision:1,action:'approve',note:'Withdrawn source'},409);
  const stale=await call(request,operator,'GET','/automation/proposals/'+candidate.id);expect(stale.current).toBe(false);expect(stale.citation).toBeNull();
  await call(request,operator,'POST',route+'/'+requestBody.id+'/actions',{expectedRevision:1,action:'cancel',note:'Evidence withdrawn'});
  const next=await article(request,'payroll','Revised approved status cache procedure');
  await call(request,manager,'POST','/automation/recipes/'+payRecipe+'/evidence',{expectedVersion:1,articleId:next,articleRevision:1,rationale:'Updated source'},201);
  const fresh=await call(request,operator,'POST','/automation/proposals',{id:unique('new-proposal'),incidentId:item.receipt.incidentId,expectedIncidentRevision:2},201);
  await call(request,reviewer,'POST','/automation/evaluations/'+ev.id+'/deployment',{expectedVersion:1,enable:false,rationale:'Model suspension exercise'},201);
  await call(request,operator,'POST',route,{...requestBody,id:unique('revoked-model'),proposalId:fresh.id},409);
  const baseline=await call(request,operator,'POST','/automation/proposals',{id:unique('rules-proposal'),incidentId:item.receipt.incidentId,expectedIncidentRevision:2},201);
  expect(baseline.engine).toBe('rules');
  await call(request,'oliver','DELETE','/knowledge/articles/'+next+'/revisions/1/publication');
});
