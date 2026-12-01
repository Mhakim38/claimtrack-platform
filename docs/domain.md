# Domain model

## Entities

| Entity | Purpose | Key fields |
|---|---|---|
| **User** | Someone who signs in | `id`, `name`, `role` (`Claimant` \| `Officer` \| `Manager`), `market` |
| **Policy** | What a claim is made against (seeded, read-only here) | `id`, `policyNumber`, `holderId` → User, `product` (`Motor` \| `Property`), `market`, `currency`, `sumInsured` |
| **Claim** | The aggregate root. All state changes go through it | `id`, `claimNumber`, `policyId`, `claimantId`, `assignedOfficerId?`, `type`, `market`, `currency`, `incidentDate`, `incidentLocation`, `description`, `estimatedLoss`, `reserveAmount`, `approvedAmount?`, `settledAmount?`, `rejectionReason?`, `status`, `submittedAt`, `updatedAt`, `version` (concurrency token) |
| **ClaimEvent** | Append-only audit trail (who did what, when) | `id`, `claimId`, `type`, `actorId`, `occurredAt`, `detail` |
| **InformationRequest** | Officer asks, claimant answers | `id`, `claimId`, `question`, `askedBy`, `askedAt`, `response?`, `respondedAt?`, `status` (`Open` \| `Answered`) |
| **Notification** _(owned by Worker)_ | Messages to claimants, built from events | `id`, `userId`, `claimId`, `message`, `createdAt`, `read` |

`market` and `currency` are copied from the Policy onto the Claim when it is submitted. A claim keeps them even if the policy changes later.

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
| UnderReview | `setReserve` | UnderReview | Assigned officer | amount ≥ 0 |
| UnderReview | `requestInformation` | AwaitingInformation | Assigned officer | non-empty question; only one open request at a time |
| AwaitingInformation | `provideInformation` | UnderReview | Owning claimant | answers the open request |
| UnderReview | `approve` | Approved | Assigned officer | 0 < amount ≤ policy sum insured |
| Approved | `settle` | Settled | Assigned officer | settled amount = approved amount (the payment itself is out of scope) |
| Submitted / UnderReview / AwaitingInformation | `reject` | Rejected | Assigned officer (or any officer while Submitted) | reason required |

Settled and Rejected are **terminal**. Any other transition throws a domain error, which the API turns into **409 Conflict**.

## Liability exposure

**Outstanding liability** of an open claim:

| Status | Outstanding amount |
|---|---|
| Submitted | `estimatedLoss` (provisional, since no officer has looked at it yet) |
| UnderReview / AwaitingInformation | `reserveAmount` (starts at `estimatedLoss` until an officer sets a reserve) |
| Approved | `approvedAmount` (agreed but not yet paid) |
| Settled / Rejected | 0 |

Exposure is reported **per currency** (and broken down by market and claim type). No FX conversion is done,
because inventing exchange rates would produce a misleading total.
