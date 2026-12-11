# Architecture conformance (Milestone 3, task Y8)

## 1. Mapping table: M2 component → code

Every component of the M2 component view (Figure 2, component catalog) exists in the code under the same
name. Layer = top-level folder and namespace; module = sub-folder.

| M2 component | Layer / module | Code (namespace and file) | Interface |
|---|---|---|---|
| AuthorizationFilter | Cross-cutting / Identity and Authorization | `FindIt.Presentation.Filters.AuthorizationFilter` (`Presentation/Filters/AuthorizationFilter.cs`) + fallback policy and role policies in `Program.cs` | `IAuthorizationMiddlewareResultHandler` |
| AccountController | Presentation / Identity | `Presentation/Identity/AccountController.cs` | – |
| AdminController | Presentation / Identity + Categories | `Presentation/Admin/AdminController.cs` | – |
| SearchController | Presentation / Search | `Presentation/Search/SearchController.cs` (IF2 `GET /items`) | – |
| ReportController | Presentation / Reports | `Presentation/Reports/ReportController.cs` (IF1 `POST /items`) | – |
| SecurityController | Presentation / Claims + Reports | `Presentation/Security/SecurityController.cs` (IF4, IF5) | – |
| ClaimController | Presentation / Claims | `Presentation/Claims/ClaimController.cs` (IF3) | – |
| UserService | Business / Identity | `Business/Identity/UserService.cs` | `IUserService` |
| AuditLogService | Business / Identity | `Business/Identity/AuditLogService.cs` | `IAuditLogService` |
| CategoryService | Business / Categories | `Business/Categories/CategoryService.cs` | `ICategoryService` |
| SearchService | Business / Search | `Business/Search/SearchService.cs` | `ISearchService` |
| ReportService | Business / Reports | `Business/Reports/ReportService.cs` | `IReportService` |
| ClaimService | Business / Claims | `Business/Claims/ClaimService.cs` | `IClaimService` |
| NotificationService | Business / Notifications | `Business/Notifications/NotificationService.cs` | `INotificationService` |
| NotificationWorker | Business / Notifications | `Business/Notifications/NotificationWorker.cs` (hosted `BackgroundService`) | – |
| SmtpEmailSender | Business / Notifications | `Business/Notifications/SmtpEmailSender.cs` (+ `FakeEmailSender` for tests and local runs) | `IEmailSender` |
| FindItDbContext | Persistence | `Persistence/Context/FindItDbContext.cs`, entities in `Persistence/Entities`, mappings and indexes in `Persistence/Configurations` | `DbContext` (unit of work) |
| PhotoStorage | Persistence | `Persistence/Storage/PhotoStorage.cs` | `IPhotoStorage` |
| Database | Database | SQL Server (`docker-compose.yml` service `db`); schema in `Migrations/` | – |
| Photo Folder | Container | `App_Data/photos` locally, Docker volume `findit-photos` | – |
| Email Service | External system | smtp4dev container `smtp` (stand-in for the real provider) | SMTP |

New in M3 (recorded in ADRs): `OutboxMonitor` (ADR-009), `EmailOutageSwitch` (ADR-011),
`FindItController` base class and `Ui`/`Icon` helpers (presentation only).

### Interfaces of M2 Section 4 → endpoints

| ID | M2 request | Implemented as | Success | Errors implemented |
|---|---|---|---|---|
| IF1 | `POST /items` | `ReportController.Create` | 303 → `/items/{id}` | 400 invalid, 401, 403, 413 photo too large, 500 |
| IF2 | `GET /items?category=&location=&from=&to=&q=&page=` | `SearchController.Index` | 200 (page of public cards) | 400 from > to, 401 |
| IF3 | `POST /items/{id}/claims` | `ClaimController.Create` | 303 → `/items/{id}` | 400, 403 not a student, 404, 409 returned / already pending |
| IF4 | `POST /security/claims/{id}/decision` | `SecurityController.Decide` | 303 → `/security/claims` | 400, 403 (filter **and** ClaimService), 404, 409 already decided, 500 nothing saved |
| IF5 | `POST /security/items/{id}/return` | `SecurityController.Return` | 303 → `/security/items/{id}` | 403, 404, 409 no approved claim / already returned |

## 2. How erosion is prevented

1. **Automated dependency rules (NetArchTest, `FindIt.Tests/Architecture/ArchitectureTests.cs`).** They run
   with every `dotnet test` and fail when a rule is broken:
   * Presentation never depends on `FindIt.Persistence.Context`, `FindIt.Persistence.Storage` or EF Core
     (controllers never touch the DbContext – closed layers, risk R5).
   * Business never depends on Presentation or MVC; Persistence never depends on Business or Presentation
     (no upward calls).
   * Only `ReportService` uses `ItemPrivateDetails` in the business layer (ADR-005 rule 1).
   * `SearchService` depends on nothing but `Item` and `Category` (ADR-005 rule 4).
   * The claim workflow does not know `IEmailSender`, `SmtpEmailSender` or `System.Net.Mail` (ADR-004).
   * Only `SmtpEmailSender` uses `System.Net.Mail` (T8).
   * Only five actions are anonymous (login, register, access denied, status, error); every other
     action needs a signed-in user (default deny, ADR-002, risk R3).
   * `SecurityController`, `AdminController` and `ClaimController` declare their role policy at class level.
2. **Interfaces between modules.** Modules talk through `I…Service` interfaces registered in one place
   (`Program.cs`, the composition root). `ClaimService` changes an item only through
   `IReportService.SetStatus`, and asks `IReportService` whether private details exist.
3. **One folder per layer and module.** A file's folder and namespace show its layer; a reviewer sees a
   violation from the `using` lines.
4. **Pull-request review.** Every merge is reviewed by another member against this table.

## 3. Pass-through (sinkhole) count – risk R9

| Controller | Actions | Pass-through actions (no rule applied in the business layer) |
|---|---|---|
| HomeController | Index, Status, Error | – (Index composes role-specific data) |
| AccountController | Login ×2, Register ×2, Logout, AccessDenied | – (Identity rules: active account, student-only registration) |
| SearchController | Index | – (validation, public fields only, paging) |
| ReportController | Create ×2, Details, Mine, Photo | Mine, Photo |
| ClaimController | Create ×2, Mine | Mine |
| SecurityController | Claims, Review, Decide, Items, Item, Details, Return | – (role check + state rules in services) |
| AdminController | Users, SetRole, SetUserActive, Categories, AddCategory, RenameCategory, SetCategoryActive, SystemPage, SetOutage, RetryNow | Users, Categories, SystemPage |

**6 of 35 action methods (17%)** only pass data through. This is below the ~20% that the lecture calls
normal and far from the 80% warning sign, so the layered style is a good fit (R9 closed for M3). The
architecture test `Pass_through_actions_stay_a_small_share` keeps the number visible.
