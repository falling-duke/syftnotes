#!/usr/bin/env python3
"""Runs one test project's tests, or one shard of them, and goes green only if every test it was given really ran.

  python3 tools/run-tests.py <App|Core> <results folder> [--shard 2/4] [-- more dotnet test arguments]

Build the project first (dotnet build engine/tests/StudyStash.<App|Core>.Tests). `--shard 2/4` runs the second of four
parts, each on a computer of its own. Each process (LANES) writes a .trx file for .github/scripts/test-summary.py.

The built tests say which tests there are, so a new class is always in some shard; class-seconds.txt only balances them.
`verdict` decides the colour. tools/ci-proof/src/Gate.antt proves what a green run of every shard means: each test ran in
one of them and didn't fail. Standard library only, so it runs on the macOS, Linux and Windows runners as they come."""
import argparse
import json
import os
import re
import subprocess
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
TESTS = ROOT / "engine" / "tests"
NS = "{http://microsoft.com/schemas/VisualStudio/TeamTest/2010}"
# Processes at once. Avalonia's headless platform has one UI thread a process, so the App tests in one process can't run
# side by side; the Core tests can.
LANES = {"App": 2, "Core": 1}
MARKED = re.compile(r"^\s*\[(?:[^\]\n]*[\s,])?\w*(?:Fact|Theory)\b(?:\(|\]|,)", re.M)


def listed_tests(project):
    """Every test method the built tests hold, as "Namespace.Class.Method"."""
    dll = project / "bin" / "Debug" / "net10.0" / f"{project.name}.dll"
    said = subprocess.run(["dotnet", str(dll), "-list", "methods/json"], capture_output=True, encoding="utf-8", check=True)
    return [t for line in said.stdout.splitlines() if line.startswith("[") for t in json.loads(line)]


def marked_tests(project):
    """How many tests the source marks with [Fact], [Theory] or one of their kin: a second count, made another way."""
    sources = (f for f in project.rglob("*.cs") if not {"bin", "obj"} & set(f.relative_to(project).parts))
    return sum(len(MARKED.findall(f.read_text(encoding="utf-8-sig"))) for f in sources)


def class_of(test):
    return test.rsplit(".", 1)[0]


def plan(classes, bins):
    """Which bin (a lane of a shard) runs each class: the longest first, each into the emptiest bin so far."""
    seconds, together = {}, {}
    for line in (TESTS / "class-seconds.txt").read_text(encoding="utf-8").splitlines():
        words = line.split("#")[0].split()
        for name in words[1:]:
            seconds[name], together[name] = float(words[0]) / len(words[1:]), words[1]
    groups = {}
    for c in classes:
        name = c.rsplit(".", 1)[-1]
        groups.setdefault(together.get(name, name), []).append(c)
    cost = {g: sum(seconds.get(c.rsplit(".", 1)[-1], 0.3) for c in cs) for g, cs in groups.items()}
    full, where = [0.0] * bins, {}
    for g in sorted(groups, key=lambda g: (-cost[g], g)):
        emptiest = full.index(min(full))
        full[emptiest] += cost[g]
        where.update(dict.fromkeys(groups[g], emptiest))
    return where


def rows_of(trx):
    """(test, outcome) for each result in a .trx file."""
    root = ET.parse(trx).getroot()
    names = {}
    for unit in root.iter(f"{NS}UnitTest"):
        method = unit.find(f"{NS}TestMethod")
        names[unit.get("id")] = f"{method.get('className')}.{method.get('name').split('(')[0].rsplit('.', 1)[-1]}"
    outcome = {"Passed": "passed", "NotExecuted": "skipped"}
    return [(names[r.get("testId")], outcome.get(r.get("outcome"), "failed")) for r in root.iter(f"{NS}UnitTestResult")]


def verdict(mine, rows):
    """Gate.antt's `gate`: no row failed, and every test given has a row."""
    have = {test for test, _ in rows}
    return all(outcome != "failed" for _, outcome in rows) and all(test in have for test in mine)


def main():
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    ours, theirs = sys.argv[1:], []
    if "--" in ours:
        ours, theirs = ours[: ours.index("--")], ours[ours.index("--") + 1 :]
    p = argparse.ArgumentParser()
    p.add_argument("project", choices=["App", "Core"])
    p.add_argument("results", type=Path)
    p.add_argument("--shard", default="1/1")
    a = p.parse_args(ours)
    shard, shards = (int(n) for n in a.shard.split("/"))
    lanes = LANES[a.project]
    project = TESTS / f"StudyStash.{a.project}.Tests"
    a.results.mkdir(parents=True, exist_ok=True)

    tests, marked = listed_tests(project), marked_tests(project)
    if not tests or len(set(tests)) != marked:
        sys.exit(f"The built {a.project} tests hold {len(set(tests))} tests, but the source marks {marked}.")
    where = plan(sorted({class_of(t) for t in tests}), shards * lanes)
    mine = [t for t in tests if where[class_of(t)] // lanes == shard - 1]
    # Gate.antt's `exists`: the plan names only shards there are. With `verdict` green in each, nothing is left out.
    if not mine or not all(0 <= b < shards * lanes for b in where.values()):
        sys.exit(f"Shard {a.shard} has no tests to run, or some test is in no shard.")

    running = []
    for lane in range(lanes):
        classes = sorted(c for c, b in where.items() if b == (shard - 1) * lanes + lane)
        if not classes:
            continue
        name = f"{a.project}-{shard}-{lane + 1}"
        trx = a.results / f"{name}.trx"
        trx.unlink(missing_ok=True)
        log = open(a.results / f"{name}.log", "w+", encoding="utf-8", errors="replace")
        command = ["dotnet", "test", str(project), "--no-build", "--filter", "|".join(f"FullyQualifiedName~{c}." for c in classes),
                   "--logger", f"trx;LogFileName={trx.name}", "--results-directory", str(a.results), *theirs]
        running.append((name, trx, log, subprocess.Popen(command, stdout=log, stderr=subprocess.STDOUT, env={**os.environ, "STUDYSTASH_TEST_LANE": name})))

    rows, clean = [], True
    for name, trx, log, process in running:
        code = process.wait()
        log.seek(0)
        print(f"::group::{name} (exit {code})\n{log.read()}\n::endgroup::")
        log.close()
        clean = clean and code == 0
        if trx.is_file():
            rows += rows_of(trx)

    have = {test for test, _ in rows}
    for test in [t for t in mine if t not in have][:50]:
        print(f"::error::never ran: {test}")
    for test in sorted({t for t, outcome in rows if outcome == "failed"})[:50]:
        print(f"::error::failed: {test}")
    skipped = len({t for t, outcome in rows if outcome == "skipped"})
    print(f"{a.project} shard {a.shard}: given {len(mine)} of {len(tests)} tests; {len(have & set(mine))} have a result, {skipped} of them skipped.")
    return 0 if clean and verdict(mine, rows) else 1


if __name__ == "__main__":
    sys.exit(main())
