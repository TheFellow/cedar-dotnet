"""Deterministic stages and working-tree checks for semport.dot."""

import argparse
import hashlib
import os
import re
import subprocess
import sys
from pathlib import Path

from ledger import Ledger, normalize_shortsha

SCRATCH = Path(".ai")
LEDGER = Path("semport/ledger.tsv")
PENDING_LEDGER = SCRATCH / "semport_pending.tsv"
UPSTREAM = Path("inspiration/cedar-go")
BASE = SCRATCH / "semport_base.txt"
COMMIT = SCRATCH / "semport_new_commits.md"
PLAN = SCRATCH / "semport_plan.md"
FINAL_PLAN = SCRATCH / "semport_plan_finalized.md"
REVIEW = SCRATCH / "semport_review.md"
MESSAGE = SCRATCH / "semport_commit_msg.txt"
REPORT = SCRATCH / "semport_validation_report.md"
VALIDATED = SCRATCH / "semport_validated.txt"
PORT_DIRS = ("src", "test", "benchmarks")
CORPUS_ARCHIVES = (
    "testdata/corpus-tests.tar.gz",
    "testdata/corpus-tests-json-schemas.tar.gz",
    "testdata/corpus-tests-validation.tar.gz",
)
TEST_SUITES = ("Cedar.Tests", "Cedar.Schema.Tests", "Cedar.Batch.Tests", "Cedar.Experimental.Tests")


def git(*args):
    return subprocess.check_output(["git", *args])


def run(*args):
    subprocess.run(args, check=True)


def changes():
    status = git("status", "--porcelain=v1", "-z", "--no-renames", "--untracked-files=all")
    return [(entry[:2], os.fsdecode(entry[3:])) for entry in status.split(b"\0") if entry]


def scope(phase):
    if git("rev-parse", "HEAD").decode() != BASE.read_text():
        raise ValueError("HEAD changed during semport")
    edits = changes()
    for status, path in edits:
        if phase == "port":
            if status == b" M" and path in CORPUS_ARCHIVES:
                continue
            if status in (b" M", b" D", b" T", b"??") and path.startswith(
                tuple(f"{directory}/" for directory in PORT_DIRS)
            ):
                continue
        raise ValueError(f"Unexpected {phase} change: {status.decode()} {path}")
    return edits


def fingerprint():
    edits = scope("port")
    digest = hashlib.sha256(git("diff", "--binary", "--no-ext-diff", "--no-textconv", "HEAD", "--"))
    for status, name in edits:
        if status == b"??":
            path = Path(name)
            content = os.fsencode(os.readlink(path)) if path.is_symlink() else path.read_bytes()
            digest.update(repr((name, path.lstat().st_mode, hashlib.sha256(content).hexdigest())).encode())
    return digest.hexdigest()


def fetch():
    if changes():
        raise ValueError("Semport needs a clean working tree and index before selecting a commit")
    SCRATCH.mkdir(exist_ok=True)
    for path in (BASE, COMMIT, PENDING_LEDGER, PLAN, FINAL_PLAN, REVIEW, MESSAGE, REPORT, VALIDATED):
        path.unlink(missing_ok=True)
    BASE.write_text(git("rev-parse", "HEAD").decode())
    pending = Ledger(PENDING_LEDGER)
    pending.entries = Ledger(LEDGER).load().entries
    entry = pending.get_earliest_new()
    if UPSTREAM.exists() and not (UPSTREAM / ".git").exists():
        raise ValueError(f"{UPSTREAM} is not a Git checkout")
    if entry is None or not UPSTREAM.exists():
        if not UPSTREAM.exists():
            subprocess.run(
                ["git", "clone", "https://github.com/cedar-policy/cedar-go.git", str(UPSTREAM)],
                check=True,
                stdout=sys.stderr,
            )
        if entry is None:
            subprocess.run(
                ["git", "-C", str(UPSTREAM), "fetch", "origin", "main"],
                check=True,
                stdout=sys.stderr,
            )
            history = git("-C", str(UPSTREAM), "log", "--format=%H %cI", "FETCH_HEAD")
            known = {item.shortsha for item in pending.entries}
            upstream = set()
            for line in history.decode().splitlines():
                sha, timestamp = line.split()
                shortsha = normalize_shortsha(sha)
                if shortsha in upstream:
                    raise ValueError(f"Ambiguous upstream ledger SHA: {shortsha}")
                upstream.add(shortsha)
                if shortsha not in known:
                    pending.add(shortsha, timestamp)
            entry = pending.get_earliest_new()
    if entry is None:
        print("CAUGHT_UP", end="")
        return
    metadata = git("-C", str(UPSTREAM), "show", "--no-patch", "--format=%cI%n%an <%ae>%n%B", entry.shortsha)
    COMMIT.write_bytes(entry.shortsha.encode() + b"\n" + metadata)
    pending.save()
    print("HAS_COMMIT", end="")


def verdict(path, allowed):
    with path.open() as report:
        value = report.readline().rstrip("\n")
    if value not in allowed:
        raise ValueError(f"Invalid verdict in {path}: {value!r}")
    return value


