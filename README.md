# FindIt – University Lost & Found System

**CSE4203 Principles of Software Architecture · FindIt Team · Milestone 3 (architectural prototype)**

FindIt is a web application for a university lost-and-found office. Students report lost or found items,
search all reports and claim their item. Campus security records the private proof of each found item
(contents, marks), reviews each claim next to that proof, approves or rejects it with a reason, and hands
the item over. The claimant gets an email when the claim is decided. Administrators manage accounts,
roles and categories.

| Member | ID | Area |
|---|---|---|
| Yahia Mohamed | 231006531 | Foundation and security (Identity, authorization, categories, admin, conformance) |
| Ramy Khalid | 231014165 | Claim workflow and notifications (transaction, outbox, worker, email) |
| Seif El Dein Hany Ibrahim | 231006373 | Reports, private details, search, claim status, evidence |

---

## 1. Run it (one command)

### Option A – Docker (recommended for the demo)

```bash
docker compose up --build
```

| What | Address |
|---|---|
| FindIt | http://localhost:8080 |
| Email inbox (smtp4dev, shows every email FindIt sends) | http://localhost:5001 |
| SQL Server (for SSMS) | `localhost,14333` · user `sa` · password `FindIt_Strong!Pass123` |

The first start takes a few minutes (images are downloaded, SQL Server starts, the database is created
and filled with demo data). Stop with `Ctrl+C`; reset everything with `docker compose down -v`.

### Option B – Visual Studio / `dotnet run` (local SQL Server Express)

1. Check the connection string `conString` in `appsettings.json` (default: `DESKTOP-M0NK3S0\SQLEXPRESS`).
2. Press **F5** in Visual Studio, or run `dotnet run` in this folder.
3. Open http://localhost:5030. The database is migrated and seeded automatically.

In this mode emails are written as HTML files to `App_Data/emails/` (fake sender).

## 2. Demo accounts

| Role | Email | Password |
|---|---|---|
| Student | `student@findit.test` | `Student@123` |
| Student (second claimant) | `omar@findit.test` | `Student@123` |
| Security staff | `security@findit.test` | `Security@123` |
| Administrator | `admin@findit.test` | `Admin@123` |

While demo data is on (`Seed:DemoData`), the login page has buttons for the three main roles that fill in the email and password; press **Sign in** to log in. With demo data off the buttons are hidden. New registrations are always students.

## 3. Architecture summary

* **Style:** layered (n-tier) modular monolith – ADR-001. Four closed layers (Presentation, Business,
  Persistence, Database) and six modules (Reports, Search, Claims, Notifications, Identity and
  Authorization, Categories).
* **Runnable parts:** web application (ASP.NET Core 10 MVC + background worker), SQL Server database,
  and the external email service (smtp4dev in Docker) – ADR-003.
* **Tactics implemented:**
  * Server-side role checks with default deny + a second check in the services + security log (ADR-002, QAS1)
  * Private data in its own table, read only by `ReportService`; public view models (ADR-005, QAS2)
  * One database transaction per claim decision (ADR-006, QAS4)
  * Transactional outbox + background worker with retry, back-off and message id (ADR-004, QAS5)
  * Indexes on category, location and date + pagination (ASR4, QAS3)
  * Categories stored as data (QAS7)

```
FindIt/
├── Presentation/          Controllers, view models, AuthorizationFilter (layer 1)
│   ├── Filters/           AuthorizationFilter, Policies, UserExtensions
│   ├── Home/ Reports/ Search/ Claims/ Security/ Admin/
├── Views/                 Razor views (layer 1)
├── Business/              Services of the six modules (layer 2)
│   ├── Identity/          UserService, AuditLogService
│   ├── Categories/        CategoryService
│   ├── Reports/           ReportService (owns item status and private details)
│   ├── Search/            SearchService
│   ├── Claims/            ClaimService (one SaveChanges per decision)
│   └── Notifications/     NotificationService, NotificationWorker, SmtpEmailSender, FakeEmailSender
├── Persistence/           FindItDbContext, entities, configurations, PhotoStorage (layer 3)
├── Migrations/            EF Core migrations (layer 4 schema)
├── FindIt.Tests/          Unit, integration, quality (QAS) and architecture tests
├── tests/load/            k6 load test for QAS3
├── docs/                  Conformance mapping, evidence, ADRs, testing guide
├── Dockerfile, docker-compose.yml
```

Full mapping of every M2 component to its code: [docs/M3-Conformance.md](docs/M3-Conformance.md).
Design changes since M2: [docs/ADRs.md](docs/ADRs.md).

## 4. Tests

```bash
dotnet test
```

| Kind | Where | What it proves |
|---|---|---|
| Unit | `FindIt.Tests/Unit` | ClaimService, ReportService, SearchService, CategoryService rules |
| Integration | `FindIt.Tests/Integration` | Browser request → controllers → services → database → outbox → email, through the real HTTP pipeline |
| QAS1 | `Quality/Qas1AuthorizationTests` | 39 direct requests from wrong roles: all refused, logged, nothing changed |
| QAS2 | `Quality/Qas2PrivacyAndQas7Tests` | No private text in any student page; private words never match in search |
| QAS4 | `Quality/Qas4FaultInjectionTests` | 150 injected failures at 3 points: 0 inconsistent records |
| QAS5 | `Quality/Qas5EmailOutageTests` | Email outage: 100% decisions saved, all emails delivered after recovery, 0 duplicates |
| QAS7 | `Quality/Qas2PrivacyAndQas7Tests` | New category live at once; disabled category stays searchable |
| Architecture | `Architecture/ArchitectureTests` | Closed layers, only ReportService reads private data, default deny |

The quality tests write their measured results to `FindIt.Tests/TestResults/evidence/*.txt`.
The QAS3 load test is in [tests/load/README.md](tests/load/README.md).
The step-by-step manual test script is in [docs/Testing-Guide.md](docs/Testing-Guide.md).

## 5. Useful commands

```bash
dotnet run -- --seed-load 10000        # add 10,000 reports for the load test, then exit
docker compose stop smtp               # take the email service down (QAS5 demo)
docker compose start smtp              # bring it back; queued emails are delivered
dotnet test --filter "FullyQualifiedName~Quality"     # only the quality-scenario tests
```

## 6. References

Bass, Clements & Kazman, *Software Architecture in Practice*, 4th ed. · Richards & Ford, *Fundamentals of
Software Architecture*, 2nd ed. · C. Richardson, “Pattern: Transactional outbox” · Microsoft Learn,
ASP.NET Core MVC and EF Core documentation · NetArchTest · k6 · smtp4dev.
