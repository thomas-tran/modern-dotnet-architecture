import type { Activity, Citation } from './api';

export interface MajorIncident { id:string; service:string; title:string; commander:string; state:string; revision:number; createdAt:number; recoveredAt?:number; review?:string }
export interface MajorCandidate { id:string; revision:number; symptoms:string; priority:string }
export interface MajorLink extends MajorCandidate { linkedRevision:number; service:string; queue:string; state:string; verifiedAt?:number; acknowledgedAt?:number; isMonitoring?:boolean }
export interface Communication { revision:number; status:string; message:string; publishedAt:number }
export interface PublicUpdate { id:string; service:string; status:string; message:string; publishedAt:number }
export interface RecoveryRun { id:string; majorId:string; majorRevision:number; requester:string; diagnosis:string; guidance:string; articleId?:string; articleRevision?:number; state:string; revision:number; reviewer?:string; approvedUntil?:number; createdAt:number; outcome?:string }
export interface RecoveryDetail { run:RecoveryRun; major:MajorIncident; targets:{id:string; expectedRevision:number; initialState:string}[]; reviewCurrent:boolean; activity:Activity[] }
export interface MajorDetail { item:MajorIncident; incidents:MajorLink[]; unavailableIncidents:number; unavailableLinks:{id:string;linkedRevision:number}[]; communications:Communication[]; workflows:RecoveryRun[]; activity:Activity[] }
export interface Diagnosis { state:string; engine:string; majorRevision:number; summary:string; recommendation:string; citation?:Citation; evidence:{id:string;revision:number;priority:string;state:string;verifiedAt?:number;acknowledgedAt?:number}[] }
export const activeRecovery = (state:string) => ['pending-review','approved','awaiting-confirmation'].includes(state);
