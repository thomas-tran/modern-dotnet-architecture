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
        if (req.url === "/fixture/fault" && req.method === "POST") {
            db.prepare("UPDATE faults SET lose=1 WHERE id=1").run();
            return send(res, 200, { armed: true });
        }
        if (req.url === "/fixture/effects" && req.method === "GET")
            return send(res, 200, db.prepare("SELECT * FROM effects ORDER BY rowid").all());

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
            res.destroy();
            return;
        }
        return send(res, 200, outcome(find.get(tenant, operation)));
    } catch {
        if (!res.headersSent) send(res, 400, { reason: "invalid fixture request" });
    }
});
server.listen(0, "127.0.0.1", () => console.log("http://127.0.0.1:" + server.address().port));
