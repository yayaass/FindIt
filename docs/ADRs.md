# Architecture Decision Records – changes in Milestone 3

Template: Appendix A of the course document (Nygard format). ADR-001 to ADR-006 from M2 are now
**Accepted** (confirmed at the team meeting) and implemented. The records below are the design changes
made while building the prototype.

| ADR | Title | Status | Relation to M2 | Owner |
|---|---|---|---|---|
| ADR-001 | Layered (n-tier) architecture in modules | Accepted | implemented as designed | Yahia |
| ADR-002 | Roles checked on the server, in one central place | Accepted, refined by ADR-010 | | Yahia |
| ADR-003 | Web application and database deployed separately | Accepted | implemented with Docker Compose | Yahia |
| ADR-004 | Notifications behind an interface (outbox + worker) | Accepted, amended by ADR-011 | | Ramy |
| ADR-005 | Public and private item data kept separate | Accepted | | Seif |
| ADR-006 | One database transaction per claim decision | Accepted, extended by ADR-007 | | Ramy |
| ADR-007 | Approving a claim closes rival claims in the same transaction | Accepted | new | Ramy |
| ADR-008 | Database provider chosen by configuration; SQLite for automated tests | Accepted | new | Yahia |
| ADR-009 | Read-only System health page for administrators | Accepted | changes the access table of the M2 data view | Yahia |
| ADR-010 | AuthorizationFilter as an authorization-result handler, real 403 page, antiforgery everywhere | Accepted | refines ADR-002 | Yahia |
| ADR-011 | Retry values, message id header and smtp4dev as the email service in the demo | Accepted | amends ADR-004 (decides the open retry values) | Ramy |
| ADR-012 | Photo folder as a Docker volume; photo limits 5 MB and image types only | Accepted | closes open issue O-4 | Seif |

---

### ADR-007: Approving a claim closes the rival claims of the same item in the same transaction

| Field | Content |
|---|---|
| Status | Accepted (extends ADR-006) |
| Date and deciders | December 2, 2026 – Ramy Khalid, reviewed by Yahia Mohamed and Seif El Dein Hany Ibrahim |
| Context | Several students can claim the same found item (the demo phone has two claims). M2 Flow A changes only the decided claim. After an approval the other claims would stay Pending forever, the officer would have to reject them one by one, and an item could show "approved" while rival claims still look open (B3, QAS4). |
| Alternatives | **A.** Leave rival claims Pending; officer rejects them manually. + no extra code. − forgotten claims, students never get an answer, queue fills up. **B.** Reject rivals in a second request after the approval. + simple. − two transactions: a crash between them leaves inconsistent data (breaks ADR-006). **C.** Reject rivals inside the same `DecideAsync`, before the single `SaveChanges`. + one transaction; every claimant is emailed through the outbox. − `DecideAsync` does a little more work. |
| Decision | Option C. When a claim is approved, `ClaimService` sets every other Pending claim of the item to Rejected with a standard reason, writes a history entry and queues a ClaimDecided event for each, and then calls `SaveChanges` once. |
| Rationale | Keeps the "all or nothing" guarantee of ADR-006 for the whole item, and every student gets an answer (FR9, FR12). |
| Consequences | + Queue stays clean; item and claims always agree. − Larger transaction when an item has many claims (rare; small numbers). Tested by `Approving_one_claim_rejects_the_rival_claims_in_the_same_transaction`. |

### ADR-008: Database provider chosen by configuration; SQLite for the automated tests

| Field | Content |
|---|---|
| Status | Accepted |
| Date and deciders | November 30, 2026 – Yahia Mohamed, with Ramy and Seif |
| Context | The quality tests (QAS1, QAS2, QAS4, QAS5, QAS7) must run with one command on every laptop and in CI, without installing SQL Server. They need real transactions (the EF Core in-memory provider has none, so QAS4 could not be tested with it). ADR-003 requires SQL Server for the real deployment. |
| Alternatives | **A.** Tests against SQL Server only. + same engine. − every machine needs SQL Server; slow; tests share data. **B.** EF Core in-memory provider. + fast. − no transactions, no SQL; would make QAS4 evidence meaningless. **C.** Provider selected by the setting `Database:Provider` (SqlServer by default, Sqlite for tests), read when the DbContext is created. + real relational transactions in milliseconds; production unchanged. − two providers to keep compatible (small differences, e.g. case-sensitive text search in SQLite). |
| Decision | Option C. SQL Server stays the production and demo database (migrations). SQLite (in-memory) is used by the automated tests; its schema is built from the same EF Core model. |
| Rationale | Gives real all-or-nothing transactions for fault injection while keeping ADR-003 for the deployment. |
| Consequences | + `dotnet test` needs nothing installed. − QAS3 performance must still be measured on SQL Server (the load test does that). |

### ADR-009: Read-only "System health" page for administrators

