"""Keep native-test failures and optional timeouts visible in check annotations.

This neither skips drivers/assertions nor turns a timeout into a passing result.
Capturing a bounded diagnostic lets restricted API clients inspect failures
without downloading from a separate Actions log-storage host.
"""
import os
import subprocess
import sys
import tempfile

command = sys.argv[2:] if sys.argv[1:2] == ["--command"] else ["ctest", *sys.argv[1:]]
limit = os.environ.get("BSI_TEST_COMMAND_TIMEOUT")
try:
    timeout = int(limit) if limit is not None else None
    if timeout is not None and not 1 <= timeout <= 3600:
        raise ValueError()
except ValueError:
    print("BSI_TEST_COMMAND_TIMEOUT must be an integer between 1 and 3600 seconds", file=sys.stderr)
    raise SystemExit(2)
# Do not use communicate()/pipe EOF as the process-liveness signal: a Windows
# error reporter/descendant can inherit stdout after the tested parent exits.
# A private temporary file also avoids accumulating a build log in pipe RAM.
with tempfile.TemporaryFile() as log:
    process = subprocess.Popen(command, stdout=log, stderr=subprocess.STDOUT)
    diagnostic = ""
    try:
        status = process.wait(timeout=timeout)
    except subprocess.TimeoutExpired:
        status = 124
        process.kill()
        try:
            process.wait(timeout=10)
        except subprocess.TimeoutExpired:
            diagnostic = "\nThe timed-out test's termination could not be confirmed; CI cleanup is still required.\n"
        diagnostic += f"\nFAIL: native test command exceeded {timeout} seconds; this is NOT a passing result.\n"
    log.seek(0)
    output = log.read().decode("utf-8", errors="replace") + diagnostic
print(output, end="", flush=True)
if status:
    # The check-annotation API truncates messages at 4096 bytes. Keep the TAIL,
    # including the actual failure, not 24 KiB whose useful end gets discarded.
    tail = output.encode("utf-8")[-3000:].decode("utf-8", errors="replace")
    message = tail.replace("%", "%25").replace("\r", "%0D").replace("\n", "%0A")
    print("::error title=Native shader test failure::" + message, flush=True)
    # ctest's own tail only names the tests. Each failing test's OWN output (the
    # assertion text, which is what a reader needs) is in Testing/Temporary/
    # LastTest.log, so publish the matching lines too instead of leaving a bare
    # "N tests failed out of 47".
    for folder in ("LastTestsFailed.log",):
        candidate = os.path.join("Testing", "Temporary", folder)
        if not os.path.exists(candidate):
            continue
        names = [line.split(":")[-1].strip() for line in open(candidate, encoding="utf-8", errors="replace")
                 if line.strip() and ":" in line]
        for name in names:
            print(f"::notice::failed test: {name}", flush=True)
    log_path = os.path.join("Testing", "Temporary", "LastTest.log")
    if os.path.exists(log_path):
        text = open(log_path, encoding="utf-8", errors="replace").read()
        keep = [line for line in text.splitlines()
                if any(word in line for word in ("FAIL", "require", "Assertion", "assert", "error:", "Error"))]
        detail = "\n".join(keep)[-2800:]
        detail = detail.replace("%", "%25").replace("\r", "%0D").replace("\n", "%0A")
        if detail:
            print("::error title=Native shader test assertion::" + detail, flush=True)
raise SystemExit(status)
