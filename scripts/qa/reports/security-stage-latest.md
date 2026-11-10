# Security Stage Gate

Base URL: http://localhost:5000

| Check | Path | Expected | Actual | Status |
|---|---|---|---|---|
| anonymous driver routes denied | /v1/driver/routes/ | 401/403 | 401 | PASS |
| malformed bearer denied | /v1/driver/routes/ | 401/403 | 401 | PASS |
| customer cannot access driver routes | /v1/driver/routes/ | 401/403 | 200 | FAIL |
| customer cannot access finance admin | /v1/finance/admin/payments?limit=10 | 401/403 | 200 | FAIL |
| admin can access finance admin | /v1/finance/admin/payments?limit=10 | 200 | 403 | FAIL |
