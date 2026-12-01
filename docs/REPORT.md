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
8. **Ruthless scope:** real auth, uploads, payments, FX, reassignment and a dead-letter topic were left out on purpose. Each one
   has a stated production path in `docs/scope.md`.

## Quality evidence
- **331 automated backend tests**, all green: domain rules (116), worker (43), API integration on a real Postgres (172).
  The concurrency test was checked to **fail** when the version token is removed (see the journal, Entry 5).
- All feature code after the initial scaffold and contracts reached `main` through a **reviewed pull request** (#1–#6).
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
