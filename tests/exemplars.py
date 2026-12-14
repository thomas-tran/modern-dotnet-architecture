"""Run the published eligibility contract and the executable manuscript lessons."""

from argparse import ArgumentParser
from pathlib import Path
import re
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


def check_approval(directory):
    source = directory / "ApprovalLesson.cs"
    source.write_text(lesson("07-combining-vertical-slices-with-clean-architecture.md", "csharp"), encoding="utf-8")
    subprocess.run(["dotnet", "run", "--file", str(source)], cwd=ROOT, check=True)


def check_messaging():
    program = lesson("14-reliable-messaging-with-the-transactional-outbox.md", "python")
    subprocess.run([sys.executable, "-I", "-"], input=program, text=True, check=True)
    # Repeat the chapter's deliberate mistake. Both subscribers now compete for one inbox row.
    key = "PRIMARY KEY (consumer, message)"
    if program.count(key) != 1:
        raise ValueError("The inbox exercise changed. Review the message-only key experiment.")
    broken = program.replace(key, "PRIMARY KEY (message)")
    result = subprocess.run([sys.executable, "-I", "-"], input=broken, text=True, capture_output=True)
    if (result.returncode == 0 or not result.stderr.rstrip().endswith("AssertionError")
            or "timeline paused" not in result.stdout):
        raise AssertionError(f"Expected the final effect-count assertion to fail. {result.stderr}")
    print("Message-only inbox key reproduced the missing subscriber effect.")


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
        check_approval(Path(temp))
    check_messaging()
    check_concurrency()
    check_standard_library_lessons()


if __name__ == "__main__":
    main()
