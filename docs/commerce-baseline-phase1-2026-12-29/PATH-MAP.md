# Commerce baseline phase 1 — current decision paths

Clock for fixtures: `2026-12-29T08:00:00Z`. Production code was not changed.

Owner of a sellable offer: `Catalog.Product.VendorId` → the single active `StoreVendorBranches` pair for `(StoreId, VendorId)` → active `VendorProduct` on that branch. Pricing `ResolveProductOffersQueryHandler` encodes this. If two branches of the same vendor were assigned to one store, the handler currently keeps `OrderBy(VendorBranchId).First()`. Fixture company A has only branch A1 on store 1, so that tie is not exercised as a purchase grant.

## Active paths

| Path | Consumer | Decision location | Offer / branch | Quantity | Price | Tax | Discount | Inventory |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Homepage | customer home | `GetHomepage` → `GetHomepageQueryHandler` | `StorefrontProductPricing` + Pricing offers | Catalog min/pack, then offer min | Pricing selected list price | Catalog tax policy on card | Engagement preview batch 100 | `StorefrontStock` on listed branch |
| Category / list | `GET catalog/products` | `GetProductsQueryHandler` | same storefront scope | same | same | same | same | same |
| By ids | `POST catalog/products/by-ids` | `GetProductsByIds` | same | same | same | same | same | same |
| Details | `GET catalog/products/{id}` | `GetProduct` | same | same | same | same | same | same |
| Product schemes | `GET engagement/promotions/product-schemes` | `GetProductSchemes` | caller supplies product/qty | request quantity + carton | not a price owner | n/a | Engagement discovery | none |
| Single plan status | `POST mobile/portal/promotions/{id}/status` | `GetMobilePromotionStatus` | cart snapshot + store | cart qty | cart snapshot | cart/checkout later | Engagement evaluator | none on status read |
| Batch plan status | `POST mobile/portal/promotions/statuses` | `GetMobilePromotionStatuses` | same cart loaded once | same | same | same | same evaluator | none |
| Add | `POST ordering/carts/{id}/items` | `AddCartItemCommandHandler` | Pricing resolve + verified quote | `CartPricing.EffectiveMinimumQuantity` then pack round-up | verified quote | catalog facts stored for later | none on add | `GetAvailableQuantityAsync` for quote branch |
| Change | upsert cart item | `UpsertCartItemCommandHandler` | selected vendor product | `ValidateQuantity` | live quote | later display | later display | available on increase |
| Delete | remove cart item | `RemoveCartItem` | cart ownership | n/a | n/a | n/a | n/a | n/a |
| Read cart | `GET ordering/carts/{id}` | `GetCartQueryHandler` | snapshot | snapshot | display applier | display | Engagement preview | not re-checked as reservation |
| Suggestions | cart discount suggestions | `GetCartDiscountSuggestionsQueryHandler` | cart branches | pack/min/carton facts | quote batches of 100 | suggestion tax helpers | Engagement quote | stock gates on candidates |
| Preview | `POST .../checkout/preview` | `PreviewCheckoutCommandHandler` | branch scope | live rules | live quotes | `CheckoutTaxCalculator` | Engagement quote/reserve path as implemented | live availability |
| Checkout | `POST .../checkout` | `CheckoutCartCommandHandler` | same | live rules | live quotes + rowVersion + idempotency | checkout tax | reserve/commit | reserve |
| Reorder | `POST orders/{id}/reorder` | `ReorderOrderCommandHandler` | current offers, not historical branch if invalid | current min/pack | current quotes | current | current | current |
| Assistant | assistant tools | catalog/pricing/cart purchase until Ordering/Catalog/Pricing/Inventory | visitor branch only narrows | assistant uses catalog min/pack **before** offer min | same pricing APIs | same | suggestions/preview | same inventory API |

## Inactive or blocked in this environment

- SQL-backed homepage/list/cart read/checkout: no isolated local SQL Server and test connection variables are unset. Those handlers were mapped from source, not executed.
- Stage E2E scripts under `scripts/qa` were not run.
- `GetProductsQueryHandler` still uses `DateTime.UtcNow` for homepage section windows; fixtures cannot freeze that handler without a production change, which this phase forbids.

## Access

Customers `StoreOrderableAccess` checks membership, customer/store activity, store ownership, and optional `StoreAccessGrants`. Visitor claims must match customer/store. Catalog category grants drop forbidden products. Pricing visitor filters only narrow the already authorized branch.
