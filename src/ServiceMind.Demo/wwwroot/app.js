"use strict";

const el = id => document.getElementById(id);
let selected = null;
let displayed = null;
let stream = null;
const names = { maya: "Maya", daniel: "Daniel", priya: "Priya", oliver: "Oliver" };
const states = {
  draft: "Draft", "pending-review": "Awaiting review", approved: "Approved",
  "awaiting-fulfilment": "Awaiting fulfilment", "waiting-training": "Waiting for training",
  complete: "Complete", partial: "In progress", retained: "Awaiting delivery", queued: "Queued",
  ready: "Ready", running: "In progress", uncertain: "Reply missing", reconciling: "Reconciling",
  "release-pending": "Release pending", cancelled: "Cancelled", "cancelled-cleanup-pending": "Cleanup pending",
  "cancelled-settled": "Cancelled · settled", preserved: "Preserved", released: "Released",
  "needs-attention": "Needs attention"
};
const title = word => word[0].toUpperCase() + word.slice(1);

function announce(message, error = false) {
  const banner = el("notice");
  banner.textContent = message;
  banner.classList.toggle("error", error);
  banner.hidden = !message;
}

async function api(path, { method = "GET", body, key } = {}) {
  const headers = { "X-Demo-Actor": el("actor").value };
  if (body !== undefined) headers["Content-Type"] = "application/json";
  if (key) headers["Idempotency-Key"] = key;
  const result = await fetch("/api" + path, { method, headers, body: body === undefined ? undefined : JSON.stringify(body) });
  const data = await result.json().catch(() => ({}));
  if (!result.ok) throw new Error(data.reason || "ServiceMind returned HTTP " + result.status + ".");
  return data;
}

const planPath = id => "/plans/" + encodeURIComponent(id);

function busy(node, run) {
  return async event => {
    event.preventDefault();
    node.disabled = true;
    el("actor").disabled = true;
    announce("");
    try { await run(); }
    catch (error) { announce(error.message, true); }
    finally { node.disabled = false; el("actor").disabled = false; }
  };
}

function statusLabel(state) {
  const badge = document.createElement("span");
  badge.className = "status";
  badge.dataset.state = state;
  badge.textContent = states[state] || state;
  return badge;
}

function renderHistory(id, entries) {
  const list = el(id);
  list.replaceChildren();
  for (const entry of entries) {
    const line = document.createElement("li");
    const stamp = new Date(entry.time * 1000).toLocaleTimeString([], { hour: "2-digit", minute: "2-digit" });
    line.textContent = stamp + " · " + entry.detail;
    list.append(line);
  }
  if (!entries.length) {
    const line = document.createElement("li");
    line.textContent = "No deliveries recorded yet.";
    list.append(line);
  }
}

