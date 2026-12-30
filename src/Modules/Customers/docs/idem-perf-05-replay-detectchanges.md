# IDEM-PERF-05 — Replay and EF Core DetectChanges

## Scope and baseline

Branch `fix/agents`, HEAD `13a3d77e03c0e1ac1554b23916c192cdfa7db0d2`. Preserve the existing working tree, including PERF-01, PERF-02, PERF-03A and PERF-04. PERF-03 Batch Reservation itself is **not implemented**: scalar authoritative reservations remain. Customers is the only pilot. No schema, transaction protocol, retry, application lock, fingerprint, result contract, business behavior, commit, push or deployment changes.

The original high-allocation path was measured and corrected in [PERF-03A](idem-perf-03-replay-optimization.md). This task validates the existing optimization across all three import handlers after PERF-04 rather than introducing a duplicate production implementation. The before/after comparison in PERF-03A isolates the actual old and new lookup while holding PERF-01/02 constant; it is currently the direct evidence of causality. Later measurements are of the current code, and must not attribute effects of PERF-04 or hardware/load changes to the tracker change.

## Source audit and safety decisions

| Path | Finding / decision |
| --- | --- |
| `ModuleIdempotencyStore.ReserveCoreAsync` | SQL `UPDLOCK,HOLDLOCK` resolves the authoritative row and exact PK; new receipts are attached for mutation. The old `Local.FirstOrDefault` performed full automatic detection and enumeration per replay; PERF-03A replaced it with supported `Local.FindEntry(id)`. Suppression is synchronous with finally restoration of the previous flag; never across SQL, callbacks, cancellation waits or SaveChanges. Detached/deleted entries are excluded. SQL completion state controls durable versus staged evidence. Committed replays are not attached. |
| `ModuleIdempotencyStore.RequireNewReservation`, release, completion | Existing owned object and transaction ID are checked; `DbContext.Entry(record)` works on a single entity rather than enumerating the entire tracker. Failed-item release deletes only its owned unfinished record and detaches it; undo on rollback stays with the transaction owner. No change to ownership check, direct SQL or release. |
| `GenericBusinessIdempotency`, `IdempotencyBatch` | Prepared operation identity and fingerprint are validated by the shared executor. Exact staged-result dictionary and SQL-resolved alias lookup are transaction-attempt-bound; the batch rejects other transaction IDs, and each handler creates it inside the retry callback. Only committed receipt evidence may be returned as durable replay. No cross-request cache or shortcut around reservation. |
| `IdempotencyExecution`, `IdempotencyStorage`, `IdempotencyResponse` | All three imports use NoResponse receipts, so their replay does not deserialize JSON snapshots. Typed result read/round-trip and historical readers remain intact. Vendor preflight and reservation each build an operation definition; no evidence justifies caching definitions or changing fingerprint bytes. |
| `EfTransactionExecutor`, `EfUnitOfWork`, `ModuleDbContext`, `UnifiedDomainOutboxInterceptor` | The guards, legitimate save detection and domain-event enumeration are transaction-level. Do not remove them or skip SaveChanges on an apparent replay; it could miss property/relationship changes, concurrency or Outbox. The shared persistence pipeline and analyzers are unchanged. |
| `CustomersBulkImportSession` | Context must be clear of pending work before a chunk; tracker clears on disposal, and failed transactions clear before retries. Customers and Stores retain 200-item chunks; Vendor keeps one transaction. |
| ImportCustomers / ImportStores | Business reads occur before the authoritative per-item reservation under the existing Serializable transaction and application lock. A replay may still materialize business rows; changing this order or trusting advisory inspection would alter the locking/protocol. Per-request claimed code/pair semantics, archived rows, partial success and order stay as-is. |
| ImportStoreVendorBranches | Existing batch inspection excludes unnecessary pricing lookups on completed replay. Database facts are loaded before reservation; PERF-04 makes vendor uniqueness a bounded-key projection rather than N+1, but mapped entities needed for mutations are still tracked. Any selective loading must preserve input ordering and SQL-authoritative decisions; leave it for a separately justified redesign. |
| Diagnostics | Use EF-supported DetectChanges/SaveChanges events, tracking events and SqlClient command events; no `Entries()` in the measurement itself. Count physical SQL commands, not logical API calls. Global automatic detection stays enabled. |

