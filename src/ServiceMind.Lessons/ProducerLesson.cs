using System.Text.Json.Nodes;

namespace ServiceMind.Lessons;

internal static class ProducerLesson
{
    public static void Initialise(string path)
    {
        if (File.Exists(path)) throw new IOException("Choose a new disposable lesson file.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var connection = LabSql.Open(path);
        LabSql.Execute(connection, null, """
            CREATE TABLE cases (
                id TEXT PRIMARY KEY NOT NULL, revision INTEGER NOT NULL,
                days INTEGER NOT NULL, state TEXT NOT NULL);
            CREATE TABLE decisions (
                id TEXT PRIMARY KEY NOT NULL, case_id TEXT NOT NULL,
                revision INTEGER NOT NULL, reviewer TEXT NOT NULL,
                UNIQUE (case_id,revision));
            CREATE TABLE receipts (
                retry_key TEXT PRIMARY KEY NOT NULL, fingerprint TEXT NOT NULL,
                decision_id TEXT NOT NULL);
            CREATE TABLE outbox (
                id TEXT PRIMARY KEY NOT NULL, kind TEXT NOT NULL,
                payload TEXT NOT NULL, state TEXT NOT NULL);
            INSERT INTO cases VALUES ('R42',2,3,'pending-review');
            """);
    }

    public static string Approve(string path, string retryKey, int expected = 2,
        bool interrupt = false, bool earlyCommit = false)
    {
        var fingerprint = $"R42|{expected}|approve";
        using var connection = LabSql.Open(path);
        using var transaction = connection.BeginTransaction(deferred: false);
        using (var command = LabSql.Command(connection, transaction,
            "SELECT fingerprint,decision_id FROM receipts WHERE retry_key=$key", ("$key",
                retryKey)))
        using (var reader = command.ExecuteReader())
        {
            if (reader.Read())
            {
                if (reader.GetString(0) != fingerprint)
                    throw new InvalidDataException("Retry key used with different terms.");
                return reader.GetString(1);
            }
        }
        var changed = LabSql.Execute(connection, transaction, """
            UPDATE cases SET state='approved'
            WHERE id='R42' AND revision=$revision AND state='pending-review'
            """, ("$revision", expected));
        if (changed != 1) throw new InvalidDataException("Review conflict.");
        LabSql.Execute(connection, transaction,
            "INSERT INTO decisions VALUES ('D4','R42',2,'Priya')");
        var commandPayload = new JsonObject
        {
            ["requestId"] = "R42", ["revision"] = 2, ["operationId"] = "O7", ["days"] = 3
        };
        var factPayload = new JsonObject
        {
            ["requestId"] = "R42", ["revision"] = 2, ["decisionId"] = "D4"
        };
        LabSql.Execute(connection, transaction,
            "INSERT INTO outbox VALUES ('M9','FulfilRequest',$payload,'pending')",
            ("$payload", commandPayload.ToJsonString()));
        if (earlyCommit) transaction.Commit();
        if (interrupt) throw new InterruptedLesson("Interrupted before event staging.");
        LabSql.Execute(connection, transaction,
            "INSERT INTO outbox VALUES ('E9','RequestApproved',$payload,'pending')",
            ("$payload", factPayload.ToJsonString()));
        LabSql.Execute(connection, transaction,
            "INSERT INTO receipts VALUES ($key,$fingerprint,'D4')",
            ("$key", retryKey), ("$fingerprint", fingerprint));
        transaction.Commit();
        return "D4";
    }

    public static void Run(string path, bool earlyCommit = false)
    {
        Initialise(path);
        Check.Throws<InterruptedLesson>(() =>
            Approve(path, "approve-r42", interrupt: true, earlyCommit: earlyCommit));
        using (var connection = LabSql.Open(path))
        {
            Check.That((string)LabSql.Scalar(connection, null,
                "SELECT state FROM cases")! == "pending-review",
                    "An interrupted decision survived.");
            foreach (var table in new[] { "decisions", "receipts", "outbox" })
                Check.That(LabSql.Count(connection, table) == 0, $"Rollback left {table}.");
        }
        Console.WriteLine("Interrupted attempt: pending case, no decision, receipt or messages.");
        Check.That(Approve(path, "approve-r42") == "D4", "Approval did not return D4.");
        Check.That(Approve(path, "approve-r42") == "D4", "Receipt did not recover D4.");
        Check.Throws<InvalidDataException>(() => Approve(path, "approve-r42", expected: 1));
        using (var connection = LabSql.Open(path))
        {
            Check.That(LabSql.Count(connection, "decisions") == 1, "Expected one decision.");
            Check.That(LabSql.Count(connection, "outbox") == 2,
                "Expected two outgoing messages.");
            Check.That(LabSql.Scalar(connection, null,
                "SELECT id FROM outbox WHERE id='M9'") is not null,
                "Allocation instruction missing.");
            Check.That(LabSql.Scalar(connection, null,
                "SELECT id FROM outbox WHERE id='E9'") is not null,
                "Approval fact missing.");
        }
        Console.WriteLine("Committed D4 once. Receipt recovers D4. M9 and E9 remain pending.");
    }
}
