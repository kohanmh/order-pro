# گزارش وضعیت ماژول Catalog

## تست‌های خودکار

| لایه | نتیجه |
|---|---:|
| Unit | 49 Pass / 0 Fail |
| Contract | 3 Pass / 0 Fail |
| Integration | 2 Pass / 0 Fail |
| Architecture | 27 Pass / 0 Fail |
| مجموع | **81 Pass / 0 Fail** |

## سناریوهای QA/Stage

| سناریو | نتیجه |
|---|---|
| Product فعال در فهرست | HTTP 200 — Pass |
| جزئیات Product با Customer/Store | HTTP 200 — Pass |
| Product غیرفعال در Search | نتیجه خالی — Pass |
| Product غیرفعال در Barcode با Context | HTTP 404 — Pass |
| جلوگیری از افزودن Product غیرفعال به Cart | HTTP 400 `Carts.OfferUnavailable` — Pass |
| Store و Branch | Fixture و مسیر Orderable Branch — Pass |
| Search Product | HTTP 200 — Pass |
| Product Lookup (`POST /catalog/products/lookup`) | HTTP 200 — Pass |
| Barcode Search با Customer/Store | HTTP 200 — Pass |
| Import معتبر برای Product موجود | HTTP 204 — Pass |
| Import نامعتبر | HTTP 400 — Pass |
| Export واقعی | HTTP 200 و رکورد خروجی — Pass |
| Pagination و Sort | HTTP 200 — Pass |

## موارد باقی‌مانده

1. `GET /v1/catalog/products/{id}` بدون `customerId/storeId` با HTTP 500 پاسخ می‌دهد؛ مسیر واقعی با Context صحیح HTTP 200 است.
2. `GET /v1/catalog/barcode-search` بدون Context نیز HTTP 500 می‌دهد؛ با Context صحیح HTTP 200 است.
3. افزودن Product فعال به Cart در مسیر چندماژولی HTTP 500 می‌دهد. بررسی وابستگی نشان داد Customer Token برای endpoint موجودی HTTP 403 می‌گیرد؛ این مانع از Ordering/Inventory است، نه منطق فهرست Catalog. Product غیرفعال به‌درستی با HTTP 400 رد می‌شود.

## وضعیت کلی

`NOT READY — دو قرارداد بدون Context و یک وابستگی Ordering/Inventory باقی‌مانده`

در کد Production تغییری داده نشد. برای سبزشدن کامل باید قرارداد Context برای Lookup/Barcode اصلاح یا اجباری شود و مجوز/مسیر داخلی بررسی موجودی برای Customer Cart اصلاح شود.
