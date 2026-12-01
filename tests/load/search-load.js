// QAS3 load test (task S5) - k6 script
//
// Run (FindIt running on http://localhost:5030 or http://localhost:8080):
//   k6 run -e BASE_URL=http://localhost:5030 -e TARGET_MS=2000 tests/load/search-load.js     (10,000 reports)
//   k6 run -e BASE_URL=http://localhost:5030 -e TARGET_MS=3000 tests/load/search-load.js     (50,000 reports)
//
// 50 virtual users share 2,000 search requests (at least 1,000 per test, QAS3).
// Each user signs in once as the demo student, then searches with random keyword, category,
// location and date filters. k6 reports the 95th percentile and the error rate.

import http from "k6/http";
import { check } from "k6";

const BASE = __ENV.BASE_URL || "http://localhost:5030";
const TARGET = parseInt(__ENV.TARGET_MS || "2000", 10);

export const options = {
  scenarios: {
    search: { executor: "shared-iterations", vus: 50, iterations: 2000, maxDuration: "10m" },
  },
  thresholds: {
    "http_req_duration{name:search}": [`p(95)<${TARGET}`],
    "http_req_failed{name:search}": ["rate<0.01"],
  },
  summaryTrendStats: ["avg", "min", "med", "p(90)", "p(95)", "max"],
};

const words = ["phone", "wallet", "key", "card", "laptop", "bag", "black", "blue", "silver", "umbrella", "bottle", "watch", "charger"];
const places = ["Library", "Cafeteria", "Gym", "Building C", "Parking", "Gate", "Lab", ""];

function token(html) {
  const m = html.match(/name="__RequestVerificationToken"[^>]*value="([^"]+)"/);
  return m ? m[1] : "";
}

function login() {
  const page = http.get(`${BASE}/Account/Login`, { tags: { name: "login" } });
  const res = http.post(`${BASE}/Account/Login`, {
    Email: "student@findit.test",
    Password: "Student@123",
    __RequestVerificationToken: token(page.body),
  }, { redirects: 0, tags: { name: "login" } });
  check(res, { "signed in": (r) => r.status === 302 });
}

export default function () {
  if (__ITER === 0 || !http.cookieJar().cookiesForURL(BASE)[".AspNetCore.Identity.Application"]) {
    login();
  }

  const q = words[Math.floor(Math.random() * words.length)];
  const loc = places[Math.floor(Math.random() * places.length)];
  const category = 1 + Math.floor(Math.random() * 7);
  const daysBack = Math.floor(Math.random() * 365);
  const from = new Date(Date.now() - daysBack * 86400000).toISOString().slice(0, 10);

  // Mix of query shapes: keyword only, keyword + filters, filters only
  const shape = Math.random();
  let url = `${BASE}/items?q=${q}`;
  if (shape > 0.33) url += `&category=${category}&from=${from}`;
  if (shape > 0.66) url = `${BASE}/items?location=${encodeURIComponent(loc)}&category=${category}&page=${1 + Math.floor(Math.random() * 3)}`;

  const res = http.get(url, { redirects: 0, tags: { name: "search" } });
  check(res, { "status 200": (r) => r.status === 200 });
}
