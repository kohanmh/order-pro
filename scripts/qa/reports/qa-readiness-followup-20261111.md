# QA readiness follow-up — 2026-11-11

Scope: local QA/Development, branch `develop-test`. No production source changes.

## Verified

- Customer core order flow produced a second Approved order `880222d4-a0ca-4f51-9e8e-39f3605afd97`; its order line is `4b5bb1e4-41a0-4de5-8c88-631fe323276e`.
- Isolated race warehouse `4e6c94d5-9219-4717-b2ec-557af167cadc` has a stock record `5b2d42b2-5e63-45f5-a7ee-87d83fb7de0c` opened at one unit for product `b369845e-50ec-4029-b0f5-60a64e2130aa`.
- Delivery route `ee61a4fb-c44d-4149-ac70-ddeda5ee6d17` was dispatched. Driver stop `368a37f2-13ac-4706-9fe1-c88849f23fb1` was completed as `Delivered`, with GPS, recipient and an uploaded PNG object proof. Local file proof storage was enabled in `modules.ordering.Local.json`; upload was verified again after restart.
- Health gate passed after restart.

## Not green

- Inventory race: both reservations returned HTTP 400 `StockReservations.OrderItemQuantityExceeded`. Both order lines had already been fully reserved by checkout, so this fixture does not reach the one-unit stock race. Need two distinct order items with unreserved quantity through a supported QA setup path, or a disposable database seed designed for this gate.
- Ordering checkout race: the second customer cart remained empty. Direct add returned `Carts.OfferUnavailable`; the gate saw `Carts.Empty`, not a concurrency result. Need a valid priced line in an isolated cart before launching two checkouts.
- Return: despite the driver stop being `Delivered`, the order still read `Approved`. Creating a return returned HTTP 400 `Returns.RequiresDeliveredOrder`. Verify the intended order/shipment transition and event processing; if delivery should advance the order, investigate production flow.
- Delivery proof here uses a local QA file store and an existing test image. It does not prove cloud/object-storage provider delivery or a genuine customer signature.
- External SMS, Push, Email and payment callbacks remain unverified without provider sandbox credentials and endpoints.

## Next production-code investigation if QA data cannot resolve it

1. Determine why the second customer cannot add the product (`Carts.OfferUnavailable`) despite the primary customer core flow succeeding.
2. Determine whether successful route-stop delivery should transition Order status; the current delivered stop leaves the Order at Approved and blocks Return.
3. Resolve the existing backend regression failures and Assistant quality/tool-call failures separately; do not make these green by relaxing assertions.
