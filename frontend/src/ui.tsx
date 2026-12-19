import type { ReactNode } from 'react';
import { AlertCircle, CheckCircle2, Inbox, RefreshCw, ArrowUpRight } from 'lucide-react';
import { label } from './api';

export function Status({value}: {value:string}) {
  const color = ['p1','outage','declined','rejected','critical','high','blocked','needs-attention','failed','overdue','breached'].includes(value) ? 'danger' : ['p2','pending-review','pending-dispatch','awaiting-confirmation','uncertain','review-required','awaiting-evidence','retry','dispatching','verifying','executing','medium','moderate','known-error','implementing','rolled-back','monitoring','investigating','awaiting-on-call'].includes(value) ? 'warning'
    : ['verified','received','restored','complete','ready','published','approved','accepted','recommended','observed','low','resolved','completed','recovered','closed','acknowledged','met','passed','reviewed'].includes(value) ? 'success' : 'neutral';
  return <span className={'badge '+color}>{/^p[1-3]$/.test(value) ? value.toUpperCase() : label(value)}</span>;
}
export function Empty({title='Nothing to show',children}: {title?:string;children?:ReactNode}) {
  return <div className="empty"><Inbox size={28} strokeWidth={1.5}/><strong>{title}</strong>{children && <p>{children}</p>}</div>;
}
export function Notice({error,message}: {error?:string;message?:string}) {
  return <>{error && <div className="notice error" role="alert"><AlertCircle size={18}/>{error}</div>}{message && <div className="notice good" role="status"><CheckCircle2 size={18}/>{message}</div>}</>;
}
export function Title({eyebrow,title,description,children}: {eyebrow?:string;title:string;description?:string;children?:ReactNode}) {
  return <div className="page-title"><div>{eyebrow && <div className="eyebrow">{eyebrow}</div>}<h1>{title}</h1>{description&&<p>{description}</p>}</div>{children && <div className="actions">{children}</div>}</div>;
}
export function Panel({title,extra,children,className=''}: {title?:string;extra?:ReactNode;children:ReactNode;className?:string}) {
  return <section className={'panel '+className}>{(title||extra)&&<header className="panel-head">{title&&<h2>{title}</h2>}{extra}</header>}{children}</section>;
}
export function Refresh({onClick,disabled=false}: {onClick:()=>void;disabled?:boolean}) { return <button className="button secondary" onClick={onClick} disabled={disabled}><RefreshCw size={15} aria-hidden="true"/> Refresh</button>; }
export function Meta({fields}: {fields: [string, ReactNode][]}) { return <dl className="metadata">{fields.map(([key,value])=><div key={key}><dt>{key}</dt><dd>{value}</dd></div>)}</dl>; }
export function Metric({label,value,caption,tone=''}: {label:string;value:ReactNode;caption:string;tone?:string}) {
  return <div className={'metric '+tone}><span>{label}</span><strong>{value}</strong><small>{caption}</small></div>;
}
export function Shortcut({title,description,icon,href}: {title:string;description:string;icon:ReactNode;href:string}) {
  return <a href={href} className="shortcut"><span className="shortcut-icon">{icon}</span><span><strong>{title}</strong><small>{description}</small></span><ArrowUpRight className="shortcut-arrow" size={16}/></a>;
}

