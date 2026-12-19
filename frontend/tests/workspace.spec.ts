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
async function peer(context:BrowserContext,actor:string){const page=await context.newPage();await account(page,actor);return page;}

test('the root redirects to the onboarding workspace',async({page})=>{
  await page.goto('/');await expect(page).toHaveURL(/workspace\/index.html/);
  await account(page,'maya');await expect(page.getByRole('heading',{name:'How can we help, Maya?'})).toBeVisible();
  await page.screenshot({path:'test-results/employee-portal.png',fullPage:true});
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
  await page.getByRole('button',{name:'Open menu'}).click();await nav(page,'Onboarding');
  await expect(page.getByRole('heading',{name:'Onboarding',exact:true})).toBeVisible();
  expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBeTruthy();
  await page.screenshot({path:'test-results/mobile-portal.png',fullPage:true});
});
