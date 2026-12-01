# ClaimTrack — Claims Platform (Take-Home Assessment)

A claims platform for motor and property claims across six APAC markets.
**Claimants** report an incident, track their claim, answer information requests and receive decisions.
**Claims staff** pick up claims, assess them, take them to settlement or rejection, and see team workload,
performance and outstanding liability exposure. Both roles use the same Angular application.

> Built in a time-boxed sprint for local use only, with no public hosting. All names, data and branding are fictional.
> How AI was directed, challenged and overridden is logged in [`AI_JOURNAL.md`](AI_JOURNAL.md).
> The one-page summary for reviewers is in [`docs/REPORT.md`](docs/REPORT.md).

## Screenshots

| Officer: claim assessment (only valid actions shown) | Manager: team workload, performance and liability per currency |
|---|---|
| ![Officer claim assessment](docs/screenshots/05-officer-assessment.png) | ![Manager dashboard](docs/screenshots/06-manager-dashboard.png) |
| **Officer: work queue** (Unassigned / Mine / All, filters) | **Claimant: notifications** produced by the Kafka worker |
| ![Officer work queue](docs/screenshots/04-officer-queue.png) | ![Claimant notifications](docs/screenshots/07-claimant-notifications.png) |

| Dev sign-in | Claimant: report an incident | Claimant: claim decision and progress |
|---|---|---|
| ![Sign in](docs/screenshots/01-sign-in.png) | ![Report an incident](docs/screenshots/02-claimant-report.png) | ![Claim detail](docs/screenshots/03-claimant-claim-detail.png) |

## Architecture

```mermaid
flowchart LR
    UI["Angular app<br/>(claimant + staff)"] -- "REST /api/v1<br/>commands + queries" --> API["ClaimTrack.Api<br/>.NET 10 minimal APIs"]
    API -- "claim change + outbox row<br/>(one transaction)" --> PG[("PostgreSQL<br/>schema: claims")]
    API -- "outbox publisher<br/>(background service)" --> K{{"Kafka<br/>topic: claims.events<br/>key = claimId"}}
    K -- "consumer group<br/>claimtrack-worker" --> W["ClaimTrack.Worker<br/>notifications"]
    W -- "idempotent writes" --> PGN[("PostgreSQL<br/>schema: notifications")]
    API -. "read-only<br/>GET /notifications" .-> PGN
    UI -. "polling 10s / 30s" .-> API
```

