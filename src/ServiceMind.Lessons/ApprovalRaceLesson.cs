namespace ServiceMind.Lessons;

internal static class ApprovalRaceLesson
{
    public static string Approve(string path, int expected, string reviewer,
        bool interrupt = false, Barrier? barrier = null, bool omitRevisionGuard = false)
    {
        using var connection = LabSql.Open(path);
        if (barrier is not null && !barrier.SignalAndWait(TimeSpan.FromSeconds(10)))
            throw new TimeoutException("Competing writer did not arrive.");
        using var transaction = connection.BeginTransaction(deferred: false);
        var revisionGuard = omitRevisionGuard
            ? "AND $revision IS NOT NULL"
            : "AND revision=$revision";
        var changed = LabSql.Execute(connection, transaction, $"""
            UPDATE cases SET state='approved'
            WHERE tenant=$tenant AND id=$case {revisionGuard} AND state='pending-review'
            """, ("$tenant", "Inventory"), ("$case", "R42"), ("$revision", expected));
        if (changed == 0) return "conflict";
        LabSql.Execute(connection, transaction,
            "INSERT INTO decisions VALUES ($tenant,$case,$revision,$reviewer)",
            ("$tenant", "Inventory"), ("$case", "R42"),
            ("$revision", expected), ("$reviewer", reviewer));
        if (interrupt) throw new InterruptedLesson("Failure before commit.");
        transaction.Commit();
        return "approved";
    }

    public static void Run(bool omitRevisionGuard = false)
    {
        using var lab = new TemporaryLab();
        var path = lab.DatabasePath;
        using (var connection = LabSql.Open(path))
            LabSql.Execute(connection, null, """
                CREATE TABLE cases (
                    tenant TEXT NOT NULL, id TEXT NOT NULL,
                    revision INTEGER NOT NULL, state TEXT NOT NULL,
                    PRIMARY KEY (tenant,id));
                CREATE TABLE decisions (
                    tenant TEXT NOT NULL, case_id TEXT NOT NULL,
                    revision INTEGER NOT NULL, reviewer TEXT NOT NULL,
                    UNIQUE (tenant,case_id,revision));
                INSERT INTO cases VALUES ('Inventory','R42',1,'pending-review');
                UPDATE cases SET revision=2 WHERE tenant='Inventory' AND id='R42';
                """);
        Check.That(Approve(path, 1, "Priya", omitRevisionGuard: omitRevisionGuard) == "conflict",
            "A stale review was accepted.");
        using (var connection = LabSql.Open(path))
            Check.That(LabSql.Count(connection, "decisions") == 0,
                "A rejected review left a decision.");
        Console.WriteLine("Stale review: no decision.");

        Check.Throws<InterruptedLesson>(() => Approve(path, 2, "Priya", interrupt: true));
        using (var connection = LabSql.Open(path))
        {
            Check.That((string)LabSql.Scalar(connection, null,
                "SELECT state FROM cases")! == "pending-review",
                    "Rollback lost the pending state.");
            Check.That(LabSql.Count(connection, "decisions") == 0, "Rollback left a decision.");
        }
        Console.WriteLine("Rollback: pending case and no decision.");

        using var barrier = new Barrier(2);
        var first = Task.Run(() => Approve(path, 2, "Priya", barrier: barrier));
        var second = Task.Run(() => Approve(path, 2, "AnotherReviewer", barrier: barrier));
        if (!Task.WaitAll([first, second], TimeSpan.FromSeconds(25)))
            throw new TimeoutException("Competing approvals did not finish.");
        var results = new[] { first.Result, second.Result }.Order().ToArray();
        Check.That(results.SequenceEqual(["approved", "conflict"]),
            "Expected one winner and one conflict.");
        using (var connection = LabSql.Open(path))
        {
            Check.That(LabSql.Count(connection, "decisions") == 1, "Expected one decision.");
            Check.That((string)LabSql.Scalar(connection, null,
                "SELECT state FROM cases")! == "approved", "Winner was not committed.");
        }
        Console.WriteLine("Competing approvals: one decision.");
    }
}
