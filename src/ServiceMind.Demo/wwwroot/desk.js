"use strict";

const el = id => document.getElementById(id);
const serviceNames = { vpn: "VPN", payroll: "Payroll" };
const payrollLabels = { unconfirmed: "No confirmed outage", outage: "Confirmed outage", restored: "Restored" };
const incidentLabels = { open: "Open", "awaiting-confirmation": "Awaiting confirmation", verified: "Recovery confirmed" };
const queueNames = {
  "service-desk": "Service Desk", "network-support": "Network Support", "payroll-support": "Payroll Support",
  "network-on-call": "Network On-call", "payroll-on-call": "Payroll On-call"
};
const actionNames = {
  reported: "Reported", triage: "Triaged", handoff: "Handed off", escalate: "Escalated", "propose-fix": "Resolution proposed",
  verify: "Recovery confirmed", "acknowledge-alert": "Alert acknowledged"
};
const time = seconds => seconds === null ? "Pending" : new Date(seconds * 1000).toLocaleString();
const incidentPath = id => "/incidents/" + encodeURIComponent(id);
let session, displayed, pendingReport, pendingDraft;
let alerts = [];
let updates = [];
let running = false;
let payrollVersion = 0;
let copilotDraftId;

function actor() {
  if (session.profile !== "demo") return session;
  const id = el("actor").value;
  const deskQueues = {
    oliver: ["service-desk", "network-support", "payroll-support"],
    "desk-analyst": ["service-desk"], "network-analyst": ["network-support"], "payroll-analyst": ["payroll-support"]
  }[id] || [];
  const onCallQueues = {
    oliver: ["network-on-call", "payroll-on-call"], "network-on-call": ["network-on-call"]
  }[id] || [];
  return { id, isEmployee: id === "maya" || id === "daniel", deskQueues, onCallQueues };
}

function announce(message, error = false) {
  el("notice").textContent = message;
  el("notice").classList.toggle("error", error);
  el("notice").hidden = !message;
}

async function api(path, body) {
  const headers = {};
  if (session.profile === "demo") headers["X-Demo-Actor"] = actor().id;
  if (session.csrf) headers["X-CSRF-Token"] = session.csrf;
  if (body !== undefined) headers["Content-Type"] = "application/json";
  const response = await fetch("/api/desk" + path, {
    method: body === undefined ? "GET" : "POST", headers,
    body: body === undefined ? undefined : JSON.stringify(body)
  });
  const value = await response.json().catch(() => ({}));
  if (!response.ok) throw new Error(value.reason || "ServiceMind returned HTTP " + response.status + ".");
  return value;
}

function bind(id, event, run) {
  el(id).addEventListener(event, async input => {
    input.preventDefault();
    if (running) return;
    running = true;
    const controls = Array.from(el("workspace").querySelectorAll("button, select, textarea")).concat(el("actor"));
    controls.forEach(control => { control.disabled = true; });
    announce("");
    try { await run(input); }
    catch (error) { announce(error.message, true); }
    finally {
      controls.forEach(control => { control.disabled = false; });
      running = false;
    }
  });
}

function list(id, items, empty, makeRow) {
  const rows = items.map(item => {
    const row = document.createElement("li");
    row.append(makeRow(item));
    return row;
  });
  if (!rows.length && empty) {
    const row = document.createElement("li");
    row.textContent = empty;
    rows.push(row);
  }
  el(id).replaceChildren(...rows);
}

function listButton(text, value) {
  const button = document.createElement("button");
  button.type = "button";
  button.dataset.key = value;
  button.textContent = text;
  return button;
}

function setupAction() {
  const action = el("staff-action").value;
  el("target-control").hidden = action !== "handoff";
  el("operator-note-label").textContent = action === "propose-fix" ? "Resolution visible to the requester" : "Private note";
}