function render(plan) {
  displayed = plan;
  const actor = el("actor").value;
  const isOwner = actor === plan.owner;
  const isDraft = ["draft", "pending-review"].includes(plan.state);
  el("empty").hidden = true;
  el("detail").hidden = false;
  el("plan-label").textContent = "Plan " + plan.id;
  el("plan-title").textContent = plan.owner ? names[plan.owner] + "’s onboarding" : "Onboarding progress";
  el("plan-ticket").textContent = plan.ticket || "";
  el("original-ticket").hidden = !plan.ticket;
  const progress = el("progress");
  progress.textContent = states[plan.progress] || plan.progress;
  progress.dataset.state = plan.progress;
  const metadata = el("metadata");
  metadata.replaceChildren();
  const rows = [["Review revision", plan.revision || "Awaiting terms"]];
  if (plan.days) rows.push(["Database duration", plan.days + (plan.days === 1 ? " day" : " days")]);
  if (plan.decision) rows.push(["Approval", "Recorded"]);
  if (plan.owner) rows.push(["Training evidence", plan.trainingCurrent ? "Verified" : "Awaiting completion"]);
  for (const [label, value] of rows) {
    const field = document.createElement("div");
    const term = document.createElement("dt");
    const description = document.createElement("dd");
    term.textContent = label;
    description.textContent = value;
    field.append(term, description);
    metadata.append(field);
  }

  el("candidate-panel").hidden = !plan.candidate || !isDraft;
  if (plan.candidate) {
    const days = plan.candidate.days;
    const suggestion = days ? "Proposed duration " + days + " days. " : "";
    el("candidate").textContent = suggestion + plan.candidate.explanation + " Source: " + plan.candidate.source + ".";
  }

  el("terms-form").hidden = !isOwner || !isDraft;
  el("days").value = plan.days ?? plan.candidate?.days ?? "";
  el("reuse").checked = plan.reuseDatabase === true;
  el("reuse-field").hidden = plan.owner !== "maya";
  el("approve").hidden = actor !== "priya" || plan.state !== "pending-review";
  el("cancel").hidden = !isOwner || plan.state === "cancelled";
  el("grant").hidden = actor !== "maya" || !isOwner;
  el("grant").textContent = plan.assistantGrant ? "Revoke assistant read" : "Grant assistant read";
  el("evidence").hidden = actor !== "daniel" || !isOwner || plan.revision === 0 || plan.state === "cancelled";
  el("training").hidden = actor !== "oliver" || plan.owner !== "maya" ||
    plan.state !== "approved" || plan.trainingCurrent || !plan.tasks.some(t => t.kind === "training" && t.state === "ready");
  el("expire").hidden = actor !== "oliver" || !plan.tasks.some(t =>
    t.kind === "database" && t.state === "ready" && t.attributable);
  el("watch").hidden = plan.state === "draft" || plan.state === "pending-review";
  el("task-empty").hidden = plan.tasks.length > 0;
  const tasks = el("tasks");
  tasks.replaceChildren();
  for (const task of plan.tasks) {
    const row = document.createElement("li");
    const label = document.createElement("strong");
    label.textContent = title(task.kind);
    const badge = statusLabel(task.state);
    if (task.kind === "training" && task.state === "ready") badge.textContent = "Assigned";
    row.append(label, badge);
    if (task.detail) {
      const detail = document.createElement("p");
      detail.textContent = task.detail;
      row.append(detail);
    }
    tasks.append(row);
  }
  el("history").hidden = actor === "assistant";
  renderHistory("timeline", plan.timeline || []);
  renderHistory("notifications", plan.notifications || []);
  el("ledger-panel").hidden = actor !== "oliver";
}

function stopProgress() {
  const previous = stream;
  stream = null;
  previous?.abort();
  el("watch").textContent = "Watch progress";
}

async function open(id) {
  if (selected !== id) stopProgress();
  const plan = await api(planPath(id));
  selected = id;
  el("open-id").value = id;
  el("ledger").textContent = "";
  render(plan);
}

async function saved() {
  const list = el("plans");
  const plans = await api("/plans");
  list.replaceChildren();
  for (const plan of plans) {
    const item = document.createElement("li");
    const button = document.createElement("button");
    const state = document.createElement("small");
    button.type = "button";
    button.textContent = plan.id + " · " + names[plan.owner];
    state.textContent = states[plan.state];
    button.append(state);
    button.addEventListener("click", busy(button, () => open(plan.id)));
    item.append(button);
    list.append(item);
  }
}

async function controls() {
  const current = await api("/operator/controls");
  for (const [id, key] of [["pause-relay", "pauseRelay"], ["pause-timeline", "pauseTimeline"],
     ["pause-provider", "pauseProvider"], ["lose-reply", "loseNextReply"], ["pause-after-reply", "pauseAfterLostReply"]])
    el(id).checked = current[key];
}

async function setActor() {
  stopProgress();
  const actor = el("actor").value;
  sessionStorage.setItem("servicemind.actor", actor);
  selected = null;
  displayed = null;
  el("detail").hidden = true;
  el("empty").hidden = false;
  el("intake").hidden = !["maya", "daniel"].includes(actor);
  el("controls").hidden = actor !== "oliver";
  if (actor === "maya" || actor === "daniel") {
    el("intake-id").value = actor === "maya" ? "P12" : "P84";
    el("ticket").value = actor === "maya"
      ? "Set me up for Inventory. I need contributor access, a workspace, team tools, training, and a development database for seven days."
      : "Set me up for Inventory with access, a workspace, team tools, training, and a development database until sprint end.";
  }
  await saved();
  if (actor === "oliver") await controls();
}

const action = (id, callback) => el(id).addEventListener("click", busy(el(id), callback));
const onSubmit = (id, callback) => el(id).addEventListener("submit", busy(el(id).querySelector("button"), callback));

