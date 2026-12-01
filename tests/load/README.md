# QAS3 load test (task S5)

1. Start FindIt (Visual Studio, `dotnet run`, or `docker compose up --build`).
2. Create the test data (the command adds reports and stops):
   ```
   dotnet run -- --seed-load 10000
   ```
3. Run the test for 10,000 reports (target: 95% under 2 s, errors under 1%):
   ```
   k6 run -e BASE_URL=http://localhost:5030 -e TARGET_MS=2000 tests/load/search-load.js
   ```
4. Add 40,000 more reports, then run again for 50,000 (target: 95% under 3 s):
   ```
   dotnet run -- --seed-load 40000
   k6 run -e BASE_URL=http://localhost:5030 -e TARGET_MS=3000 tests/load/search-load.js
   ```
5. Copy `http_req_duration{name:search}` p(95) and `http_req_failed{name:search}` into docs/M3-Evidence.md.

Install k6 on Windows: `winget install k6 --source winget` (or `choco install k6`).
