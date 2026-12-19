import { expect,test,type Page,type BrowserContext } from '@playwright/test';
import { randomUUID } from 'node:crypto';

const shell='/workspace/index.html';
const unique=(prefix:string)=>prefix+'-'+randomUUID().slice(0,8);
async function account(page:Page,actor:string){
  await page.goto(shell);await expect(page.getByRole('combobox',{name:'Demo account'})).toBeVisible();
  await page.getByRole('combobox',{name:'Demo account'}).selectOption(actor);
  await expect(page.getByRole('combobox',{name:'Demo account'})).toHaveValue(actor);
}
async function nav(page:Page,name:string){const link=page.getByRole('navigation').getByRole('link',{name,exact:true});const href=await link.getAttribute('href');await link.click();await expect(page.locator('nav a[aria-current="page"]')).toHaveAttribute('href',href!);}
async function reporter(page:Page,service:string,symptoms:string){
  await nav(page,'My incidents');await page.getByRole('button',{name:'Report issue'}).click();
  await page.getByRole('combobox',{name:'Service',exact:true}).selectOption(service);
  await page.getByRole('combobox',{name:'Impact',exact:true}).selectOption('individual');await page.getByLabel('Describe the issue').fill(symptoms);
  await page.getByRole('button',{name:'File incident'}).click();
  const row=page.getByRole('button',{name:/Open incident/}).filter({hasText:symptoms});
  await expect(row).toBeVisible();return (await row.getAttribute('aria-label'))!.replace('Open incident ','');
}
async function openIncident(page:Page,id:string,menu='Incident queue'){await nav(page,menu);await page.getByRole('button',{name:'Refresh',exact:true}).click();await page.getByRole('button',{name:'Open incident '+id,exact:true}).click();await expect(page.locator('.case-head .record-id')).toContainText(id);}
async function openEquipment(page:Page,id:string){await nav(page,'Equipment requests');await page.getByRole('button',{name:'Refresh',exact:true}).click();await page.getByRole('button',{name:'Open equipment '+id,exact:true}).click();await expect(page.locator('.case-head .record-id')).toHaveText(id);}
async function peer(context:BrowserContext,actor:string){const page=await context.newPage();await account(page,actor);return page;}

test('employee portal and queue boundaries through handoff, escalation and recovery',async({page,context})=>{
  await page.goto('/');await expect(page).toHaveURL(/workspace\/index.html/);
  await account(page,'maya');await expect(page.getByRole('heading',{name:'How can we help, Maya?'})).toBeVisible();
  await page.screenshot({path:'test-results/employee-portal.png',fullPage:true});
  const symptoms=unique('VPN sign-in fails');
  const id=await reporter(page,'vpn',symptoms);
  const analyst=await peer(context,'desk-analyst');
  await openIncident(analyst,id);
  await analyst.getByLabel('Private note').fill('PRIVATE-TRIAGE');
  await analyst.getByRole('button',{name:'Acknowledge and triage'}).click();
  await expect(analyst.getByText('PRIVATE-TRIAGE',{exact:true})).toBeVisible();
  const due=await analyst.locator('dl').getByText('Original response due',{exact:true}).locator('..').locator('dd').innerText();
  await analyst.getByRole('button',{name:'Hand off',exact:true}).click();
  await analyst.getByRole('combobox',{name:'Destination queue'}).selectOption('network-support');
  await analyst.getByLabel('Private note').fill('Handoff to network specialists.');
  await analyst.getByRole('button',{name:'Hand off incident'}).click();
  await expect(analyst.getByRole('button',{name:'Open incident '+id,exact:true})).toHaveCount(0);
  const other=await peer(context,'payroll-analyst');await nav(other,'Incident queue');
  await expect(other.getByRole('button',{name:'Open incident '+id,exact:true})).toHaveCount(0);
  await account(analyst,'network-analyst');await openIncident(analyst,id);
  await expect(analyst.getByText('PRIVATE-TRIAGE',{exact:true})).toBeVisible();
  await expect(analyst.locator('dl').getByText('Original response due',{exact:true}).locator('..').locator('dd')).toHaveText(due);
  await analyst.getByRole('button',{name:'Escalate',exact:true}).click();
  await analyst.getByLabel('Private note').fill('Wider impact confirmed.');await analyst.getByRole('button',{name:'Escalate to critical'}).click();
  await expect(analyst.locator('.case-head').getByText('P1',{exact:true})).toBeVisible();
  await analyst.screenshot({path:'test-results/analyst-workspace.png',fullPage:true});
  const responder=await peer(context,'network-on-call');await nav(responder,'On-call inbox');
  await expect(responder.getByRole('navigation').getByRole('link',{name:'Incident queue'})).toHaveCount(0);
  await responder.locator('.alert-row').filter({hasText:id}).getByRole('button',{name:'Acknowledge alert'}).click();
  await expect(responder.locator('.alert-row').filter({hasText:id})).toHaveCount(0);
  await analyst.getByRole('button',{name:'Refresh',exact:true}).click();
  await analyst.getByRole('button',{name:'Resolve',exact:true}).click();
  await analyst.getByLabel('Resolution visible to the requester').fill('Reconnect using the approved client.');
  await analyst.getByRole('button',{name:'Propose resolution'}).click();
  await expect(analyst.locator('.case-head').getByText('Awaiting confirmation',{exact:true})).toBeVisible();
  await openIncident(page,id,'My incidents');await expect(page.getByText('PRIVATE-TRIAGE',{exact:true})).toHaveCount(0);
  await expect(page.getByText('Reconnect using the approved client.',{exact:true})).toBeVisible();
  await page.getByRole('button',{name:'Confirm recovery'}).click();
  await expect(page.locator('.case-head').getByText('Recovery confirmed',{exact:true})).toBeVisible();
});

