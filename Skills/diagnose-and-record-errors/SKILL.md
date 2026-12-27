---
name: diagnose-and-record-errors
description: Diagnose recurring Unity or project failures, stop unproductive retries and record verified fixes in the project error log.
---

# Diagnose and record errors

Read Docs/ERRORS.md and search for the exact error, affected subsystem and recent changes. Capture the command, error text, stack trace and reproduction conditions.

Form a testable hypothesis. Run the smallest relevant check and change one cause at a time. If two attempts produce the same failure without new evidence, stop repeating them. Inspect source, logs or official documentation and choose a new diagnostic check.

After a verified fix, add an entry to Docs/ERRORS.md with symptom, root cause, evidence, fix, verification and prevention. Mark unverified hypotheses as such. If unresolved, record attempted checks and the next diagnostic step. Never claim a fix passed without running the relevant check.
