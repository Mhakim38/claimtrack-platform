# ClaimTrack — Claims Platform (Take-Home Assessment)

A claims platform for motor and property claims across six APAC markets.
**Claimants** report incidents, track their claims, answer information requests and receive decisions.
**Claims staff** pick up claims, assess them, move them to settlement or rejection, and see workload and liability exposure.

> Status: work in progress. Built in a time-boxed sprint (target 2–3 h, hard cap 5 h).
> Built for local use only, with no public hosting. All names, data and branding are fictional.

## Stack

| Layer | Choice |
|---|---|
| Frontend | Angular (standalone components) |
| Backend | .NET 10 (C#), ASP.NET Core minimal APIs, EF Core |
| Messaging | Apache Kafka (KRaft) |
| Database | PostgreSQL |
| Tests | xUnit |

## Repository layout

```
backend/    .NET solution (Domain, Contracts, Api, Worker + tests)
frontend/   Angular app (claimant + staff views)
docs/       Architecture notes, ADRs, API contract
AI_JOURNAL.md   Running log of how AI was directed, challenged and overridden
```

## Running locally

_Coming soon: written once the services exist._

## Decisions and trade-offs

See [`docs/adr/`](docs/adr/). What was deliberately left out, and why, is listed in [`docs/scope.md`](docs/scope.md).
