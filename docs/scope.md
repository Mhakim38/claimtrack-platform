# Scope — what's in, what's out, and why

The brief says to prioritise ruthlessly. These are the calls made.

## In (priority order)
1. Claim lifecycle as a tested domain model (the core business rules)
2. REST API for claimants and officers, with ownership/role checks and concurrency protection
3. Domain events through a transactional outbox to Kafka, consumed by a notification worker
4. Workload and liability exposure dashboards (per currency)
5. Angular app: claimant (submit, track, answer requests, see decisions) and staff (queue, assess, decide, dashboards)

## Out (deliberately)
| Left out | Why | What production would need |
|---|---|---|
| Real authentication | Large and not what's being assessed. A dev `X-User-Id` header with seeded users stands in | OIDC (e.g. Entra ID / Keycloak), JWT bearer, role claims |
| Document/photo uploads | Storage plus scanning is a project on its own | Object storage, virus scanning, presigned URLs |
| Real payments | Settlement records the decision only | Integration with a finance/payment system via events |
| Fraud checks, coverage rules engine | Domain-heavy | Rules engine fed by `ClaimSubmitted` |
| Email/SMS delivery | The Worker writes notifications to a table and logs them | Delivery provider behind the same consumer |
| FX conversion for exposure | Made-up rates would mislead | Rates service, reporting currency |
| Multi-language UI | Time | i18n |
| Excess/deductible, partial payments, reopening a settled claim | Domain depth beyond the time box. Approval is capped at the sum insured only | Product rules per policy, payment schedule, reopen workflow |
| Reassigning claims between officers | Managers are view-only in v1 | Manager "reassign" action with an audit event |
| Dead-letter topic for unprocessable Kafka messages | The Worker logs and skips them | `claims.events.dlq` + alerting + replay tooling |
