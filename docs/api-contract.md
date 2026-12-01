# API contract (v1)

The backend owns the contract. The running API publishes an OpenAPI document at `/openapi/v1.json`,
and the Angular client's TypeScript interfaces are written to match it. This page is the human-readable version agreed before the build started.

Base path: `/api/v1`. JSON throughout. Errors use RFC 7807 `application/problem+json`.

## Identity (development only)

There is no real identity provider in scope. The caller identifies itself with the header **`X-User-Id: <guid>`**,
using one of the seeded users. The frontend has a "sign in as…" picker.
**This is a deliberate scope cut, not a security design.** See `docs/scope.md`. The Api refuses to start in any
environment other than Development while this identity is in place.

## Errors

Every error is `application/problem+json`. One table for the whole API.

Order of checks: identity (401) and the endpoint's role policy (403) first, then the **request shape**
(unreadable request → 400, a required field missing → 422), then the claim (404), then the domain rules in the order
role → status → assigned officer → values. So a claimant sending `{}` to `/approve` gets 403, while a manager
(who passes the staff policy) gets 422 for the missing amount before the domain's "officers only" 403.

| Status | When |
|---|---|
| 400 | The request can't be read: malformed JSON, a value of the wrong type (`"amount": "abc"`, `pageSize=abc`, an invalid date), or a missing body |
| 401 | `X-User-Id` missing, not a GUID, or not a known user |
| 403 | Wrong role for the endpoint (e.g. a claimant calling an officer action, a manager trying to act), or an officer who isn't the claim's assigned officer |
| 404 | The claim doesn't exist, **or it belongs to another claimant**. This applies to reads AND writes, so ids can't be probed |
| 409 | The action isn't allowed in the claim's current status (incl. a second open information request), the assign race (another officer got there first), or a stale `If-Match` / concurrent save |
| 422 | Bad values: missing fields, amounts out of range (reserve < 0, approve ≤ 0 or > sum insured), empty question/reason/response, incident date in the future or outside cover, unknown policy, bad query filters. The body has an `errors` map: `{ "field": ["message"] }` |

## Endpoints

### Shared
| Method | Path | Who | Notes |
|---|---|---|---|
| GET | `/users` | anyone | Seeded users for the dev sign-in picker (no auth header needed) |
| GET | `/me` | any signed-in user | Current user |
| GET | `/claims/{id}` | owner claimant, any officer/manager | Detail with history (ClaimEvents) and information requests |

### Claimant
| Method | Path | Body | Result |
|---|---|---|---|
| GET | `/policies` | – | The caller's policies |
| POST | `/claims` | `{ policyId, incidentDate, incidentLocation, description, estimatedLoss }` | **201** `{ id, claimNumber, status }` |
| GET | `/claims` | – | The caller's own claims |
| POST | `/claims/{id}/information-requests/{requestId}/response` | `{ response }` | 200 claim |
| GET | `/notifications` | – | The caller's notifications (written by the Worker from Kafka events) |

### Officer / Manager
Managers can call the reads and dashboards. The actions are for officers only (managers get 403).

| Method | Path | Body | Result |
|---|---|---|---|
| GET | `/claims?status=&assigned=me\|unassigned\|any&market=&type=` | – | Work queue (paged: `page`, `pageSize`) |
| POST | `/claims/{id}/assign` | – | Assigns to the caller |
| PUT | `/claims/{id}/reserve` | `{ amount }` | |
| POST | `/claims/{id}/information-requests` | `{ question }` | |
| POST | `/claims/{id}/approve` | `{ amount }` | |
| POST | `/claims/{id}/settle` | – | |
| POST | `/claims/{id}/reject` | `{ reason }` | |
| GET | `/dashboard/workload` | – | Per officer: open claims by status, oldest open claim age, settled and rejected in the last 30 days |
| GET | `/dashboard/exposure` | – | Outstanding liability per currency, broken down by market and type, plus open-claim counts |

All state-changing claim endpoints take an optional `If-Match: <version>` header (`3` or `"3"`). When it's sent
and the claim has changed since that version, the API returns 409, so two officers can't silently overwrite each other.
Without it, the database still checks the version on save (optimistic concurrency), so of two officers assigning
the same claim at once, one gets 409. `GET /claims/{id}` and every action return the claim detail with an
`ETag: "<version>"` header and a `version` field.

## Response shapes

Enums are JSON strings (`"UnderReview"`, `"MY"`, `"Motor"`). Money is a JSON number in the claim's currency.

| Endpoint | Shape |
|---|---|
| `GET /users`, `GET /me` | `{ id, name, role, market }` |
| `GET /policies` | `[{ id, policyNumber, product, market, currency, sumInsured, inceptionDate, expiryDate }]` |
| `POST /claims` | `{ id, claimNumber, status }` + `Location` header |
| `GET /claims` | `{ items, page, pageSize, totalCount }`, newest first. Defaults `page=1`, `pageSize=20` (max 100). Item: `{ id, claimNumber, status, type, market, currency, incidentDate, estimatedLoss, submittedAt, claimantName, assignedOfficerName }`. Claimants get only their own claims, and the staff filters (`assigned`) don't apply to them |
| `GET /claims/{id}` and every action | Claim detail: all claim fields, plus `version`, `policyNumber`, `product`, `sumInsured`, `claimantName`, `assignedOfficerId`, `assignedOfficerName`, `informationRequests[] { id, question, askedAt, response, respondedAt, status }`, `history[] { type, occurredAt, detail, actorName }` (`type` is a `ClaimEventTypes` name). **For claimants, `reserveAmount` is null and `ReserveSet` history is left out** |
| `GET /dashboard/workload` | `{ unassigned, oldestUnassignedDays, officers[] { officerId, officerName, underReview, awaitingInformation, approved, openTotal, oldestOpenDays, settledLast30Days, rejectedLast30Days } }` |
| `GET /dashboard/exposure` | `[{ currency, outstanding, openCount, byMarket[] { market, outstanding, openCount }, byType[] { type, outstanding, openCount } }]` |

Claim numbers look like `CLM-<MARKET>-<YYYY>-<6 digits>`, e.g. `CLM-MY-2026-000123`.