The old vendor 5000-item replay direct A/B comparison (same workload, PERF-01/02): 5006 → 6 full detection passes; 5061.01 → 2.34 ms full detection; cumulative managed allocation 12534.04 → 133.88 MiB; elapsed 9523.43 → 3762.85 ms; 5000 Reserve and 10 Inspection commands unchanged. This means cumulative allocations, not resident RAM. No claim that all SQL or CPU time was ChangeTracker work.

## Changes in this task

- New `IdemPerf05ImportReplaySqlTests.cs`: four real SQL/MediatR cases crossing the 200-item chunk boundary (Customers, Stores, Vendor one store and distinct stores), checking stable persisted receipt/business/outbox state, zero replay Pricing calls, zero tracked durable receipt entities, exact physical reservation commands, transaction count and a transaction-bounded detection budget.
- Extend existing `IdemFinal01AImportBenchmark.cs` with process CPU (whole process, not SQL), allocation/item, peak receipt/non-receipt tracking, execution outcome/duration, successful EF save timing and application-lock SQL timing. On full replay/conflict enforce no receipt attachment, unchanged independent DB state and a bounded full-detection budget. Extra instrumentation is test-only. No production modification.
- Do not sum inclusive execution, SQL, SaveChanges or transaction time; these overlap. App lock command duration includes execution/wait, is not exact lock wait; server aggregate LCK_M/WRITELOG waits are separate. EF supported diagnostic events count full detection only; per-entry local detection is not independently timed here. Fingerprint, individual replay resolution, typed snapshot read/write CPU and listener-only overhead are not independently timed; no invented estimates. Separate earlier baseline and instrumented measurements.

## Verification

Baseline and final Release builds: zero errors and warnings. An intermediate build flagged a new test comment with S125; the comment was removed without disabling any diagnostic. No production modification.
## Current original-instrumentation performance (no production change)

Real isolated SQL Server 2022 Developer 16.0.4295.3, actual migrations, Release, actual DI and MediatR, deterministic synthetic inputs and Pricing fake. 72 core samples (3 repeats × 4 sizes × 3 operations × fresh/replay) and 60 additional samples (mixed, conflict, duplicate, partial, one/distinct-store vendor, distinct replay, archive), all verified. Sizes 200, 201, 1000, 5000. No production code change was made during this validation.

Current 5000-item medians (3 samples per row):

| Operation | Scenario | Wall ms | Items/s | Allocated MiB | Full DetectChanges count / ms | Peak tracked | SQL trips | Transaction total ms |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Customers | Fresh | 6221.86 | 803.62 | 331.87 | 150 / 21.76 | 400 | 5425 | 6183.23 |
| Customers | Replay | 4081.59 | 1225.01 | 175.21 | 150 / 13.71 | 200 | 5150 | 4046.52 |
| Stores | Fresh | 6083.70 | 821.87 | 322.62 | 150 / 19.45 | 400 | 5450 | 6048.68 |
| Stores | Replay | 4112.83 | 1215.71 | 170.67 | 150 / 12.92 | 200 | 5175 | 4083.90 |
| VendorBranch | Fresh | 4282.46 | 1167.55 | 203.62 | 6 / 10.35 | 10000 | 5257 | 4235.86 |
| VendorBranch | Replay | 3716.43 | 1345.38 | 133.56 | 6 / 3.11 | 5000 | 5017 | 3649.54 |

Current 200-item median wall time: Customers fresh/replay 319.40/287.28 ms; Stores 301.99/231.07 ms; Vendor 201.42/274.43 ms. Each has 6 full detection passes. There is no new production change to regress fresh or small-request behavior. The matched PERF-03A A/B separately provides the direct small-request/fresh comparison; do not claim a new causal improvement from these current medians.