test('equipment rejects a stale review and records approval, dispatch, receipt and decline',async({page,context})=>{
  await account(page,'maya');await nav(page,'Equipment requests');
  await page.getByRole('button',{name:'Submit request'}).click();
  const current=page.locator('.case-head .record-id');await expect(current).toBeVisible();const id=(await current.innerText()).trim();
  const reviewer=await peer(context,'priya');await openEquipment(reviewer,id);
  await page.getByRole('combobox',{name:'Headset model'}).selectOption('wireless');await page.getByRole('button',{name:'Save revision'}).click();
  await expect(page.locator('.case-head').getByRole('heading',{name:/Wireless/i})).toBeVisible();
  await reviewer.getByRole('button',{name:'Approve request'}).click();
  await expect(reviewer.getByRole('alert')).toContainText('revision or request state changed');
  await reviewer.getByRole('button',{name:'Refresh',exact:true}).click();await reviewer.getByRole('button',{name:'Approve request'}).click();
  await expect(reviewer.locator('.case-head').getByText('Awaiting dispatch',{exact:true})).toBeVisible();
  const operator=await peer(context,'oliver');await openEquipment(operator,id);
  await operator.getByLabel('Dispatch reference').fill('UI-DISPATCH');await operator.getByRole('button',{name:'Record dispatch'}).click();
  await expect(operator.locator('.case-head').getByText('Dispatched',{exact:true})).toBeVisible();
  await page.getByRole('button',{name:'Refresh',exact:true}).click();await page.getByRole('button',{name:'Confirm receipt'}).click();
  await expect(page.locator('.case-head').getByText('Received',{exact:true})).toBeVisible();
  await page.getByRole('button',{name:'Submit request'}).click();await expect(current).not.toHaveText(id);const declined=(await current.innerText()).trim();
  await openEquipment(reviewer,declined);await reviewer.getByRole('button',{name:'Decline request'}).click();
  await expect(reviewer.locator('.case-head').getByText('Declined',{exact:true})).toBeVisible();
  await expect(reviewer.getByText('Dispatch task',{exact:true})).toHaveCount(0);
});

