# Milestone 3 – Quality attribute evidence

All automated results below come from `dotnet test` (57/57 tests passing) on Yahia's laptop on
**November 30, 2026** (.NET SDK 10.0.403). Each quality test writes its raw output to
`FindIt.Tests/TestResults/evidence/`. Re-run with:

```bash
dotnet test --filter "FullyQualifiedName~Quality"
```

| Scenario | Owner | Response measure (M1) | Measured | Result |
|---|---|---|---|---|
| QAS1 Unauthorized approval | Yahia | 100% of ≥ 20 unauthorized requests rejected, 0 changes, every attempt logged | 39/39 rejected, 0 changes, 39/39 logged | **Met** |
| QAS2 Privacy | Seif | 0 private fields in student responses, 0 search hits from private text | 34 responses × 16 secrets: 0 leaks; 7 private-word searches: 0 hits | **Met** |
| QAS3 Search under load | Seif | p95 < 2 s (10,000 reports) and < 3 s (50,000), errors < 1% | *to be measured – see section 3* | **Open** |
| QAS4 Consistency under faults | Ramy | 0 inconsistent records in ≥ 100 injected failures, 0 lost reports | 150 failures (50 per point): 0 inconsistent, 0 lost | **Met** |
| QAS5 Email service down | Ramy | 100% decisions saved, email ≤ 1 h after recovery, no duplicates | 25/25 saved, 25/25 delivered 4.0 min after recovery, 0 duplicates | **Met** |
| QAS7 Category change | Yahia | < 5 min, 0 code changes, 0 redeployments | 35 ms server time, 0 code changes, old reports searchable | **Met** |

---

## 1. QAS1 – Unauthorized claim approval (security)

**Method.** `Qas1AuthorizationTests` starts the whole application in memory (real HTTP pipeline,
authorization, antiforgery). Signed-in users of the wrong role send **direct HTTP requests** – bypassing
the user interface and carrying a valid antiforgery token, so the role is the only reason to refuse – to
**every** security-only and admin-only endpoint: the student to all 18, security to the 10 admin endpoints,
the admin to the 8 security endpoints, plus 3 anonymous POSTs. Before and after, a snapshot of claims,
items, categories, user roles, private details and outbox is compared, and the security log is counted.

**Results.** 39 requests: **39 rejected** (36 × 403, 3 × 401), **0 changes**, **39 security-log entries**
(user, method, path, role, IP, time). Duration 136 ms.

**Interpretation.** The response measure is met. The first run found a defect – anonymous POSTs got 400
instead of 401 because the re-executed status page itself demanded an antiforgery token; the request was
still refused and logged, and the fix (`[IgnoreAntiforgeryToken]` on the status page) is in the code. This
shows the value of testing the real pipeline. Tactics: default deny (fallback policy), role policies, second
check in `ClaimService`, `AuthorizationFilter` logging (ADR-002, ADR-010).

## 2. QAS2 – Private details never reach students (privacy)

**Method.** `Qas2PrivacyTests` signs in as a student and requests every page a student can reach: dashboard,
search (several variants), every item page, every claim form, own reports, own claims, and searches for
seven words that exist only in private details (e.g. "Hyundai", "Eiffel", "7QX"). Every response is
searched for all 16 private sentences in the database (contents and marks of every item) and for every
claim text written by another student.

**Results.** 34 responses checked: **0 private fields or foreign claims found**; 7 private-word searches:
**0 results**; the student opening the security item view gets 403.

**Interpretation.** Met. The guarantee comes from structure, not from care in each page: private data is in
its own table, only `ReportService` reads it (enforced by an architecture test), public view models have no
private property, and `SearchService` reads only `Item` and `Category` (ADR-005). Residual risk: users can
still put private information into public fields or photos (M4 risk RK6).

## 3. QAS3 – Search under load (performance) – to be completed by Seif

**Method.** Data generator `dotnet run -- --seed-load 10000` (then `--seed-load 40000` to reach 50,000)
and the k6 script `tests/load/search-load.js`: 50 virtual users share 2,000 search requests (keyword,
category, location, date and paging combinations), signed in as a student. Measures:
`http_req_duration{name:search}` p95 and `http_req_failed{name:search}`.

| Reports | p95 (ms) | Errors | Target | Result |
|---|---|---|---|---|
| 10,000 | _fill in_ | _fill in_ | p95 < 2,000 ms, errors < 1% | _fill in_ |
| 50,000 | _fill in_ | _fill in_ | p95 < 3,000 ms, errors < 1% | _fill in_ |

Machine: _fill in (CPU, RAM, SQL Server edition)_. **Interpretation:** _fill in_.

## 4. QAS4 – Failure during a claim decision (reliability)

**Method.** `Qas4FaultInjectionTests` runs on a real relational database (SQLite in memory, ADR-008) so
transactions behave as on SQL Server. 150 runs: 120 claim decisions (approve or reject) and 30 returns.
Each run injects one failure at one of the three points of M2 Flow A: **A** before `SaveChanges` (the
outbox write throws), **B** during the transaction (an EF Core command interceptor makes one random SQL
command fail – UPDATE Claims, UPDATE Items, INSERT AuditLogEntries or INSERT OutboxEvents – like a lost
connection), **C** after COMMIT (a transaction interceptor throws after the commit, like a crash before the
answer). After each run a fresh `DbContext` checks that claim status, item status, history entry and outbox
event agree; then the officer's repeat is executed and checked again.

**Results.** 150 failures injected (50 per point): **0 inconsistent records**, **0 lost reports** of 150.
Repeats after A and B succeeded normally; repeats after C were refused with 409 and created nothing twice.

**Interpretation.** Met. One `SaveChanges` per decision (ADR-006) makes the four writes atomic; the state
rule makes the repeat safe. Not covered: two officers deciding the same claim at the same instant (no
concurrency token) – recorded as M4 risk RK3.

## 5. QAS5 – Email service down (availability)

**Method.** `Qas5EmailOutageTests` uses the real `NotificationWorker` with a fake sender and a manual clock.
The email service is switched to "outage", 25 claims are decided, the worker runs once per simulated minute
for 30 minutes, then the service recovers and the worker runs every 30 simulated seconds.

**Results.** **25/25 decisions saved (100%)**, no error to the officer; 255 failed send attempts with
back-off during the outage; after recovery **25/25 emails delivered, the last one 4.0 minutes** after
recovery (target 60); 25 distinct message ids; **0 repeated sends** after a success. Extra tests: a
permanent rejection is marked Failed and logged; after the attempt limit an event is marked Failed;
the retry delay never exceeds 5 minutes; the email contains public fields only.

**Interpretation.** Met. The transactional outbox (ADR-004) separates the decision from the email; the
5-minute cap on the back-off (ADR-011) bounds the delay after recovery. Delivery is at-least-once (risk R4).
Live demo: Admin → System health → Simulate email outage, or `docker compose stop smtp`.

## 6. QAS7 – Category added and disabled (modifiability)

**Method.** `Qas7CategoryChangeTests`: the admin adds "Sports equipment" and disables "Keys" through the
running application; then the student's report form, the search filters and a search by the disabled
category are checked. Timed human exercise: see below.

**Results.** Both admin requests 303 (success), **35 ms** server time, **0 code changes, 0 redeployments**;
the new category appears in the form and filters; the disabled one is gone from the form; its 2 existing
reports are still found by search.

**Timed human exercise** (stopwatch, admin + student pages): _fill in – target under 5 minutes_.

**Interpretation.** Met: categories are data managed by `CategoryService` (QAS7), never deleted, only disabled.
