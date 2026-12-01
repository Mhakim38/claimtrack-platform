# Events (Kafka)

## Topic

| Topic | Key | Partitions | Producer | Consumers |
|---|---|---|---|---|
| `claims.events` | `claimId` | 3 | Api (through the outbox) | Worker (`claimtrack-worker` group) |

Keying by `claimId` keeps every event for one claim on one partition, so consumers see a claim's events **in order**.

## Envelope

Every message value is JSON:

```json
{
  "eventId": "guid",
  "eventType": "ClaimSubmitted",
  "occurredAt": "2026-12-01T10:00:00Z",
  "claimId": "guid",
  "claimNumber": "CLM-MY-2026-000123",
  "claimantId": "guid",
  "sequence": 3,
  "data": { }
}
```

`sequence` is the claim's version after the change. Consumers can use it to spot gaps or stale events.

## Event types

| eventType | `data` |
|---|---|
| `ClaimSubmitted` | `{ market, type, currency, estimatedLoss }` |
| `ClaimAssigned` | `{ officerId }` |
| `ReserveSet` | `{ amount, currency }` |
| `InformationRequested` | `{ requestId, question }` |
| `InformationProvided` | `{ requestId }` |
| `ClaimApproved` | `{ amount, currency }` |
| `ClaimSettled` | `{ amount, currency }` |
| `ClaimRejected` | `{ reason }` |

## Delivery guarantees

- **Transactional outbox:** the Api writes the event to an `outbox_messages` table in the **same database
  transaction** as the claim change. A background publisher sends unsent rows to Kafka and marks them sent.
  This avoids "the DB saved but Kafka publish failed" (or the reverse).
- The publisher sends rows in `occurredAt` order and **stops the batch at the first failure**, so a later
  event of a claim is never published ahead of an earlier one.
- Because that order is global, a row that **permanently** fails to publish blocks **all claims'** events behind it.
  Next step: block only the affected claim, then add an attempt limit and a dead-letter topic.
- That gives **at-least-once** delivery. The Worker is **idempotent**: it records each processed `eventId`
  and skips duplicates.
- The Worker commits Kafka offsets only **after** it has handled the message.

## Trust and production hardening

The local broker is unauthenticated (plaintext, published on `127.0.0.1` only) and the Worker trusts the
`claimantId` in each message. In production: SASL or mTLS on the broker, a topic ACL so that only the Api can
produce to `claims.events`, and optionally a Worker check that `claimId` belongs to `claimantId`.
