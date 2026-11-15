# Identity Readiness Report

- UTC time: 2026-11-15T05:46:58.0694542Z
- Environment: QA/Development (http://localhost:5000)
- Overall: **BLOCKED**

| Scenario | Expected | Actual | Status |
|---|---|---|---|
| Login | accessToken and refreshToken | both issued | PASS |
| Invalid login denied | 400/401/403 | HTTP 400 | PASS |
| Refresh Token rotation | new access and refresh token | both issued | PASS |
| Installation tracking | success=true | tracked | PASS |
| Device list | HTTP 200 | HTTP 200 | PASS |
| Device approval and revocation | pending -> approved -> revoked | no pending QA device created | BLOCKED |
| Own customer scope | HTTP 200 and response | response received | PASS |
| Customer data isolation | 401/403/404 | HTTP 403 | PASS |
| Real OTP | mobile and SMS code | mobile/code parameters missing | BLOCKED |
| Logout and refresh invalidation | 400/401/403 | HTTP 401 | PASS |

Real OTP is green only after receiving and verifying the SMS code from the provider.
