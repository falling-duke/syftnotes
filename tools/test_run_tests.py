#!/usr/bin/env python3
"""tools/run-tests.py is what makes ci green, so: does it go red when it should? It runs here on a small made-up project,
with a stand-in for dotnet that goes wrong in one way at a time. Then: does ci.yml run every shard of each split?
  python3 tools/test_run_tests.py"""
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

TOOLS = Path(__file__).resolve().parent
TESTS = [f"Made.Up.{c}Tests.{t}" for c in "ABCDEFGH" for t in ("One", "Two")]
DOTNET = r'''#!/usr/bin/env python3
import json, os, sys
tests, wrong, args = json.loads(os.environ["TESTS"]), os.environ["WRONG"], sys.argv[1:]
if args[0] != "test":
    print("a line that isn't the list")
    print(json.dumps(tests))
    sys.exit()
after = lambda name: args[args.index(name) + 1]
rows = [(t, "Passed") for t in tests if any(f.split("~")[1] in t for f in after("--filter").split("|"))]
bad = "Made.Up.CTests.Two"
if wrong in ("a failure", "a failure the exit code hides"):
    rows = [(t, "Failed" if t == bad else o) for t, o in rows]
if wrong == "a test that never ran":
    rows = [r for r in rows if r[0] != bad]
if wrong == "a skipped test":
    rows = [(t, "NotExecuted" if t == bad else o) for t, o in rows]
if wrong != "no results file":
    ns = 'xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010"'
    split = [(i, *t.rsplit(".", 1), o) for i, (t, o) in enumerate(rows)]
    with open(os.path.join(after("--results-directory"), after("--logger").split("=")[1]), "w") as f:
        f.write(f"<TestRun {ns}><Results>" + "".join(f'<UnitTestResult testId="{i}" outcome="{o}"/>' for i, _, _, o in split))
        f.write("</Results><TestDefinitions>")
        f.write("".join(f'<UnitTest id="{i}"><TestMethod className="{c}" name="{m}"/></UnitTest>' for i, c, m, _ in split))
        f.write("</TestDefinitions></TestRun>")
sys.exit(wrong == "an exit code" or (wrong == "a failure" and any(o == "Failed" for _, o in rows)))
'''


def shards_green(wrong, built=TESTS):
    """Each of the three shards: did it go green, and how many tests was it given?"""
    with tempfile.TemporaryDirectory() as tmp:
        root = Path(tmp)
        for folder in ("tools", "bin", "engine/tests/StudyStash.App.Tests"):
            (root / folder).mkdir(parents=True)
        shutil.copy(TOOLS / "run-tests.py", root / "tools")
        (root / "engine/tests/class-seconds.txt").write_text("# seconds\n9 CTests\n4 ATests BTests\n")
        (root / "engine/tests/StudyStash.App.Tests/Made.cs").write_text("    [Fact]\n    [Theory, InlineData(1)]\n" * (len(TESTS) // 2))
        (root / "bin/dotnet").write_text(DOTNET)
        (root / "bin/dotnet").chmod(0o755)
        env = {**os.environ, "PATH": f"{root / 'bin'}{os.pathsep}{os.environ['PATH']}", "WRONG": wrong, "TESTS": json.dumps(built)}
        runs = [subprocess.run([sys.executable, root / "tools/run-tests.py", "App", root / f"results-{i}", "--shard", f"{i}/3"],
                               env=env, capture_output=True, text=True) for i in (1, 2, 3)]
        given = [int((re.search(r"given (\d+) of", r.stdout) or [0, 0])[1]) for r in runs]
        return [r.returncode == 0 for r in runs], given


def main():
    wrong_colour = []

    def check(what, right):
        print(("ok     " if right else "WRONG  ") + what)
        if not right:
            wrong_colour.append(what)

    green, given = shards_green("")
    check("nothing wrong: every shard is green, and together they were given every test", all(green) and sum(given) == len(TESTS))
    check("a skipped test: green (the run's page counts it)", all(shards_green("a skipped test")[0]))
    for wrong in ("a failure", "a failure the exit code hides", "a test that never ran"):
        check(f"{wrong}: one shard is red", shards_green(wrong)[0].count(False) == 1)
    for wrong in ("no results file", "an exit code"):
        check(f"{wrong}: every shard is red", not any(shards_green(wrong)[0]))
    check("a test the build lost: every shard is red", not any(shards_green("", TESTS[1:])[0]))
    check("a build with no tests: every shard is red", not any(shards_green("", [])[0]))

    splits = {}
    for suite, i, n in re.findall(r'"os":"([^}]*?)","shard":"(\d+)/(\d+)"', (TOOLS.parent / ".github/workflows/ci.yml").read_text()):
        splits.setdefault((suite, int(n)), []).append(int(i))
    check("ci.yml runs every shard of each split, once", bool(splits) and all(sorted(got) == list(range(1, n + 1)) for (_, n), got in splits.items()))
    return 1 if wrong_colour else 0


if __name__ == "__main__":
    sys.exit(main())