onSubmit("intake-form", async () => {
  const created = await api("/plans", { method: "POST", body: { id: el("intake-id").value, ticket: el("ticket").value } });
  await saved();
  await open(created.id);
  announce("Onboarding ticket saved.");
});
onSubmit("open-form", () => open(el("open-id").value));
onSubmit("terms-form", async () => {
  const updated = await api(planPath(selected) + "/terms", { method: "PUT", body: {
    expectedRevision: displayed.revision, days: Number(el("days").value), reuseDatabase: el("reuse").checked
  } });
  render(updated);
  await saved();
  announce("Revision " + updated.revision + " is ready for Priya to review.");
});
onSubmit("control-form", async () => {
  await api("/operator/controls", { method: "PUT", body: {
    pauseRelay: el("pause-relay").checked, pauseTimeline: el("pause-timeline").checked,
    pauseProvider: el("pause-provider").checked, loseNextReply: el("lose-reply").checked,
    pauseAfterLostReply: el("pause-after-reply").checked
  } });
  announce("Delivery controls saved.");
});
el("watch").addEventListener("click", async () => {
  if (stream) {
    stopProgress();
    return;
  }
  const source = new AbortController();
  stream = source;
  el("watch").textContent = "Stop watching";
  try {
    const reply = await fetch("/api" + planPath(selected) + "/progress", {
      headers: { "X-Demo-Actor": el("actor").value },
      signal: source.signal
    });
    if (!reply.ok || !reply.body) throw new Error("Progress is unavailable to this caller.");
    const reader = reply.body.getReader();
    const decoder = new TextDecoder();
    let buffer = "";
    try {
      while (stream === source) {
        const { value, done } = await reader.read();
        if (done || stream !== source) break;
        buffer += decoder.decode(value, { stream: true });
        const frames = buffer.split("\n\n");
        buffer = frames.pop();
        for (const frame of frames) {
          if (!frame.startsWith("data: ")) continue;
          const snapshot = JSON.parse(frame.slice(6));
          const prior = new Map(displayed.tasks.map(task => [task.kind, task]));
          render({
            ...displayed, ...snapshot,
            tasks: snapshot.tasks.map(task => ({ ...prior.get(task.kind), ...task }))
          });
        }
      }
    } finally {
      await reader.cancel().catch(() => {});
      reader.releaseLock();
    }
  } catch (error) {
    if (!source.signal.aborted) announce(error.message, true);
  } finally {
    if (stream === source) stopProgress();
  }
});
action("refresh-list", saved);
action("reload-plan", () => open(selected));
action("approve", async () => {
  const revision = displayed.revision;
  const keyName = ["servicemind.approval", selected, revision].join(".");
  let key = sessionStorage.getItem(keyName);
  if (!key) {
    key = crypto.randomUUID();
    sessionStorage.setItem(keyName, key);
  }
  await api(planPath(selected) + "/approval", { method: "POST", key, body: { expectedRevision: revision } });
  await open(selected);
  await saved();
  announce("Approval recorded. Required tasks are tracked below.");
});
action("cancel", async () => {
  render(await api(planPath(selected) + "/cancellation", { method: "POST", body: { expectedRevision: displayed.revision } }));
  await saved();
  announce("Cancellation recorded. Check the task list for any remaining cleanup.");
});
action("grant", async () => {
  const result = await api(planPath(selected) + "/grant", { method: "POST", body: { enabled: !displayed.assistantGrant } });
  await open(selected);
  announce(result.enabled ? "The assistant can read this plan for ten minutes." : "Assistant access revoked.");
});
action("evidence", async () => {
  const path = planPath(selected) + "/evidence";
  const { nonce } = await api(path + "/challenge", { method: "POST" });
  const { presentation } = await api(path + "/present", { method: "POST", body: { nonce } });
  await api(path + "/verify", { method: "POST", body: { nonce, presentation } });
  await open(selected);
  announce("Course completion verified. The exam score stayed with the simulated holder.");
});
action("training", async () => {
  render(await api(planPath(selected) + "/training", { method: "POST" }));
  announce("Training completion recorded.");
});
action("expire", async () => {
  await api("/operator" + planPath(selected) + "/expire-database", { method: "POST" });
  await open(selected);
  announce("The original database is due for release.");
});
action("inspect", async () => {
  const payload = await api("/operator" + planPath(selected) + "/ledger");
  el("ledger").textContent = JSON.stringify(payload, null, 2);
});
el("actor").addEventListener("change", () => {
  announce("");
  setActor().catch(error => announce(error.message, true));
});
const lastActor = sessionStorage.getItem("servicemind.actor");
if ([...el("actor").options].some(option => option.value === lastActor)) el("actor").value = lastActor;
setActor().catch(error => announce(error.message, true));
