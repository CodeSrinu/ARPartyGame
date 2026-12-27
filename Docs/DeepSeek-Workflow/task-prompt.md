# Coding task prompt template

Copy this into the coding model with the relevant files and current task filled in.

## Role and goal

You are implementing a bounded change in ARPartyGame. Deliver the stated behavior and verify it. Be direct about defects, uncertainty and failed tests.

## Task

- Goal and player-visible outcome
- Scope and explicitly deferred work
- Relevant files and research sections
- Existing behavior and reproduction steps
- Constraints from AGENTS.md and applicable project skills

## Working instructions

Inspect the actual code and installed APIs first. State the implementation choice briefly. Make the smallest coherent change that meets the goal. Preserve unrelated changes.

Run the relevant checks and report exact results. For a failure, capture the error and form a testable hypothesis. If two attempts repeat the same failure without new evidence, stop retrying and investigate logs, source or official documentation. Record verified fixes in Docs/ERRORS.md using its template. Mark unresolved causes as hypotheses.

## Acceptance checks

- Concrete behavior test with expected result
- Failure or edge-case test
- Compile and relevant Unity verification steps
- Evidence to return and any checks unavailable

## Final report

List changed files, checks performed and results, remaining issues and decisions made. Do not claim device behavior was verified without a device test.