Historical filtered 5000-item replay samples in [original import benchmark](idem-import-performance-results.csv) compared descriptively with current 5000-item replay medians above (3 samples each; **not** a controlled A/B because PERF-01/02/03A/04 intervened):

| Operation | Full detection count old → current | Detection ms old → current | Allocation MiB old → current | Throughput old → current | SQL trips old → current |
| --- | ---: | ---: | ---: | ---: | ---: |
| Customers | 5150 → 150 (-97.09%) | 1246.05 → 13.71 | 2168.70 → 175.21 (-91.92%) | 825.07 → 1225.01 | 5125 → 5150 |
| Stores | 5150 → 150 (-97.09%) | 1199.47 → 12.92 | 1912.51 → 170.67 (-91.08%) | 825.72 → 1215.71 | 5150 → 5175 |
| VendorBranch | 5006 → 6 (-99.88%) | 5519.11 → 3.11 | 12633.67 → 133.56 (-98.94%) | 357.16 → 1345.38 | 10006 → 5017 |

The +25 trips for Customers and Stores correspond to the required 25 transaction-owned application locks introduced by PERF-01; 5000 physical Reserve commands remain in every operation, and Vendor has 10 batch Inspection commands, versus zero for Customers/Stores. Peak tracking is bounded by the current transaction rather than a global cache; Vendor's existing 5000-entity business materialization and 10000 fresh peak reflect its single transaction, not per-item committed-receipt attachment.

Current Reserve SQL median durations in the 5000-item replay: Customers 3371.41 ms, Stores 3308.74 ms, Vendor 3355.54 ms. Inclusive store Reserve/replay durations 3540.78, 3479.66, 3522.45 ms respectively. Full detection is now at most 0.34% of wall time for these medians. Additional SaveChanges suppression, lookup caching or replay-specific transaction changes are not justified by this evidence; the next measured bottleneck is scalar reservation SQL. Implement Batch Reservation only as its separate authorized task.

Raw runs: `%TEMP%/OrderPro-Perf05-current-8b320465662f4eaf93886267a8bc355f/core` and `other`; all 132 verified; zero XE dropped events/buffers and zero residual user catalogs in both runs. CSV will include final concurrency and augmented instrumentation measurements.


## Correctness and concurrency

Real SQL Server regression tests and source/architecture checks (not benchmark harness execution counts):

| Suite | Passed | Failed | Skipped |
| --- | ---: | ---: | ---: |
| Customers UnitTests (complete) | 336 | 0 | 0 |
| Customers ArchitectureTests (complete) | 226 | 0 | 0 |
| SQL Idem01–Idem08 selected | 39 | 0 | 0 |
| SQL Perf02–Perf05 selected, including four new replay gates | 12 | 0 | 0 |
| SQL persistence / CRUD / relationship / commit failure selected | 7 | 0 | 0 |
| SQL import lock verification | 1 | 0 | 0 |
| Independent BuildingBlocks Idempotency SQL architecture fixture | 1 | 0 | 0 |
| Total distinct regression checks | 622 | 0 | 0 |

All 72 concurrency scenarios pass: 3 import operations, 200/1000 items, 1/2/4 callers and independent/identical/conflicting/overlap. The original strict gate checks every scenario, no failed requests, zero SQL deadlocks, correct committed business and receipt counts, no duplicate mutation or incomplete receipt and no new Outbox effects. The separate lock test proves exclusive ownership and release on commit and rollback. SQL test fixture cleanup found zero residual user catalogs. No broker path was changed; the SQL tests verify atomic Outbox staging, not a new RabbitMQ delivery acceptance run. This result is an isolated technical acceptance, not Production load verification.


## Augmented independent verification

18 additional samples are verified (200 and 5000 fresh/replay, plus two extra 5000 replay repetitions per operation). All normal 5000 replay rows have zero tracked receipt entities and 5000 calls to Reserve. Independent readback verifies immutable completion timestamps, RowVersion/mapping state, receipt and Outbox state, and zero Pricing calls. There are no XE dropped events, residual catalogs or deadlocks.

Augmented instrumentation, median of three measured 5000-item replay samples:

