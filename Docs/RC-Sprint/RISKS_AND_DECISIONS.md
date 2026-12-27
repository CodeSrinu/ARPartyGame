# RC Sprint: Risks and Decisions

L = likelihood, I = impact (H, M, L). Ratings are judgment, not data.

## Problems in the brief

| Brief says | Problem | Plan does |
|---|---|---|
| Host scans the room, then shared origin | a scan on one phone is not a shared frame for the others | shared marker (P5-T5) |
| Chase and cockpit camera views | they cannot be AR views; they need a virtual world | architecture section 8 |
| "Satisfying" physics | not testable | numeric targets plus human gate |
| Mostly straight track | 3 m at 1.2 m/s is about a 2.5 s run | slalom, return leg or penalties (D6) |
| Two-thumb driving with portrait QA | portrait is cramped for both thumbs and the AR view | try both (P2-T3) |
| Reuse for soccer, delivery, bumper | invites a framework before those games exist | clean sim boundary only |
| Every phase down to subtasks now | later detail will change after G0 to G2 | later phases are outlines; re-expand |

## Risk register

| ID | Risk | L | I | Mitigation | Act when |
|---|---|---|---|---|---|
| R1 | Plan conflicts with existing code | H | H | P0 audit, G0 | an assumption is refuted |
| R2 | Driving while aiming is unpleasant | M | H | P2 before race features | G2 fails |
| R3 | Car feels bad | M | H | handling tests, feel loop, arcade fallback | G1 fails twice |
| R4 | Physics unstable at toy scale | M | H | sim scale, spike P1-T3-S5 | jitter or tunnelling |
| R5 | UI Toolkit multitouch sticks | M | H | device test in P1, EnhancedTouch fallback | any stuck control |
| R6 | Phones disagree on positions | M | H | marker, measured alignment | error over 5 cm |
| R7 | Client input lag | H | M | measure, ladder, no car collision | over 150 ms |
| R8 | Netcode churn (NGO 3.x is new and pulls Entities) | M | H | no mid-sprint upgrades | an upgrade is proposed |
| R9 | Car model licence or trademark | M | H | record before import, generic fallback | terms unclear |
| R10 | AR plus heavy model overheats phone | M | M | budgets, soak test | frame drops |
| R11 | iOS local network permission | M | M | unicast join, usage description | iOS is added |
| R12 | Agents claim untested work or collide | H | H | evidence column, one agent per assembly | DONE without evidence |
| R13 | Scope outgrows the team | H | H | treat P1-P3 as the first release | P3 slips |

## Open decisions

| ID | Question | Recommendation | Decide by |
|---|---|---|---|
| D1 | Portrait or landscape | landscape, unless the platform forbids it | G2 |
| D2 | Android only, or iOS too | Android first | G0 |
| D3 | Sim scale S | measure it | P1-T3-S5 |
| D4 | Shared origin | printed marker | P5-T5 |
| D5 | Nissan model or generic car | generic until the licence is clear | P4-T1 |
| D6 | Race format | out-and-back slalom, +1 s per hit | P3-T1-S3 |
| D7 | Car-to-car collision in v1 | off | P5-T1 |
| D8 | Player count | 2 first, then 4 | P5-T1 |
| D9 | Netcode | what the platform already uses | P5-T1 |
| D10 | Weakest phone to support | name a real model | G0 |

## Missing information

- The project itself, including `AGENTS.md`, `Docs/` and `Skills/`.
- Unity version, target platforms and orientation.
- Which phones are available for testing, and how many.
- Where the Versa Note model came from and under what licence.
- Team size and deadline.
