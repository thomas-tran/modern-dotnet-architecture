"use strict";

const el = id => document.getElementById(id);
const base = "/api/knowledge";
const citationPath = (id, revision) => "/articles/" + encodeURIComponent(id) + "/revisions/" + revision;
let session, citation, revisions = [];
let busy = false;

function publisher() {
  return session.profile === "demo" ? el("actor").value === "oliver" : session.isKnowledgePublisher;
}

function announce(message, error = false) {
  el("notice").textContent = message;
  el("notice").classList.toggle("error", error);
  el("notice").hidden = !message;
}

async function api(path, method = "GET", body) {
  const headers = {};
  if (session.profile === "demo") headers["X-Demo-Actor"] = el("actor").value;
  if (session.csrf) headers["X-CSRF-Token"] = session.csrf;
  if (body !== undefined) headers["Content-Type"] = "application/json";
  const result = await fetch(base + path, { method, headers, body: body === undefined ? undefined : JSON.stringify(body) });
  const data = await result.json().catch(() => ({}));
  if (!result.ok) throw new Error(data.reason || "ServiceMind returned HTTP " + result.status + ".");
  return data;
}

function bind(id, event, run) {
  el(id).addEventListener(event, async input => {
    input.preventDefault();
    if (busy) return;
    busy = true;
    announce("");
    const controls = Array.from(document.querySelectorAll("button, input, select, textarea"));
    controls.forEach(item => { item.disabled = true; });
    try { await run(input); }
    catch (error) { announce(error.message, true); }
    finally {
      controls.forEach(item => { item.disabled = false; });
      busy = false;
    }
  });
}

function renderList(id, data, rowFor, empty) {
  el(id).replaceChildren(...data.map(item => {
    const row = document.createElement("li");
    rowFor(row, item);
    return row;
  }));
  if (!data.length) {
    const row = document.createElement("li");
    row.textContent = empty;
    el(id).append(row);
  }
}

function control(label, item, action) {
  const button = document.createElement("button");
  button.type = "button";
  button.dataset.id = item.id;
  button.dataset.revision = item.revision;
  button.dataset.action = action;
  button.textContent = label;
  return button;
}

async function loadRevisions() {
  revisions = publisher() ? await api("/articles") : [];
  el("publication").hidden = !publisher();
  renderList("revisions", revisions, (row, revision) => {
    const status = revision.retiredAt ? "Retired" : revision.publishedAt ? "Published" : "Draft";
    const label = document.createElement("p");
    label.textContent = revision.id + " · revision " + revision.revision + " · " + status + " · " + revision.audience;
    row.append(label);
    if (revision.retiredAt) return;
    const actions = document.createElement("div");
    actions.className = "actions";
    if (revision.publishedAt) actions.append(control("Withdraw", revision, "withdraw"));
    else {
      const preview = document.createElement("p");
      preview.textContent = revision.title + " — " + revision.guidance;
      row.append(preview);
      actions.append(control("Publish", revision, "publish"));
    }
    actions.append(control("Start next revision", revision, "revise"));
    row.append(actions);
  }, "No article revisions.");
}

function clearCitation() {
  citation = null;
  el("article").hidden = true;
  for (const id of ["article-title", "citation", "guidance"]) el(id).textContent = "";
}

async function showCitation(id, revision) {
  clearCitation();
  citation = await api(citationPath(id, revision));
  el("article-title").textContent = citation.title;
  el("citation").textContent = citation.id + " · revision " + citation.revision + " · " + citation.service;
  el("guidance").textContent = citation.guidance;
  el("article").hidden = false;
}

async function search() {
  const params = new URLSearchParams({ q: el("keywords").value.trim() });
  if (el("search-service").value) params.set("service", el("search-service").value);
  renderList("results", await api("/search?" + params), (row, item) =>
    row.append(control(item.title + " · revision " + item.revision, item, "read")), "No active articles match.");
}

async function openRequestedCitation() {
  const params = new URLSearchParams(location.search);
  const id = params.get("id");
  const revision = params.get("revision");
  if (id && revision && /^[0-9]+$/.test(revision)) await showCitation(id, revision);
}

bind("search", "submit", async () => { clearCitation(); await search(); });
bind("results", "click", async e => {
  const selected = e.target.closest("button[data-id]");
  if (selected) await showCitation(selected.dataset.id, selected.dataset.revision);
});
bind("recheck", "click", () => showCitation(citation.id, citation.revision));
bind("actor", "change", async () => {
  clearCitation();
  el("results").replaceChildren();
  el("revisions").replaceChildren();
  el("draft").reset();
  await loadRevisions();
  await openRequestedCitation();
});
bind("refresh", "click", loadRevisions);
bind("draft", "submit", async () => {
  const id = el("article-id").value;
  const expectedRevision = Math.max(0, ...revisions.filter(item => item.id === id).map(item => item.revision));
  await api("/articles", "POST", {
    id, expectedRevision, service: el("article-service").value, audience: el("audience").value,
    title: el("title").value, guidance: el("content").value
  });
  el("draft").reset();
  await loadRevisions();
});
bind("revisions", "click", async e => {
  const selected = e.target.closest("button[data-action]");
  if (!selected) return;
  const { id, revision, action } = selected.dataset;
  if (action === "revise") {
    const source = revisions.find(item => item.id === id && item.revision === Number(revision));
    el("article-id").value = id;
    el("article-service").value = source.service;
    el("audience").value = source.audience;
    el("title").value = source.title;
    el("content").value = source.guidance;
    el("title").focus();
    return;
  }
  clearCitation();
  el("results").replaceChildren();
  await api(citationPath(id, revision) + "/publication", action === "withdraw" ? "DELETE" : "POST");
  await loadRevisions();
});

async function start() {
  const response = await fetch("/session");
  if (!response.ok) throw new Error("Could not load the ServiceMind session.");
  session = await response.json();
  el("actor-control").hidden = session.profile !== "demo";
  if (session.profile !== "demo" && !session.authenticated) {
    el("signin").hidden = !session.browser;
    announce("Sign in to use the knowledge base.");
    return;
  }
  await loadRevisions();
  el("workspace").hidden = false;
  await openRequestedCitation();
}

start().catch(error => announce(error.message, true));
