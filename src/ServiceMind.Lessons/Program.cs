using Microsoft.Data.Sqlite;
using ServiceMind.Lessons;

try
{
    var command = args.FirstOrDefault() ?? "verify";
    switch (command)
    {
        case "verify":
            ApprovalRaceLesson.Run();
            ContractLesson.Run();
            using (var lab = new TemporaryLab())
            {
                ProducerLesson.Run(lab.DatabasePath);
                ConsumerLesson.Run(lab.DatabasePath);
            }
            using (var lab = new TemporaryLab())
            {
                var candidate = Path.Combine(lab.DirectoryPath, "candidate.json");
                File.WriteAllText(candidate,
                    """{"serviceCode":"database.dev","durationDays":null,"evidence":"until sprint end"}""");
                CandidateLesson.Run(candidate);
            }
            RetrievalLesson.Run();
            PlanLesson.Run();
            DisclosureLesson.Run();
            ChallengeLesson.Run();
            BacklogLesson.Run();
            Check.Throws<LessonFailure>(() => ApprovalRaceLesson.Run(omitRevisionGuard: true));
            Console.WriteLine("Missing revision guard: stale approval detected.");
            using (var lab = new TemporaryLab())
            {
                Check.Throws<LessonFailure>(() => ProducerLesson.Run(lab.DatabasePath,
                    earlyCommit: true));
                using var connection = LabSql.Open(lab.DatabasePath);
                Check.That(LabSql.Count(connection, "decisions") == 1 &&
                    LabSql.Count(connection, "outbox") == 1 && LabSql.Count(connection,
                        "receipts") == 0,
                    "Early commit did not reproduce the expected partial acceptance.");
            }
            Console.WriteLine("Early commit: decision and M9 survive without E9 or a receipt.");
            using (var lab = new TemporaryLab())
            {
                ProducerLesson.Run(lab.DatabasePath);
                var error = Check.Throws<SqliteException>(() =>
                    ConsumerLesson.Run(lab.DatabasePath, sharedInbox: true));
                Check.That(error.SqliteErrorCode == 19,
                    "Expected the broken inbox uniqueness constraint.");
            }
            Console.WriteLine("Message-only inbox key: independent subscriber blocked.");
            var noCapacity = Check.Throws<InvalidOperationException>(() =>
                BacklogLesson.Run(service: 40));
            Check.That(noCapacity.Message.Contains("cannot drain", StringComparison.Ordinal),
                "Wrong capacity failure.");
            Console.WriteLine("No spare capacity: model stops instead of looping.");
            Console.WriteLine("All .NET mechanism lessons and deliberate fault variants passed.");
            break;
        case "race": ApprovalRaceLesson.Run(); break;
        case "race-without-revision-guard": ApprovalRaceLesson.Run(omitRevisionGuard: true); break;
        case "contracts": ContractLesson.Run(); break;
        case "producer": ProducerLesson.Run(RequiredPath()); break;
        case "producer-early-commit": ProducerLesson.Run(RequiredPath(),
            earlyCommit: true); break;
        case "consumer": ConsumerLesson.Run(RequiredPath()); break;
        case "consumer-shared-inbox": ConsumerLesson.Run(RequiredPath(),
            sharedInbox: true); break;
        case "candidate": CandidateLesson.Run(args.Length > 1 ? args[1] : null); break;
        case "retrieval": RetrievalLesson.Run(); break;
        case "plan": PlanLesson.Run(); break;
        case "disclosure": DisclosureLesson.Run(); break;
        case "challenge": ChallengeLesson.Run(); break;
        case "backlog":
            if (args.Length is not (1 or 4)) throw new ArgumentException("Use backlog [arrival service outageSeconds].");
            if (args.Length == 4) BacklogLesson.Run(int.Parse(args[1]), int.Parse(args[2]),
                int.Parse(args[3]));
            else BacklogLesson.Run();
            break;
        default: throw new ArgumentException($"Unknown lesson '{command}'. See src/ServiceMind.Lessons/README.md.");
    }
    return 0;

    string RequiredPath() => args.Length == 2 ? Path.GetFullPath(args[1]) :
        throw new ArgumentException("Supply one database path. Producer requires a new file; consumer reuses it.");
}
catch (Exception error)
{
    Console.Error.WriteLine($"{error.GetType().Name}: {error.Message}");
    return 1;
}