function render(detail) {
  renderDraft(null);
  displayed = detail?.incident;
  el("detail").hidden = !displayed;
  if (!displayed) return;
  const incident = displayed;
  el("incident-title").textContent = serviceNames[incident.service] + " · " + incident.id;
  el("incident-symptoms").textContent = incident.symptoms;
  el("incident-status").textContent = incidentLabels[incident.state];
  el("incident-status").dataset.state = incident.state;
  el("resolution").textContent = incident.publicResolution || "";
  el("resolution").hidden = !incident.publicResolution;
  const handlesQueue = actor().deskQueues.includes(incident.queue);
  el("action-form").hidden = !handlesQueue || incident.state !== "open";
  el("acknowledge").hidden = !alerts.some(alert => alert.incidentId === incident.id);
  el("verify").hidden = actor().id !== incident.owner || incident.state !== "awaiting-confirmation";
  el("activity-panel").hidden = !detail.activity;
  el("copilot-panel").hidden = !handlesQueue || incident.state !== "open";
  const destination = incident.service === "vpn" ? "network-support" : "payroll-support";
  el("target-queue").replaceChildren(...["service-desk", destination].filter(queue => queue !== incident.queue)
    .map(queue => new Option(queueNames[queue], queue)));
  el("staff-action").value = "triage";
  el("staff-action").querySelector('[value="escalate"]').hidden = incident.priority === "p1";
  el("operator-note").value = "";
  setupAction();
  list("activity", detail.activity ?? [], "", item => actionNames[item.action] + " · " + item.detail);
  const fields = [["Priority", incident.priority.toUpperCase()], ["Queue", queueNames[incident.queue]],
    ["Opened", time(incident.openedAt)], ["Original response due", time(incident.responseDue)],
    ["First acknowledged", time(incident.respondedAt)], ["Revision", incident.revision]];
  el("incident-fields").replaceChildren(...fields.map(([label, value]) => {
    const field = document.createElement("div");
    const term = document.createElement("dt");
    const definition = document.createElement("dd");
    term.textContent = label;
    definition.textContent = value;
    field.append(term, definition);
    return field;
  }));
}

function renderDraft(draft) {
  copilotDraftId = draft?.id ?? null;
  el("copilot-result").hidden = !draft;
  el("copilot-state").textContent = draft?.id ? "Review required · " + draft.engine : "No matching evidence";
  el("copilot-guidance").textContent = draft?.recommendation ?? draft?.message ?? "";
  const source = el("copilot-source");
  source.hidden = !draft?.citation;
  source.removeAttribute("href");
  source.textContent = "";
  if (draft?.citation) {
    const citation = draft.citation;
    source.href = "/knowledge.html?" + new URLSearchParams({ id: citation.id, revision: citation.revision });
    source.textContent = citation.title + " · revision " + citation.revision;
  }
  el("copilot-review").hidden = !draft?.id;
}

async function refresh(id = displayed?.id) {
  const canSeeAlerts = actor().onCallQueues.length > 0;
  const canPublishPayroll = actor().deskQueues.includes("payroll-support");
  const [incidents, pending, publications] = await Promise.all([
    api("/incidents"), canSeeAlerts ? api("/on-call") : [], canPublishPayroll ? api("/payroll/updates") : []
  ]);
  alerts = pending;
  updates = publications;
  payrollVersion = Math.max(0, ...updates.map(item => item.version ?? 0));
  el("report-panel").hidden = !actor().isEmployee;
  el("alerts-panel").hidden = !canSeeAlerts;
  el("publication-panel").hidden = !canPublishPayroll;
  list("incidents", incidents, "No incidents are visible to this account.", item =>
    listButton(serviceNames[item.service] + " · " + incidentLabels[item.state] + " · " + item.id, item.id));
  list("alerts", alerts, "No pending alerts.", alert => {
    const canOpen = incidents.some(item => item.id === alert.incidentId);
    const text = queueNames[alert.queue] + " · " + alert.incidentId;
    const button = listButton(canOpen ? text : "Acknowledge " + text, alert.incidentId);
    if (!canOpen) button.dataset.acknowledge = alert.revision;
    return button;
  });
  list("updates", updates, "No status updates.", update => {
    const entry = document.createElement("div");
    const message = document.createElement("p");
    message.textContent = (update.version ? "Version " + update.version : "Draft") + " · " +
      payrollLabels[update.status] + " · " + update.message;
    entry.append(message);
    if (!update.version) entry.append(listButton("Publish this draft", update.id));
    return entry;
  });
  if (id && incidents.some(item => item.id === id)) render(await api(incidentPath(id)));
  else render(null);
}

async function act(action, note, queue) {
  const id = displayed.id;
  const relinquishing = action === "handoff" && !actor().deskQueues.includes(queue) && displayed.owner !== actor().id;
  await api(incidentPath(id) + "/actions", { expectedRevision: displayed.revision, action, note, queue });
  if (relinquishing) {
    render(null);
    announce("Incident handed off to " + queueNames[queue] + ".");
  }
  await refresh(id);
}

