import { createServer } from "node:http";

const server = createServer(async (request, response) => {
  if (request.method !== "POST" || request.url !== "/api/generate") {
    response.writeHead(404).end();
    return;
  }
  const chunks = [];
  for await (const chunk of request) chunks.push(chunk);
  const body = JSON.parse(Buffer.concat(chunks).toString("utf8"));
  const { service, candidates } = JSON.parse(body.prompt);
  const safeInput = !JSON.stringify(body).includes("PRIVATE-INCIDENT-NOTE") &&
    candidates.length > 1 && candidates.every(candidate =>
      Object.keys(candidate).sort().join(",") === "article,choice,matchedTerms,score");
  if (!safeInput || (service === "payroll" && candidates.some(item => !item.article.startsWith("Payroll")))) {
    response.writeHead(422).end();
    return;
  }
  response.writeHead(200, { "Content-Type": "application/json" });
  response.end(JSON.stringify({ response: JSON.stringify({ choice: service === "vpn" ? 1 : 99 }) }));
});

server.listen(0, "127.0.0.1", () => console.log("http://127.0.0.1:" + server.address().port));
