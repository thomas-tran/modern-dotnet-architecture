using System.Text.Json;
using System.Text.Json.Nodes;

namespace ServiceMind.Lessons;

internal static class ContractLesson
{
    public static (string Case, int Revision, string Decision) Read(string json)
    {
        using var document = JsonDocument.Parse(json);
        var body = document.RootElement;
        if (body.GetProperty("contract").GetString() != "requests.request-approved" ||
            body.GetProperty("version").GetInt32() != 1)
            throw new InvalidDataException("Unsupported contract.");
        var payload = body.GetProperty("payload");
        var revision = payload.GetProperty("revision");
        if (revision.ValueKind != JsonValueKind.Number ||
            !revision.TryGetInt32(out var number) || number < 1)
            throw new InvalidDataException("Invalid revision.");
        return (payload.GetProperty("requestId").GetString()!, number,
            payload.GetProperty("decisionId").GetString()!);
    }

    public static void Run()
    {
        var body = JsonNode.Parse("""
            {"contract":"requests.request-approved","version":1,
             "payload":{"requestId":"R42","revision":2,"decisionId":"D4"}}
            """)!.AsObject();
        var before = Read(body.ToJsonString());
        body["payload"]!["decisionReason"] = "Within current catalogue terms";
        Check.That(Read(body.ToJsonString()) == before,
            "An additive field changed the interpretation.");
        body["payload"]!["revision"] = "2";
        Check.Throws<InvalidDataException>(() => Read(body.ToJsonString()));
        body["payload"]!["revision"] = true;
        Check.Throws<InvalidDataException>(() => Read(body.ToJsonString()));
        Console.WriteLine("Additive field accepted; changed revision type rejected.");
    }
}
