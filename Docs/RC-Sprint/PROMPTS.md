# RC Sprint: Ready-to-use Prompts

Put these documents in `Docs/RC-Sprint/` first.

## Prompt A: run now (P0-T1, read-only audit)

```
You are auditing the ARPartyGame Unity project before RC Sprint work.
Do not implement anything.

Read first: AGENTS.md; Docs/RC-Sprint/ARCHITECTURE.md (section 14, assumptions)
and TASKS.md (P0-T1); then Docs/RC-Sprint-Research/, Docs/DeepSeek-Workflow/,
Docs/ERRORS.md, Docs/ENGINEERING_NOTES.md and the relevant Skills/*/SKILL.md.

Allowed writes: Docs/RC-Sprint/PROJECT_AUDIT.md, Docs/RC-Sprint/PROGRESS.md
and log files under Logs/. Nothing else. No package, setting, scene or asset
changes. No git reset, checkout, stash, clean, commit or push.

Steps:
1. Record the branch and `git status --porcelain` BEFORE anything else.
2. Record the Editor version (ProjectSettings/ProjectVersion.txt), packages
   (manifest.json and packages-lock.json), platforms, orientation, input
   handling and render pipeline.
3. Inventory AR setup, networking, UI Toolkit tokens, safe-area code, game
   shell, Bubble Rain, and any vehicle code or model (with its licence).
4. Only if that exact Editor version is installed and the project is closed:
   batch compile, then existing EditMode and PlayMode tests (commands in
   TEST_PLAN.md, no -quit with -runTests). Otherwise write NOT RUN and why.
   Never open the project with a different Editor version.
5. Run `git status --porcelain` again and report any unintended difference.
   Do not revert it; tell me.
6. Mark A1-A12 CONFIRMED, REFUTED or UNKNOWN, each with a file path or log line.
7. List plan changes by task ID and which existing systems to reuse.

Label facts as FACT (with path) and inferences as GUESS.
Finish with a summary of 10 lines at most, then stop and wait.
```

## Prompt B: first implementation task (P1-T1, only after I approve G0)

```
Implement P1-T1 from Docs/RC-Sprint/TASKS.md. Nothing beyond it.

Preconditions: PROJECT_AUDIT.md exists and G0 is recorded as passed in
PROGRESS.md. If not, stop.

Read: AGENTS.md, PROJECT_AUDIT.md, ARCHITECTURE.md sections 3, 5 and 13.

Deliver:
- RCCar.Sim, RCCar.Client and RCSprint asmdefs, referencing one way only
  (RCSprint -> Client -> Sim). RCCar.Sim references no project assembly and
  no AR, UI or netcode package.
- DriveCommand, VehicleState, VehicleConfig, IDriveInput, SimUnits.
- An EditMode test asmdef with tests for axis clamping, NaN/Infinity becoming
  neutral, course/sim round trip at S = 1 and 10, and rejection of S <= 0.

Rules:
- Use API names valid for the audited Editor version
  (Rigidbody.linearVelocity, for example, is the Unity 6 name).
- Where existing naming or folders differ from the plan, follow the project
  and say so.
- No gameplay, scenes, project settings or packages.
- Do not touch uncommitted changes you did not make.

Verify: batch compile with zero errors; run EditMode tests; report the counts
from the result XML. If you cannot run Unity, say so and leave status DOING.

Finish: update PROGRESS.md with evidence, list changed files, stop and wait.
```
