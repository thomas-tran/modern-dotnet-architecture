namespace ServiceMind.Lessons;

internal static class ChallengeLesson
{
    public static bool Accept(string path, string nonce, string account,
        int now, bool failReceipt = false)
    {
        using var connection = LabSql.Open(path);
        using var transaction = connection.BeginTransaction(deferred: false);
        var changed = LabSql.Execute(connection, transaction, """
            UPDATE challenges SET used=1
            WHERE nonce=$nonce AND account=$account AND used=0 AND expires>$now
                AND revision=(SELECT revision FROM cases WHERE id='R84')
            """, ("$nonce", nonce), ("$account", account), ("$now", now));
        if (changed != 1) return false;
        if (failReceipt) throw new InterruptedLesson("Synthetic receipt write failure.");
        LabSql.Execute(connection, transaction, "INSERT INTO receipts VALUES ($nonce,'R84')",
            ("$nonce", nonce));
        transaction.Commit();
        return true;
    }

    public static void Run()
    {
        using var lab = new TemporaryLab();
        using (var connection = LabSql.Open(lab.DatabasePath))
            LabSql.Execute(connection, null, """
                CREATE TABLE cases (id TEXT PRIMARY KEY NOT NULL, revision INTEGER NOT NULL);
                INSERT INTO cases VALUES ('R84',2);
                CREATE TABLE challenges (
                    nonce TEXT PRIMARY KEY NOT NULL, account TEXT NOT NULL,
                    revision INTEGER NOT NULL, expires INTEGER NOT NULL, used INTEGER NOT NULL DEFAULT 0);
                INSERT INTO challenges (nonce,account,revision,expires)
                VALUES ('fixture-a','Daniel',2,100),('fixture-b','Daniel',2,100);
                CREATE TABLE receipts (nonce TEXT PRIMARY KEY NOT NULL, case_id TEXT NOT NULL);
                """);
        Check.That(!Accept(lab.DatabasePath, "fixture-a", "DifferentAccount", 99),
            "Wrong account accepted.");
        Check.That(!Accept(lab.DatabasePath, "fixture-a", "Daniel", 100),
            "Expired challenge accepted.");
        Check.Throws<InterruptedLesson>(() => Accept(lab.DatabasePath, "fixture-a", "Daniel",
            99, failReceipt: true));
        using (var connection = LabSql.Open(lab.DatabasePath))
        {
            Check.That(LabSql.Count(connection, "receipts") == 0, "Failed write left a receipt.");
            Check.That(Convert.ToInt32(LabSql.Scalar(connection, null,
                "SELECT used FROM challenges WHERE nonce='fixture-a'")) == 0,
                    "Failure consumed challenge.");
        }
        Check.That(Accept(lab.DatabasePath, "fixture-a", "Daniel", 99),
            "Retry after rollback failed.");
        Check.That(!Accept(lab.DatabasePath, "fixture-a", "Daniel", 99), "Replay accepted.");
        using (var connection = LabSql.Open(lab.DatabasePath))
            LabSql.Execute(connection, null, "UPDATE cases SET revision=3 WHERE id='R84'");
        Check.That(!Accept(lab.DatabasePath, "fixture-b", "Daniel", 99),
            "Stale revision accepted.");
        using (var connection = LabSql.Open(lab.DatabasePath))
        {
            Check.That(LabSql.Count(connection, "receipts") == 1,
                "Expected exactly one receipt.");
            Check.That((string)LabSql.Scalar(connection, null,
                "SELECT nonce FROM receipts")! == "fixture-a",
                "Wrong challenge receipt.");
        }
        Console.WriteLine("One receipt. Wrong account, expiry, replay and stale revision rejected.");
    }
}
