# AI Working Journal

Running log of how I used AI on this assessment: what I asked, what I accepted,
what I challenged, what I overrode, and why. Not polished on purpose.

**Tools:** Claude Code (Claude Opus 5.5) in the terminal, set up as a personal assistant persona I call "Yappy".
**Rule I set myself:** no code reaches `main` without an independent review, and I'm responsible for every line I submit.
**How this journal was written:** the lead AI session drafted it from the session log and my decisions; I reviewed it before submitting.

## The AI team

I ran the work as a small team of separate Claude Code sessions. Each one had its own role, brief, git branch
and worktree. The names are just labels I use to tell the sessions apart; they're all the same AI tooling.
The lead session (Yappy) acted as project manager, and I made the final calls on product questions.

| Name | Role | Model | What it did in this project |
|---|---|---|---|
| **Yappy** | Lead / project manager | Opus | Analysed the brief, wrote the contract docs and ADRs, split the work, answered routine questions, gave the final verdict on every review, merged PRs |
| **Team Build**: builds, works only on its own branch | | | |
| Hana | Backend developer | Opus | Domain model and lifecycle rules, EF Core/Postgres + outbox writes, REST API, dashboards |
| Kai | Infrastructure / messaging | Sonnet | docker-compose (Postgres + Kafka), outbox publisher, notification Worker, Worker tests |
| Mira | UI/UX designer | Sonnet | Design spec for the Angular screens (no code) |
| Zara | Frontend developer | Opus | Angular app built from the design spec |
| Davai | Tester | Sonnet | API integration tests on a real Postgres, end-to-end QA in the browser |
| Reza | Security reviewer | Opus | Read-only security gate: isolation, data exposure, input handling, git history scan |
| **Team Panel**: independent reviewers, read-only, never build | | | |
| Kenji | Lead judge | Opus | Architecture and brief-fit review, including this journal |
| Noa | UX judge | Sonnet | Design spec review, then frontend review |
| Airi | Code judge | Sonnet | Code and test review of every backend branch before merge |

How one change flowed: builder on a branch → independent review (SHIP / FIX) → fixes → lead AI's final verdict →
pull request merged with a merge commit. Questions the builders couldn't settle from the docs came back to the lead AI,
and product decisions came to me (see Entry 4).

---

## Entry 1 — Tue 1 Dec 2026, 17:50 — Brief analysis (before the clock)

**Asked:** Read the brief and analyse it: what's being assessed, a proposed domain model,
service boundaries, the REST vs Kafka split and a time plan.

**AI proposed:**
- Entities: User(role), Policy, Claim, ClaimEvent (audit), InfoRequest
- Claim lifecycle: SUBMITTED → UNDER_REVIEW ⇄ AWAITING_INFO → APPROVED → SETTLED | REJECTED
- A modular monolith Claims API, plus one Kafka consumer for notifications and an exposure/workload projection
- REST for commands that need an immediate answer (submit, officer actions, reads). Kafka for domain events.
- Exposure reported per currency, with no FX conversion
- Optimistic concurrency for two officers claiming the same claim

**Accepted:** the analysis as the plan. I told the AI to proceed with it and asked it to prepare my machine.
**Challenged:** nothing at this stage. My first challenge came in Entry 3.
**Overrode:** nothing at this stage.

## Entry 2 — Tue 1 Dec 2026, 18:00 — Stack + environment setup

**Asked:** Prepare my Mac for a .NET backend, Angular, Kafka and Postgres.

