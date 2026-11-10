# OrderPro QA readiness consolidated report

Generated UTC: 2026-11-09T08:42:13.6252240Z

## Scope

این گزارش فقط وضعیت QA/Stage را جمع می‌کند. `OrderProDb` طبق تأیید مالک محیط غیرProduction است و هیچ تغییری در Production انجام نشده است.

- سناریوهای کاتالوگ: 28
- آیتم‌های Fixture آخر: 35
- Fixture: qa-fixtures-20261109083808.json

## Backend Stage evidence

# OrderPro QA/Stage Execution Report

Environment: local QA/Development API (`http://localhost:5000`), never Production.
Fixture manifest: `qa-fixtures-20261109044751.json`.

| Gate | Result | Evidence / exact finding |
|---|---|---|
| Assistant E2E + Mobile Assistant | PASS | Conversation and mobile turn completed; cart flow completed. |
| Assistant quality dataset | FAIL | `product-search` response did not contain expected `قیمت`; provider returned an unreadable-input response. |
| Offer to Cart | FAIL | Offer applied, but Cart unit price remained `1000000` instead of expected `850000`. |
| Catalog/Pricing/Engagement/MarketingIntel capabilities | PASS | All four capability endpoints returned HTTP 200. |
| Catalog product lookup | FAIL | `/v1/catalog/products/{id}` returned HTTP 500. |
| Core Cart → Checkout → Order | PASS | Checkout returned an order and final status `Approved`; preview total `900000`. |
| Finance/Payment Sandbox | PASS | Payment, idempotent replay, conflict check, credit reservation/release and payment listing passed. Real gateway callback was not configured. |
| Role/Scope | FAIL | Customer token received HTTP 200 from `/v1/driver/routes/`; expected 401/403. |
| Notification smoke | BLOCKED | SMS/Push/Email delivery rows did not reach `Sent` within the smoke window; provider credentials/device delivery are not proven. |
| Inventory Race | FAIL/BLOCKED | No successful reservation from the supplied order-item pair; two fresh, unreserved order items are still required. |
| Ordering Race | FAIL | One checkout succeeded, but the competing request did not return the expected 409/422 conflict. |
| FieldSales/Driver | BLOCKED | A Sales Visit exists, but a Driver route-stop id and row-version are not available for the Driver mutation gate. |
| RabbitMQ Fault Injection | FAIL | Queue stopped and restarted, but health remained HTTP 503 afterward. |
| Health Gate | FAIL | `/health` returned HTTP 503; `uri-group=Unhealthy`. |
| Load Test | BLOCKED | `k6` is not installed on the execution machine. |
| Backup/Restore/Rollback | BLOCKED | No disposable QA database was authorized; the safety guard correctly refused mutation. |

Fixture creation result: 35 QA manifest entries, 0 fixture creation failures. The latest manifest contains Customer, Race Customer, Store, Product, Vendor Product, Cart, Order, Invoice, Credit Account, Campaign, Segment, Journey, Promotion, Discount, Device Token, Route, Route Store and Visit data.

## Frontend evidence

# Frontend/Admin QA report

Environment: local Admin web with Playwright fixtures. Backend Production was not changed.

## Automated results

- Full Node test suite on the latest Backend/Frontend checkout: 380 passing, 3 failing, 2 skipped (385 tests total).
- Focused Cart, Checkout pricing, Offline/Driver Sync, API resilience, Auth refresh/logout and Permission suite: 54 passing, 0 failing.
- Frontend security surface suite: 2 passing, 0 failing (no embedded provider keys/bearer credentials; no raw passwords in browser storage).
- Playwright Admin suite discovers 56 E2E tests. Execution is not green yet.

## Remaining failures

1. Admin shell test expects `min-h-dvh`; the current layout uses `h-dvh` and `overflow-hidden`.
2. Customer vendor activation test expects `disabled={inactive}`; the current component renders the inactive visual state but does not disable the Pressable.
3. Customer Admin E2E still needs a stable `مدیریت مشتریان` region/error-boundary selector in the rendered page.
4. Product-list E2E fixture assertions do not receive the expected `محصول 1`/tax rows in the current admin data flow.
5. Admin identity CRUD E2E can time out while the dialog fixture is still loading.
6. Backend permission catalog no longer contains `driver-routes`, while the Frontend catalog still expects it.

The Playwright customer fixture was corrected so `/customers/customer/list` uses the `/customers` API contract. The dynamic `[orderId]` route folder is now excluded from the kebab-case architecture false-positive check.

## Security evidence

# Security Stage Gate

Base URL: http://localhost:5000

| Check | Path | Expected | Actual | Status |
|---|---|---|---|---|
| anonymous driver routes denied | /v1/driver/routes/ | 401/403 | 401 | PASS |
| malformed bearer denied | /v1/driver/routes/ | 401/403 | 401 | PASS |
| customer cannot access driver routes | /v1/driver/routes/ | 401/403 | 200 | FAIL |
| customer cannot access finance admin | /v1/finance/admin/payments?limit=10 | 401/403 | 200 | FAIL |
| admin can access finance admin | /v1/finance/admin/payments?limit=10 | 200 | 403 | FAIL |

## Final gate

وضعیت کلی: `NOT READY` تا وقتی حتی یک FAIL یا BLOCKED باقی است.
