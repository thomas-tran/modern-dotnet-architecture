import { useRef, useState } from 'react';

export interface Actor {
  id: string; name: string; profile: 'demo' | 'production'; authenticated: boolean;
  browser?: boolean; csrf?: string; evidenceAudience?: string;
  isEmployee?: boolean; isReviewer?: boolean; isOperator?: boolean; isContractor?: boolean;
  isTrainer?: boolean; isAgent?: boolean;
}
export const personas = [
  ['maya', 'Maya · Employee'], ['daniel', 'Daniel · Contractor'], ['priya', 'Priya · Reviewer'],
  ['oliver', 'Oliver · Onboarding operations'], ['assistant', 'Assistant · Delegated access']
] as const;
export function demoActor(id: string): Actor {
  const name = personas.find(person => person[0] === id)?.[1] ?? personas[0][1];
  return { id, name, profile: 'demo', authenticated: true, isEmployee: id === 'maya' || id === 'daniel',
    isContractor: id === 'daniel', isReviewer: id === 'priya', isOperator: id === 'oliver',
    isTrainer: id === 'oliver', isAgent: id === 'assistant' };
}
export function isStaff(a: Actor) { return Boolean(a.isReviewer || a.isOperator || a.isTrainer); }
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

export interface PlanSummary { id: string; owner?: string; revision: number; state: string }
export interface Task { kind: string; state: string; operation?: string; reference?: string; attributable?: boolean; detail?: string }
export interface Plan extends PlanSummary { ticket?: string; days?: number; reuseDatabase?: boolean; decision?: string; contractor?: boolean; trainingCurrent?: boolean;
  assistantGrant?: boolean; progress: string; candidate?: { days?: number; source: string; explanation: string }; tasks: Task[];
  timeline?: { kind: string; detail: string; time: number }[]; activity?: { kind: string; detail: string; time: number }[];
  notifications?: { kind: string; detail: string; time: number }[] }

export const path = (prefix: string, id: string) => prefix + '/' + encodeURIComponent(id);
export const planPath = (id: string) => path('/plans', id);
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