| Piece | What it owns |
|---|---|
| **ClaimTrack.Domain** | The `Claim` aggregate and its lifecycle rules. No HTTP or database code, so the rules are unit-tested in isolation |
| **ClaimTrack.Api** | REST API, persistence (EF Core), the transactional outbox and its Kafka publisher, dashboards |
| **ClaimTrack.Worker** | Consumes `claims.events` and writes claimant notifications (stands in for email/SMS) |
| **ClaimTrack.Contracts** | The Kafka event envelope and payloads, shared by producer and consumer |
| **frontend/** | Angular 21 app: dev sign-in, claimant screens, staff work queue, claim assessment, dashboard |

**Claim lifecycle:** `Submitted → UnderReview ⇄ AwaitingInformation → Approved → Settled`. A claim can be rejected
from Submitted, UnderReview or AwaitingInformation. Full rules: [`docs/domain.md`](docs/domain.md).

## Running locally

### Prerequisites
- **.NET SDK 10** (`dotnet --version` → 10.x)
- **Node.js 22.12+ or 24 LTS** and npm (required by Angular 21)
- **Docker** with Compose (Docker Desktop, Colima or similar). With Colima, run `colima start` first, and use
  `docker-compose` (with a hyphen) wherever this guide says `docker compose`.
- Free local ports: **5080** (API), **5433** (Postgres), **9092** (Kafka), **4200** (frontend). The first run downloads the container images.

```bash
git clone https://github.com/Mhakim38/claimtrack-platform.git
cd claimtrack-platform
```

### 1. Start Postgres and Kafka
```bash
docker compose up -d        # or: docker-compose up -d
docker compose ps           # wait until postgres and kafka show "healthy"
```
This also creates the `claims.events` topic (3 partitions). Ports are bound to 127.0.0.1 only.

### 2. Start the Worker (first, because it creates the notifications tables)
```bash
cd backend
dotnet run --project src/ClaimTrack.Worker
```

On a brand-new database the Worker (and later the API) logs one red `fail: … Failed executing DbCommand … __ef_migrations_history`
line before `Applying migration…`. That's expected: EF Core checks for a migrations table that doesn't exist yet, then creates it.

### 3. Start the API (second terminal, from the repo root)
```bash
cd backend
dotnet run --project src/ClaimTrack.Api     # http://localhost:5080
```
In Development the API migrates the database and seeds fictional demo data. API reference: **http://localhost:5080/scalar**
(OpenAPI document: `/openapi/v1.json`). Sample requests: `backend/src/ClaimTrack.Api/ClaimTrack.Api.http`.

### 4. Start the frontend (third terminal, from the repo root)
```bash
cd frontend
npm install
npm start                   # http://localhost:4200 (proxies /api to :5080)
```
npm 11 may list packages whose install scripts it didn't run (`npm warn install-scripts …`). That's safe to ignore: the app
builds and runs without them.
Open http://localhost:4200 and **sign in as** a seeded user:

| User | Role | Try this |
|---|---|---|
| Aisyah Rahman | Claimant (MY) | Report an incident, answer an officer's question, see the decision and notifications |
| Daniel Tan | Claimant (SG) | Can't see Aisyah's claims (404) |
| Farid Ismail / Grace Lim / Somchai Wong | Claims officers | Work queue → assign → set reserve → request info → approve/settle or reject |
| Mei Ling Chua | Manager | Dashboard (team workload and performance, exposure per currency). View-only |

Within a few seconds of the API starting, the seed claims' events pass through Kafka, so Aisyah already has notifications.
Tip: sign-in is per browser tab, so you can run a claimant tab and an officer tab side by side.

### Reset the demo data
Stop the Worker and the API first, then:
```bash
docker compose down -v && docker compose up -d     # wait until both are healthy
```
Then start the Worker, then the API again (they recreate their tables and the API re-seeds).

## Tests

```bash
cd backend
dotnet test                 # Domain, Worker and API integration tests
```
The automated tests are on the backend, where the business rules live. The frontend was verified with end-to-end
runs in real Chrome (claimant on phone width, staff on desktop): **30 of 30 flows passed**, see [`docs/QA.md`](docs/QA.md).
The API integration tests start a throwaway PostgreSQL with **Testcontainers**, so Docker must be running.
On **Colima**, set these first:
```bash
export DOCKER_HOST=unix://$HOME/.colima/default/docker.sock
export TESTCONTAINERS_DOCKER_SOCKET_OVERRIDE=/var/run/docker.sock
```

| Suite | What it proves |
|---|---|
| Domain (116) | Every allowed and forbidden lifecycle transition, business rules (cover period, money precision, sum-insured caps), outstanding liability per status |
| Worker (43) | Notification text per event, malformed/poison messages skipped, idempotent handling of duplicates |
| API integration (172) | Full lifecycle over HTTP; one outbox row per change, and none after a refused or failed change; claimant isolation (404 on reads and writes); 401/403 matrix; reserve hidden from claimants; 400/409/422 problem responses; a forced two-officer assign race; queue filters and paging; dashboards |

## The brief's questions → our answers

| Question in the brief | Our answer | Detail |
|---|---|---|
| What are the core entities and how do they relate? | `Claim` is the aggregate root. It references a `Policy` (cover period, sum insured) and a claimant `User`, and owns its `ClaimEvent` audit trail and `InformationRequest`s | [domain.md](docs/domain.md) |
| One service or more? | Two: a modular-monolith **Api** that owns all claim state (one owner = consistent transitions), and a **Worker** for side effects. Splitting intake/assessment/settlement would buy distributed-consistency problems and nothing else at this scale | [ADR-001](docs/adr/001-service-boundaries.md) |
| What's synchronous, what's event-driven? | **Commands that need an answer go over REST** (submit, officer actions, reads). **Facts that something happened go over Kafka** (claim events → notifications, and future consumers such as finance or analytics) | [ADR-002](docs/adr/002-rest-vs-kafka.md) |
| Frontend/backend contract: who defines it? | The **backend** owns it, because it enforces the rules. It publishes OpenAPI, and the Angular types mirror it (hand-written, and generating them is the next step) | [api-contract.md](docs/api-contract.md) |
| How do you handle the async nature of claims across both tiers? | Claims live for days. Each state change writes an event through a **transactional outbox** (so the DB and Kafka can't disagree), and the Worker turns events into claimant notifications. The UI **polls** (10s, 30s for the dashboard), pauses while hidden or while the user is editing, and uses **If-Match/409** so two officers can't overwrite each other | [events.md](docs/events.md) |
| What does a claims officer need to see? | A work queue (Unassigned / Mine / All, filtered by status, market and type), a claim page that shows only the valid next actions, and **team workload and performance**: open claims per status per officer, oldest open claim age, settled vs rejected in the last 30 days, unassigned backlog | [api-contract.md](docs/api-contract.md) |
| What does the system need to know about liability exposure? | **Outstanding liability per open claim** = estimate → reserve → approved amount, as the claim progresses, capped at the sum insured. It's reported **per currency**, by market and type, with **no FX conversion**, because made-up rates would give a misleading total | [domain.md](docs/domain.md#liability-exposure) |

## Decisions, trade-offs and what was left out
- **Time allocation:** backend first, and the frontend only after the API contract was stable. Timeline and reasoning: [`docs/REPORT.md`](docs/REPORT.md#how-i-allocated-the-time-and-why)
- Technology choices (database, **why no caching**, testing libraries, API tooling, frontend architecture): [ADR-003](docs/adr/003-technology-choices.md)
- Decisions: [`docs/adr/`](docs/adr/), plus the "why" notes in [`docs/domain.md`](docs/domain.md) and [`docs/events.md`](docs/events.md)
- Deliberate cuts (real auth, uploads, payments, FX, reassignment, dead-letter topic…) and the production path for each: [`docs/scope.md`](docs/scope.md)
- **Identity is a development stand-in:** the `X-User-Id` header with seeded users. The API refuses to start outside Development while it's in place.

## Repository layout
```
backend/      .NET solution: Domain, Contracts, Api, Worker + tests
frontend/     Angular app
docs/         Domain model, API and event contracts, ADRs, scope, report
docker-compose.yml   Postgres + Kafka for local development
AI_JOURNAL.md        How AI was used: asked, accepted, challenged, overrode
```
