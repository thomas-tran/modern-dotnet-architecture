import { randomUUID } from "node:crypto";
import { performance } from "node:perf_hooks";
import { setTimeout as delay } from "node:timers/promises";

const [origin, secondsArg = "15", rateArg = "10", mode = "desk"] = process.argv.slice(2);
const seconds = Number(secondsArg);
const rate = Number(rateArg);
const token = process.env.SERVICEMIND_PILOT_TOKEN;
const url = new URL(origin);
if (url.username || url.password || url.pathname !== "/" || url.search || url.hash ||
    (url.protocol !== "https:" && !(url.protocol === "http:" && url.hostname === "127.0.0.1")) ||
    !token || !Number.isInteger(seconds) || seconds < 1 || seconds > 300 ||
    !Number.isInteger(rate) || rate < 1 || rate > 30 || !["desk", "analytics", "integrations","inventory","paging","automation","automation-proposals","pilot-qualification"].includes(mode)) {
  throw new Error("Use an authorised pilot HTTPS origin or HTTP loopback, 1–300 seconds, 1–30 requests per second, and a test identity token.");
}

const routes = mode === "analytics" ? [
  "/api/analytics/dashboard?scope=enterprise&days=90",
  "/api/analytics/dashboard?scope=enterprise&service=vpn&days=30",
  "/api/analytics/predictions?scope=enterprise&days=90",
  "/api/analytics/predictions?scope=enterprise&service=payroll&days=30"
] : mode === "integrations" ? [
  "/api/sla/calendars?service=vpn",
  "/api/sla/policies?service=vpn",
  "/api/integrations/monitoring/events?service=vpn",
  "/api/integrations/remediations?service=vpn"
] : mode === "inventory" ? [
  "/api/cmdb/items?service=enterprise",
  "/api/discovery/observations?service=vpn",
  "/api/discovery/observations?service=payroll",
  "/api/cmdb/items/inventory-scale-vpn-1"
] : mode === "pilot-qualification" ? ["/api/automation/pilot-qualification"] : mode === "automation" ? [
  "/api/automation/catalogue?service=vpn",
  "/api/automation/qualification?service=vpn",
  "/api/automation/catalogue?service=payroll",
  "/api/automation/qualification?service=payroll"
] : mode === "automation-proposals" ? ["/api/automation/proposals"] : mode === "paging" ? [
  "/api/paging/deliveries",
  "/api/desk/on-call"
] : ["/api/desk/incidents", "/api/knowledge/search?service=vpn&q=certificate", "/api/desk/payroll/lookups"];
const headers = { Authorization: "Bearer " + token };
const started = Date.now();
const start = performance.now();
const observations = [];
const pending = new Set();
const proposalCases = mode === "automation-proposals" ? JSON.parse(process.env.SERVICEMIND_AUTOMATION_INCIDENTS ?? "[]") : [];
if (mode === "automation-proposals" &&
    (proposalCases.length !== rate * seconds || proposalCases.length > 60 ||
     proposalCases.some(item => typeof item.id !== "string" || !Number.isInteger(item.revision)) ||
     new Set(proposalCases.map(item => item.id)).size !== proposalCases.length)) {
  throw new Error("Supply one distinct, triaged synthetic incident per requested proposal, at most 60.");
}

async function measure(index) {
  const path = routes[index % routes.length];
  const isProposal = mode === "automation-proposals";
  const isWrite = isProposal || path.endsWith("/lookups");
  const startedAt = performance.now();
  let status = 0;
  let valid = true;
  try {
    const response = await fetch(new URL(path, url), {
      method: isWrite ? "POST" : "GET",
      headers: isWrite ? { ...headers, "Content-Type": "application/json" } : headers,
      body: isProposal ? JSON.stringify({ id: randomUUID(), incidentId: proposalCases[index].id,
        expectedIncidentRevision: proposalCases[index].revision }) : isWrite ? JSON.stringify({ id: randomUUID() }) : undefined,
      redirect: "manual",
      signal: AbortSignal.timeout(5000)
    });
    status = response.status;
    if (isProposal && response.ok) {
      const result = await response.json();
      valid = result.state === "recommended" && result.engine === "learned" &&
        result.recipe === "refresh-payroll-status-cache-v1";
    } else {
      await response.arrayBuffer();
    }
  } catch {
    // Record timeout and transport failures without emitting credentials or response content.
    valid = false;
  }
  observations.push({ path, status, valid, elapsedMs: Math.round(performance.now() - startedAt) });
}

let skipped = 0;
for (let index = 0; index < rate * seconds; index++) {
  const until = start + index * 1000 / rate - performance.now();
  if (until > 0) await delay(until);
  if (pending.size >= 24) {
    skipped++;
    continue;
  }
  const item = measure(index);
  pending.add(item);
  void item.finally(() => pending.delete(item));
}
await Promise.all(pending);

const good = observations.filter(item => item.valid && item.status >= 200 && item.status < 300);
const latencies = good.map(item => item.elapsedMs).sort((a, b) => a - b);
const percentile = fraction => latencies[Math.ceil(latencies.length * fraction) - 1] ?? null;
const counts = {};
for (const item of observations) counts[item.status] = (counts[item.status] || 0) + 1;
const routeMetrics = routes.map(path => {
  const samples = good.filter(item => item.path === path).map(item => item.elapsedMs).sort((a,b) => a-b);
  return { path, succeeded: samples.length, p95Ms: samples[Math.ceil(samples.length * .95) - 1] ?? null };
});
console.log(JSON.stringify({
  startedAt: new Date(started).toISOString(), origin: url.origin, mode, seconds, requestedRate: rate,
  sent: observations.length, skipped, succeeded: good.length, statusCounts: counts,
  p50Ms: percentile(0.50), p95Ms: percentile(0.95), p99Ms: percentile(0.99), routeMetrics, observations
}, null, 2));
if (good.length !== rate * seconds) process.exitCode = 1;

