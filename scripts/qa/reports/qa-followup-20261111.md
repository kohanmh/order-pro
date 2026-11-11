# QA follow-up — 2026-11-11

Branch `develop-test`, commit `ba10267e`. Local QA/Development database only.

## Driver fixture and execution

- Customer order `f91dd413-bbde-461f-81c9-04cf3e5476cb` was Approved.
- Vendor order `ae4487b6-e24e-4da4-a21e-b531db063055` was transitioned from Pending to Approved, enabling route loading.
- Delivery route `033a23c4-dc02-4419-83fc-21795c3d5f54` and stop `7583f793-dce1-4998-a302-e4da3d8e712e` were created and dispatched for the QA Driver.
- Driver read the stop and its row version successfully.
- Deliver without proof was rejected HTTP 400 `Routing.RecipientAndProofRequired`; this is an expected guard, not a successful delivery test.
- No-show/fail was accepted; stop status became `Failed` with reason `QA no-show`.
- Full delivery, photo/signature, partial delivery and return remain unproven. Use a separate route and valid object-storage proofs; do not reuse the failed stop.

## Assistant quality

- Dataset rerun: 8 Pass, 18 Fail, 0 Blocked; evidence: `assistant-quality-20261111152247.json`.
- Search tool was not called in several cases; other cases returned `Assistant.Invalid` or `Assistant.RateLimited`.
- QA process-only rate-limit overrides were attempted, but rate limiting was still observed. No production configuration changed.

## Regression

- Full backend `run-tests.ps1` was rerun after stopping the API process to avoid locked Release DLLs.
- The run exited 1. The output identified failed tests in Customers Contract, Identity Unit and Ordering suites; the exact final count was not captured in this report. The previous complete count was 1457 Pass and 8 Fail. Capture a complete log before changing that count.

## Remaining QA fixture work

- Inventory race requires two distinct real order item IDs and a stock record constrained to one reservable unit; the existing stock fixture opens at 100.
- Ordering race requires a cart with a real line. The second customer's `add-products` left the cart empty; direct add returned `Carts.OfferUnavailable`.
- Quota race needs two eligible customer carts and a one-use promotion. The one-use promotion exists in the fixture manifest, but no valid race was executed.
- Sandbox provider credentials and object storage proof are not configured.
