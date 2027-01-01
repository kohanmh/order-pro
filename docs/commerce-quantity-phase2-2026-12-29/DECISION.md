# Phase 2 quantity decision

## Conflict

Reported case: product minimum 12, offer minimum 6, pack 6.

Catalog storefront already requires both minima. `CartPricing.EffectiveMinimumQuantity` and `CartItem` use the offer minimum when it is present. Pricing test `VendorProductTests.Supplier_minimum_overrides_product_minimum_when_present` states that a present supplier minimum overrides the product minimum.

Phase 2 forbids changing financial or registration behavior when a binding test says the offer minimum fully replaces the product minimum. The simultaneous rule is implemented in `OrderQuantityMath` and used by Catalog display, stock alert, and price-lookup quantity. Ordering registration, cart item validation, suggestions, reorder, and checkout keep `OfferWhenPresent`.

Business decision still open: whether purchase registration must require both minima. Until that decision, quantity 6 remains acceptable to Ordering and unacceptable to Catalog display.

## Shared calculator

`OrderQuantityMath` is pure integer math in BuildingBlocks.Domain. It performs no SQL.

- Maximum 0 or null means unlimited.
- Offer minimum null or not positive means absent.
- Invalid pack or minimum is rejected and is not coerced to 1.
- `Product.FirstPackMultiple` keeps its legacy coercion for existing Catalog tests.

## Registration rounding

Add no longer raises or rounds the customer quantity. PUT still validates the final quantity. Suggestion targets may still snap a computed quantity to the pack.