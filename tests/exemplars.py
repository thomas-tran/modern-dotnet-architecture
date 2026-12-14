"""Run the published eligibility contract and the executable manuscript lessons."""

from argparse import ArgumentParser
from pathlib import Path
import re
import shutil
import subprocess
import sys
from tempfile import TemporaryDirectory

from eligibility import run as check_eligibility


ROOT = Path(__file__).resolve().parents[1]
CHAPTERS = ROOT / "book" / "chapters"


def lesson(filename, language):
    manuscript = (CHAPTERS / filename).read_text(encoding="utf-8")
    blocks = re.findall(rf"^```{language}\n(.*?)^```$", manuscript, re.MULTILINE | re.DOTALL)
    if len(blocks) != 1:
        raise ValueError(f"Expected one {language} lesson in {filename}, found {len(blocks)}")
    return blocks[0]


def check_csharp_lessons(directory):
    shutil.copyfile(ROOT / "NuGet.Config", directory / "NuGet.Config")
    credential = directory / "CredentialLesson.cs"
    credential.write_text(lesson("26-verifying-contractor-credentials.md", "csharp"),
                          encoding="utf-8")
    subprocess.run(["dotnet", "run", "--file", str(credential)], cwd=ROOT, check=True)
    source = directory / "ApprovalLesson.cs"
    source.write_text(lesson("07-combining-vertical-slices-with-clean-architecture.md", "csharp"), encoding="utf-8")
    subprocess.run(["dotnet", "run", "--file", str(source)], cwd=ROOT, check=True)
    delegated = directory / "DelegatedRead.cs"
    delegated.write_text(lesson("23-governing-agent-identity-capabilities-and-human-approval.md",
                                "csharp"), encoding="utf-8")
    subprocess.run(["dotnet", "run", "--file", str(delegated)], cwd=ROOT, check=True)


def check_messaging(directory):
    producer = lesson("14-reliable-messaging-with-the-transactional-outbox.md", "python")
    consumer = lesson("15-idempotency-inboxes-and-duplicate-delivery.md", "python")
    producer_path = directory / "producer_lesson.py"
    consumer_path = directory / "consumer_lesson.py"
    producer_path.write_text(producer, encoding="utf-8")
    consumer_path.write_text(consumer, encoding="utf-8")
    database = directory / "journey.db"
    subprocess.run([sys.executable, str(producer_path), str(database)],
                   cwd=directory, check=True)
    subprocess.run([sys.executable, str(consumer_path), str(database)],
                   cwd=directory, check=True)

    # Remove subscriber scope. Notifications takes the row Timeline also needs.
    key = "PRIMARY KEY (consumer, message)"
    if consumer.count(key) != 1:
        raise ValueError("Review the subscriber-scope mutation.")
    consumer_path.write_text(consumer.replace(key, "PRIMARY KEY (message)"), encoding="utf-8")
    broken_database = directory / "message-only.db"
    subprocess.run([sys.executable, str(producer_path), str(broken_database)],
                   cwd=directory, check=True, capture_output=True)
    result = subprocess.run([sys.executable, str(consumer_path), str(broken_database)],
                            cwd=directory, text=True, capture_output=True)
    if (result.returncode == 0 or "sqlite3.IntegrityError" not in result.stderr
            or "Timeline paused" not in result.stdout):
        raise AssertionError(f"Expected independent Timeline handling to fail. {result.stderr}")
    print("Message-only inbox key prevented the independent subscriber effect.")

    # Commit after M9 but before E9. The rollback assertions must detect partial acceptance.
    marker = "        if interrupt:"
    if producer.count(marker) != 1:
        raise ValueError("Review the early-commit mutation.")
    producer_path.write_text(producer.replace(marker, "        db.commit()\n" + marker),
                             encoding="utf-8")
    result = subprocess.run(
        [sys.executable, str(producer_path), str(directory / "early-commit.db")],
        cwd=directory, text=True, capture_output=True)
    if result.returncode == 0 or not result.stderr.rstrip().endswith("AssertionError"):
        raise AssertionError(f"Expected partial acceptance to fail rollback checks. {result.stderr}")
    print("Early producer commit reproduced a decision without all outgoing work.")


def check_concurrency():
    program = lesson("10-modelling-business-rules-approvals-and-concurrency.md", "python")
    subprocess.run([sys.executable, "-I", "-"], input=program, text=True, check=True)
    guard = "AND revision=? AND state='pending-review'"
    if program.count(guard) != 1:
        raise ValueError("Review the concurrency exercise and its revision mutation.")
    broken = program.replace(guard, "AND ? IS NOT NULL AND state='pending-review'")
    result = subprocess.run([sys.executable, "-I", "-"], input=broken, text=True, capture_output=True)
    if result.returncode == 0 or not result.stderr.rstrip().endswith("AssertionError"):
        raise AssertionError("The stale-review check did not catch the missing revision guard.")
    print("Missing revision guard reproduced an invalid stale approval.")


def check_standard_library_lessons():
    filenames = [
        "12-designing-event-contracts-and-integration-boundaries.md",
        "20-designing-structured-and-deterministic-ai-integrations.md",
        "21-retrieval-augmented-generation-and-knowledge-boundaries.md",
        "22-building-an-event-driven-ai-onboarding-agent.md",
        "25-understanding-selective-disclosure-with-sd-jwt.md",
        "26-verifying-contractor-credentials.md",
        "35-measuring-application-and-workflow-performance.md",
    ]
    for filename in filenames:
        program = lesson(filename, "python")
        subprocess.run([sys.executable, "-I", "-"], input=program, text=True, check=True)
        if filename.startswith("20-"):
            fixture = lesson("19-running-small-language-models-locally.md", "json")
            with TemporaryDirectory(prefix="servicemind-candidate-") as temp:
                saved = Path(temp) / "candidate.json"
                saved.write_text(fixture, encoding="utf-8-sig")
                result = subprocess.run([sys.executable, "-I", "-", str(saved)], input=program,
                                        text=True, capture_output=True, check=True)
                if "Saved sprint-end candidate: clarify" not in result.stdout:
                    raise AssertionError(result.stdout)
            print("Chapter 19 saved response reached Chapter 20 clarification.")
        print(f"Verified manuscript lesson: {filename}")


def main():
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("jit", type=Path, help="Published eligibility executable using JIT")
    parser.add_argument("aot", type=Path, help="Published Native AOT eligibility executable")
    args = parser.parse_args()
    if args.jit.resolve() == args.aot.resolve():
        parser.error("Supply the two distinct published builds.")
    if check_eligibility(args.jit) != check_eligibility(args.aot):
        raise AssertionError("Eligibility decision bodies differ across builds")
    with TemporaryDirectory(prefix="servicemind-approval-") as temp:
        check_csharp_lessons(Path(temp))
        check_messaging(Path(temp))
    check_concurrency()
    check_standard_library_lessons()


if __name__ == "__main__":
    main()
