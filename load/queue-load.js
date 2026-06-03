// k6 load test: simulates many players registering, logging in, and hammering read endpoints.
// Run:  k6 run load/queue-load.js   (install k6 from https://k6.io)
//
// Tweak VUs/duration via stages below. Targets the REST surface (SignalR is exercised separately
// by client/e2e-test.mjs). Use this to observe queue size + match timings via /metrics.

import http from "k6/http";
import { check, sleep } from "k6";
import { Trend } from "k6/metrics";

const BASE = __ENV.BASE_URL || "http://localhost:5080";
const registerTime = new Trend("register_time_ms");

export const options = {
  stages: [
    { duration: "20s", target: 50 },  // ramp to 50 virtual players
    { duration: "40s", target: 100 }, // hold ~100 concurrent
    { duration: "20s", target: 0 },   // ramp down
  ],
  thresholds: {
    http_req_failed: ["rate<0.05"],
    http_req_duration: ["p(95)<800"],
  },
};

export default function () {
  const username = `load_${__VU}_${__ITER}_${Date.now()}`;
  const headers = { "Content-Type": "application/json" };

  const reg = http.post(
    `${BASE}/api/auth/register`,
    JSON.stringify({ username, email: `${username}@load.gg`, password: "password123", region: "us-east" }),
    { headers },
  );
  registerTime.add(reg.timings.duration);
  check(reg, { "register 200": (r) => r.status === 200 });

  if (reg.status !== 200) {
    sleep(1);
    return;
  }

  const token = reg.json("token");
  const authHeaders = { headers: { Authorization: `Bearer ${token}` } };

  const me = http.get(`${BASE}/api/players/me`, authHeaders);
  check(me, { "me 200": (r) => r.status === 200 });

  const lb = http.get(`${BASE}/api/leaderboard?count=100`, authHeaders);
  check(lb, { "leaderboard 200": (r) => r.status === 200 });

  sleep(Math.random() * 2);
}