| Field | Content |
|---|---|
| Status | Accepted (changes the M2 data-view access table: Administrator can now *read* AuditLogEntry and OutboxEvent) |
| Date and deciders | December 4, 2026 – Yahia Mohamed and Ramy Khalid |
| Context | M2 kept the security log and the outbox without any page (FR11 is Could). To demonstrate QAS1 (attempts are logged) and QAS5 (emails wait and are delivered later) the team needs to *see* them, and an operator must notice failed emails (ADR-004 says failures must be visible). |
| Alternatives | **A.** No page; inspect the database with SSMS. − not usable by an administrator; poor demo. **B.** Full FR11 history page for security and admin. − more work, out of M3 scope. **C.** One read-only admin page with outbox counts, latest events, security log and decision history, plus a switch that simulates an email outage when the setting `Email:AllowOutageSimulation` is true. |
| Decision | Option C (`AdminController.SystemPage`, `IOutboxMonitor`). Read-only, admin role only; no private details are shown. |
| Rationale | Makes the two reliability/security tactics observable with minimal code and no new data. |
| Consequences | + Live QAS5 demo without stopping containers. − The outage switch must be off in production (setting). FR11 remains future work. |

### ADR-010: AuthorizationFilter implemented as the authorization-result handler; real 403 page; antiforgery on every form

| Field | Content |
|---|---|
| Status | Accepted (refines ADR-002) |
| Date and deciders | November 29, 2026 – Yahia Mohamed |
| Context | ADR-002 asks for one central place that applies role checks and logs every refusal (QAS1). In ASP.NET Core with endpoint routing, authorization runs in middleware *before* MVC filters, so an MVC filter would not see every refusal. Cookie authentication by default answers a wrong role with a redirect (302), not the 403 of IF4/IF5. |
| Alternatives | **A.** MVC action filter. − runs too late, misses some refusals. **B.** Custom middleware that repeats the policy evaluation. − duplicates framework logic. **C.** Fallback policy (signed-in user required) + role policies on controllers + an `IAuthorizationMiddlewareResultHandler` named `AuthorizationFilter` that logs every 403 and every non-GET 401 before the default handler answers. |
| Decision | Option C. Wrong role → real 403 with a friendly status page; not signed in → login redirect for pages, 401 for posts. Every POST form carries an antiforgery token (global `AutoValidateAntiforgeryToken`). |
| Rationale | One place sees all refusals; default deny means a new endpoint is protected even if its author forgets an attribute (risk R3). |
| Consequences | + QAS1 test: 39 direct requests, all 403/401 and logged. − Status codes are shown through a re-executed page, so tests check codes, not redirects. |

### ADR-011: Retry policy, message id and the email service used in the demo

| Field | Content |
|---|---|
| Status | Accepted (amends ADR-004: decides the values left open in M2 "Items to confirm") |
| Date and deciders | December 3, 2026 – Ramy Khalid |
| Context | ADR-004 required a retry interval and limit chosen so QAS5 holds (delivery within 1 hour after recovery), a message id passed to the provider, and a way to test with a failing sender. |
| Alternatives | **A.** Fixed retry every minute. + simple. − hammers a provider that is down. **B.** Exponential back-off without a cap. − waits can exceed the 1-hour target. **C.** Exponential back-off 15 s, 30 s, 1 min, 2 min, 4 min, then every 5 min; Failed after 20 attempts (≈1.4 h) or on a permanent rejection. |
| Decision | Option C. The message id is sent as the SMTP `Message-ID` header on every attempt. The worker saves after each event (a crash can repeat at most one email, R4). Demo: smtp4dev container as the email service (`docker compose stop smtp` = outage); locally a `FakeEmailSender` that writes HTML files. |
| Rationale | The longest wait after recovery is 5 minutes, well inside the 1-hour target; the fake sender makes QAS5 testable. |
| Consequences | + QAS5 test: all emails delivered within 5 minutes after recovery, 0 repeated sends. − Delivery is still at-least-once in the rare crash case (R4 unchanged). |

### ADR-012: Photo folder as a Docker volume; size and type limits

| Field | Content |
|---|---|
| Status | Accepted (closes open issue O-4 of M2) |
| Date and deciders | December 3, 2026 – Seif El Dein Hany Ibrahim and Ramy Khalid |
| Context | O-4 asked where photos live (folder or database) and whether the host keeps files between restarts (T5). |
| Alternatives | **A.** Photos as BLOBs in SQL Server. − grows the database, slows backups. **B.** Folder on the web server, lost when a container is recreated. **C.** Folder behind `IPhotoStorage`, mapped to a named Docker volume; only the file name is stored in `Item.PhotoFileName`. |
| Decision | Option C. Limit 5 MB (`Storage:MaxPhotoMegabytes`), JPG/PNG/WEBP/GIF only; too large → 413, wrong type → 400; if saving fails the report is rolled back. Photos are served by `ReportController.Photo` to signed-in users only. |
| Consequences | + Photos survive restarts; storage can move to cloud storage by replacing `PhotoStorage` only. − Photos are public to signed-in users, so the form warns not to photograph IDs or cards. |