**Decided:** .NET (C#) over Spring Boot. I accepted the AI's recommendation (one SDK to install, and the panel would question me on it either way).

**AI did / proposed:**
- Homebrew's `dotnet-sdk` cask installs .NET 11 (STS) and needs sudo. The AI instead installed
  **.NET 10 (LTS)** user-locally with Microsoft's official `dotnet-install.sh`.
  Reasoning: LTS is the sensible default for a platform. Accepted.
- Angular CLI 21 installed globally. Colima (Docker runtime) raised to 4 CPU / 6 GB because Kafka + Postgres
  were too much for the default 2 GB.

**My directive to the AI:** small, meaningful commits, no bulk commits. The history should show the process.

## Entry 3 — Tue 1 Dec 2026, 18:10 — Repo, team set-up and working rules

**Asked:** plan the work properly from start to end, including testing. Agents must ask me rather than make decisions themselves,
and every open question or TODO goes to my phone.

**AI proposed:** make the GitHub repo private (it read "no public hosting" as covering the repo too).

**Overrode:** the repo is **public**. The panel needs to read it, and "no public hosting" is about the
running application, not the source code. The AI misread the brief here.

**How I'm using AI from here (my directives):**
- One "lead" AI session acts as project manager. It splits the work and hands parts to separate AI
  agent sessions (backend, events/infra, frontend, then a security reviewer and a tester at the end).
- **Agents must not make product or design decisions on their own.** If something in the brief is
  ambiguous, they stop and ask. The lead AI forwards the question to me, and I decide.
- Each agent works on its own git branch/worktree and makes small commits. Work reaches `main` only
  through a pull request, after the review and test gate.

**AI proposed:** commit the tests with the code. My other projects keep tests local, but here they are part of
what's being assessed. **My decision:** the backend tests are committed. I chose **not** to commit the two small frontend unit-test files. They stay on my machine, which is my usual rule for tests.

**AI proposed (lead session), accepted:** the domain model, lifecycle, REST/Kafka split and phase plan
from Entry 1 became the written contract in `docs/` before any agent started coding. That way the agents
build against the same contract and don't each invent their own.

## Entry 4 — Tue 1 Dec 2026, 18:25 — How the "ask, don't decide" rule actually worked, and a second AI team as reviewers

**Asked:** bring in a second team to judge the first team's work, with the lead AI giving the final verdict. Send me progress
(what's committed, what each agent is doing) on my phone, and batch the questions into one message.

**Correction to Entry 3 (flagged by the AI review team, see below):** in practice the rule was *not* "every
question comes to me". About 20 agent questions came in during the first 15 minutes. The lead AI answered the
routine ones itself when the agreed contract (`docs/`) already implied the answer: error codes, paging shape,
validation limits, polling intervals. It forwarded the real product calls to me:
- Can a Manager act on claims, or only view them? Lead AI default: view-only. → Me: accepted. I didn't override the default when the lead AI raised it.
- Can a claimant see the reserve amount? Lead AI default: no, and the API doesn't send it at all, rather than just hiding it in the UI. → Me: accepted. I didn't override the default when the lead AI raised it.

**Where the AI overrode the AI:**
- The events agent planned to notify claimants on every event, *including* reserve changes, with a generic message.
  The lead AI overrode that: no notification for reserve changes at all, to stay consistent with keeping
  reserves internal.
- The events agent proposed log-and-skip for malformed Kafka messages (poison messages). Accepted for this scope,
  and a dead-letter topic is listed as the production step.

**My directive:** I asked for a **second, independent AI team** that only reviews and judges the build team's work
against the brief (like a mock panel), with the lead AI giving the final verdict. First results:
- Design review: the officer's "Unassigned" queue would have filled up with rejected claims. The conflict-handling design
  was too complex to defend, so it was replaced by "pause auto-refresh while editing, and rely on the API's 409".
  "Team performance" was too thin.
- Architecture review: this journal over-claimed the rule above (hence this correction). It also caught that the ADR contradicted
  the notifications design, that policies had no cover period (you can't check the policy was in force on the incident date),
  and that the first commits landed minutes apart.

**About the early commit timestamps:** the docs on `main` were drafted by the lead AI between about 18:05 and 18:12, from
the Entry 1 analysis (drafting overlapped the end of the setup), and committed as separate logical commits. That's why they're only seconds/minutes apart.
**Time box (my decision):** the clock starts when the assessment work started, right after my Mac was set up:
**18:08** (hard cap 23:08). Two things happened before that, and I'm stating them openly rather than hiding them: the
brief analysis in Entry 1 (about 17:50–17:55) and installing the toolchain in Entry 2 (about 18:00–18:06).
The reviewer AI suggested counting from 17:50. I count from 18:08, because installing an SDK is not assessment work.

## Entry 5 — Tue 1 Dec 2026, 18:25–19:15 — Build, review and merge (PRs #1–#8)

**Asked:** proceed with the build. Then: list the AI team in this journal, and have everything ready for me to submit by 21:00.

**What happened (timeline from the PRs):**
- 18:29 **PR #1** events: docker-compose, outbox publisher, Kafka Worker. Verified with hand-made Kafka messages: duplicates → 1 notification, malformed → skipped.
- 18:47 **PR #2** backend core: domain, Postgres, REST API, dashboards. Real end-to-end check: submit → Kafka → claimant notification in about 4s.
  With Kafka stopped, the API kept working and the outbox drained in order once Kafka was back.
- 18:50 **PR #3** review follow-ups · 18:58 **PR #4** API integration tests · 18:58 **PR #5** security follow-ups · 19:04 **PR #6** Angular frontend.
- 19:08 **PR #7** and 19:15 **PR #8**: two fixes found by the end-to-end run in Chrome (IDR money rounded on screen; a same-instant double click could submit twice). End-to-end result: 30 of 30 flows passed (`docs/QA.md`).

**Defects the review AIs caught before merge (the builder AIs had missed them):**
| Caught by | Defect | Fix |
|---|---|---|
| Code judge | Approving `0.001` returned 0.001, **stored 0.00** and **published 0.001**: three different numbers | Domain rule: at most 2 decimals (422), plus an upper bound |
| Code judge | Malformed JSON, huge numbers and NUL characters gave **500** instead of 400/422 | One error mapping + input guards |
| Code judge | An empty Kafka message (tombstone) would **block its partition forever**, although the docs claimed bad messages are skipped | Treated as unreadable → logged and skipped, + test |
| Code judge | The outbox ordering, the strongest Kafka claim, had **no automated test** | Publisher tests with a fake store/producer |
| Architecture judge | No **policy cover period**, so you couldn't check that the policy was in force on the incident date | `inceptionDate`/`expiryDate` + 422 |
| UX judge | The officer's "Unassigned" queue would have **filled with rejected claims** | Rejecting an unassigned claim assigns it to the rejecting officer; the tab filters on Submitted |
| UX judge | After a 409, the page could stay stuck in "paused while you edit" | Only visible forms count as editing |
| Tester | `status=Submitted,UnderReview` was **silently combined** into a wrong filter | Comma lists → 422 |
| Tester (browser E2E) | IDR amounts **rounded on screen** (100.50 shown as "IDR 101") while the API stored 100.50 | Money always formatted with 2 decimals (PR #7) |
| Security reviewer | Staff names left in code comments; a NUL in a Kafka message would be retried forever | Comments reworded; message skipped |

**"Did you see the test fail?"** The race test was checked by removing the version concurrency token: both officers got 200
and one assignment was lost (red). With the token restored, it went green. Run by the backend agent and recorded in its report.

**AI over AI:** the lead AI overrode its own verdict once. It had capped only officer-set reserves at the sum insured,
and the backend agent pointed out that the *starting* reserve (the claimant's estimate) could still exceed it. That was changed.

**My part (my directives during the build):**
- Asked for a **second, independent AI team** to judge the builders' work, with the lead AI giving the final verdict (Entry 4).
- Asked for progress and questions to be sent to my phone, and then for questions to be **batched into one message**
  with already-answered ones left out, instead of arriving one by one.
- Asked for the AI team (names, roles, tasks) to be documented in this journal.
- Set the time box: the clock starts after machine setup (Entry 4), and then brought my own submission deadline forward to 21:00.
- Decided not to commit the frontend unit-test files, and to keep my commit history as it is.
- I followed the reviews through the lead AI's summaries of each verdict. The line-by-line code review was done by the review AIs.

## Entry 6 — Tue 1 Dec 2026, 19:15–19:55 — My challenges before submitting

**Asked / challenged:** four times I asked the lead AI whether it had really covered specific lines of the brief.
Each time it had to check, and twice it found a gap:
- *"Underspecified, decisions are evaluated"*: covered (design before code, ADRs, the README table answering the brief's questions).
- *"Backend first, and explain how you allocated the time"*: the build followed it, but the **explanation was missing**.
  → Added "How I allocated the time (and why)" to `docs/REPORT.md`, with times taken from the git history.
- *"Database, caching, testing libraries, API tooling, frontend architecture are your decisions"*: the tools were used but
  **never justified, and caching wasn't mentioned at all**. → Added ADR-003, including why there is deliberately no cache.
- *"A running log of what you asked the AI"*: only the first entries had an explicit "Asked" line. → Added to every entry.

**Also asked:** add screenshots to the README and report (the first set showed a bug and test data, so a clean set was
taken on the fixed build), and have the lead AI personally re-check the frontend–backend integration by **response
bodies, not just status codes**, plus server-side async pagination and docs vs code. Result: 76/76 API body checks,
all 10 frontend models matching the live API, and paging verified in the browser.

## Entry 7 — Tue 1 Dec 2026, 20:03–20:06 — Following the README as if I were the client

**Asked:** follow the README exactly, as a reviewer setting the project up on their own computer, and make sure every step is valid.

**What the lead AI did:** a fresh `git clone` from GitHub into an empty folder, then the README steps in order on a clean
Docker state: compose up → Worker → API → `npm install` + `npm start`. Then the README's "Try this" table in a real browser:
- Aisyah reports an incident (`CLM-MY-2026-000009`, MYR 1,850.40) → Farid assigns it and asks a question → Aisyah answers
  → Farid approves MYR 1,800.00 and marks it settled → Aisyah sees "Settled: MYR 1,800.00" and 6 notifications delivered via Kafka.
- Aisyah never sees the reserve. Daniel opening Aisyah's claim gets "Claim not found". The manager sees the dashboard and
  "View only" on claims.

**Result:** every step worked as written. Two first-run messages looked alarming without explanation, and are now
explained in the README: a red `fail:` line from EF Core checking for a migrations table that doesn't exist yet, and npm 11's
`install-scripts` warning. Both are harmless.

## Closing entry — Tue 1 Dec 2026, about 20:06

- **Time:** clock started 18:08. Backend merged by 18:48, tests and security by 19:00, frontend by 19:05, docs and review until submission.
  Roughly: backend about 40 min of build time (parallel agents), frontend about 30 min, reviews and fixes throughout.
- **Where the AI was wrong most often (from the reviews):** over-claiming in its own writing (this journal's delegation rule, and the
  report saying every change went through a PR), input edge cases (malformed input → 500, NUL characters, comma lists) and money precision.
  Each was caught by a *different* AI session reviewing the work, not by the one that wrote it.
- **What I would build next:** see `docs/REPORT.md` → "What I would do next".

## Appendix A — Every question the AI team raised, and who answered it

Builder and reviewer agents were told to **ask instead of deciding**. They logged 27 questions. The lead AI answered the ones the
agreed docs already covered, and product calls came to me. "Answered" times are approximate (±2 min); commit times are from git.

### A1. My own decisions
| About | Question | My decision | Where it shows |
|---|---|---|---|
| 18:10 | Make the repo private (the AI's suggestion)? | **Public**, because the panel must read it. *My override of the AI* | Entry 3 |
| 18:58 | When does the time box start? | **18:08**, after machine setup | `4e10d9e` (18:56) |
| 19:01 | Submission deadline? | Ready to send by **21:00** | Entry 5 |
| 19:02 | Commit the two frontend unit-test files? | **No**, they stay local | `3a7086d` (19:06) |
| 19:02 | Write the journal placeholders myself? | **No**: the AI fills them only with what I actually said and did | `e1f393f` (19:06) |
| 19:02 | Hide my email address on commits? | **No** change | – |
| 19:35 | State that the AI drafted this journal? | **Yes** | `0476b7e` (19:35) |

Defaults the lead AI set and sent to me, which I accepted without overriding: managers are view-only; claimants never see
the reserve; officers see all six markets; reserve and exposure are capped at the sum insured; 2 decimals for every currency.

### A2. Questions answered by the lead AI
| Answered | Asked by | Question | Answer | Commit (time) |
|---|---|---|---|---|
| 18:16 | Backend agent | How do error codes split? | 409 wrong status / race / stale version · 422 bad values · 403 wrong role or not the assigned officer | `1c3b28c` (18:28), `775f3ef` (18:29) |
| 18:16 | Backend agent | Can managers act on claims? | View-only (product call, sent to me; default kept) | `dd75f0a` (18:18) |
| 18:16 | Backend agent | Validation for submitting a claim? | Own policy, loss > 0, date not in the future, required text ≤ 2000 chars | `d296549` (18:28) |
| 18:16 | Backend agent | List response shape? | One paged shape for every role: `{items, page, pageSize, totalCount}` | `d296549` (18:28) |
| 18:16 | Backend agent | If-Match / ETag format? | Accept `3` or `"3"`; return `ETag` and `version` | `d296549` (18:28) |
| 18:16 | Messaging agent | Publisher behind a small `IOutboxStore`; connection string key? | Yes; `ConnectionStrings:ClaimTrack` for Api and Worker | `a27d0fe` (18:16) |
| 18:16 | Messaging agent | Add Kafka/EF packages to the Api project? | Yes, in their own commit | `4f41508` (18:16) |
| 18:16 | Messaging agent | Notifications response shape? | `[{id, claimId, message, createdAt, read}]`, newest first, max 50 | `c2252d8` (18:19), `8064710` (18:33) |
| 18:18 | Designer agent | Can a claimant see the reserve? | **No**: the API doesn't send it at all, rather than the UI hiding it (product call, sent to me; default kept) | `d296549` (18:28) |
| 18:18 | Designer agent | Unread badge on notifications? | No: a plain list (no mark-as-read API) | `eb17afe` (18:39) |
| 18:18 | Designer agent | Extra fields the screens need (names, sum insured…)? | Approved and passed to the backend agent | `0b4dc41`, `d296549` (18:28) |
| 18:18 | Designer agent | Form validation limits? | Same rules as the API | `1a5d7d6` (18:39) |
| 18:18 | Designer agent | Can managers act? | Same as above: view-only | `dd75f0a` (18:18) |
| 18:18 | Designer agent | Polling intervals? | 10 s claims/queue/notifications, 30 s dashboard, paused when the tab is hidden | `a55d59c` (18:39) |
| 18:19 | Messaging agent | Notify claimants about reserve changes? | **No notification at all.** *The lead AI overrode the agent*, who had chosen a generic message | `c79b29d` (18:18) |
| 18:19 | Messaging agent | What to do with an unreadable Kafka message? | Log, commit and skip; a dead-letter topic is the production step | `68a8113` (18:17), `87d4a11` (18:18) |
| 18:23 | Designer agent | How to show money in history text? | As the API sends it | – |
| 18:26 | Code reviewer | Add publisher tests before the frontend? | Yes, backend first | `bd79481` (18:27) |
| 18:35 | Frontend agent | Where to keep the dev sign-in? | sessionStorage, so a claimant tab and an officer tab can run side by side | `57ce3af` (18:37) |
| 18:35 | Frontend agent | Source of the unassigned backlog count? | The workload endpoint (one call) | `534701f` (18:43) |
| 18:35 | Frontend agent | Show "Set reserve" while awaiting information? | Yes, matching what the API allows | `82e5313` (18:42) |
| 18:40 | Code reviewer | Malformed request: 400 or 422? | 400 for unreadable requests, 422 for bad values | `d1eec52` (18:42) |
| 18:41 | Backend agent | Cap the *starting* reserve at the sum insured too? | Yes. *The agent caught a gap in the lead AI's own ruling* | `bc7cdcd` (18:41) |
| 18:43 | Tester agent | An open information request stays on a rejected claim. Intended? | Keep the model; show the answer box only while awaiting information; add a test | `66a0fe7`, `7d03ecd` (18:43) |
| 18:49 | Tester agent | `status=Submitted,UnderReview` is silently combined. Refuse? | Yes, 422 | `b511770`, `4d3e9de` (18:49) |
| 19:07 | Tester agent (browser) | IDR 100.50 shown as "IDR 101". Fix now? | Yes, before submission (PR #7) | `4f2794d` (19:07) |
| 18:22 | UX reviewer | Desktop-only staff UI if time runs short? | Default yes; not needed in the end | – |

## Appendix B — Everything I asked the lead AI to do or check (chronological)

My own inputs during the session, paraphrased faithfully. Times are approximate. "Phone" means a message sent from my phone.

| ≈ Time | What I asked / told the AI | What it led to |
|---|---|---|
| 17:50 | Analyse the brief with the team while I create the repo | Entry 1: analysis and proposed design |
| 18:00 | Prepare my machine; suggest a repo name; follow my git rules with **no bulk commits**; go with .NET; how should the AI journal work? | Entry 2: toolchain; this journal's format |
| 18:08 | Here is the repo. It must be **public** so the panel can read it. Plan the whole thing end to end, including testing. Agents must **ask, not decide**. Send every question/TODO to my phone, and tell me when it's ready | Entry 3: repo override, contracts first, team rules |
| 18:16 | Send me progress on my phone: what's been committed, and what each agent is doing right now | Progress updates at every milestone |
| 18:17 | Bring in **a second team that judges the first team's work**, with the lead AI giving the final verdict | Entry 4: the review panel; every PR reviewed |
| 18:54 | Batch questions into **one** message and leave out ones already answered; send me the overall progress | Batched questions (Appendix A) |
| 18:57 | Put the AI team (names, roles, tasks) in the journal | "The AI team" table |
| 18:58 | The clock starts after my machine setup | Time box from 18:08 (Entry 4) |
| 18:59 | (phone) This must be done within 3 hours; send me progress | Deadline set |
| 19:01 | It must be ready **before 21:00**: I'm replying to their email with the repo and report | Compressed plan; README, `docs/REPORT.md`, email draft |
| 19:02 | (phone) Don't commit the frontend test files; I won't write the journal placeholders myself; keep my email on commits | Appendix A1 decisions |
| 19:08 | Add screenshots to the README and the report | Clean screenshot set (the first set showed a bug and test data) |
| 19:13 | Did you consider: *"the brief is underspecified, decisions are evaluated"* and *"backend first, and how you explain the time allocation"*? | **Gap found:** "How I allocated the time (and why)" added to the report |
| 19:30 | What do you mean, the journal "goes out under my name"? | Explanation; then I approved adding the authorship line |
| 19:38 | **Personally re-check** the team's work: frontend–backend integration, API **response bodies, not just status 200**, and docs vs what was built | 76/76 body-level API checks; 10/10 frontend models match the API; docs updated to PRs #1–#8 |
| 19:40 | Make sure the table pagination is async | Verified server-side async paging in the API and in the browser |
| 19:50 | What's the team status: are we good to go? | All agents finished; all reviews SHIP |
| 19:51 | Close the team sessions and save | Sessions closed; notes saved |
| 19:54 | Did you consider: *"database, caching, testing libraries, API tooling, frontend architecture are your decisions"* and *"a log of what you asked the AI"*? | **Two gaps found:** ADR-003 (including why there's no cache); an "Asked" line in every entry |
| 19:58 | What did the team ask, and who answered? | Appendix A |
| 20:00 | Add that as an appendix with times and commits; then add what **I** asked as well | Appendices A and B |
| 20:03 | Follow the README as if you were the client setting it up on your own computer; make sure every step is valid. Then update the journal | Entry 7: fresh clone runs end to end; README notes for two first-run messages |

---

<!--
Template for each new entry:

## Entry N — <date, time> — <topic>
**Asked:**
**AI proposed:**
**Accepted:**
**Challenged:**
**Overrode:**
-->
