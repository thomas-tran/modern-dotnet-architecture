import { useRef, useState } from 'react';

export interface Actor {
  id: string; name: string; profile: 'demo' | 'production'; authenticated: boolean;
  deskOnly?: boolean; browser?: boolean; csrf?: string; evidenceAudience?: string;
  isEmployee?: boolean; isReviewer?: boolean; isOperator?: boolean; isContractor?: boolean;
  isTrainer?: boolean; isKnowledgePublisher?: boolean; isAgent?: boolean;
  isChangeReviewer?: boolean;
  isMajorCommander?: boolean; isRecoveryReviewer?: boolean;
  isAnalyticsViewer?:boolean; isSlaManager?:boolean; isRemediationOperator?:boolean; isRemediationReviewer?:boolean; isInventoryManager?:boolean; isAutomationManager?:boolean; isAutomationReviewer?:boolean;
  deskQueues: string[]; onCallQueues: string[];
}
export const personas = [
  ['maya', 'Maya · Employee'], ['daniel', 'Daniel · Contractor'], ['priya', 'Priya · Reviewer'],
  ['oliver', 'Oliver · Service operations'], ['desk-analyst', 'Service Desk analyst'],
  ['network-analyst', 'Network Support analyst'], ['payroll-analyst', 'Payroll Support analyst'],
  ['network-change-reviewer', 'Network change reviewer'], ['payroll-change-reviewer', 'Payroll change reviewer'],
  ['network-commander','Network incident commander'], ['payroll-commander','Payroll incident commander'],
  ['network-recovery-reviewer','Network recovery reviewer'], ['payroll-recovery-reviewer','Payroll recovery reviewer'],
  ['executive-analytics','Enterprise analytics viewer'], ['network-sla-manager','Network SLA manager'], ['payroll-sla-manager','Payroll SLA manager'],
  ['network-remediation-operator','Network remediation operator'], ['payroll-remediation-operator','Payroll remediation operator'],
  ['network-remediation-reviewer','Network remediation reviewer'], ['payroll-remediation-reviewer','Payroll remediation reviewer'],
  ['network-inventory-manager','Network inventory manager'], ['payroll-inventory-manager','Payroll inventory manager'],
  ['enterprise-inventory-manager','Enterprise inventory manager'], ['enterprise-inventory-reviewer','Enterprise inventory reviewer'],
  ['network-automation-manager','Network automation manager'], ['payroll-automation-manager','Payroll automation manager'],
  ['network-automation-reviewer','Network automation reviewer'], ['payroll-automation-reviewer','Payroll automation reviewer'],
  ['enterprise-automation-manager','Enterprise automation manager'], ['enterprise-automation-reviewer','Enterprise automation reviewer'],
  ['network-on-call', 'Network on-call responder'], ['payroll-on-call','Payroll on-call responder'], ['assistant', 'Assistant · Delegated access']
] as const;
export function demoActor(id: string): Actor {
  const name = personas.find(person => person[0] === id)?.[1] ?? personas[0][1];
  const support: Record<string, string[]> = { oliver: ['service-desk', 'network-support', 'payroll-support'],
    'desk-analyst': ['service-desk'], 'network-analyst': ['network-support'], 'payroll-analyst': ['payroll-support'],
    'network-change-reviewer': ['network-support'], 'payroll-change-reviewer': ['payroll-support'],
    'network-commander':['network-support'],'payroll-commander':['payroll-support'],
    'network-recovery-reviewer':['network-support'],'payroll-recovery-reviewer':['payroll-support'],
    'network-sla-manager':['network-support'],'payroll-sla-manager':['payroll-support'],'network-remediation-operator':['network-support'],'payroll-remediation-operator':['payroll-support'],'network-remediation-reviewer':['network-support'],'payroll-remediation-reviewer':['payroll-support'],'network-inventory-manager':['network-support'],'payroll-inventory-manager':['payroll-support'],'enterprise-inventory-manager':['network-support','payroll-support'],'enterprise-inventory-reviewer':['network-support','payroll-support'],'network-automation-manager':['network-support'],'payroll-automation-manager':['payroll-support'],'network-automation-reviewer':['network-support'],'payroll-automation-reviewer':['payroll-support'],'enterprise-automation-manager':['network-support','payroll-support'],'enterprise-automation-reviewer':['network-support','payroll-support'] };
  return { id, name, profile: 'demo', authenticated: true, isEmployee: id === 'maya' || id === 'daniel',
    isContractor: id === 'daniel', isReviewer: id === 'priya', isOperator: id === 'oliver',
    isTrainer: id === 'oliver', isKnowledgePublisher: id === 'oliver', isAgent: id === 'assistant', isChangeReviewer: id.endsWith('-change-reviewer')||id==='enterprise-inventory-reviewer',
    isMajorCommander:id.endsWith('-commander'), isRecoveryReviewer:id.endsWith('-recovery-reviewer'),
    isAnalyticsViewer:id==='executive-analytics',isSlaManager:id.endsWith('-sla-manager'),isRemediationOperator:id.endsWith('-remediation-operator')||id==='enterprise-inventory-manager',isRemediationReviewer:id.endsWith('-remediation-reviewer')||id==='enterprise-inventory-reviewer',isInventoryManager:id.includes('-inventory-'),isAutomationManager:id.endsWith('-automation-manager'),isAutomationReviewer:id.endsWith('-automation-reviewer'),
    deskQueues: support[id] ?? [], onCallQueues: id === 'oliver' ? ['network-on-call', 'payroll-on-call'] : id.endsWith('-on-call') ? [id] : [] };
}
export function isStaff(a: Actor) { return Boolean(a.isReviewer || a.isOperator || a.isKnowledgePublisher || a.isTrainer || a.isAnalyticsViewer || a.deskQueues.length || a.onCallQueues.length); }
export class ApiError extends Error { constructor(public status: number, message: string) { super(message); } }
export function headersFor(actor: Actor) {
  const headers: Record<string, string> = {};
  if (actor.profile === 'demo') headers['X-Demo-Actor'] = actor.id;
  if (actor.csrf) headers['X-CSRF-Token'] = actor.csrf;
  return headers;
}
export type Api = <T>(path: string, method?: string, body?: unknown, key?: string) => Promise<T>;
export function createApi(actor: Actor): Api {
  return async <T,>(path: string, method = 'GET', body?: unknown, key?: string): Promise<T> => {
    const headers = headersFor(actor);
    if (body !== undefined) headers['Content-Type'] = 'application/json';
    if (key) headers['Idempotency-Key'] = key;
    const response = await fetch('/api' + path, { method, credentials: 'same-origin', headers,
      cache: 'no-store', body: body === undefined ? undefined : JSON.stringify(body) });
    const value = await response.json().catch(() => null);
    if (response.status === 401 && actor.profile === 'production') window.dispatchEvent(new Event('servicemind:session-expired'));
    if (!response.ok) throw new ApiError(response.status, value?.reason ?? 'ServiceMind returned HTTP ' + response.status + '.');
    return value as T;
  };
}
export function useAction() {
  const lock = useRef(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');
  async function run(task: () => Promise<void>, success = '') {
    if (lock.current) return;
    lock.current = true; setBusy(true); setError(''); setMessage('');
    try { await task(); setMessage(success); }
    catch (e) { setError(e instanceof Error ? e.message : 'The request could not be completed.'); }
    finally { lock.current = false; setBusy(false); }
  }
  return { busy, error, message, run, setError };
}

export interface Incident { id: string; owner: string; service: string; symptoms: string; impact: string; priority: string; queue: string;
  state: string; revision: number; openedAt: number; responseDue: number; respondedAt: number | null; publicResolution: string | null; verifiedAt: number | null; }
export interface Activity { revision: number; actor: string; action: string; detail: string; at: number }
export interface IncidentSla { originalPriority:string;policyVersion:number;calendarVersion?:number|null;responseDue:number;resolutionDue:number;respondedAt?:number|null;verifiedAt?:number|null;responseStatus:string;resolutionStatus:string }
export interface IncidentDetail { incident: Incident; activity?: Activity[]; sla?:IncidentSla }
export interface Alert { incidentId: string; queue: string; raisedAt: number; revision: number }
export interface Citation { id: string; revision: number; service: string; audience: string; title: string; guidance: string; publishedAt: number; url: string }
export interface Article extends Omit<Citation, 'publishedAt'|'url'> { publishedAt: number|null; retiredAt: number|null }
export interface Draft { state: string; id?: string; engine?: string; audience?: string; recommendation?: string; message?: string; citation?: Citation }
export interface Equipment { id: string; owner: string; reviewer: string; revision: number; model: string; modelName: string; state: string; createdAt: number;
  catalogueVersion: number; decision?: { id: string; outcome: string; reviewer: string; decidedAt: number }; dispatch?: { id: string; reference?: string; operator?: string; dispatchedAt: number|null; receivedAt: number|null } }
export interface Catalogue { item: string; version: number; models: { code: string; name: string }[] }
export interface PayrollUpdate { id: string; status: string; message: string; version: number|null; publishedAt?: number|null }
export interface PayrollLookup { id: string; status: string; message: string; version: number|null; checkedAt: number }
export interface PlanSummary { id: string; owner?: string; revision: number; state: string }
export interface Task { kind: string; state: string; operation?: string; reference?: string; attributable?: boolean; detail?: string }
export interface Plan extends PlanSummary { ticket?: string; days?: number; reuseDatabase?: boolean; decision?: string; contractor?: boolean; trainingCurrent?: boolean;
  assistantGrant?: boolean; progress: string; candidate?: { days?: number; source: string; explanation: string }; tasks: Task[];
  timeline?: { kind: string; detail: string; time: number }[]; notifications?: { kind: string; detail: string; time: number }[] }

export const path = (prefix: string, id: string) => prefix + '/' + encodeURIComponent(id);
export const incidentPath = (id: string) => path('/desk/incidents', id);
export const equipmentPath = (id: string) => path('/equipment/requests', id);
export const planPath = (id: string) => path('/plans', id);
export const citationPath = (item: {id: string; revision: number}) => path('/knowledge/articles', item.id) + '/revisions/' + item.revision;
export function time(value?: number | null) { return value == null ? 'Pending' : new Date(value * 1000).toLocaleString(undefined, {dateStyle:'medium',timeStyle:'short'}); }
export function label(value: string) {
  const labels: Record<string,string> = {'vpn':'VPN','payroll':'Payroll','service-desk':'Service Desk','network-support':'Network Support','payroll-support':'Payroll Support',
    'network-on-call':'Network On-call','payroll-on-call':'Payroll On-call','pending-review':'Awaiting review','pending-dispatch':'Awaiting dispatch',
    'awaiting-confirmation':'Awaiting confirmation','verified':'Recovery confirmed','no-evidence':'No matching evidence','unconfirmed':'No confirmed outage',
    'outage':'Confirmed outage','requester':'All signed-in users','operator':'Internal support'};
  return labels[value] ?? value.replace(/-/g,' ').replace(/^./, c=>c.toUpperCase());
}
export function decisionKey(actor: Actor, scope: string) {
  const key = 'servicemind.workspace.decision.' + actor.id + '.' + scope;
  let value = sessionStorage.getItem(key);
  if (!value) { value = crypto.randomUUID(); sessionStorage.setItem(key, value); }
  return value;
}
export function retryId(ref: { current: { fingerprint: string; id: string } | null }, body: object) {
  const fingerprint = JSON.stringify(body);
  if (ref.current?.fingerprint !== fingerprint) ref.current = { fingerprint, id: crypto.randomUUID() };
  return ref.current.id;
}

