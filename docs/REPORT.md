# ClaimTrack — Submission report

**Candidate:** Hakim · **Role:** Young Graduate Program (Full-stack Developer) · **Submitted:** Tue 1 Dec 2026

## What I built
A working claims platform that runs locally: `docker compose up`, then the Worker, the API and the Angular app (step by step in the README).

- **Backend first, as the brief asks.** A .NET 10 API that owns the claim lifecycle as a tested domain model, with Postgres
  persistence, optimistic concurrency and a **transactional outbox** that publishes every claim change to **Kafka**.
  A separate **Worker** consumes those events idempotently and produces claimant notifications.
- **Claimant journey:** report an incident (validated against the policy's cover period), track the claim, answer an
  officer's information request, receive the decision and notifications.
- **Staff journey:** a work queue (unassigned / mine / all), assessment with only the valid next actions (assign, reserve,
  request information, approve, settle, reject), and a manager dashboard for **team workload and performance** and
  **outstanding liability per currency**.
- **Angular frontend** for both roles, built after the backend was merged and reviewed.

| Officer assessment | Manager dashboard | Claimant notifications (from Kafka) |
|---|---|---|
| ![Officer assessment](screenshots/05-officer-assessment.png) | ![Manager dashboard](screenshots/06-manager-dashboard.png) | ![Claimant notifications](screenshots/07-claimant-notifications.png) |

More screenshots are in the [README](../README.md#screenshots).

## How I allocated the time (and why)

The brief says a well-built backend with a partial frontend beats a rushed attempt at both, so the plan was **backend first,
and the frontend only once the backend's contract was stable**, with a written cut order if time ran short. Times are from
the git history (clock started 18:08):

| When | Phase | What it produced |
|---|---|---|
| 18:08–18:12 | **Design before code** | Domain model, lifecycle, API and event contracts, two ADRs, scope cuts, all committed before any feature code |
| 18:12–18:47 | **Backend build** | Kafka infrastructure + Worker (PR #1, 18:29) and the claim domain + API (PR #2, 18:47), built in parallel against the contracts |
| 18:29–18:58 | **Backend hardening** | Independent reviews and fixes (PR #3), 172 API integration tests on a real Postgres (PR #4), security review (PR #5) |
| 18:34–19:08 | **Frontend** | Started only after the API was built. Angular app (PR #6), review fixes, two E2E-found fixes: money display (PR #7) and a double-submit guard (PR #8) |
| 19:00– | **Verify and document** | End-to-end run in Chrome (30/30 flows), a fresh-clone build check, README, this report |

**Where the effort went:** most of the build and *all* of the automated testing went into the backend, because that's where the
business rules, money and concurrency live (331 backend tests). The frontend has no unit tests. It was verified end to end
in the browser instead, which is a deliberate trade-off. The frontend was never allowed to change the API to suit itself:
the backend owns the contract.

**The pre-agreed cut order if time ran short** (from the design review): first the manager dashboard UI, then the
notifications screen. The APIs behind both would stay. In the end nothing had to be cut, because the review panel kept the frontend
from needing rework.

## Key decisions (one line each; the reasoning is in `docs/`)
1. **Two services, not five.** All claim state has one owner (the Api); side effects live in an event consumer. (ADR-001)
2. **REST for commands that need an answer, Kafka for facts that something happened.** (ADR-002)
3. **Transactional outbox.** The claim change and its event are written in one DB transaction, so they can't disagree.
   Delivery is at-least-once, and the consumer de-duplicates on `eventId`.
4. **Ordering:** events are keyed by `claimId`, and the publisher stops at the first failure, so a claim's events never go out of order.
5. **Concurrency:** an integer version token with If-Match/ETag. Two officers acting at once → one succeeds, the other gets 409.
6. **Liability exposure** = estimate → reserve → approved amount as the claim progresses, capped at the sum insured,
   reported **per currency** with no FX conversion.
7. **Security by design:** claimants get 404 (not 403) for other people's claims, the reserve is hidden from claimants
   **by the API** (not just the UI), managers are view-only, and the dev identity refuses to start outside Development.
8. **Technology:** PostgreSQL (transactions, sequence, numeric money, jsonb), EF Core, xUnit + Testcontainers on a real Postgres,
   built-in OpenAPI + Scalar, and Angular standalone components with signals. **No cache on purpose:** claim status and exposure
   must be correct, not fast. Reasoning and the next steps are in ADR-003.
9. **Ruthless scope:** real auth, uploads, payments, FX, reassignment and a dead-letter topic were left out on purpose. Each one
   has a stated production path in `docs/scope.md`.

## Quality evidence
- **331 automated backend tests**, all green: domain rules (116), worker (43), API integration on a real Postgres (172).
  The concurrency test was checked to **fail** when the version token is removed (see the journal, Entry 5).
- All feature code after the initial scaffold and contracts reached `main` through a **reviewed pull request** (#1–#8).
  Docs and the journal were committed directly. Reviews caught real defects before merge, e.g. a money-precision bug (`0.001` stored as `0.00` but published as `0.001`), a Kafka message that could
  block a partition forever, and a missing policy cover-period check.
- A read-only **security review** found no blockers: claimant isolation on every endpoint, no over-posting, parameterised
  SQL, no vulnerable packages, and no secrets in the git history.

## How I used AI
AI generated the bulk of the code, as the brief expects. I set it up as a small team of separate AI sessions with clear roles
(builders, testers, a security reviewer and an independent review panel), with a lead session as project manager. I made
the product calls and overrode the AI where it was wrong. The full log, including what I accepted, challenged and overrode,
is in [`AI_JOURNAL.md`](../AI_JOURNAL.md).

## What I would do next
Real identity (OIDC/JWT) → generated TypeScript client from OpenAPI → dead-letter topic and per-claim blocking in the
publisher → document uploads → manager reassignment → server-sent events instead of polling.
