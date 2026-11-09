# Security Stage Gate

Base URL: http://localhost:5000

| Check | Path | Expected | Actual | Status |
|---|---|---|---|---|
| anonymous driver routes denied | /v1/driver/routes/ | 401/403 | 401 | PASS |
| malformed bearer denied | /v1/driver/routes/ | 401/403 | 401 | PASS |
| customer token prerequisites |  | token | missing | BLOCKED |
| admin positive token prerequisite | /v1/finance/admin/payments?limit=10 | admin token | missing | BLOCKED |
