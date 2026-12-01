# Domain model

## Entities

| Entity | Purpose | Key fields |
|---|---|---|
| **User** | Someone who signs in | `id`, `name`, `role` (`Claimant` \| `Officer` \| `Manager`), `market` |
| **Policy** | What a claim is made against (seeded, read-only here) | `id`, `policyNumber`, `holderId` → User, `product` (`Motor` \| `Property`), `market`, `currency`, `sumInsured`, `inceptionDate`, `expiryDate` (cover period, both inclusive) |
| **Claim** | The aggregate root. All state changes go through it | `id`, `claimNumber`, `policyId`, `claimantId`, `assignedOfficerId?`, `type`, `market`, `currency`, `incidentDate`, `incidentLocation`, `description`, `estimatedLoss`, `reserveAmount`, `approvedAmount?`, `settledAmount?`, `rejectionReason?`, `status`, `submittedAt`, `updatedAt`, `version` (concurrency token) |
| **ClaimEvent** | Append-only audit trail (who did what, when) | `id`, `claimId`, `type`, `actorId`, `occurredAt`, `detail` |
| **InformationRequest** | Officer asks, claimant answers | `id`, `claimId`, `question`, `askedBy`, `askedAt`, `response?`, `respondedAt?`, `status` (`Open` \| `Answered`) |
| **Notification** _(owned by Worker)_ | Messages to claimants, built from events | `id`, `userId`, `claimId`, `message`, `createdAt`, `read` |

`market`, `currency` and `sumInsured` are copied from the Policy onto the Claim when it is submitted. A claim keeps them even if the policy changes later.
A claim's `type` is always its policy's `product` (a Motor policy gives a Motor claim).

State is stored; ClaimEvent is an audit log written in the same transaction, not an event store.
Every change also writes an outbox row in that same transaction (see `docs/events.md`).

## Markets (fictional data, six markets)

| Market | Currency |
|---|---|
| SG | SGD |
| MY | MYR |
| HK | HKD |
| TH | THB |
| ID | IDR |
| PH | PHP |

## Claim lifecycle

```
Submitted ──assign──▶ UnderReview ──approve──▶ Approved ──settle──▶ Settled
                        │      ▲
          request info  │      │  claimant responds
                        ▼      │
                   AwaitingInformation

reject: allowed from Submitted, UnderReview or AwaitingInformation ──▶ Rejected
```

| From | Action | To | Who | Rules |
|---|---|---|---|---|
| Submitted | `assign` | UnderReview | Officer (to self) | Fails with 409 if another officer has already assigned it |
| UnderReview / AwaitingInformation | `setReserve` | (unchanged) | Assigned officer | 0 ≤ amount ≤ sum insured. Allowed while awaiting information because reserves get revised as information arrives |
| UnderReview | `requestInformation` | AwaitingInformation | Assigned officer | non-empty question; only one open request at a time |
| AwaitingInformation | `provideInformation` | UnderReview | Owning claimant | answers the open request |
| UnderReview | `approve` | Approved | Assigned officer | 0 < amount ≤ policy sum insured |
| Approved | `settle` | Settled | Assigned officer | settled amount = approved amount (the payment itself is out of scope) |
| Submitted / UnderReview / AwaitingInformation | `reject` | Rejected | Assigned officer (or any officer while Submitted) | reason required. Rejecting an unassigned claim assigns it to the rejecting officer, so workload counts it |

Settled and Rejected are **terminal**. Any action in a status that doesn't allow it is refused with **409 Conflict**.
The wrong user gets **403** and bad values get **422**. The full mapping is the error table in `docs/api-contract.md`.

### Submitting a claim

| Rule | Result if broken |
|---|---|
| Caller is a claimant and holds the policy | 403 / 422 (`policyId`) |
| `estimatedLoss` > 0 (it may exceed the sum insured: it's the claimant's view, kept as entered) | 422 |
| `incidentDate` no later than UTC today + 1 day (claimants in UTC+7/+8 can be a day ahead of UTC) | 422 |
| `incidentDate` inside the policy's cover period | 422 |
| `incidentLocation` and `description` present, at most 2000 characters | 422 |

### Who can act, and who can see what
- **Officers** do every staff action. **Managers are view-only** (queue, claim detail, dashboards). This is
  decided in one place, `Claim.CanActOnClaims`, so letting managers act is a one-line change.
- **Claimants** see only their own claims. Anyone else's claim is a 404, so ids can't be probed. Claimants
  never see the reserve figure or `ReserveSet` history, because the reserve is the insurer's internal estimate.
- **Officers and managers** see claims from all six markets and narrow them with the `market` filter.
  This is decided in one place, `ClaimVisibility.VisibleTo`.

## Liability exposure

**Outstanding liability** of an open claim:

| Status | Outstanding amount |
|---|---|
| Submitted | `min(estimatedLoss, sumInsured)` (provisional, since no officer has looked at it yet) |
| UnderReview / AwaitingInformation | `reserveAmount` (starts at `min(estimatedLoss, sumInsured)` until an officer sets a reserve) |
| Approved | `approvedAmount` (agreed but not yet paid) |
| Settled / Rejected | 0 |

Outstanding liability is never more than the sum insured: it's the most the insurer can actually pay.

### Money
- Every amount has **at most 2 decimal places**, in every currency (IDR included, for one simple rule). Finer values
  are refused with 422, not rounded, so the response, the stored claim, the audit text and the Kafka event always agree.
- Every amount is at most **999,999,999,999.99** (422 above that). The database column is `numeric(18,2)`, so nothing can overflow it.
- The reserve and the approved amount are capped at the claim's sum insured. The estimated loss is not.

Exposure is reported **per currency** (and broken down by market and claim type). No FX conversion is done,
because inventing exchange rates would produce a misleading total.
