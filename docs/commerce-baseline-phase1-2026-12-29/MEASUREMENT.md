# Phase 1 measurement

These numbers are in-process simulation counts. They are not SQL timings and not Stage timings.

Runtime: .NET 10.0.15 test host, Debug build, 2026-12-29.
Warmup: one unmeasured call before each measured call.
Inputs: synthetic product ids `60000000-0000-4000-8000-{n}`, quantity 12, authorized branch A1, fixed clock `2026-12-29T08:00:00Z`.
SQL count: not measured. No isolated local SQL Server was configured.

## Add products to cart (in-process fakes)

Command: Ordering `CommerceBaselineMeasurementTests`.

| Lines | Discovery quote calls | Selected offer calls | Catalog fact batches | Catalog single facts | Inventory available calls | Engine | Elapsed ms |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| 1 | 1 | 0 | 1 | 0 | 1 | not in this handler | 0.264 |
| 25 | 1 | 0 | 1 | 0 | 25 | not in this handler | 0.125 |
| 100 | 1 | 0 | 1 | 0 | 100 | not in this handler | 0.419 |
| 101 | 1 | 0 | 2 | 0 | 101 | not in this handler | 0.423 |

Catalog facts batch at 100. Inventory availability is still one call per line. The discovery quote is reused when the combined quantity equals the discovery quantity, so selected-offer calls stayed 0.

## Discount engine (in-process)

Command: Engagement `CommerceBaselineMeasurementTests`.

| Lines | Evaluations | SQL | Elapsed ms |
| --- | ---: | --- | ---: |
| 1 | 1 | not measured | 0.118 |
| 25 | 1 | not measured | 0.079 |
| 100 | 1 | not measured | 0.073 |
| 101 | 1 | not measured | 0.080 |

One engine evaluation covers the whole cart size in this simulation. Elapsed time is process time of that evaluation, not database time.
