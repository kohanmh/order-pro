# Customers idempotency final review

## IDEM-FINAL-01 — Import SQL audit

Source baseline `13a3d77e`. The table counts explicit receipt database calls on one successful attempt with valid distinct keys. A Dapper reservation uses a single QueryMultiple command even when the SQL batch inserts and reads. EF completion writes, transaction control, business reads, retries and provider internals are excluded. These are source counts, not measured latency or total SQL round trips.

| Input | Transaction count | Receipt inspections | Reservations | Other work |
| --- | ---: | ---: | ---: | --- |
| N customers | ceil(N/200) | 0 | N | Per chunk load IDs, codes, archive stores and code owners |
| N stores | ceil(N/200) | 0 | N | Per chunk load customers, optional cities, IDs, pairs and code owners |
| N vendor mappings including A archives | 1 for N > 0 | N − A | N | Three bulk reads plus one list per distinct existing store, even on replay |

For 201 fresh non-archive mappings across 201 existing stores, expect 402 receipt calls and 201 per-store loads. For 201 customers expect 201 receipt calls over two transactions. Previously committed replays still reserve and inspect as applicable but skip mutations. A failed newly reserved item adds a DELETE. An exact staged duplicate can skip reservation within its transaction. SQL aliases may still reach the store. Deadlock retry repeats transaction work. Pricing receives at most one batched lookup per vendor request and none for all-archive or fully recognized replays.

Evidence follows the three import handlers, CustomersOperations.Imports, GenericBusinessIdempotency.ExecuteAsync with IdempotencyBatch, ModuleIdempotencyStore and StoreCommandRepository.ListVendorBranchesAsync.

Before optimizing, capture SQL client calls including Dapper and EF on an isolated catalog for 1, 200 and 201 items, same versus distinct stores, fresh, replay, mixed conflicts and rejected items. Record transaction duration, lock waits, rows, Pricing calls and latency percentiles separately. Compare bulk store loads first if dominant. If inspections dominate, evaluate set-based preflight while retaining authoritative transactional reservation, SQL collation, original item ordering and rollback boundaries. No timing benchmark or change to transaction semantics in this audit.

## IDEM-FINAL-02 — Registration replay

CreateMyStore validates the persisted InitialCoverage after the existing customer and fingerprint checks. The current writer emits all five PricingCoverageMatch properties, including null branch values. A valid empty array remains a successful result. Missing constructor fields, duplicate JSON properties, malformed data, null items, empty vendor IDs, blank vendor names, negative counts or a unique match without a usable branch fail replay with Customers.IdempotencyConflict. The live Pricing response is validated before mutation. Query display retains its tolerant fallback and cannot establish replay eligibility.

Before rollout sample historical snapshots by writer generation in an isolated copy. If a legitimate older shape is found, add an explicit compatibility case with golden evidence before rollout. Preserve damaged evidence and reconcile against the original registration. Current Pricing coverage cannot establish the original result.

## IDEM-FINAL-03 — Retention and import cutover

ModuleIdempotencyStore.CompleteVersioned leaves ExpiresAtUtc null. UnifiedMessagingMaintenance only deletes completed expired rows. Keep this behavior. Deleting a receipt could allow a late retry to repeat a credit adjustment or overwrite newer imported data. The unique index on operation, scope and key remains part of capacity planning.

1. Capture daily counts by operation and result version, incomplete count and oldest incomplete age, rows with expiry, table and index allocated bytes and free space. Compare equivalent intervals before and after a representative import. Avoid exporting keys, payloads or fingerprints.
2. Forecast additional rows as days × daily newly committed unique receipts, including the separate verification consumption where applicable. For example, 10,000 new successful item keys per day add 3.65 million rows in 365 days. Multiply by measured incremental data and index bytes per receipt. Budget log, backup and maintenance space separately. Replays and rolled-back reservations add no permanent rows.
3. For each source record the last acknowledged batch and item checkpoint before enabling the new writer. Drain old retries or quarantine uncertain items. Reconcile those against source acknowledgments and target business state before resubmitting. A pre-cutover import has no receipt and could run again. Never infer historical success from today's row or fabricate fingerprints. Keep source keys stable across retries.
4. On rollback pause ingestion, preserve checkpoints and receipts, and reconcile in-flight batches before resuming with a compatible writer. An older writer may ignore receipts. Any TTL requires approved replay horizons per operation, including delayed retries, offline clients, restore and reprocessing windows, plus expiry-boundary and recovery verification. No expiry, backfill or destructive repair is enabled here.

## IDEM-FINAL-04 — Reference acceptance

The [operation inventory](idem-04-operation-coverage.md) classifies 44 handlers. Twelve use the typed executor including three per-item imports. Fourteen use natural-key or association guards, seventeen rely on state or transaction checks and one is an expiring inquiry. The latter 32 have no general original-response guarantee. Requiring historical responses for the 31 state-changing commands needs an explicit stable request identity. Confirm postal provider billing and retry policy separately. Inbox deduplication and Outbox delivery do not settle either question.

Reuse [the shared policy](business-idempotency.md) for a future authorized pilot. Require module-owned operation names, scope, authorization on replay, stable keys, snapshot or reference compatibility, scoped DI, own schema and transaction, analyzer opt-in and focused concurrency, rollback and replay evidence. Keep cross-module lookups behind PublicApi. No other module has been migrated by this review.

Source review is complete. Historical IDEM-04 results predate this change. Current runtime acceptance remains open for the added cases in StoreCoverageOutcomeTests and CustomersCommandPersistenceSqlTests, import measurements and environment-specific capacity and cutover verification.
