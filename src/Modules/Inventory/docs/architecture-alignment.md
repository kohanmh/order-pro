# Inventory architecture alignment

Status: PASS — source architecture and isolated provider acceptance, 2026-12-30. Branch `fix/agents`, baseline `996d6b60`. Existing Inventory changes from Catalog/Pricing compatibility preserved. No unrelated module migration, commit, push or deployment.

## Completed against Customers reference and migration checklist

- Domain: 13 entities/aggregate roots use shared generic `Entity<Guid>` / `AggregateRoot<Guid>`; business concepts own their source folders. Existing business decisions, validation, ledger semantics and state transitions retained.
- Application: 31 command handlers and 26 query handlers use the intended paths; command ports and all 10 command repositories use shared generic operations; 11 read repositories expose 41 typed SQL methods via the shared read-only Dapper executor. No application direct SQL/EF persistence bypass. Command writes use shared `EfUnitOfWork` with module-specific transaction semantics; `ModuleDbContext` has zero explicit DbSets (14 removed). Read/Write connection configuration and database permission isolation follow Customers.
- Infrastructure folder layout: concept-owned Commands, Queries and EF Configurations (12 EF mapping files moved to their owning concepts), separate Database, Composition, Inbox/Outbox routing adapters; assembly-based EF mapping and snapshot parity verified. Presentation, PublicApi, IntegrationEvents and Bootstrapper are organized by responsibility; bootstrapper owns composition.
- Messaging: shared BuildingBlocks InboxMessages, OutboxMessages and IdempotencyRecords; module schema ownership. Retained stable logical event IDs; opt-in separate deterministic broadcast delivery ID for the translated integration event consumed by legacy Ordering saga. No direct event-bus publishing bypass. Existing append-only movement, route-return and completed operation records retained. Reservation rejection/outcome handled atomically with owning Inbox transaction; idempotency reserved before mutation reads.
- Sync module boundaries: typed PublicApi contracts for Availability, Assistant and Intelligence; Inventory dependencies already use typed APIs; Assistant and MarketingIntel Inventory HTTP paths converted to in-process typed calls with existing authorization and failure behavior. Catalog and Ordering consumers use updated availability contract. No unrelated HTTP paths modified.
- Forward cutover migration preserves historical data. Actual SQL tests verify legacy processed inbox mapping, historical operation fingerprint/receipt preservation, guard against unresolved legacy outbox and duplicate operation keys, and no pending EF model changes. Deployment requires drain and duplicate reconciliation; production untouched.

## Verified on disposable SQL Server and RabbitMQ

- Real command persistence: warehouse and stock create/read/update/archive; lot mutation, concurrent same-key replay/conflict, rollback/retry; purchase receipt, transfer, cycle count, stock movement ledger, reservation/allocation, route return/damage lot. All 41 typed SQL methods exercised. Actual read principal denied INSERT, UPDATE, DELETE; separate write principal. Existing soft archive semantics retained; not changed to physical deletion.
- Real RabbitMQ: Ordering reserve and release events reach Inventory's shared Inbox; Inventory success/rejection/release published to actual Ordering PlaceOrderSaga, with invoice/cancellation outcome verified. Saga state repository isolated/in-memory in this test (not proof of production Redis persistence). Three processed Inbox rows, three published integration Outbox rows and no unresolved message states. Verified duplicate/replay and rollback on SQL; no production broker touched.
- Cleanup: verified zero remaining disposable databases and synthetic SQL read/write logins inside test SQL container. Both exact isolated fixture containers stopped and removed. No business database accessed.

## Final acceptance

| Scope | Architecture | Unit | Contract | Integration | Total |
|---|---:|---:|---:|---:|---:|
| Inventory | 33 | 66 | 4 | 5 | 108 |
| Catalog compatibility | 65 | 177 | 11 | — | 253 |
| Ordering compatibility | 27 | 479 | 24 | — | 530 |
| Assistant compatibility | 2 | 602 | 2 | — | 606 |
| MarketingIntel compatibility | 2 | 33 | 2 | — | 37 |
| Total | 129 | 1357 | 43 | 5 | 1534 |

All 1,534 distinct tests passed, zero failed/skipped. After the final file-only configuration regrouping, full solution Debug build again passed with zero warnings/errors and Inventory architecture (33) and real integration (5) reruns passed. Consumer regressions are focused architecture/unit/contract tests, not full consumer provider suites. Reusable guide updated with configuration folder convention, idempotency locking, broadcast IDs, real-provider boundaries.

No known outstanding Inventory source migration gates. Production cutover and production-specific infrastructure assurance are separate. No next module started.