test('publish payroll update, observe public status and keep separate incident',async({page,context})=>{
  await account(page,'maya');await nav(page,'Payroll status');await page.getByRole('button',{name:'Check status'}).click();
  await expect(page.getByText('No confirmed outage',{exact:true})).toBeVisible();
  const publisher=await peer(context,'payroll-analyst');await nav(publisher,'Payroll status');
  await publisher.getByLabel('Public message').fill('Payroll submissions are temporarily unavailable.');
  await publisher.getByRole('button',{name:'Save draft'}).click();
  await expect(publisher.getByRole('button',{name:'Publish this draft'})).toBeVisible();
  await page.getByRole('button',{name:'Check status'}).click();await expect(page.getByText('No confirmed outage',{exact:true})).toBeVisible();
  await publisher.getByRole('button',{name:'Publish this draft'}).click();
  await expect(publisher.getByText('Publication 1',{exact:true})).toBeVisible();
  await page.getByRole('button',{name:'Check status'}).click();await expect(page.getByText('Confirmed outage',{exact:true})).toBeVisible();
  await page.getByRole('link',{name:'Report payroll issue'}).click();await page.getByLabel('Describe the issue').fill(unique('Payroll submission fails'));
  await page.getByRole('button',{name:'File incident'}).click();await expect(page.locator('.case-head').getByText('Open',{exact:true})).toBeVisible();
});

test('knowledge audience restrictions, cited copilot and withdrawal across tabs',async({page,context})=>{
  const term=unique('cert').replace('-','');const article=unique('vpn-guide');
  await account(page,'oliver');await nav(page,'Article publishing');
  await page.getByLabel('Article ID').fill(article);await page.getByLabel('Title',{exact:true}).fill('VPN '+term+' instructions');await page.getByLabel('Guidance').fill('Check the '+term+' certificate.');
  await page.getByRole('button',{name:'Save article revision'}).click();
  await page.locator('.revision-row').filter({hasText:article}).getByRole('button',{name:'Publish',exact:true}).click();
  const privateArticle=article+'-internal';
  await page.getByLabel('Article ID').fill(privateArticle);await page.getByRole('combobox',{name:'Audience',exact:true}).selectOption('operator');
  await page.getByLabel('Title',{exact:true}).fill('VPN '+term+' internal procedure');await page.getByLabel('Guidance').fill('Internal-only escalation notes.');
  await page.getByRole('button',{name:'Save article revision'}).click();
  await page.locator('.revision-row').filter({hasText:privateArticle}).getByRole('button',{name:'Publish',exact:true}).click();
  await expect(page.locator('.revision-row').filter({hasText:privateArticle}).getByText('Published',{exact:true})).toBeVisible();
  const employee=await peer(context,'maya');await nav(employee,'Knowledge base');await employee.getByLabel('Knowledge keywords').fill(term);
  await employee.getByRole('button',{name:'Search',exact:true}).click();await employee.getByRole('button',{name:'VPN '+term+' instructions'}).click();
  await expect(employee.getByText('Check the '+term+' certificate.',{exact:true})).toBeVisible();
  await expect(employee.getByRole('button',{name:'VPN '+term+' internal procedure'})).toHaveCount(0);
  const id=await reporter(employee,'vpn',term+' certificate issue');
  const analyst=await peer(context,'oliver');await openIncident(analyst,id);
  await analyst.getByRole('combobox',{name:'Draft audience'}).selectOption('requester');await analyst.getByRole('button',{name:'Draft from evidence'}).click();
  await expect(analyst.getByText('Check the '+term+' certificate.',{exact:true})).toBeVisible();
  const publicRow=page.locator('.revision-row').filter({hasText:'VPN '+term+' instructions'});
  await publicRow.getByRole('button',{name:'Withdraw'}).click();
  await expect(publicRow.getByText('Retired',{exact:true})).toBeVisible();
  await analyst.getByRole('button',{name:'Recheck draft'}).click();await expect(analyst.getByRole('alert')).toContainText('cited article changed');
  await expect(analyst.getByText('Check the '+term+' certificate.',{exact:true})).toHaveCount(0);
  await employee.goto(shell+'#knowledge?q='+encodeURIComponent(term));
  await expect(employee.getByText('No active articles match',{exact:true})).toBeVisible();
});

