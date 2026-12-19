"use strict";

const el = id => document.getElementById(id);
const requestsPath = "/equipment/requests";
const states = {
  "pending-review": "Awaiting review", declined: "Declined",
  "pending-dispatch": "Awaiting dispatch", dispatched: "Dispatched", received: "Received"
};
let session;
let displayed;
let pendingSubmission;
const decisionKeys = new Map();
const requestPath = id => requestsPath + "/" + encodeURIComponent(id);

function currentActor() {
  if (session.profile !== "demo") return session;
  const id = el("actor").value;
  return { id, isEmployee: id === "maya" || id === "daniel", isReviewer: id === "priya", isOperator: id === "oliver" };
}

function announce(message, error = false) {
  el("notice").textContent = message;
  el("notice").classList.toggle("error", error);
  el("notice").hidden = !message;
}

async function api(path, method = "GET", body, key) {
  const headers = {};
  if (session.profile === "demo") headers["X-Demo-Actor"] = currentActor().id;
  if (session.csrf) headers["X-CSRF-Token"] = session.csrf;
  if (key) headers["Idempotency-Key"] = key;
  if (body !== undefined) headers["Content-Type"] = "application/json";
  const response = await fetch("/api" + path, { method, headers,
    body: body === undefined ? undefined : JSON.stringify(body) });
  const data = await response.json().catch(() => ({}));
  if (!response.ok) throw new Error(data.reason || "ServiceMind returned HTTP " + response.status + ".");
  return data;
}

function bind(id, eventName, run) {
  el(id).addEventListener(eventName, async event => {
    event.preventDefault();
    const controls = Array.from(document.querySelectorAll("button, input, select"));
    controls.forEach(control => { control.disabled = true; });
    announce("");
    try { await run(event); }
    catch (error) { announce(error.message, true); }
    finally { controls.forEach(control => { control.disabled = false; }); }
  });
}

function render(request) {
  displayed = request;
  el("detail").hidden = !request;
  if (!request) return;

  const actor = currentActor();
  const owner = actor.id === request.owner;
  const pending = request.state === "pending-review";
  el("request-id").textContent = "Request " + request.id;
  el("request-title").textContent = request.modelName;
  el("state").textContent = states[request.state];
  el("state").dataset.state = request.state;
  el("edit-model").value = request.model;
  el("terms-form").hidden = !owner || !pending;
  el("review-actions").hidden = !pending || !actor.isReviewer || actor.id !== request.reviewer || owner;
  el("dispatch-form").hidden = !actor.isOperator || request.state !== "pending-dispatch";
  el("receive").hidden = !owner || request.state !== "dispatched";
  el("reference").value = "";

  const fields = [["Requester", request.owner], ["Review revision", request.revision],
    ["Catalogue version", request.catalogueVersion]];
  if (request.decision) fields.push(["Decision", request.decision.id], ["Reviewer", request.decision.reviewer]);
  if (request.dispatch) fields.push(["Dispatch task", request.dispatch.id]);
  if (request.dispatch?.reference) fields.push(["Dispatch reference", request.dispatch.reference]);
  if (request.dispatch?.receivedAt) {
    fields.push(["Received", new Date(request.dispatch.receivedAt * 1000).toLocaleString()]);
  }
  const entries = fields.map(([name, value]) => {
    const field = document.createElement("div");
    const term = document.createElement("dt");
    const description = document.createElement("dd");
    term.textContent = name;
    description.textContent = value;
    field.append(term, description);
    return field;
  });
  el("request-fields").replaceChildren(...entries);
}

async function refreshList() {
  el("new-request").hidden = !currentActor().isEmployee;
  const requests = await api(requestsPath);
  el("empty-list").hidden = requests.length > 0;
  const entries = requests.map(request => {
    const item = document.createElement("li");
    const button = document.createElement("button");
    button.type = "button";
    button.className = "secondary";
    button.dataset.requestId = request.id;
    button.textContent = request.modelName + " · " + request.id + " · " + states[request.state];
    item.append(button);
    return item;
  });
  el("requests").replaceChildren(...entries);
}

async function refresh(id = displayed.id) {
  render(await api(requestPath(id)));
  await refreshList();
}

async function decide(outcome) {
  const { id, revision } = displayed;
  const action = JSON.stringify([currentActor().id, id, revision, outcome]);
  if (!decisionKeys.has(action)) decisionKeys.set(action, crypto.randomUUID());
  await api(requestPath(id) + "/decision", "POST", { expectedRevision: revision, outcome }, decisionKeys.get(action));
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
    announce("Sign in to view equipment requests.");
    return;
  }
  if (session.profile !== "demo") {
    el("user-name").textContent = session.name || session.id;
    el("user-name").hidden = false;
  }
  const catalogue = await api("/equipment/catalogue");
  for (const id of ["new-model", "edit-model"]) {
    el(id).replaceChildren(...catalogue.models.map(model => new Option(model.name, model.code)));
  }
  await refreshList();
  el("workspace").hidden = false;
}

bind("actor", "change", async () => {
  render(null);
  el("requests").replaceChildren();
  await refreshList();
});
bind("requests", "click", async event => {
  const button = event.target.closest("button[data-request-id]");
  if (button) render(await api(requestPath(button.dataset.requestId)));
});
bind("reload-list", "click", refreshList);
bind("reload", "click", () => refresh());
bind("submit-form", "submit", async () => {
  const model = el("new-model").value;
  const owner = currentActor().id;
  if (!pendingSubmission || pendingSubmission.model !== model || pendingSubmission.owner !== owner) {
    pendingSubmission = { id: crypto.randomUUID(), model, owner };
  }
  const request = await api(requestsPath, "POST", { id: pendingSubmission.id, model });
  pendingSubmission = null;
  render(request);
  await refreshList();
});
bind("terms-form", "submit", async () => {
  render(await api(requestPath(displayed.id) + "/terms", "PUT",
    { expectedRevision: displayed.revision, model: el("edit-model").value }));
  await refreshList();
});
bind("approve", "click", () => decide("approved"));
bind("decline", "click", () => decide("declined"));
bind("dispatch-form", "submit", async () => {
  render(await api(requestPath(displayed.id) + "/dispatch", "POST",
    { expectedRevision: displayed.revision, reference: el("reference").value }));
  await refreshList();
});
bind("receive", "click", async () => {
  render(await api(requestPath(displayed.id) + "/receipt", "POST", { expectedRevision: displayed.revision }));
  await refreshList();
});

start().catch(error => announce(error.message, true));
