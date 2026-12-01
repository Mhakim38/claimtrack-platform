# ADR-001: Service boundaries — modular monolith + one event consumer

**Status:** Accepted · 1 Dec 2026

## Context
The platform has one core aggregate, the Claim, plus several things that react to its changes
(claimant notifications, and later email/SMS, analytics, finance). The build window is a few hours.

## Decision
Two deployable services:

1. **ClaimTrack.Api**: owns claims, policies, users, the lifecycle rules and the dashboard queries. It's a
   modular monolith: Domain, Contracts and Api are separate projects, so the rules stay testable without HTTP or a DB.
2. **ClaimTrack.Worker**: consumes `claims.events` from Kafka and produces claimant notifications.

## Why not more services?
Every claim state change must be consistent: one owner, one transaction. Splitting "intake",
"assessment" and "settlement" into separate services would add distributed consistency problems
(sagas, partial failure) and wouldn't buy anything at this scale or in this time box.

## Why not just one?
Notifications (and anything else downstream) shouldn't slow down or fail a claim action.
Making them event-driven decouples them, and it shows the seam where future consumers
(email/SMS, finance, analytics) would plug in without changing the Api.

## Consequences
- Api and Worker share one Postgres instance, but each owns **its own schema** (`claims`, `notifications`).
  Neither writes to the other's schema. In production they would be separate databases.
- **Shortcut:** the Api has **read-only** access to the Worker's `notifications` table so it can serve
  `GET /notifications`. In production the notification service would own that endpoint (or the data would
  reach the Api through its own projection), and the two services wouldn't share a database.
- The dashboards query the claims schema directly, so exposure figures are always consistent.
  A Kafka-fed read model is the scale-out path, but not needed now.
