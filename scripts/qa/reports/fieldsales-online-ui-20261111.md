# FieldSales online UI QA — 2026-11-11

Backend `develop-test` 27e4c91d; Frontend `front-test` 138083bb. QA/Development only.

## Passed

- All four FieldSales backend test projects passed (217 tests total).
- Frontend offline operation queue tests: 5 passed; TypeScript check and sales web development export passed.
- QA visitor signed into the sales web app at localhost:8082. Routes, profile, today plan and sync returned HTTP 200 on localhost origin.
- Planned visit `979bf756-2238-4bd0-a27f-d057f2fdee5e` was opened in the UI. Browser geolocation check-in returned HTTP 200 and `verified` with GPS. The UI queued `no_order`, sync sent completion HTTP 200, and a fresh API read and browser reload showed `done`/`no_order`.
- Separate planned visit `5c7b3e57-1298-4a92-bc83-022733867f06` was created for the order UI path.

## QA role setup

- The visitor initially had only `visitor-app:access` and `sales-ai:visits:write`; Catalog and Cart returned HTTP 403.
- A dedicated QA Visitor role `36` (`QA FieldSales Online 20261111`) was created and assigned only to QA visitor `d71bdfef-df28-4645-bfe7-422490c9c340`, retaining role 33. It grants visitor permissions plus customer catalog, pricing, cart, checkout, order and method permissions. The shared systemic Visitor role was not changed.
- After this, catalog returned HTTP 200 (17 items); Cart no longer returned 403.

## Blocking online order UI issue

- `apps/sales/features/visits/visit-order-panel.tsx` calls `GET ordering/carts/` without the required `storeId` query parameter. Gateway `GetCarts` requires `Guid storeId`; the browser receives HTTP 400 and the page shows a generic request failure with no products.
- The same visitor token successfully gets the Catalog list (17 products) and `GET ordering/carts/?storeId=a95d1411-7415-4622-b0ef-cbf864e253d7` when called directly. This isolates the UI request defect. The panel uses `Promise.all`, so Cart 400 also suppresses the successful product list.
- A first browser attempt from `127.0.0.1:8082` was blocked by the QA API CORS allowlist; `localhost:8082` is allowed and the retest reached the API. One transient Sync 500 occurred; subsequent Sync calls returned 200. It was not reproduced consistently.

Conclusion: the visited online lifecycle passes in the app; online cart and checkout from the sales UI are not green. A Frontend production change to include `storeId` in the Cart query (and ideally handle independent Catalog/Cart failures) is required before the full online module can be declared ready. No production source was changed during this run.