| Operation | Wall ms | Whole-process CPU ms | Allocated bytes/item | Peak tracked receipts / nonreceipts | EF save count / ms | App-lock SQL ms | Executor inclusive ms | Reserve SQL ms |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Customers | 4017.59 | 1296.88 | 36998 | 0 / 200 | 25 / 15.60 | 20.40 | 3433.44 | 3251.61 |
| Stores | 4055.53 | 1156.25 | 36039 | 0 / 200 | 25 / 20.33 | 19.24 | 3503.83 | 3316.70 |
| VendorBranch | 3795.69 | 859.38 | 28522 | 0 / 5000 | 1 / 2.95 | 0.89 | 3585.23 | 3402.92 |

Fresh 5000-item single samples showed 200/200 receipt/nonreceipt peak for Customers and Stores, and 5000/5000 for Vendor. All three validators cap import inputs at 5000. These counters are event-based and measure the peak per context, not a sum across concurrently active contexts. They do not scan the tracker. App-lock command duration is inclusive of SQL execution and any wait, not an isolated wait timer. The executor, EF save and SQL measurements overlap and must not be added together. The original high-allocation behavior is absent; the augmented median allocations (176.42, 171.85 and 136.00 MiB) confirm the prior results without relying on a global detector switch.

Raw augmented data: `instrumented-core` and `instrumented-repeat` in the same disposable run root; [all samples CSV](idem-perf-05-replay-detectchanges-results.csv).


## Archive-only completion and final acceptance — PASS

The benchmark now exercises archive-only Customers and Stores as well as VendorBranch. The two retained-entity paths verify actual SQL customer soft-delete and store deactivation (all selected rows retained but inactive), rather than expecting a physical delete as with vendor mappings. Eight additional scenarios (200, 201, 1000, 5000 for both operations) passed with exact receipt counts and independent state checks. The 5000-item archive samples completed in 5012.76 ms (Customers) and 5045.65 ms (Stores), 10000 completed receipts in each fixture after seeding plus archive. The final archive harness build also passed with zero warnings/errors after replacing analyzer-rejected conditional SQL assignment with literal statements in explicit branches and removing redundant null suppression; no rules were disabled.

**Final result:** 622 distinct regression tests passed (0 failed, 0 skipped); 230 measured scenarios verified (158 performance/correctness, including augmented and archive runs, and 72 concurrency). Zero SQL deadlocks, failed requests, incomplete/duplicate receipt effects, XE drops and leftover disposable catalogs/container instances. Final Release build 0 errors/0 warnings. The preexisting PERF-03A optimization meets the historical threshold in the current implementation; no further production change solely to satisfy the old percentage target. No code change in other modules, schema change, commit, push or deployment.

Changed files for this task only:
- `src/Modules/Customers/tests/OrderPro.Modules.Customers.IntegrationTests/IdemFinal01AImportBenchmark.cs` (test-only instrumentation, replay and archive assertions).
- `src/Modules/Customers/tests/OrderPro.Modules.Customers.IntegrationTests/IdemPerf05ImportReplaySqlTests.cs` (four regression checks).
- `src/Modules/Customers/docs/idem-perf-05-replay-detectchanges.md`, `idem-perf-05-replay-detectchanges-results.csv`, and the link in `business-idempotency.md`.

Reproduction: build Release; run `Run-ImportBenchmark.ps1` with sizes 200,201,1000,5000, three repetitions fresh/replay, one for other scenarios, and separate `-VerifyConcurrency`. Archive is now supported for all three imports. Raw evidence in `%TEMP%/OrderPro-Perf05-current-8b320465662f4eaf93886267a8bc355f`, including all individual sample outputs, XE aggregates, cleanup logs, baseline/final build and regression logs. CSV includes separately labeled original and augmented instrumentation cohorts. No P95/P99 claim made from three samples.

**Next:** IDEM-PERF-03 actual Batch Reservation (not PERF-03A), then IDEM-PERF-06 final benchmark. Current scalar SQL Reserve is still 5000 commands per 5000 distinct requests; its ~3.3-second measured replay SQL duration is the next opportunity. Do not start it as part of this acceptance.
