import {chromium} from '@playwright/test';
import {randomUUID} from 'node:crypto';
import {writeFile} from 'node:fs/promises';
import {setTimeout as delay} from 'node:timers/promises';

const [originArg,expectedScope,evidencePath]=process.argv.slice(2);
const origin=new URL(originArg);
if(origin.protocol!=='https:'||origin.username||origin.password||origin.pathname!=='/'||origin.search||origin.hash||
    !['network','payroll','enterprise'].includes(expectedScope)||!evidencePath){
  throw new Error('Provide the authorised HTTPS pilot origin, expected scope (network, payroll, enterprise) and a new evidence file.');
}
const report={reference:'entra-browser-'+randomUUID().replaceAll('-',''),profile:'production',origin:origin.origin,expectedScope,
  startedAt:new Date().toISOString(),checks:[]};
const browser=await chromium.launch({headless:false,executablePath:process.env.SERVICEMIND_CHROME||undefined});
function check(id,passed){report.checks.push({id,state:passed?'passed':'failed'});}
try{
  const context=await browser.newContext();
  const page=await context.newPage();
  const sessionUrl=new URL('session',origin).href;
  const anonymous=await context.request.get(sessionUrl);
  const anonymousSession=await anonymous.json();
  check('anonymous-session',anonymous.ok()&&anonymousSession.profile==='production'&&!anonymousSession.authenticated&&anonymousSession.browser===true);
  const refused=await context.request.get(new URL('api/automation/catalogue?service=vpn',origin).href);
  check('anonymous-api-denial',refused.status()===401);
  await page.goto(new URL('signin',origin).href,{waitUntil:'domcontentloaded'});
  console.log('Complete Microsoft sign-in in the opened browser using the assigned pilot test user.');
  let session;
  const deadline=Date.now()+300000;
  while(Date.now()<deadline){
    const response=await context.request.get(sessionUrl);
    const current=await response.json();
    if(current.profile==='production'&&current.authenticated){session=current;break;}
    await delay(2000);
  }
  if(!session){report.checks.push({id:'interactive-sign-in',state:'blocked'});throw new Error('Assigned pilot sign-in was not completed.');}
  check('interactive-sign-in',true);
  const expectedQueues=expectedScope==='enterprise'?['network-support','payroll-support']:[expectedScope==='network'?'network-support':'payroll-support'];
  const actualSpecialist=session.deskQueues.filter(q=>['network-support','payroll-support'].includes(q));
  check('specialist-role-scope',actualSpecialist.length===expectedQueues.length&&expectedQueues.every(q=>actualSpecialist.includes(q)));
  for(const service of ['vpn','payroll']){
    const response=await context.request.get(new URL('api/automation/catalogue?service='+service,origin).href);
    const allowed=expectedQueues.includes(service==='vpn'?'network-support':'payroll-support');
    check('catalogue-'+service,response.status()===(allowed?200:403));
  }
  const missingCsrf=await context.request.post(new URL('api/automation/pilot-qualification/evidence',origin).href,{data:{}});
  const denial=await missingCsrf.json();
  check('missing-antiforgery',missingCsrf.status()===400&&denial.reason?.includes('anti-forgery'));
  const cookie=(await context.cookies(origin.href)).find(item=>item.name==='__Host-servicemind');
  check('secure-session-cookie',Boolean(cookie?.secure&&cookie.httpOnly&&cookie.path==='/'&&cookie.sameSite==='Lax'));
  const logout=await context.request.post(new URL('signout',origin).href,{headers:{'X-CSRF-Token':session.csrf}});
  const after=await context.request.get(sessionUrl);
  check('local-sign-out',logout.status()===204&&!(await after.json()).authenticated);
}catch(error){
  // Do not persist authentication response bodies, redirect URLs, credentials or personal identifiers.
  if(!report.checks.some(item=>item.state==='blocked'))report.checks.push({id:'browser-run',state:'blocked'});
  console.error('The browser qualification could not complete. Review the dedicated pilot in the browser.');
}finally{
  await browser.close();
  report.finishedAt=new Date().toISOString();
  await writeFile(evidencePath,JSON.stringify(report,null,2)+'\n',{flag:'wx'});
  console.log(JSON.stringify(report,null,2));
  if(report.checks.some(item=>item.state!=='passed'))process.exitCode=1;
}
