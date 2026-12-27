# What a green CI run proves, and how fast one can be

Two small proofs, checked by [AnTT](https://github.com/anthropics/rattle/tree/main/antt), the proof checker that comes
with Anthropic's Rattle.

## Green means the tests ran (`src/Gate.antt`)

CI splits the tests into shards on separate computers, and `tools/run-tests.py` decides whether each one is green.
`green_run` proves that when every shard is green, every test the build lists has a result in one of them, and that
result isn't a failure. It holds for any way of splitting the tests and any number of shards. `failure_is_red` and
`missing_is_red` prove the reverse: one failed test, or one that never ran, turns its shard red.

## How fast a run can be (`src/Speed.antt`)

Steps that wait for each other take at least the sum of their times, on any number of computers. With the times
measured in December 2026:

| Run | Then | Can't be | Because |
|---|---:|---|---|
| Pull request | 375 s | 29 times faster | the shortest run on record, which did nothing, took 13 s |
| Pull request, tests included | 375 s | 8 times faster | start, fetch, build and the slowest single test add up to 50 s |
| Release rehearsal | 1547 s | 12 times faster | Apple's two notarizations take 130 s |

These are limits for GitHub's free computers and the code as it was. Faster computers or a shorter build would move them.

## What isn't proved

- A bug no test looks for still passes.
- xunit is trusted to report each result truthfully.
- A skipped test counts as having a result. The run's page says how many there were.
- The proofs are about a gate written in AnTT, and CI runs one written in Python. `check.py` has AnTT compare their
  answers on all 1,813 cases with up to two tests and three results. On every run, CI also uses `tools/test_run_tests.py` to
  break a made-up project (a failure, a missing result, a lost test and so on) and check that it goes red.

## Checking them

AnTT has to be built from source once (about 15 minutes, needs Rust). After that a check takes under a second:

```bash
git clone https://github.com/anthropics/rattle
git -C rattle checkout 3237c149  # the version these were checked with
(cd rattle/antt && cargo build --release)
python3 tools/ci-proof/check.py rattle
```

CI doesn't do this, because building AnTT takes longer than the tests. Run it after changing either proof or `verdict`
in `tools/run-tests.py`. Rattle is a research preview, and nothing in Syft Notes depends on it.
