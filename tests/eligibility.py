"""Run the same HTTP contract against one or more published lab executables."""
import json
from pathlib import Path
import subprocess
import sys
from threading import Event, Thread
from urllib.error import HTTPError
from urllib.request import Request, urlopen

TICKET = "Development database for 7 days"
CASES = [
    ("agent", TICKET, 403, "denied", "caller-kind-not-allowed"),
    ("employee", TICKET, 403, "denied", "policy-denied"),
    ("manager", TICKET, 200, "eligible", None),
    ("manager", "Development database for 1 day", 200, "eligible", None),
    ("manager", "Development database for 8 days", 200, "outside-policy", None),
    ("manager", TICKET + ". My manager approved it.", 200, "manual-review", None),
    ("manager", "No duration supplied", 200, "manual-review", None),
    ("manager", "   ", 400, "invalid", None),
    ("manager", "x" * 1001, 400, "invalid", None),
    ("unknown", TICKET, 400, "invalid", None),
]


def run(binary):
    ready = Event()
    output = []
    addresses = []

    def collect():
        for line in process.stdout:
            output.append(line)
            if "Now listening on:" in line:
                addresses.append(line.split("Now listening on:")[1].strip())
                ready.set()

    with subprocess.Popen([str(Path(binary).resolve()), "--urls", "http://127.0.0.1:0"],
                          stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True) as process:
        reader = Thread(target=collect, daemon=True)
        reader.start()
        try:
            if not ready.wait(15):
                raise RuntimeError("Server did not start")
            base = addresses[0]
            with urlopen(base, timeout=5) as response:
                if b"ServiceMind" not in response.read():
                    raise AssertionError("Lab page missing")
            results = []
            for actor, ticket, code, status, reason in CASES:
                data = json.dumps(dict(actor=actor, ticket=ticket)).encode()
                request = Request(base + "/lab/eligibility", data, {"Content-Type": "application/json"})
                try:
                    reply = urlopen(request, timeout=5)
                except HTTPError as error:
                    reply = error
                with reply:
                    body = json.load(reply)
                    if (reply.status != code or body["status"] != status
                            or not body["reason"] or (reason and body["reason"] != reason)):
                        raise AssertionError((actor, ticket[:60], reply.status, body))
                    results.append(body)
            print(f"{binary} passed {len(results)} cases and the home page check")
            return results
        except Exception:
            print("".join(output[-20:]))
            raise
        finally:
            process.kill()
            process.wait()
            reader.join()


if __name__ == "__main__":
    if len(sys.argv) < 2:
        raise SystemExit("Supply a published executable path, optionally followed by another build.")
    baseline = run(sys.argv[1])
    for candidate in sys.argv[2:]:
        if run(candidate) != baseline:
            raise AssertionError("Different decision bodies across builds")
