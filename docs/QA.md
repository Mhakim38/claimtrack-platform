# End-to-end QA

The whole stack (Angular app, API, Worker, Postgres, Kafka) was run locally from fresh volumes and driven in real Chrome
through Playwright: staff at 1280 px, claimant at 390 px with phone emulation (360 and 800 px checked too).

**Result: 30 of 30 flows passed.** The one major issue found, IDR amounts rounded on screen, was fixed in PR #7 and re-checked.
A minor one, a same-instant double click submitting twice, was fixed in PR #8.

| ID | Flow | Result |
|---|---|---|
| S01 | Sign-in picker; signed-out deep link goes to sign-in | PASS |
| S02 | Seed events become notifications on a fresh stack | PASS |
| S03 | Manager dashboard baseline | PASS |
| S04-S05 | Empty submit, future date, 3 decimals, "4,500" refused | PASS |
| S06 | Expired policy: field error under the date, focus, input kept | PASS |
| S07-S08 | Claimant submits (quick double click creates one); backlog and liability move | PASS |
| S09-S10 | Officer assigns, sets reserve (over cover and negative refused); dashboard moves | PASS |
| S11-S12 | Request info and answer; both open pages update by polling | PASS |
| S13-S14 | Approve with confirm and focus, settle; open dashboard updates within its 30 s poll | PASS |
| S15 | Claimant sees the decision and 6 notifications, one per notified event (Kafka) | PASS |
| S16 | Claimant never gets the reserve (screen and 23 API responses) | PASS |
| S17 | Claimant cannot open staff pages or another claimant's claim | PASS |
| S18-S19 | 409 in two tabs: refused, explained, typed text kept or shown | PASS |
| S20 | Assign race from the queue; non-assigned officer has no actions | PASS |
| S21 | Reject with reason; claimant sees it and is notified | PASS |
| S22 | Manager view-only | PASS |
| S23-S24 | Queue filters in the URL, reload, Back, empty state; bad URL shows an error with a way out | PASS |
| S25-S26 | HTML-like and very long text is inert; no horizontal page scroll | PASS |
| S27 | Kafka stopped: submit, officer actions, dashboard still work; no new notifications | PASS |
| S28 | Kafka restarted: 3 held notifications arrive, once each, first after about 10 s | PASS |
| S29-S30 | Session survives reload, Switch user, no page errors | PASS |

## Known minor issues (not fixed in the time box)
- A hand-edited queue URL with an unknown filter value shows a generic validation message ("Clear filters" recovers).
- At phone width the dashboard's "By type" table can break "Property"/"Motor" mid-word. Staff screens are desktop-first.
- If the API is started before the Worker has ever run, `GET /notifications` returns 500 until the Worker creates its tables.
  The README's start order (Worker first) avoids this.

Not covered: a real phone, a full screen-reader pass, browsers other than Chrome.
