import { createServer } from "node:http";
import { randomUUID } from "node:crypto";
import { DatabaseSync } from "node:sqlite";

const db = new DatabaseSync(process.argv[2]);
db.exec([
    "CREATE TABLE IF NOT EXISTS effects (operation TEXT PRIMARY KEY, tenant TEXT NOT NULL, plan TEXT NOT NULL,",
    "task TEXT NOT NULL, reference TEXT NOT NULL, attributable INTEGER NOT NULL, released INTEGER NOT NULL, release_key TEXT);",
    "CREATE TABLE IF NOT EXISTS faults (id INTEGER PRIMARY KEY, lose INTEGER NOT NULL);",
    "INSERT OR IGNORE INTO faults VALUES (1,0);",
    "CREATE TABLE IF NOT EXISTS enrolments (course INTEGER NOT NULL, account INTEGER NOT NULL,",
    "completed INTEGER NOT NULL, PRIMARY KEY(course, account));"
].join(" "));
const find = db.prepare("SELECT * FROM effects WHERE tenant=? AND operation=?");
db.exec(`
    CREATE TABLE IF NOT EXISTS remediation_effects (
        tenant TEXT NOT NULL, operation TEXT NOT NULL, service TEXT NOT NULL, targetId TEXT NOT NULL,
        recipe TEXT NOT NULL, reference TEXT NOT NULL, healthy INTEGER NOT NULL,
        PRIMARY KEY(tenant,operation));
    CREATE TABLE IF NOT EXISTS remediation_fault (id INTEGER PRIMARY KEY, lose INTEGER NOT NULL);
    INSERT OR IGNORE INTO remediation_fault VALUES (1,0);
`);
const findRemediation = db.prepare("SELECT * FROM remediation_effects WHERE tenant=? AND operation=?");
const hiddenReceipts = new Set();
let lookupsHeld = false, holdAfterLoss = false;
let pagingDelay = 0, activePages = 0, peakPages = 0;
db.exec(`
    CREATE TABLE IF NOT EXISTS paging_events (
        dedup_key TEXT NOT NULL, action TEXT NOT NULL, queue TEXT NOT NULL,
        PRIMARY KEY(dedup_key,action));
    CREATE TABLE IF NOT EXISTS paging_attempts (
        dedup_key TEXT NOT NULL, action TEXT NOT NULL, queue TEXT NOT NULL, count INTEGER NOT NULL,
        PRIMARY KEY(dedup_key,action));
    CREATE TABLE IF NOT EXISTS paging_faults (
        dedup_key TEXT PRIMARY KEY, mode TEXT NOT NULL);
`);

function remediationOutcome(row) {
    return { ...row, state: "succeeded", healthy: row.healthy === 1 };
}

async function boundedBody(request) {
    let value = "";
    for await (const chunk of request) {
        value += chunk;
        if (value.length > 32768) throw new Error("Oversized fixture request");
    }
    return value;
}

function send(response, status, data) {
    response.writeHead(status, { "Content-Type": "application/json" });
    response.end(JSON.stringify(data));
}

function outcome(row) {
    return {
        operation: row.operation, reference: row.reference,
        attributable: row.attributable === 1, released: row.released === 1
    };
}

async function moodle(request, response) {
    const fields = new URLSearchParams(await boundedBody(request));
    if (fields.get("wstoken") !== "integration-moodle-token" || fields.get("moodlewsrestformat") !== "json")
        return send(response, 403, {});
    const account = Number(fields.get("userid") ?? fields.get("enrolments[0][userid]"));
    if (![101, 202].includes(account)) return send(response, 400, {});
    const course = 10;
    switch (fields.get("wsfunction")) {
        case "core_enrol_get_users_courses": {
            const row = db.prepare("SELECT course FROM enrolments WHERE account=? AND course=?").get(account, course);
            return send(response, 200, row ? [{ id: row.course }] : []);
        }
        case "enrol_manual_enrol_users":
            if (fields.get("enrolments[0][courseid]") !== String(course) || fields.get("enrolments[0][roleid]") !== "5")
                return send(response, 400, {});
            db.prepare("INSERT OR IGNORE INTO enrolments VALUES (?,?,0)").run(course, account);
            return send(response, 200, null);
        case "core_completion_get_course_completion_status": {
            if (fields.get("courseid") !== String(course)) return send(response, 400, {});
            const row = db.prepare("SELECT completed FROM enrolments WHERE account=? AND course=?").get(account, course);
            return row
                ? send(response, 200, { completionstatus: { completed: row.completed === 1 } })
                : send(response, 200, { exception: "not enrolled" });
        }
        default:
            return send(response, 400, {});
    }
}

