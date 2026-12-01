# API contract (v1)

The backend owns the contract. The running API publishes an OpenAPI document at `/openapi/v1.json`,
and the Angular client's TypeScript interfaces are written to match it. This page is the human-readable version agreed before the build started.

Base path: `/api/v1`. JSON throughout. Errors use RFC 7807 `application/problem+json`.

## Identity (development only)

There is no real identity provider in scope. The caller identifies itself with the header **`X-User-Id: <guid>`**,
using one of the seeded users. The frontend has a "sign in as…" picker.
**This is a deliberate scope cut, not a security design.** See `docs/scope.md`.

| Status | When |
|---|---|
| 401 | header missing or unknown user |
| 403 | wrong role, or a claimant touching someone else's claim |
| 404 | claim does not exist (also returned to a claimant who asks for someone else's claim, so ids can't be probed) |
| 409 | invalid lifecycle transition, or a concurrency conflict |
| 422 | validation failure |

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
| Method | Path | Body | Result |
|---|---|---|---|
| GET | `/claims?status=&assigned=me\|unassigned\|any&market=&type=` | – | Work queue (paged: `page`, `pageSize`) |
| POST | `/claims/{id}/assign` | – | Assigns to the caller |
| PUT | `/claims/{id}/reserve` | `{ amount }` | |
| POST | `/claims/{id}/information-requests` | `{ question }` | |
| POST | `/claims/{id}/approve` | `{ amount }` | |
| POST | `/claims/{id}/settle` | – | |
| POST | `/claims/{id}/reject` | `{ reason }` | |
| GET | `/dashboard/workload` | – | Per officer: open claims by status, oldest open claim age, settled/rejected in the last 30 days |
| GET | `/dashboard/exposure` | – | Outstanding liability per currency, broken down by market and type, plus open-claim counts |

All state-changing claim endpoints take an optional `If-Match: <version>` header. When it's sent and the
claim has changed since that version, the API returns 409, so two officers can't silently overwrite each other.

Claim numbers look like `CLM-<MARKET>-<YYYY>-<6 digits>`, e.g. `CLM-MY-2026-000123`.
