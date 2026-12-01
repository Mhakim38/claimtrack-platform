# ClaimTrack frontend

Angular 21 (standalone components, signals, plain CSS, no component library, no SSR).

## Run

The API must be running on `http://localhost:5080` (see the root README). Then:

```bash
npm install
npm start          # http://localhost:4200, /api is proxied to the API (proxy.conf.json)
```

Sign in by picking a seeded user. This is a development-only identity: the app sends `X-User-Id`
on every API call (`src/app/core/user-id.interceptor.ts`). The choice is kept in `sessionStorage`,
so a claimant tab and an officer tab can run side by side in one browser.

## Build and test

```bash
npm run build      # production build in dist/, works offline (fonts fall back to system fonts)
npm test -- --watch=false
```

## Where things are

| Folder | What |
|---|---|
| `src/app/core` | API models (hand-written to mirror `/openapi/v1.json`), API service, session, interceptor, role guard, polling, formatting |
| `src/app/shared` | App shell, status badge, banner, loading/error/empty state, timeline, pager, refresh stamp, pipes |
| `src/app/claimant` | My claims, report an incident, claim detail (answer a question, decision, progress), notifications |
| `src/app/staff` | Work queue, claim assessment (action panel), dashboard |

Screens poll the API (10s for claims and notifications, 30s for the dashboard) and pause while the tab is
hidden. Claim detail also pauses while the user is typing in an action form; officer actions send
`If-Match: <version>`, and a 409 reloads the claim and explains what happened.