const server = createServer(async (req, res) => {
    try {
        if (req.url === "/fixture/paging-delay" && req.method === "POST") {
            const { milliseconds } = JSON.parse(await boundedBody(req));
            if (!Number.isInteger(milliseconds) || milliseconds<0 || milliseconds>1000) return send(res,400,{});
            pagingDelay=milliseconds;peakPages=0;
            return send(res,200,{configured:true});
        }
        if (req.url === "/fixture/paging-metrics" && req.method === "GET")
            return send(res,200,{peakConcurrentRequests:peakPages});
        if (req.url === "/fixture/paging-fault" && req.method === "POST") {
            const { dedupKey, mode } = JSON.parse(await boundedBody(req));
            if (!/^sm-[a-f0-9]{64}$/.test(dedupKey) || !["lose","rate-limit"].includes(mode)) return send(res,400,{});
            db.prepare("INSERT OR REPLACE INTO paging_faults VALUES (?,?)").run(dedupKey,mode);
            return send(res,200,{armed:true});
        }
        if (req.url === "/fixture/paging-events" && req.method === "GET")
            return send(res,200,db.prepare("SELECT e.*,a.count AS attempts FROM paging_events e JOIN paging_attempts a USING(dedup_key,action) ORDER BY e.rowid").all());
        if (req.url === "/v2/enqueue" && req.method === "POST") {
            const body=JSON.parse(await boundedBody(req)),key=body.dedup_key,action=body.event_action;
            const queue=body.routing_key==="n".repeat(32)?"network-on-call":body.routing_key==="p".repeat(32)?"payroll-on-call":null;
            if (!queue || !/^sm-[a-f0-9]{64}$/.test(key) || !["trigger","acknowledge","resolve"].includes(action)) return send(res,400,{});
            if (action==="trigger" && (body.payload?.summary!=="ServiceMind critical incident "+key ||
                body.payload?.source!=="ServiceMind" || body.payload?.severity!=="critical" || body.payload?.component!==queue ||
                Object.keys(body.payload).length!==4)) return send(res,400,{});
            if (action!=="trigger" && body.payload!==undefined) return send(res,400,{});
            db.prepare("INSERT INTO paging_attempts VALUES (?,?,?,1) ON CONFLICT(dedup_key,action) DO UPDATE SET count=count+1").run(key,action,queue);
            if(pagingDelay>0) {
                activePages++;peakPages=Math.max(activePages,peakPages);
                await new Promise(resolve=>setTimeout(resolve,pagingDelay));
                activePages--;
            }
            const fault=action==="trigger"?db.prepare("SELECT mode FROM paging_faults WHERE dedup_key=?").get(key):null;
            if (fault) db.prepare("DELETE FROM paging_faults WHERE dedup_key=?").run(key);
            if (fault?.mode==="rate-limit") {
                res.writeHead(429,{"Content-Type":"application/json","Retry-After":"2"});return res.end("{}");
            }
            db.prepare("INSERT OR IGNORE INTO paging_events VALUES (?,?,?)").run(key,action,queue);
            if (fault?.mode==="lose") {res.destroy();return;}
            return send(res,202,{status:"success",message:"Event processed",dedup_key:key});
        }
        if (req.url === "/fixture/remediation-fault" && req.method === "POST") {
            db.prepare("UPDATE remediation_fault SET lose=1 WHERE id=1").run();
            return send(res, 200, { armed: true });
        }
        if (req.url === "/fixture/remediation-effects" && req.method === "GET")
            return send(res, 200, db.prepare("SELECT * FROM remediation_effects ORDER BY rowid").all());
        if (req.url === "/fixture/remediation-hide" && req.method === "POST") {
            const { tenant, operation, hidden } = JSON.parse(await boundedBody(req));
            if (!findRemediation.get(tenant,operation)) return send(res,404,{});
            const key=tenant+"/"+operation;
            if (hidden) hiddenReceipts.add(key); else hiddenReceipts.delete(key);
            return send(res,200,{hidden});
        }
        if (req.url === "/fixture/remediation-health" && req.method === "POST") {
            const { tenant, operation } = JSON.parse(await boundedBody(req));
            const changed = db.prepare("UPDATE remediation_effects SET healthy=1 WHERE tenant=? AND operation=?").run(tenant,operation);
            return send(res, changed.changes === 1 ? 200 : 404, { healthy: changed.changes === 1 });
        }
        const remediation = /^\/v1\/tenants\/([a-z0-9-]+)\/remediations\/([a-f0-9]+)$/.exec(req.url);
        if (remediation) {
            if (req.headers.authorization !== "Bearer integration-remediation-token") return send(res, 403, {});
            const [,tenant,operation] = remediation;
            const prior = findRemediation.get(tenant, operation);
            if (req.method === "GET") return prior && !hiddenReceipts.has(tenant+"/"+operation)
                ? send(res,200,remediationOutcome(prior)) : send(res,404,{});
            if (req.method !== "PUT") return send(res, 405, {});
            const data = JSON.parse(await boundedBody(req));
            const legacy=data.service==="vpn"&&data.targetId==="integration-gateway"&&data.recipe==="restart-vpn-gateway";
            const vpnAdvanced=data.service==="vpn"&&data.targetId==="integration-automation-vpn"&&
                ["refresh-vpn-session-cache-v1","reload-vpn-trust-cache-v1"].includes(data.recipe);
            const payrollAdvanced=data.service==="payroll"&&data.targetId==="integration-automation-payroll"&&
                ["refresh-payroll-status-cache-v1","recycle-payroll-status-worker-v1"].includes(data.recipe);
            if (data.tenant !== tenant || data.operation !== operation || !(legacy||vpnAdvanced||payrollAdvanced))
                return send(res, 409, {});
            if (prior) return prior.service===data.service&&prior.targetId===data.targetId&&prior.recipe===data.recipe
                ?send(res,200,remediationOutcome(prior)):send(res,409,{});
            db.prepare("INSERT INTO remediation_effects VALUES (?,?,?,?,?,?,0)").run(tenant,operation,data.service,data.targetId,data.recipe,randomUUID());
            if (db.prepare("SELECT lose FROM remediation_fault WHERE id=1").get().lose) {
                db.prepare("UPDATE remediation_fault SET lose=0 WHERE id=1").run();
                res.destroy();
                return;
            }
            return send(res, 200, remediationOutcome(findRemediation.get(tenant, operation)));
        }
        if (req.url === "/fixture/fault" && req.method === "POST") {
            db.prepare("UPDATE faults SET lose=1 WHERE id=1").run();
            return send(res, 200, { armed: true });
        }
        if (req.url === "/fixture/effects" && req.method === "GET")
            return send(res, 200, db.prepare("SELECT * FROM effects ORDER BY rowid").all());
        // Holding lookups after the next lost reply keeps that result uncertain until the hold is released.
        if (req.url === "/fixture/hold-after-loss" && req.method === "POST") {
            holdAfterLoss = true;
            return send(res, 200, { armed: true });
        }
        if (req.url === "/fixture/release-lookups" && req.method === "POST") {
            lookupsHeld = false;
            return send(res, 200, { held: false });
        }

        if (req.url === "/moodle/webservice/rest/server.php" && req.method === "POST") {
            await moodle(req, res);
            return;
        }
        if (req.url === "/fixture/enrolments" && req.method === "GET")
            return send(res, 200, db.prepare("SELECT * FROM enrolments ORDER BY course,account").all());
        if (req.url === "/fixture/course-completion" && req.method === "POST") {
            const { course, account } = JSON.parse(await boundedBody(req));
            const changed = db.prepare("UPDATE enrolments SET completed=1 WHERE course=? AND account=?").run(course, account);
            return send(res, changed.changes === 1 ? 200 : 404, { completed: changed.changes === 1 });
        }

        const route = /^\/v1\/tenants\/([a-z0-9-]+)\/operations\/([a-f0-9]+)(?:\/releases\/(release-[a-f0-9]+))?$/.exec(req.url);
        if (!route) return send(res, 404, {});
        const [, tenant, operation, key] = route;
        const previous = find.get(tenant, operation);
        if (req.method === "GET" && lookupsHeld) return send(res, 503, {});
        if (req.method === "GET") return send(res, previous ? 200 : 404, previous ? outcome(previous) : {});
        if (req.method !== "PUT") return send(res, 405, {});
        const data = JSON.parse(await boundedBody(req));
        if (data.operation !== operation) return send(res, 409, {});
        if (key) {
            if (!previous || previous.reference !== data.reference || !previous.attributable
                || key !== data.releaseKey || (previous.release_key && previous.release_key !== key))
                return send(res, 409, {});
            db.prepare("UPDATE effects SET released=1,release_key=? WHERE operation=? AND tenant=?")
                .run(key, operation, tenant);
            return send(res, 200, outcome(find.get(tenant, operation)));
        }
        if (data.tenant !== tenant) return send(res, 409, {});
        if (previous) return send(res, 200, outcome(previous));
        const recover = data.task === "database" && db.prepare("SELECT lose FROM faults WHERE id=1").get().lose;
        const existingRepository = data.task === "repository" && data.plan === "staff";
        db.prepare("INSERT INTO effects VALUES (?,?,?,?,?,?,0,NULL)").run(operation, tenant, data.plan, data.task,
            existingRepository ? "pre-existing-repository-membership" : randomUUID(),
            data.task === "database" ? 1 : 0);
        if (recover) {
            db.prepare("UPDATE faults SET lose=0 WHERE id=1").run();
            lookupsHeld = holdAfterLoss;
            holdAfterLoss = false;
            res.destroy();
            return;
        }
        return send(res, 200, outcome(find.get(tenant, operation)));
    } catch {
        if (!res.headersSent) send(res, 400, { reason: "invalid fixture request" });
    }
});
server.listen(0, "127.0.0.1", () => console.log("http://127.0.0.1:" + server.address().port));
