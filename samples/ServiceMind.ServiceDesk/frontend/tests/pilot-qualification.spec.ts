import {expect,test,type APIRequestContext} from '@playwright/test';
import {randomUUID} from 'node:crypto';

const route='/automation/pilot-qualification';
const manager='enterprise-automation-manager',reviewer='enterprise-automation-reviewer';
async function call(request:APIRequestContext,actor:string,method:string,path:string,data?:unknown,status=200){
  const response=await request.fetch('/api'+path,{method,headers:{'X-Demo-Actor':actor},data});
  expect(response.status(),method+' '+path+' '+actor+': '+await response.text()).toBe(status);
  return response.json();
}

test('pilot evidence is scoped, independently reviewed and versioned in the React workspace',async({page,request})=>{
  await call(request,'network-automation-manager','GET',route,undefined,403);
  await call(request,'maya','GET',route,undefined,403);
  await page.goto('/workspace/index.html');
  await page.getByLabel('Demo account').selectOption(manager);
  await page.getByRole('navigation').getByRole('link',{name:'Pilot qualification'}).click();
  await expect(page.getByRole('heading',{level:1,name:'Pilot qualification'})).toBeVisible();
  await expect(page.getByText('Local rehearsal environment')).toBeVisible();
  await expect(page.getByText('0 / 11',{exact:true})).toBeVisible();
  const reference='fixture-'+randomUUID().slice(0,8);
  await page.getByLabel('Evidence reference').fill(reference);
  await page.getByLabel('Evidence SHA-256').fill('a'.repeat(64));
  await page.getByLabel('Observed outcome').selectOption('blocked');
  await page.getByLabel('Observation summary').fill('Rehearsal: deployment unavailable.');
  await page.getByRole('button',{name:'Submit evidence'}).click();
  await expect(page.getByText('Evidence submitted for independent review.')).toBeVisible();
  await call(request,manager,'POST',route+'/reviews',{gate:'azure-deployment',expectedVersion:1,decision:'accept',note:'Self review'},403);
  await call(request,'network-automation-reviewer','POST',route+'/reviews',{gate:'azure-deployment',expectedVersion:1,decision:'accept',note:'Unscoped'},403);
  await page.getByLabel('Demo account').selectOption(reviewer);
  await page.getByRole('navigation').getByRole('link',{name:'Pilot qualification'}).click();
  await page.getByLabel('Review rationale').fill('Reviewed the rehearsal artifact.');
  await page.getByRole('button',{name:'Accept evidence'}).click();
  await expect(page.getByText('Evidence review recorded.')).toBeVisible();
  const report=await call(request,reviewer,'GET',route);
  expect(report.status).toBe('rehearsal');
  expect(report.passed).toBe(0);
  expect(report.gates[0].state).toBe('blocked');
  await call(request,reviewer,'POST',route+'/reviews',{gate:'azure-deployment',expectedVersion:1,decision:'accept',note:'Replay'},409);
  const next={gate:'azure-deployment',expectedVersion:1,reference:'next-'+reference,digest:'b'.repeat(64),outcome:'passed',observedAt:Math.floor(Date.now()/1000),summary:'Rehearsal: configuration passed.'};
  await call(request,reviewer,'POST',route+'/evidence',next,403);
  await call(request,manager,'POST',route+'/evidence',{...next,digest:'bad'},400);
  await call(request,manager,'POST',route+'/evidence',next,201);
  await call(request,manager,'POST',route+'/evidence',next,409);
  await call(request,reviewer,'POST',route+'/reviews',{gate:'azure-deployment',expectedVersion:1,decision:'accept',note:'Stale'},409);
  await call(request,reviewer,'POST',route+'/reviews',{gate:'azure-deployment',expectedVersion:2,decision:'accept',note:'Reviewed new evidence independently.'});
  const updated=await call(request,manager,'GET',route);
  expect(updated.status).toBe('rehearsal');
  expect(updated.passed).toBe(1);
  expect(updated.gates[0].history.map((e:any)=>e.version)).toEqual([2,1]);
  await page.getByRole('button',{name:'Refresh',exact:true}).click();
  await expect(page.getByText('1 / 11',{exact:true})).toBeVisible();
  await page.screenshot({path:'test-results/pilot-qualification.png',fullPage:true});
});
