# Amazing candidates — frontend contract

Endpoint: `POST /v1/engagement/promotions/amazing-candidates`  
Permission: `CustomerPromotionsRead`

## Request

| Field | Required | Notes |
| --- | --- | --- |
| `customerId` | yes | Empty → `InvalidPreview` |
| `storeId` | no | When set, store access + active branch offers filter the pool before paging |
| `vendorBranchId` | no | Requires `storeId`; must belong to that store |
| `customerCategoryIds` | no | Audience filter in discount SQL |
| `storeCategoryIds` | no | Audience filter in discount SQL |
| `couponCodes` | no | Normalized; used when a discount requires a code |
| `page` | no | Default `1` |
| `pageSize` | no | Default `10`, clamped to `1..100` |

There are **no** brand or distributor/vendor filter fields on this endpoint. Apply those on the catalog list (`GET /v1/catalog/products`) or client-side after resolving product cards.

## Response (product ids page)

| Field | Meaning |
| --- | --- |
| `productIds` | Page slice of ranked eligible catalog product ids (not cards) |
| `comboCandidates` | Multi-product combos; **not** paged with `productIds` |
| `cartonVolumeCandidates` | Carton volume tiers; **not** paged |
| `page` / `pageSize` | Echo of normalized paging |
| `totalCount` | Count of ranked eligible product ids **after** store/offer filters |
| `hasNextPage` | `page * pageSize < totalCount` |

## Order of operations (before paging)

1. Load active Product / Volume / Combo discounts for customer, categories, coupons, and time window.
2. If `storeId` is set: require accessible store and at least one vendor branch; keep products with an active Pricing offer on the requested branch (or any store branch when `vendorBranchId` is omitted).
3. Rank eligible product ids, then `Skip` / `Take`.

## Product ranking (final sort key)

1. `PotentialValue` descending (`max(discount value, max tier value)`)
2. `MaximumDiscountAmount` descending
3. `EndsAtUtc` ascending (null treated as latest)
4. `ProductId` ascending

**Out-of-stock is not considered.** Unavailable products are not moved to the end; inventory is not loaded here. Stock-first ordering belongs to `GET /v1/catalog/products` storefront pages.

## Two-page example

Assume 25 eligible products after store filtering, `pageSize = 10`:

- Page 1: `productIds` = ranks 1–10, `totalCount` = 25, `hasNextPage` = true  
- Page 2: `productIds` = ranks 11–20, `totalCount` = 25, `hasNextPage` = true  
- Page 3: `productIds` = ranks 21–25, `totalCount` = 25, `hasNextPage` = false  

`comboCandidates` / `cartonVolumeCandidates` are returned in full on every page response for the filtered pool (not sliced by `page`).

## Consumers

- Homepage / engagement UIs that page the amazing shelf should honor `hasNextPage` and `totalCount`.
- Ordering discount suggestions call this with `page: 1`, `pageSize: 100` and currently use only `productIds` (they do not read `hasNextPage`).
