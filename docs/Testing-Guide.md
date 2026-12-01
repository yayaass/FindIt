# FindIt – how to test the prototype

## A. Automated tests (2 minutes)

```bash
dotnet test
```

In Visual Studio: **Test → Test Explorer → Run All**. Every test should be green.
The measured results for the report are written to `FindIt.Tests/TestResults/evidence/`:
`QAS1-authorization.txt`, `QAS2-privacy.txt`, `QAS4-fault-injection.txt`, `QAS5-email-outage.txt`,
`QAS7-category-change.txt`.

## B. Manual walkthrough (10 minutes) – the demo script

Start the app (`docker compose up --build` → http://localhost:8080, or F5 → http://localhost:5030).

| # | Who | Do this | You should see |
|---|---|---|---|
| 1 | – | Open the app | Login page with three demo buttons |
| 2 | Student | Click **Student** | Dashboard with stats and recently found items (with photos) |
| 3 | Student | Search “wallet”, filter by category / date | Matching cards; pagination at the bottom |
| 4 | Student | Search “Hyundai” (a word that exists only in private details) | “No items match” (QAS2) |
| 5 | Student | Open “Three keys on a red lanyard” → **This is mine** → describe it → send | Toast; item page shows “Security is reviewing your claim” |
| 6 | Student | **I found something** → fill form, add a photo → submit | Item page of the new report |
| 7 | Student | Type `/security/claims` in the address bar | **403** page (QAS1; logged) |
| 8 | Security | Log out → **Security** → **Claim queue** | Pending claims, oldest first |
| 9 | Security | Open the phone claim of Yara | Student's text next to the dark “Private details” card |
| 10 | Security | **Approve** with a reason → Save | Toast; the rival claim of Omar is rejected automatically (ADR-007) |
| 11 | Security | Press the browser back button and submit the same decision again | **409** “already handled” (ADR-006) |
| 12 | – | Open http://localhost:5001 (Docker) or `App_Data/emails` (local) | The decision emails |
| 13 | Security | **Ready for handover** → laptop → **Mark as returned** | Item status Returned (FR8) |
| 14 | Admin | Log in as **Admin** → **Categories** → add “Sports equipment”, disable “Keys” | Appears / disappears in the student report form at once (QAS7) |
| 15 | Admin | **System health** → **Simulate email outage** | Red “Outage simulated” |
| 16 | Security | Decide another claim | Decision saved, no error (QAS5) |
| 17 | Admin | System health | Email “Pending”, attempts growing |
| 18 | Admin | **Restore email service** → **Retry pending emails now** → refresh | Email “Sent”; security log lists the 403 from step 7 |

Docker alternative for steps 15–18: `docker compose stop smtp` … decide … `docker compose start smtp`.

## C. QAS3 load test

See `tests/load/README.md` (k6, 50 users, 2,000 requests, 10,000 and 50,000 reports).

## D. QAS7 timed exercise (human)

Start a stopwatch. As admin: open Categories, add “Sports equipment”, disable “Umbrella” or “Keys”.
As student: open the report form and the search filters. Stop the stopwatch. Target: under 5 minutes,
no code change, no restart. Record the time in docs/M3-Evidence.md.
