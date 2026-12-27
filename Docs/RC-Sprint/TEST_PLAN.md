# RC Sprint: Test Plan

No test in this plan has been run.

| Level | Covers | Who |
|---|---|---|
| EditMode | clamping, units, race states, finish maths, network buffers | agent |
| PlayMode | physics stepped by hand, so seconds of driving run very quickly | agent |
| Device | touch, AR, network, frame time | owner |
| Human | feel, comfort, usability | owner and testers |

## Commands

Use the exact Editor version in `ProjectSettings/ProjectVersion.txt`, with the project closed. `Unity` stands for that Editor's executable.

```
Unity -batchmode -quit -projectPath . -logFile Logs/compile.log
Unity -batchmode -projectPath . -runTests -testPlatform EditMode -testResults Logs/editmode.xml -logFile Logs/editmode.log
Unity -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults Logs/playmode.xml -logFile Logs/playmode.log
```

Do not add `-quit` to `-runTests`; it is not supported while tests run. A pass means a result XML with tests in it and zero failures. A quiet log, or zero tests run, is not a pass.

## Handling targets (starting hypotheses, course units)

| Measure | Target |
|---|---|
| Top speed | 1.2 m/s |
| 0 to 90% of top speed | 0.8 s |
| Full brake from top speed | 0.25 m or less |
| Turning radius at low speed | 0.45 m or less |
| Steering, lock to lock | 0.15 s |
| Straight-line drift over 3 m | 5 cm or less |
| At rest after spawn | within 1 s |
| Reset | within 2 s |
| Local touch to motion | 100 ms or less |

Change a target only on purpose and log why in `TUNING_LOG.md`.

## By phase

| Phase | Automated | Device or human | Pass |
|---|---|---|---|
| P0 | compile, existing tests | none | A1-A12 each have evidence |
| P1 | units, input logic, handling suite, 100 impacts | multitouch, interruptions, latency, feel | G1 |
| P2 | anchor moves do not change sim state | placement, drift, tracking loss, fallback, usability | G2 |
| P3 | race states, finish cheating, penalties | safe area, portrait QA, audio, haptics | G3 |
| P4 | handling unchanged after model swap | camera switching, comfort, budgets | G4 |
| P5 | serialisation, loss and reorder, interpolation | two-phone race, disconnects, alignment, latency | G5 |
| P6 | full suite | soak, device matrix | G6 |

## Feel checklist (P1-T6-S3)

1. Can you put the car where you aim on the first try?
2. Can you weave all three blocks cleanly within five attempts?
3. Does it slow the instant you brake?
4. Did it ever snag, flip or jitter?
5. Can someone new drive it with no explanation?
6. After ten runs, do you want an eleventh?

A "no" (or a "yes" on question 4) is a tuning or design issue. Log it with the parameter you changed.

## When something fails

1. Capture the exact message and reproduction steps.
2. Read the relevant code and logs, then write one testable hypothesis.
3. Change one thing and rerun.
4. Same failure twice with no new evidence: change the diagnostic method.
5. Record verified fixes in `Docs/ERRORS.md`. Keep unconfirmed causes labelled as hypotheses.
