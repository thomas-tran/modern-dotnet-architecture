"""Compare fresh ServiceMind processes at the first useful HTTP response."""

from argparse import ArgumentParser
import hashlib
import json
from pathlib import Path
import platform
from statistics import median
import subprocess
from threading import Event, Thread
from time import perf_counter_ns
from urllib.request import Request, urlopen


def first_response(binary):
    ready = Event()
    addresses = []

    def observe_startup():
        for line in process.stdout:
            if "Now listening on:" in line:
                addresses.append(line.split("Now listening on:", 1)[1].strip())
                ready.set()

    payload = json.dumps({"actor": "manager", "ticket": "Development database for 7 days"}).encode()
    start = perf_counter_ns()
    with subprocess.Popen(
        [str(binary), "--urls", "http://127.0.0.1:0"],
        stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True,
    ) as process:
        reader = Thread(target=observe_startup, daemon=True)
        reader.start()
        try:
            if not ready.wait(15):
                raise RuntimeError(f"Process did not announce readiness: {binary}")
            request = Request(addresses[0] + "/lab/eligibility", payload,
                              {"Content-Type": "application/json"})
            with urlopen(request, timeout=5) as reply:
                body = json.load(reply)
                elapsed = (perf_counter_ns() - start) / 1_000_000
                if reply.status != 200 or body["status"] != "eligible":
                    raise AssertionError(f"Unexpected eligibility response: {reply.status}, {body}")
            return round(elapsed, 3), body
        finally:
            process.kill()
            process.wait()
            reader.join()


def sha256(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def main():
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("jit", type=Path)
    parser.add_argument("aot", type=Path)
    parser.add_argument("--pairs", type=int, default=12)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    builds = {"jit": args.jit.resolve(), "aot": args.aot.resolve()}
    if args.pairs < 1 or builds["jit"] == builds["aot"]:
        parser.error("Supply distinct executables and a positive pair count.")
    samples = []
    expected_body = None
    for index in range(args.pairs):
        order = ("jit", "aot") if index % 2 == 0 else ("aot", "jit")
        for build in order:
            milliseconds, body = first_response(builds[build])
            if expected_body is None:
                expected_body = body
            elif body != expected_body:
                raise AssertionError(f"Response differs for {build} in pair {index + 1}")
            samples.append({"pair": index + 1, "build": build, "elapsedMs": milliseconds})
    result = {
        "boundary": "before process creation to first decoded eligible HTTP response",
        "system": platform.platform(),
        "python": platform.python_version(),
        "executables": {build: {"file": path.name, "sha256": sha256(path)}
                        for build, path in builds.items()},
        "response": expected_body,
        "samples": samples,
    }
    args.output.write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
    for build in builds:
        values = [sample["elapsedMs"] for sample in samples if sample["build"] == build]
        print(f"{build}: {len(values)} starts, median {median(values):.2f} ms, "
              f"range {min(values):.2f}–{max(values):.2f} ms")


if __name__ == "__main__":
    main()