def validate():
    before = fingerprint()
    VALIDATED.unlink(missing_ok=True)
    REPORT.unlink(missing_ok=True)
    subprocess.check_output(["dotnet", "--version"])
    commands = [("dotnet", "build", "cedar-dotnet.sln", "-warnaserror")]
    commands.extend(("dotnet", "test", "--no-build", f"test/{suite}/") for suite in TEST_SUITES)
    passed = True
    with REPORT.open("w") as report:
        report.write("FAIL\n")
        for command in commands:
            report.write(f"\n$ {' '.join(command)}\n")
            report.flush()
            result = subprocess.run(command, stdout=report, stderr=subprocess.STDOUT)
            passed &= result.returncode == 0
            if command[1] == "build" and not passed:
                break
        if fingerprint() != before:
            raise ValueError("Working tree changed during validation")
        if passed:
            report.seek(0)
            report.write("PASS\n")
            VALIDATED.write_text(before)
    print("PASS" if passed else "FAIL", end="")


def verified_port():
    if VALIDATED.read_text() != fingerprint():
        raise ValueError("Working tree differs from the validated port")


def discard_port():
    edits = scope("port")
    verdict(REPORT, ("FAIL",))
    archives = [path for _, path in edits if path in CORPUS_ARCHIVES]
    run("git", "restore", "--worktree", "--", *PORT_DIRS, *archives)
    run("git", "clean", "-fd", "--", *PORT_DIRS)
    scope("clean")


def commit(kind):
    sha = upstream_sha()
    paths = [str(LEDGER)]
    breadcrumb = None
    if kind == "port":
        verified_port()
        verdict(REVIEW, ("APPROVED",))
        edits = changes()
        if not edits:
            raise ValueError("There are no port changes to commit")
        paths.extend(PORT_DIRS)
        paths.extend(path for _, path in edits if path in CORPUS_ARCHIVES)
        if not MESSAGE.read_text().strip():
            raise ValueError("Approved port needs a commit message")
        message_args = ("-F", str(MESSAGE))
    else:
        scope("clean")
        folder = "skipped" if kind == "skip" else "wedged"
        breadcrumb = Path(f"semport/{folder}/{sha}.md")
        if breadcrumb.exists():
            raise ValueError(f"Breadcrumb already exists: {breadcrumb}")
        paths.append(str(breadcrumb))
        if kind == "skip":
            verdict(PLAN, ("SKIP",))
            body = PLAN.read_text().partition("\n")[2].strip()
            if not body:
                raise ValueError("Skip plan needs a rationale")
            message_args = ("-m", f"semport: acknowledge {sha}")
        else:
            verdict(REPORT, ("FAIL",))
            plan = FINAL_PLAN.read_text()
            body = (
                f"# WEDGED: {sha}\n\n## Upstream commit\n\n{COMMIT.read_text()}\n"
                f"## Attempted port\n\n{plan}\n"
                f"## Validation failure\n\n    "
                + "\n    ".join(REPORT.read_text().splitlines()[-100:])
                + "\n\nRevisit the validation failure before retrying the port.\n"
            )
            message_args = ("-m", f"semport: wedge-acknowledge {sha} - validation failed")
    pending = Ledger(PENDING_LEDGER).load()
    entry = pending.get_earliest_new()
    if entry is None or entry.shortsha != sha:
        raise ValueError(f"Commit {sha} is not the next pending ledger entry")
    entry.disposition = "implemented" if kind == "port" else "acknowledged"
    try:
        if breadcrumb is not None:
            breadcrumb.parent.mkdir(exist_ok=True)
            breadcrumb.write_text(body + "\n")
        pending.path = LEDGER
        pending.save()
        run("git", "add", "-A", "--", *paths)
        run("git", "commit", *message_args)
    except (OSError, subprocess.CalledProcessError):
        if git("rev-parse", "HEAD").decode() == BASE.read_text():
            run("git", "reset", "--quiet", "HEAD", "--", *paths)
            run("git", "restore", "--worktree", "--", str(LEDGER))
            if breadcrumb is not None:
                breadcrumb.unlink(missing_ok=True)
        raise


def upstream_sha():
    with COMMIT.open() as metadata:
        sha = metadata.readline().strip()
    if not re.fullmatch(r"[0-9a-f]{7}", sha):
        raise ValueError(f"Invalid upstream SHA: {sha!r}")
    return sha


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    stages = parser.add_subparsers(dest="stage", required=True)
    for name in ("fetch", "validate", "discard", "plan", "final-plan", "review"):
        stages.add_parser(name)
    stages.add_parser("commit").add_argument("kind", choices=("port", "skip", "wedge"))
    args = parser.parse_args()
    if args.stage == "commit":
        commit(args.kind)
    elif args.stage == "plan":
        scope("clean")
        print(verdict(PLAN, ("PORT", "SKIP")), end="")
    elif args.stage == "final-plan":
        scope("clean")
        if not FINAL_PLAN.read_text().strip():
            raise ValueError("The finalized plan is empty")
    elif args.stage == "review":
        verified_port()
        print(verdict(REVIEW, ("APPROVED", "REVISE")), end="")
    else:
        {"fetch": fetch, "validate": validate, "discard": discard_port}[args.stage]()


if __name__ == "__main__":
    try:
        main()
    except (OSError, ValueError, subprocess.CalledProcessError) as error:
        sys.exit(str(error))
