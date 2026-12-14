using System.Text.Json;
using System.Text.Json.Nodes;

namespace ServiceMind.Lessons;

internal static class ConsumerLesson
{
    private static string Canonical(JsonObject payload)
    {
        var sorted = new SortedDictionary<string, JsonNode?>(StringComparer.Ordinal);
        foreach (var field in payload) sorted.Add(field.Key, field.Value);
        return JsonSerializer.Serialize(sorted);
    }

    public static string Receive(string path, string consumer, string message,
        string businessKey, JsonObject payload, bool interrupt = false)
    {
        var canonical = Canonical(payload);
        using var connection = LabSql.Open(path);
        using var transaction = connection.BeginTransaction(deferred: false);
        var prior = LabSql.Scalar(connection, transaction,
            "SELECT payload FROM inbox WHERE consumer=$consumer AND message=$message",
            ("$consumer", consumer), ("$message", message));
        if (prior is string previous)
        {
            if (previous != canonical)
                throw new InvalidDataException("Message identity changed payload.");
            return "duplicate";
        }
        LabSql.Execute(connection, transaction,
            "INSERT INTO inbox VALUES ($consumer,$message,$payload)",
            ("$consumer", consumer), ("$message", message), ("$payload", canonical));
        if (interrupt) throw new InterruptedLesson("Interrupted before effect.");
        var effect = LabSql.Scalar(connection, transaction,
            "SELECT payload FROM effects WHERE consumer=$consumer AND business_key=$key",
            ("$consumer", consumer), ("$key", businessKey));
        if (effect is string accepted)
        {
            if (accepted != canonical)
                throw new InvalidDataException("Business identity changed terms.");
        }
        else
            LabSql.Execute(connection, transaction,
                "INSERT INTO effects VALUES ($consumer,$key,$payload)",
                ("$consumer", consumer), ("$key", businessKey), ("$payload", canonical));
        transaction.Commit();
        return "recorded";
    }

    public static void Run(string path, bool sharedInbox = false)
    {
        if (!File.Exists(path)) throw new FileNotFoundException("Run the producer first.", path);
        JsonObject commandPayload;
        JsonObject factPayload;
        using (var connection = LabSql.Open(path))
        {
            var primaryKey = sharedInbox ? "PRIMARY KEY (message)" : "PRIMARY KEY (consumer,message)";
            LabSql.Execute(connection, null, $"""
                CREATE TABLE inbox (
                    consumer TEXT NOT NULL, message TEXT NOT NULL,
                    payload TEXT NOT NULL, {primaryKey});
                CREATE TABLE effects (
                    consumer TEXT NOT NULL, business_key TEXT NOT NULL,
                    payload TEXT NOT NULL, PRIMARY KEY (consumer,business_key));
                """);
            commandPayload = JsonNode.Parse((string)LabSql.Scalar(connection, null,
                "SELECT payload FROM outbox WHERE id='M9'")!)!.AsObject();
            factPayload = JsonNode.Parse((string)LabSql.Scalar(connection, null,
                "SELECT payload FROM outbox WHERE id='E9'")!)!.AsObject();
        }
        Check.Throws<InterruptedLesson>(() =>
            Receive(path, "Fulfilment", "M9", "O7", commandPayload, interrupt: true));
        using (var connection = LabSql.Open(path))
            Check.That(LabSql.Count(connection, "inbox") == 0 && LabSql.Count(connection,
                "effects") == 0,
                "Receiver rollback left partial handling.");
        Console.WriteLine("Interrupted receive: neither inbox nor job survived.");

        Check.That(Receive(path, "Fulfilment", "M9", "O7", commandPayload) == "recorded",
            "First delivery was not recorded.");
        Check.That(Receive(path, "Fulfilment", "M9", "O7", commandPayload) == "duplicate",
            "Repeated delivery was not recognised.");
        Receive(path, "Notifications", "E9", "D4", factPayload);
        using (var connection = LabSql.Open(path))
            Check.That(Convert.ToInt64(LabSql.Scalar(connection, null,
                "SELECT count(*) FROM effects WHERE consumer='Timeline'")) == 0,
                "Timeline ran before its delivery.");
        Console.WriteLine("Timeline paused: fulfilment and notification recorded.");

        Receive(path, "Timeline", "E9", "D4", factPayload);
        Receive(path, "Timeline", "E9", "D4", factPayload);
        Receive(path, "Fulfilment", "M10", "O7", commandPayload);
        foreach (var message in new[] { "M9", "M11" })
        {
            var changed = commandPayload.DeepClone().AsObject();
            changed["days"] = 7;
            Check.Throws<InvalidDataException>(() => Receive(path, "Fulfilment", message, "O7",
                changed));
        }
        using (var connection = LabSql.Open(path))
        {
            Check.That(LabSql.Count(connection, "effects") == 3,
                "Expected one effect per owner.");
            using var query = LabSql.Command(connection, null,
                "SELECT consumer,business_key FROM effects ORDER BY consumer");
            using var reader = query.ExecuteReader();
            var actual = new List<string>();
            while (reader.Read()) actual.Add($"{reader.GetString(0)}:{reader.GetString(1)}");
            Check.That(actual.SequenceEqual(["Fulfilment:O7", "Notifications:D4", "Timeline:D4"]),
                "Owner effects differ from the accepted intentions.");
            Console.WriteLine(string.Join(", ", actual));
        }
        Console.WriteLine("One effect per owner. Equivalent M10 reused O7. Conflicts rolled back.");
    }
}