test('onboarding approval, delegation, staff training and contractor evidence',async({page,context})=>{
  await account(page,'maya');await nav(page,'Onboarding');const id=unique('UI-P12');
  await page.getByLabel('Plan ID',{exact:true}).fill(id);await page.getByLabel('Onboarding request').fill('Inventory access and a database for seven days.');
  await page.getByRole('button',{name:'Submit onboarding request'}).click();
  await page.getByLabel('Database duration in days').fill('3');await page.getByRole('button',{name:'Confirm terms for review'}).click();
  await expect(page.locator('.case-head .badge')).toHaveText('Awaiting review');
  const reviewer=await peer(context,'priya');await nav(reviewer,'Onboarding');
  await reviewer.getByRole('button',{name:'Open plan '+id,exact:true}).click();
  await reviewer.getByRole('button',{name:'Approve displayed revision'}).click();await expect(reviewer.getByText('Recorded',{exact:true})).toBeVisible();
  await page.getByRole('button',{name:'Refresh plan'}).click();await page.getByRole('button',{name:'Grant assistant read'}).click();
  await expect(page.getByRole('button',{name:'Revoke assistant read'})).toBeVisible();
  const assistant=await peer(context,'assistant');await nav(assistant,'Onboarding');
  await assistant.getByLabel('Open plan ID').fill(id);await assistant.getByRole('button',{name:'Open plan',exact:true}).click();
  await expect(assistant.getByRole('heading',{name:'Fulfilment tasks'})).toBeVisible();
  await expect(assistant.getByRole('button',{name:'Approve displayed revision'})).toHaveCount(0);
  await page.getByRole('button',{name:'Revoke assistant read'}).click();await expect(page.getByRole('button',{name:'Grant assistant read'})).toBeVisible();
  await assistant.getByRole('button',{name:'Refresh plan'}).click();
  await expect(assistant.getByRole('alert')).toBeVisible();
  const operator=await peer(context,'oliver');await nav(operator,'Onboarding');await operator.getByRole('button',{name:'Open plan '+id,exact:true}).click();
  await expect(async()=>{await operator.getByRole('button',{name:'Refresh plan'}).click();await expect(operator.getByRole('button',{name:'Record course completion'})).toBeVisible({timeout:500});}).toPass({timeout:15000});
  await operator.getByRole('button',{name:'Record course completion'}).click();await expect(operator.getByText('Verified',{exact:true})).toBeVisible();
  const contractor=await peer(context,'daniel');await nav(contractor,'Onboarding');const cid=unique('UI-P84');
  await contractor.getByLabel('Plan ID',{exact:true}).fill(cid);await contractor.getByLabel('Onboarding request').fill('Inventory access and a database for three days.');
  await contractor.getByRole('button',{name:'Submit onboarding request'}).click();await contractor.getByRole('button',{name:'Confirm terms for review'}).click();
  await expect(contractor.locator('.case-head .badge')).toHaveText('Awaiting review');
  await reviewer.getByRole('button',{name:'Refresh',exact:true}).click();await reviewer.getByRole('button',{name:'Open plan '+cid,exact:true}).click();
  await reviewer.getByRole('button',{name:'Approve displayed revision'}).click();await expect(reviewer.getByText('Recorded',{exact:true})).toBeVisible();
  await contractor.getByRole('button',{name:'Refresh plan'}).click();await contractor.getByRole('button',{name:'Present course completion'}).click();
  await expect(contractor.getByText('Verified',{exact:true})).toBeVisible();
  await page.getByRole('button',{name:'Refresh plan'}).click();
  page.once('dialog',dialog=>void dialog.accept());
  await page.getByRole('button',{name:'Cancel plan'}).click();
  await expect(page.locator('.case-head .badge')).toContainText('Cancelled');
});

test('mobile navigation fits viewport',async({page})=>{
  await page.setViewportSize({width:390,height:844});await account(page,'maya');
  await expect(page.getByRole('heading',{name:'How can we help, Maya?'})).toBeVisible();
  expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBeTruthy();
  await page.getByRole('button',{name:'Open menu'}).click();await nav(page,'My incidents');
  await expect(page.getByRole('heading',{name:'My incidents'})).toBeVisible();
  expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBeTruthy();
  await page.screenshot({path:'test-results/mobile-portal.png',fullPage:true});
});
