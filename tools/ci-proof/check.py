#!/usr/bin/env python3
"""Checks the two proofs in src/ with AnTT, the proof checker that comes with Rattle (github.com/anthropics/rattle).

  python3 tools/ci-proof/check.py <a rattle checkout, with AnTT built: cd antt && cargo build --release>

Gate.antt proves things about a gate written in AnTT, and ci runs one written in Python. So this also writes Agree.antt:
both gates' answers on every case with up to two tests given and three rows (1,813 of them), which AnTT checks are equal."""
import importlib.util
import itertools
import json
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
OUTCOMES = ("passed", "skipped", "failed")


def python_gate():
    spec = importlib.util.spec_from_file_location("run_tests", HERE.parent / "run-tests.py")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module.verdict


def agree(verdict):
    def every(kinds, longest):
        return [c for n in range(longest + 1) for c in itertools.product(kinds, repeat=n)]

    def listed(items):
        return "(" + " ∷ ".join([*items, "[]"]) + ")"

    cases = list(itertools.product(every((0, 1), 2), every([(t, o) for t in (0, 1) for o in OUTCOMES], 3)))
    proven = [f"gate {listed(map(str, mine))} {listed(f'(record {{ test = {t}; outcome = {o} }})' for t, o in rows)}" for mine, rows in cases]
    python = [str(verdict(list(mine), list(rows))).lower() for mine, rows in cases]
    return f"""from ciproof.Gate use all_ran, failed, gate, good, has_row, no_failure, passed, skipped
from std.Bool use Bool, false, true
from std.List use List, [], ◌∷◌
from std.Path use refl, ◌≡◌

proven : List Bool
proven = {listed(proven)}

python : List Bool
python = {listed(python)}

agrees : proven ≡ python
unfolding proven python gate no_failure all_ran has_row good
agrees = refl
"""


def main():
    antt = Path(sys.argv[1]).resolve() / "antt"
    with tempfile.TemporaryDirectory() as tmp:
        shutil.copytree(HERE / "src", Path(tmp) / "src")
        (Path(tmp) / "src/Agree.antt").write_text(agree(python_gate()), encoding="utf-8")
        mounts = {"std": str(antt / "lib"), "native": str(antt / "lib/native")}
        (Path(tmp) / "antt-project.json").write_text(json.dumps({"name": "ciproof", "mounts": mounts, "native-extensions": ["nat"]}))
        return subprocess.run([antt / "target/release/antt", "check", "src"], cwd=tmp).returncode


if __name__ == "__main__":
    sys.exit(main())