async function start() {
  const response = await fetch("/session");
  if (!response.ok) throw new Error("Could not load the ServiceMind session.");
  session = await response.json();
  el("onboarding-link").hidden = !!session.deskOnly;
  el("actor-control").hidden = session.profile !== "demo";
  if (session.profile !== "demo" && !session.authenticated) {
    el("signin").hidden = !session.browser;
    announce("Sign in to use the service desk.");
    return;
  }
  if (session.profile !== "demo") {
    el("user-name").textContent = session.name || session.id;
    el("user-name").hidden = false;
  }
  await refresh();
  el("workspace").hidden = false;
}

bind("actor", "change", async () => {
  render(null);
  el("payroll-result").hidden = true;
  for (const id of ["incidents", "alerts", "updates"]) el(id).replaceChildren();
  el("alerts-panel").hidden = true;
  el("publication-panel").hidden = true;
  el("draft-message").value = "";
  el("symptoms").value = "";
  await refresh();
});
bind("report", "submit", async () => {
  const terms = { service: el("service").value, impact: el("impact").value, symptoms: el("symptoms").value };
  const fingerprint = JSON.stringify([actor().id, terms]);
  if (pendingReport?.fingerprint !== fingerprint) pendingReport = { fingerprint, id: crypto.randomUUID() };
  const incident = await api("/incidents", { id: pendingReport.id, ...terms });
  pendingReport = null;
  el("report").reset();
  await refresh(incident.id);
});
bind("refresh-list", "click", () => refresh());
bind("refresh-incident", "click", () => refresh());
bind("incidents", "click", async event => {
  const key = event.target.closest("button[data-key]")?.dataset.key;
  if (key) await refresh(key);
});
bind("alerts", "click", async event => {
  const selected = event.target.closest("button[data-key]");
  if (!selected) return;
  const { key, acknowledge } = selected.dataset;
  if (!acknowledge) await refresh(key);
  else {
    await api(incidentPath(key) + "/actions", { expectedRevision: Number(acknowledge), action: "acknowledge-alert" });
    await refresh();
    announce("On-call alert acknowledged.");
  }
});
el("staff-action").addEventListener("change", setupAction);
bind("action-form", "submit", () => act(el("staff-action").value, el("operator-note").value, el("target-queue").value));
bind("acknowledge", "click", () => act("acknowledge-alert"));
bind("verify", "click", () => act("verify"));
bind("copilot-form", "submit", async () => {
  renderDraft(null);
  renderDraft(await api(incidentPath(displayed.id) + "/copilot",
    { expectedRevision: displayed.revision, audience: el("copilot-audience").value }));
});
bind("copilot-review", "click", async () => {
  const id = copilotDraftId;
  renderDraft(null);
  renderDraft(await api(incidentPath(displayed.id) + "/copilot/" + encodeURIComponent(id)));
});

bind("check-payroll", "click", async () => {
  const result = await api("/payroll/lookups", { id: crypto.randomUUID() });
  el("payroll-status").textContent = payrollLabels[result.status];
  el("payroll-message").textContent = result.message;
  el("payroll-reference").textContent = (result.version ? "Update " + result.version + " · " : "") + time(result.checkedAt);
  el("report-payroll").hidden = !actor().isEmployee || result.status === "outage";
  el("payroll-result").hidden = false;
});
el("report-payroll").addEventListener("click", () => {
  el("service").value = "payroll";
  el("symptoms").focus();
});
bind("draft", "submit", async () => {
  const terms = { status: el("draft-status").value, message: el("draft-message").value };
  const fingerprint = JSON.stringify([actor().id, terms]);
  if (pendingDraft?.fingerprint !== fingerprint) pendingDraft = { fingerprint, id: crypto.randomUUID() };
  await api("/payroll/updates", { id: pendingDraft.id, ...terms });
  pendingDraft = null;
  el("draft").reset();
  await refresh();
});
bind("updates", "click", async event => {
  const key = event.target.closest("button[data-key]")?.dataset.key;
  if (!key) return;
  await api("/payroll/updates/" + encodeURIComponent(key) + "/publication", { expectedVersion: payrollVersion });
  await refresh();
});

start().catch(error => announce(error.message, true));
