# ADR-002: What uses REST and what uses Kafka

**Status:** Accepted · 1 Dec 2026

## Decision

| Interaction | Transport | Reason |
|---|---|---|
| Claimant submits a claim | REST (sync) | The claimant needs an immediate answer: validation errors or the claim number |
| Officer actions (assign, reserve, approve, reject…) | REST (sync) | They need immediate validation, and a 409 when the lifecycle or a concurrent edit forbids the action |
| All reads (claims, queues, dashboards) | REST (sync) | Query/response |
| Claim state changed → notify the claimant, and any future downstream system | **Kafka** (async) | The caller shouldn't wait for, or fail because of, side effects. Consumers can be added without changing the Api |
| Frontend learning about status changes | REST **polling** | Simple and reliable. Server-Sent Events/WebSockets are the next step if latency matters |

## Rule of thumb
**Commands that need an answer go over REST. Facts that something happened go over Kafka.**

## Reliability
Events are published through a transactional outbox (see `docs/events.md`), so a claim change and its
event can never disagree.
