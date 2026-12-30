# Business idempotency in Customers

The Application contract `IBusinessIdempotency<CustomersWriteModule>` uses the shared `GenericBusinessIdempotency<TModule>` and `CustomersIdempotencyPolicy`. The executor uses the scoped `IBusinessIdempotencyStore<CustomersWriteModule>` / `ModuleIdempotencyStore<CustomersDbContext>` and existing `customers.IdempotencyRecords` table. Reservations lock the unique operation, scope and key tuple. The executor completes the reserved keys only on a successful staged mutation with completion evidence, inside the existing SQL transaction. OPP013 forbids the raw store and direct persistence request construction in Customers Application. Rollback releases the reservation and the staged changes together. Outbound lookups for Store commands run before the transaction. An initial replay lookup skips the outbound call for completed requests. The transaction rechecks the reservation before changing business state.

## Identity and fingerprints

The scope is `module`. Each use case has its own operation name and keys are trimmed. Use the same key when retrying the same use case. Resource IDs stay in the fingerprint so that changing a target with the same operation and key produces a conflict.

| Operation | Key and result |
|---|---|
| `customers.create-customer`, `customers.update-customer`, `customers.set-credit-limit` | Request key and customer ID. Create includes the actor. |
| `customers.create-store`, `customers.update-store`, `customers.map-store-vendor-branch` | Request key and store or mapping ID. Create includes the actor. |
| `customers.register-unverified-customer` | `user-registered:{EventId:D}`. The record ID stays equal to the event ID. The fingerprint includes the user and names. |
| `customers.create-my-store` | Operation ID. The fingerprint covers the normalized registration request, including actor, customer and verification IDs. The stored Store coverage provides the original response. |
| `customers.consume-store-verification` | Verification ID and the resulting Store ID. The registration fingerprint binds consumption to the original operation, actor, customer and postal code. |
| `customers.adjust-credit` | Request key and credit ledger entry ID. The fingerprint uses the target balance at the domain precision, customer, actor and adjustment description. |

The operation names above select the V2 fingerprint. V2 uses SHA-256 over an ordered UTF-8 JSON sequence. JSON preserves value boundaries and distinguishes null from empty text. Numeric fields use invariant formatting and equivalent decimal scales are normalized for the mutation commands. Keep the order and meaning of fields stable. For a future incompatible fingerprint change, record the new version and keep the previous identity and comparator available during replay. The current Customers operations retain result format 1 and their original receipt fields. ResultVersion is distinct from the fingerprint version.

## Historical replay and rollout

- V1 mutation receipts already reconciled into `IdempotencyRecords` keep the `customers-mutation` operation and `module` scope. For commands without an actor-bound result, the compatibility lookup accepts the original field list with its process-culture or invariant V1 hash. A receipt produced under a different culture can still conflict. A mismatch keeps the original row intact.
- V1 admin CreateCustomer and CreateStore receipts omitted the actor. Current membership, access grants and current resource state cannot prove who submitted the original request. If one of these commands finds a V1 receipt for its key, it returns `Customers.IdempotencyConflict` even when the remaining payload matches. The existing row is preserved and the mutation is never repeated to infer ownership. This remains unresolved for those historical keys.
- V1 unverified registration includes the original user in its fingerprint. Replay requires the original event ID, the exact event key and the matching user-bound fingerprint. An existing historical key with a different record ID is a conflict.
- Existing self-service Store registrations can replay using the original Store fingerprint and coverage snapshot. Existing credit adjustments validate the request against the original ledger entry. The ledger remains authoritative for the adjustment history.
- Store registration commits both receipts with the Store. Verification consumption receipts have no expiration. The postal inquiry cache uses the `v2` namespace because historical stores have no recoverable VerificationId. After cutover, clients with an outstanding V1 inquiry need a new inquiry. Completed V1 operations still replay. Drain old registration replicas during cutover so they cannot process V1 cache entries alongside the new path.
- Complete the existing receipt reconciliation before deploying against historical data. Stop V1 writers and drain in-flight requests before enabling V2 writers. A V1 process cannot see a receipt recorded under a V2 operation name. Preserve the existing rows during rollback or forward recovery.

## IDEM-01 generic execution and response contracts

The module defines stable persisted names and business field selection in `CustomersOperations`, and supplies its scope and existing errors through `CustomersIdempotencyPolicy`. The generic executor validates the key/fingerprint/identity, builds the request, inspects, reserves, decides replay or conflict, stages successful completion, and reports execution metrics. `IdempotencyOperation.Context` lets a future policy explicitly validate actor, tenant, resource or scope inputs; policies that do not handle context reject it. Customers has no additional tenant identity and retains its exact actor-bound digests and historical vetoes.

- Resource replay: format 1, real `ResourceId`; the existing nine Customers operations continue to use this format without serializing their results unnecessarily. MyStore uses the actual Store's authorized original coverage snapshot through its explicit domain callback.
- Void success with no resource: format 2, null `ResourceId` and null `Result`, with explicit completion timestamp. This is completion evidence, not a fake resource identifier.
- Typed response snapshot: schema version 3 or higher, explicit `IdempotencyResponse<TResponse>` with compile-time immutable JSON metadata, stored JSON and optional genuine resource ID. Scalars including Guid, int, long and string, explicit DTOs, collections, and bounded bulk/import summaries are supported. No automatic serialization of arbitrary command responses, domain entities, contexts, exceptions, or runtime type names. Use required fields and a pure `WithValidation` predicate for semantic DTO invariants. `WithHistorical<TStored>` explicitly registers an older typed schema and conversion; unknown versions, malformed/missing JSON or invalid responses fail closed as a conflict, never rerun the mutation.
- Typed contracts validate the stored JSON centrally using the supplied STJ metadata: required members and non-default constructor parameters must be present, as must non-nullable settable members. Nullable fields and explicit optional constructor defaults retain their declared semantics. A present `0`, `false`, empty string, or empty collection is not missing. Nested DTOs and collection elements are checked recursively; a root reference-element collection without member nullability metadata rejects null elements conservatively. Define optional defaults in the DTO contract and reuse the response contract rather than constructing it per replay. A pure `WithValidation` predicate adds business invariants, not structural checks. Historical payloads must first satisfy their own schema; the converted response must satisfy the current schema and validator. Invalid stored snapshots fail closed; invalid new responses raise a technical failure before completion. No global JSON options are changed.
- The existing `Result` column supports at most 2,000 UTF-16 characters. Snapshot serialization exceeding this limit raises a technical failure before completion so the owning transaction rolls back. Large import responses need a bounded summary or separately approved response-storage design, not an automatic new table or truncation.
- `InspectAsync(operation, ct)` returns a typed inspection with Available, Replay, Conflict, Incomplete or InvalidEvidence status. Check `HasResult` before using `Result`; `AfterFailure(error)` preserves the previous dependency-failure recheck policy. MyStore composes an authorized legacy Store lookup for an available receipt. External calls stay outside the transaction; arbitrary infrastructure exceptions propagate.
- `ExecuteAsync(operation, stage, ct)` executes one operation, with a simple callback or an advanced context. Return ordinary Result/Result<T>; the selected storage policy produces technical completion using the shared clock. A declared resource or an explicitly supplied real resource is required for a resource receipt. A secondary key reserves from its own operation definition and completes with primary or independent evidence. Await sequentially, and never let the context escape; use SetCompletionTime only for an existing business timestamp relationship. Transaction ownership, failed-result rollback and exception/cancellation semantics stay with the UnitOfWork.
- `OrderPro.ModuleMessaging` exports bounded execution outcomes and duration (attempt/reserved/staged completion/replay/legacy replay/conflict/incomplete/additional failure/serialization rejection), separately from the established physical store metrics. Only the module marker and bounded outcomes are tags; no raw key, payload, fingerprint, actor or resource ID. Staged completion is not a commit metric.
- Future registration: `services.AddModuleBusinessIdempotency<ExampleWriteModule, ExampleDbContext, ExamplePolicy>();` registers one scoped store, policy and executor. The old two-argument registration remains valid for unmigrated modules. Define a stable operation name and an explicit response contract, then call the executor inside the existing module transaction:

```csharp
var operation = IdempotencyExecution<ExampleWriteModule>.Typed(
    new IdempotencyOperation<ExampleWriteModule>("example.import", key,
        BusinessIdempotencyFingerprint.ComputeVersion2(sourceId, revision)),
    IdempotencyStorage.Snapshot(new IdempotencyResponse<ImportSummary>(3,
        SnapshotJsonContext.Default.ImportSummary)));
return await transactions.ExecuteAsync(unitOfWork,
    async ct => await idempotency.ExecuteAsync(operation, StageImportAsync, ct),
    TransactionIsolation.Serializable, cancellationToken);
```

This is an illustrative future-module example; the DTO/JSON context and existing transaction belong to that module. Add actor, tenant, and resource inputs where applicable and preserve exact historical keys/fingerprints. No automatic receipt expiration/deletion/key reuse. An old binary cannot replay tagged snapshot/void records; coordinate writer adoption and forward recovery.

## Final command classification and module readiness

See the [FIX-08 final audit](idem-01-fix-08-reference-audit.md#4-all-44-customers-commandhandlers) for the exact 44-command classification, remaining decisions, concurrency findings and per-module read-only readiness matrix. All nine existing receipt-enabled handlers use the shared executor. The five create commands without receipts need an approved key/original-response contract if guaranteed ID replay is required; do not activate any additional business key by implication. Unique database constraints, business identity, Inbox and naturally stable state are distinct from receipt-backed original-response replay.

## Explicit result storage policy (IDEM-01-FIX-02)

Select an immutable policy before starting the mutation; the shared executor still owns reservation, validation, serialization and coordinated completion, while the existing UnitOfWork owns rollback and commit.

| Policy | Stored evidence | Replay |
|---|---|---|
| `IdempotencyStorage.NoResponse()` | v2, no ID or payload | Success only; rejects other strategies. |
| `IdempotencyStorage.ResourceReference()` | v1, actual Guid | Same Guid; for existing void-returning commands use `ResourceReceipt()` and retain the original Guid. Explicitly version a typed non-Guid identifier with `ResourceReference(identifierContract)`, using v3+. |
| `IdempotencyStorage.Snapshot(contract, limit)` | v3+, complete typed JSON | Strict current or explicitly registered historical schema. |
| `IdempotencyStorage.CompactSnapshot(response, snapshot, project, reconstruct, equivalent, limit)` | v3+, compact typed JSON | Reconstruct the original result, validate it; before completing, verify equivalence against the actual serialized/deserialized compact representation. |
| `IdempotencyStorage.BusinessReference(contract, reference, read)` | v1, actual durable Guid | Authorized module-owned callback returning original immutable business evidence; missing/mismatched evidence conflicts. No external calls, no rerun. |

Versions 1 and 2 have reserved wire meanings; >=3 is an operation-local typed schema/strategy contract, independent of fingerprint version. Never reuse a version for unrelated schemas. For an explicit strategy change to a later version, `newPolicy.WithHistorical(oldPolicy)` accepts distinct, earlier versions only; retain prior typed readers and validate both old and current representations where applicable. Existing stored version-1 receipts remain compatible; select the appropriate execution definition rather than a legacy specialized executor method. The optional lower limit must be positive and no more than the existing `nvarchar(2000)` capacity; final JSON uses UTF-16 code units (including escapes, supplementary characters and trailing spaces). Lower limits apply to new writes, not previously accepted historical receipts. Oversize causes a technical exception with strategy, actual length and limit only; no payload logging, truncation, automatic switch or completion. The owning transaction rolls back primary/secondary keys, business data and Outbox together. All completion evidence is prepared before any completion is staged.

### Customers storage inventory

| Operation | Return | Existing / selected | Replay source and compatibility |
|---|---|---|---|
| AdjustCustomerCredit | Result | ResourceReceipt v1 | Original credit ledger ID; historical fingerprint/ledger validation. |
| CreateCustomer | Result<Guid> | ResourceReference v1 | Customer ID; actor-less historical conflict retained. |
| RegisterUnverifiedCustomer | Result<Guid> | ResourceReference v1 | Customer ID and original event-ID evidence. |
| SetCustomerCreditLimit | Result | ResourceReceipt v1 | Customer ID; prior digest supported. |
| UpdateCustomer | Result | ResourceReceipt v1 | Customer ID; prior digest supported. |
| CreateMyStore | Result<CreateMyStoreResponse> | BusinessReference v1, existing explicit custom reader | Store ID + original persisted InitialCoverage; actor/owner/fingerprint, separate VerificationId key, preflight and post-commit cache cleanup preserved. |
| CreateStore | Result<Guid> | ResourceReference v1 | Store ID; actor-bound evidence, legacy actor-less conflict. |
| MapStoreVendorBranch | Result<Guid> | ResourceReference v1 | Mapping ID; prior digest supported. |
| UpdateStore | Result | ResourceReceipt v1 | Store ID; prior digest/preflight preserved. |

No Customers operation is switched to v2 or compact storage merely because the HTTP response is empty or large. Example future import: if the contract returns only counts, use a small typed summary; if per-row IDs/errors are contractual (Catalog/Pricing imports), a counts-only projection is incorrect. Either prove lossless reconstruction or reference an existing durable import result (DataImport batch/records only if immutable and authorized). Inventory's RouteReturnReceipt is a domain-reference candidate; Ordering checkout needs the original order/payment/checkout result, never mutable current values. Validate each operation and authorize migration separately. Do not extend schema or add Redis/blob storage. The new policies are generic; their suitability for future commands must be checked, not assumed.
## Simplified public API (IDEM-01-FIX-03)

All nine Customers mutations use the same execution/inspection API. The contract exposes early key validation, scalar or batch inspection, and typed execution. Imports use ordered batch execution within the same transaction owner. Raw request preparation, store statuses, serialization and completion records remain private to the executor. The old specialized replay and Prepare methods, and technical mutation outcome wrappers, are removed.

- CreateCustomer, CreateStore, RegisterUnverifiedCustomer, MapStoreVendorBranch: `IdempotencyExecution<CustomersWriteModule>.Resource(operation)`, ordinary Result<Guid>; Register retains its original business timestamp and replay metric.
- SetCustomerCreditLimit, UpdateCustomer, UpdateStore: `IdempotencyExecution<CustomersWriteModule>.Receipt(operation, IdempotencyStorage.ResourceReceipt(), request.Id)` (use the actual target ID); callback returns Result.Success() only after successful mutation.
- AdjustCustomerCredit: the ledger ID is only known from the business outcome, so context.SetResourceReference(ledger.Id) supplies that real evidence, followed by Result.Success().
- CreateMyStore: `IdempotencyExecution<CustomersWriteModule>.BusinessReference(operation, request.OperationId, read, whenAvailable)` binds the module's authorized original Store/coverage reader to the operation. ReserveAdditionalAsync(verificationUse, ct) consumes the independent verification key; the shared timestamp is set to the creation timestamp. Existing legacy preflight and post-commit cache cleanup remain in Customers.

Normal Create before: `Prepare(...); ExecuteForResourceAsync(...); return IdempotencyMutation.Completed(Result.Success(customer.Id), customer.Id, clock.UtcNow);`
After: `var operation = IdempotencyExecution.Resource(CustomersOperations.Mutation(...)); await idempotency.ExecuteAsync(operation, ...); return Result.Success(customer.Id);` (inside callback).

Normal update: declare resource receipt against the actual target, use the same ExecuteAsync, return Result.Success(). For a typed response use IdempotencyExecution.Typed with one of Snapshot, CompactSnapshot, ResourceReference or BusinessReference storage contracts and return Result<T> directly.

Preflight: `var inspection = await idempotency.InspectAsync(operation, ct); if (inspection.HasResult) return inspection.Result;` A dependency error may be rechecked with `(await idempotency.InspectAsync(operation, ct)).AfterFailure(error)`. This does not authorize mutation without the transaction's reservation. Business-specific authorization and legacy evidence checks remain module-owned.

The common registration reuses the existing clock and scoped executor. Store and technical record construction are blocked by OPP013 in opted-in Application. Other modules continue their existing persistence contracts until explicitly migrated.

## FIX-04 compatibility matrix (captured before refactoring)

All ten persisted identities use scope `module`. Keys trim at identity creation. Current hashes are tagged V2 SHA-256 of ordered JSON-array bytes (compatible untagged hex of the same bytes). For Mutation below, the first array item is the actor GUID or **null**; strings trim, decimals normalize invariant G29, null stays null. Historical `customers-mutation` uses the listed fields without actor, with trimmed delimiter-joined current-culture then invariant candidates; actor-bound creates deliberately have no historical candidates (fail closed). Normalized GUID collections omit empty, deduplicate, sort, then comma join. Distinct null/empty current values remain distinct. All existing receipts keep version 1. No tenant scope is introduced.

| Command / stable name | Key / identity | Exact field order after implicit actor (unless specified) | Response and receipt / history |
|---|---|---|---|
| AdjustCustomerCredit / customers.adjust-credit | trimmed request key, target CustomerId, actor | direct array: CustomerId, normalized domain TargetBalance, ActorUserId, trimmed Description | void + actual LedgerId; untagged digest; no historical identity; special CreditIdempotencyConflict |
| CreateCustomer / customers.create-customer | request key, trusted ActorUserId | uppercased Code, Name, FirstName, LastName, NationalCode, EconomicCode, RegistrationNumber, Phone, Address, PostalCode, OutSourceID, OutSourceStatusID, OutSourceCompanyID, CreditLimit, normalized CategoryIds, IsActive | Guid customer; actor-less V1 veto |
| RegisterUnverifiedCustomer / customers.register-unverified-customer | user-registered:{EventId:D}; RecordId=EventId | UserId, FirstName, LastName | Guid customer; original V1 identity/candidates; distinct events remain distinct |
| SetCustomerCreditLimit / customers.set-credit-limit | request key | CustomerId, CreditLimit, RowVersion | void + CustomerId; V1 candidates |
| UpdateCustomer / customers.update-customer | request key | Id, Code (not uppercased), Name, FirstName, LastName, NationalCode, EconomicCode, RegistrationNumber, Phone, Address, PostalCode, OutSourceID, OutSourceStatusID, OutSourceCompanyID, IsActive, RowVersion | void + Id; V1 candidates |
| CreateMyStore / customers.create-my-store | OperationId:D | direct single string of JSON object: UserId, CustomerId, OperationId, trimmed Name, normalized PostalCode, RoleCode, Phone, Fax, VerificationId (in this order) | original StoreId + InitialCoverage through business lookup; legacy delimiter digest of same JSON string in Store; no historical receipt identity |
| verification / customers.consume-store-verification | VerificationId:D | identical normalized registration payload and fingerprint | independent consumption receipt, StoreId and same completion timestamp |
| CreateStore / customers.create-store | request key, trusted ActorUserId | CustomerId, Name, Code, Phone, Fax, Address, PostalCode, Latitude, Longitude, CityId, TagCode, NfcTagUid, VisitQrCode, Description, DiscountPercent, normalized CategoryIds, PaymentIds, DeliveryIds, IsActive | Guid Store; actor-less V1 veto |
| MapStoreVendorBranch / customers.map-store-vendor-branch | request key | StoreId, VendorId, VendorBranchId, ActualBranchVendorId | Guid mapping; V1 candidates |
| UpdateStore / customers.update-store | request key | Id, CustomerId, Name, Code, Phone, Fax, Address, PostalCode, Latitude, Longitude, CityId, TagCode, NfcTagUid, VisitQrCode, Description, DiscountPercent, normalized CategoryIds, PaymentIds, DeliveryIds, IsActive, RowVersion | void + StoreId; V1 candidates |

The module policy retains IdempotencyKeyRequired and the existing per-operation conflict error. Existing validators/authorization remain in the command paths, including Store registration actor/customer membership before replay and the transaction's recheck, and no new actor in legacy update commands. Baseline representative inputs (fixed GUIDs, Persian Unicode, whitespace, null/empty, decimal scales and ID collection permutations) were executed against the pre-FIX-04 source and captured in 20 fixed vectors across en-US and fr-FR. Current/previous digest bytes match across cultures; historical credit-limit and Store-update candidates differ as expected.

The post-refactor golden test must match all 20 captured vectors byte-for-byte, not regenerate them from the new definitions. The original actor-less historical create veto, primary/secondary keys and legacy Store fingerprint are also checked in isolated SQL.

### FIX-04 developer workflow

Use `CustomersOperations.CreateCustomer(request)`, `UpdateCustomer(request)`, `AdjustCustomerCredit(request)`, `RegisterUnverifiedCustomer(request)`, `SetCustomerCreditLimit(request)`, `CreateStore(request)`, `MapStoreVendorBranch(request)`, and `UpdateStore(request)`. Each accepts its actual command and binds the matching resource/receipt policy; normalized business collections are returned alongside the definition so the handler uses exactly the same canonical data without recomputation. No generic object-array builder is accessible to handlers. The private ordered projection remains solely to preserve the established wire bytes.

`PrepareStoreRegistration(CreateMyStoreCommand)` computes a single explicit ordered nine-property JSON shape rather than serializing the entire Command. Its immutable definition supplies `CreateMyStore(registration, readOriginal, readAvailable)` and `ConsumeStoreVerification(registration)`. The primary callback is typed to Result<CreateMyStoreResponse>; the existing staging Result signal is kept so post-commit cache cleanup does not run on historical replay. The secondary definition binds its real StoreId before reservation and is used for both inspection and `ReserveAdditionalAsync`; independent evidence is prepared at the same completion timestamp. The original domain replay/authorization orchestration remains unchanged.

For future modules use `IdempotencyOperation<TWriteModule>` and `IdempotencyExecution<TWriteModule, TResult>` through `IdempotencyExecution<TWriteModule>` in the owning Abstractions/Idempotency definitions. The executor policy, inspect/execute API and reservation scope all carry the same write marker. A foreign operation cannot be passed to another executor or reservation context at compile time. No marker name is persisted. Keep the module scope stable, use explicit named fields from the authenticated command, and choose storage in the definition. New fields require intentional versioned compatibility review; before changing an existing projection capture golden vectors across cultures and prove historical receipts still replay. Use an opt-in module migration rather than modifying unmigrated modules.

Example of a future module-owned typed definition (only within the approved definitions namespace):

```csharp
internal static IdempotencyExecution<ExampleWriteModule, Result<Guid>> CreateItem(CreateItemCommand request) =>
    IdempotencyExecution<ExampleWriteModule>.Resource(
        new IdempotencyOperation<ExampleWriteModule>("example.create-item", request.Key,
            BusinessIdempotencyFingerprint.UpgradeUntaggedJson(request.ActorId, request.Code.Trim())));
```

The handler only gets the named definition and uses ExecuteAsync inside its existing transaction. OPP013 blocks raw identity/operation construction, direct fingerprint algorithms, storage and execution factories outside Abstractions/Idempotency for opted-in modules, while permitting ordinary domain DTOs and business serialization. Existing raw persistence store contracts remain unchanged for Catalog, Inventory, Pricing, Ordering and Finance; no migration is authorized in FIX-04.

## FIX-05 preflight and replay orchestration

There is one reservation/completion core. The additional ExecuteAsync overload binds the chosen operation, an explicit preflight plan, a strongly typed preparation callback and the existing module transaction owner. It inspects first, prepares only on a miss, passes prepared data to the owner, and gives that owner a bound reservation callback (must be awaited inside its transaction). No independent commit, retry, or nested transaction. The core retains existing SQL locking and response validation. The owner returns after commit/rollback; an explicitly eligible mapped transaction failure is rechecked only then. Unexpected exceptions/cancellation propagate, and no preparation or mutation is automatically repeated by this orchestration.

### Pre-refactor execution inventory / final budget

The table counts logical receipt inspection calls and authoritative reservation calls (each call can contain multiple SQL statements; it is not a measured physical-round-trip benchmark). Before and after have the same planned counts.

| Handler | Initial inspection | Preparation after miss / eligible failure | Reservation and cleanup |
|---|---:|---|---|
| AdjustCustomerCredit | 0 | Existing authoritative ledger lookup inside mutation; same amount and actor bound | Once per existing transaction attempt, preserve credit errors |
| CreateCustomer | 0 | Existing domain checks inside mutation | Existing transaction, resource receipt |
| RegisterUnverifiedCustomer | 0 | Existing event/RecordId and business timestamp | Existing Inbox/transaction ownership |
| SetCustomerCreditLimit | 0 | Existing RowVersion and domain mutation | Existing transaction |
| UpdateCustomer | 0 | Existing RowVersion and domain mutation | Existing transaction |
| CreateStore | 1 primary | Customer, city, category validation; one Ordering PublicApi lookup. Only unavailable/invalid payment or delivery result triggers one fresh primary recheck; other validation failure returns original | Existing ReadCommitted transaction and retry settings |
| UpdateStore | 1 primary | Same validated external preparation; only Ordering result failure triggers one fresh primary recheck | Existing ReadCommitted transaction and stale-row behavior |
| MapStoreVendorBranch | 1 primary | Verify Store and lookup branch once; only vendor-branch mismatch triggers one fresh primary recheck | Existing ReadCommitted transaction, duplicate mapping conflict |
| CreateMyStore | 1 primary (legacy Store lookup on miss) | Authorization first; verification cache, expiry and ownership check, one secondary inspection, city and Pricing lookup. Missing/expired verification, missing city and explicit failed coverage Result: fresh secondary then primary; ownership mismatch or consumed key after inspection: primary only. No provider lookup on confirmed replay | Existing Serializable transaction: registration lock and membership recheck BEFORE primary reservation, independent VerificationId inside same SQL transaction, one mapped plain concurrency failure recheck AFTER rollback, cache deletion only after this request commits creation |

For ordinary dependency failure, CommittedPrimary recheck uses the prior approved behavior (actual replay or conflict supersedes the dependency error; available/incomplete preserves it). MyStore requires PrimaryEvidence or PrimaryAndSecondaryEvidence as applicable, retaining its original behavior: authorize again only when evidence/consumption was found; an unrelated consumed secondary can only cause conflict, never authorize a primary replay. Failure from an explicit coverage Result remains eligible; exceptions, cancellation, invalid definitions and unrelated authorization failures are not caught and retried. Staged completion is distinct from committed outcome. Primary and secondary inspect on the module WriteDatabase (existing authoritative store), using untracked reads; no ReadDatabase replica or new SQL query was introduced. Bound operation request identity is reused through preflight/recheck/reservation.

### Examples
- Simple: ExecuteAsync(operation, stage, token) inside the existing unit of work transaction, no preflight.
- External preparation: ExecuteAsync(operation, IdempotencyPreflightPlan<TWriteModule,TResult>.Primary, PrepareAsync, ExecuteTransactionAsync, ct). Return Ready(preparedData) or Reject(error); owning module selects RejectAndRecheck only for the explicit eligible failed business result. The transaction callback calls the bound reserve delegate on the existing transaction.
- MyStore: explicitly bound secondary in CustomersPreflight.Registration; context.CheckSecondaryAsync checks once, never reserves. After both primary and secondary checks, replay requires the original authorized Store result; transaction-time ReserveAdditionalAsync still owns the independent consumption. Cache cleanup stays in module callback after commit, never on a replay.

Diagnostics add inspected attempt/miss/history, bounded recheck outcomes, secondary claimed inspection and preparation duration using the existing meter (no keys/payloads/identity in labels). Architecture tests prohibit direct technical InspectAsync/AfterFailure in the nine handlers and verify precisely the four prepared execution users. Logical call budgets and actual SQL/HTTP/dependency races are tested without a heavy benchmark.

### IDEM-01-FIX-06 enforcement matrix

Before: OPP013 covered direct raw store/request access in Application by namespace and some builder calls, but did not bind the marker to one configured symbol, allowed definition-folder namespace spoofing, missed raw states/constant fields and nested store receipt types, and broadly rejected cryptographic operations. OPP010/011 already enforced module assembly ownership; compiled handler tests and runtime/store constraints supplied the other layers.

| Violation | Diagnostic | Compile-time enforcement | Architecture / compatibility test | Runtime protection | Remaining limitation |
|---|---|---|---|---|---|
| Raw store, request, completion, result, reservation/status | OPP013 | Signatures, nested generic/delegates, calls, method groups, constructions, conversions, with, properties/fields, typeof | Roslyn negative fixtures, compiled handler references | Scoped underlying store, owning transaction | Reflective/dynamic resolution not generally detectable |
| Arbitrary operation metadata, scope, fingerprint, storage policy | OPP013 | Exact configured definition owner symbols in owning Application assembly; typed execution values permitted | Approved factories + golden FIX-04 vectors | Immutable execution definition and typed replay | Changes inside reviewed definitions require compatibility tests |
| Local hashing / raw technical serializer | OPP013 | Shared builder restriction, known crypto APIs in identifiable fingerprint context, raw storage/serializer symbols | Positive unrelated hashing/JSON, golden values | Exact persisted fingerprints and strict snapshots | Arbitrary custom algorithm or opaque helper cannot generally be inferred |
| Foreign module marker/operation/store | OPP010/011/013 | Assembly ownership plus configured write marker symbol; typed generics, nested arguments | Wrong-marker compilation, negative fixtures, compiled references | Marker-typed executor and store DI | Configuration changes/code outside opted-in modules require review |
| Manual lifecycle, direct receipt persistence | OPP013, OPP001/002/003/004/006/007/008 | Raw technical symbol use rejected in selected Application and Infrastructure; shared mapping/registration retained | Analyzer fixtures, three-table EF model | Reservation ownership, transaction ID, single completion, tracked-state handling | Dynamically built SQL/reflection cannot be exhaustively identified |
| Unauthorized preflight strategy/technical states | OPP013 | Raw status and advanced plan construction/recheck confined to approved definition owners; typed inspect and secondary allowed | Four prepared handlers / five simple; negative and positive fixtures | Central preflight, fresh recheck, bounded context | Business-specific callback logic requires regression tests |
| Duplicate executor/store/policy implementation and registration | OPP013 | Interface implementation and direct DI registration checks | Production service descriptors, actual resolution, scopes, one policy, no replacement | Strict shared registration rejects existing typed/keyed/concrete overrides | Later arbitrary host overrides or reflection require composition tests |
| Invalid result version/snapshot, expired scope, failed secondary, cancellation, rollback | OPP013 for raw access | API encapsulation only for behavior | Existing FIX-01 to FIX-05 regression cases | Strict result structure, evidence validation, payload cap, scope seal/transaction owner | SQL concurrency, crash/rollback and broker validation remain integration responsibilities |

OPP001–OPP012 retain their existing IDs/definitions; OPP013 is extended, not duplicated. All are errors. An exact module opt-in requires the analyzer reference and the globalconfig keys orderpro_persistence_module, orderpro_persistence_idempotency_executor=true, orderpro_persistence_idempotency_write_module (fully qualified marker), and orderpro_persistence_idempotency_definition_owners (pipe-delimited exact types, not namespaces). Include only reviewed operation definitions, policy, preflight and historical evidence collaborators. Do not list handlers or whole namespaces. Add negative/positive tests, actual scoped DI tests, and fixed compatibility vectors before enabling another module. Unmigrated modules retain the existing raw store compatibility path; do not activate strict mode globally.

Examples: injecting IBusinessIdempotencyStore or resolving it with GetRequiredService is OPP013; inject IBusinessIdempotency<OwningWriteModule>. Constructing IdempotencyOperation, calling a fingerprint builder or selecting storage in a handler is OPP013; call the owning typed operation factory. Using IBusinessIdempotency<WrongMarker> is OPP010; use the configured write-module marker. Do not suppress these errors. Arbitrary reflection, dynamic code, a deliberately edited analyzer configuration, or opaque custom SQL are outside the static guarantee.

## Real SQL verification

See [IDEM-01-FIX-07 isolated SQL and RabbitMQ correctness verification](idem-01-fix-07-verification.md) for the twenty-scenario acceptance matrix, committed-state readback, failure windows, and cleanup evidence.

## Final developer guide

See the [final reference audit](idem-01-fix-08-reference-audit.md). The following are the actual compiled API patterns in the independent test-only modules, not new production modules. Full executable examples are in tests/OrderPro.ArchitectureTests/Layers/IndependentIdempotencyModuleTests.cs; substitute only your separately approved module-owned types and fields. Existing CustomersOperations.Customers.cs and CustomersOperations.Stores.cs are the production examples.

A. Register inside the module's actual composition owner: services.AddModuleBusinessIdempotency<TMarker, ProbeDb<TMarker>, ProbePolicy<TMarker>>(). Probe policy owns explicit actor scope and module-specific errors. Keep the module's existing AddModuleCommandPersistence and DbContext binding.

B. Simple create returning real Guid, from a typed factory, executed inside the existing owner:

```csharp
IdempotencyExecution<T, Result<Guid>> definition =
    IdempotencyExecution<T>.Resource(Operation<T>("guid"));
Result result = await services.GetRequiredService<ITransactionExecutor<IProbeUow<T>>>().ExecuteAsync(
    services.GetRequiredService<IProbeUow<T>>(),
    async ct => await executor.ExecuteAsync(definition, _ => Task.FromResult(Result.Success(Resource)), ct),
    TransactionIsolation.Serializable, Ct);
```

The executable test fixture actually stages the resource with SaveAndReplayAsync. Production code uses the typed factory and injected owner, not a service locator; see CreateCustomerCommandHandler.Handle and its StageAsync, which stages customer + membership using the repositories before returning Result.Success(customer.Id). Its invocation is exactly: transactions.ExecuteAsync(unitOfWork, StageAsync, TransactionIsolation.ReadCommitted, retryOnDeadlock: true, cancellationToken: ct).

C. No-response: IdempotencyExecution<T>.Receipt(Operation<T>("void"), IdempotencyStorage.NoResponse()) with ordinary Result.Success() after staging, v2 with no artificial Guid.

D. Typed response: IdempotencyExecution<T>.Typed(Operation<T>("dto"), IdempotencyStorage.Snapshot(Contract<ProbeSnapshot>().WithValidation(value => value.Count > 0))). The contract is new IdempotencyResponse<ProbeSnapshot>(3, JsonTypeInfo<ProbeSnapshot>); use explicitly immutable metadata.

E. Compact: IdempotencyStorage.CompactSnapshot(Contract<string>(), Contract<int>(), text => text.Length, count => new string('x', count), (a, b) => a == b). The fixture's original string contains only repeated x; arbitrary text cannot use length alone. Equivalence is verified against the actual stored/reconstructed representation.

F. Business reference: IdempotencyStorage.BusinessReference(Contract<ProbeSnapshot>(), snapshot => snapshot.Id, async (id, ct) => Result.Success(new ProbeSnapshot(id, (await db.Set<ProbeEffect>().AsNoTracking().SingleAsync(row => row.Id == id && row.Key == "reference", ct)).Amount))). The test reader uses real durable fixture evidence; in a module use an authorized domain port, never direct DB in Application or mutable current provider data.

G. Advanced secondary keys (inside executor staging callback and owning transaction):

```csharp
Result secondary = await reservations.ReserveAdditionalAsync(
    Operation<T>("multi-secondary-a"), IdempotencySecondaryCompletion.ForResource(Resource), ct);
if (secondary.IsFailure)
{
    return secondary;
}
return Result.Success();
```

Use the independent typed receipt definition where available (e.g. CustomersOperations.ConsumeStoreVerification) and never construct technical operations in a handler. Stage the actual business effect before returning success.

H. Prepared operation: use executor.ExecuteAsync(definition, IdempotencyPreflightPlan<T, Result<int>>.Primary, (_, _) => Task.FromResult(IdempotencyPreparation<int>.Ready(11)), executeInTransaction, ct). The fully compiled fixture passes prepared data into the existing owner and awaits the bound reserve callback inside SQL; use explicit eligible RejectAndRecheck only for approved failures. For MyStore, CustomersPreflight.Registration defines the authorized secondary and post-transaction classifier.

I. Historical response: Contract<ProbeSnapshot>(4).WithHistorical(3, Info<int>(), value => new ProbeSnapshot(Resource, value)); For historical fingerprints the actual CustomersOperations.Mutation factory calls BusinessIdempotencyFingerprint.UpgradeUntaggedJson([actor, .. fields.Select(BusinessIdempotencyFingerprint.NormalizePreservingNull)]) and supplies the historical identity/compatible CultureInfo-based digests when ownership is provable. The exact ordered vectors are fixed by CustomersOperationGoldenTests. Never rehash old data merely to make replay succeed.

J. Opt-in: use the exact globalconfig procedure above and the [migration workflow](../../../../docs/ai/workflows/module-migration.md). Enable only on the approved module, enforce exact marker/definition owners, run negative and positive analyzer tests and real SQL verification. Do not retain direct Store calls in opted-in Application. Never manually manage primary reservation, completion, result version, raw serialization or expiry.

The examples are proven by the Alpha/Beta SQL fixture with real isolated stores and scoped registrations. The test-specific fixture type names are not production abstractions. Per module tests must prove compatible keys and hashes, scope/actor/target mismatch, exact replay, row/receipt counts independent of change tracking, failed and canceled execution, secondary keys and Outbox/Inbox effects as applicable.

## IDEM-02-FIX-01: shared key policy

The sole technical key owner is `OrderPro.BuildingBlocks.Domain.IdempotencyKey` (lower layer so the credit aggregate never references Application). Its immutable value is trimmed once per construction; the 160 limit counts UTF-16 code units, not graphemes. Identity and generic executor delegate to it. `IdempotencyIdentity.MaxKeyLength` forwards to it for EF/storage compatibility. The active credit ledger EF mapping and nine public validator limits use the same constant. Operation and scope limits remain separate.

| Input | Existing public raw validator | Canonical technical key |
| --- | --- | --- |
| null, empty, whitespace only (including tabs and Unicode whitespace) | reject | reject |
| leading/trailing whitespace | accepted within raw limit | trimmed |
| internal whitespace, casing, Persian/Unicode/digits, punctuation | preserved | preserved |
| 159/160 UTF-16 units | accepted | accepted |
| 161 normalized units | reject | reject |
| 160 normalized plus surrounding whitespace exceeding 160 raw units | reject | accepted internally |
| 80 supplementary emoji (160 units) | accepted | accepted |

No Unicode normalization, case folding, truncation or new key generation. SQL comparison follows the existing database collation and index, not ordinal .NET equality. Domain-only historical credit calls could store an empty key (filtered unique index excludes empty); keep that behavior with the same optional normalization primitive, but receipt identities always reject missing keys. Ledger lookup and new ledger creation receive the same canonical string that the executor uses. Existing operation keys, `OperationId:D`, `VerificationId:D`, and `user-registered:{EventId:D}` remain unchanged. Other command-specific string normalization is not technical key normalization. Invalid historical identity construction now short-circuits so expected invalid input maps to the existing Result error.

Example: previously `request.IdempotencyKey.Trim()` and independent length checks; now `IdempotencyKey.TryCreate(request.IdempotencyKey, out var canonical)`, with `canonical.Value` used for durable lookup. Keep raw validator order/messages and raw length limit; reusable FluentValidation rule (FIX-02), remaining unrelated hardcoded constraints (FIX-03), scope/fingerprint work and broader analyzer hardening (FIX-05) are separate tasks. Do not edit historical migrations or other modules.

Verification (IDEM-02-FIX-01): full Debug build 0 errors/0 warnings; 285 Unit (including 21 additional key/executor cases, original 20 golden vectors unchanged), 170 Architecture, 28 Contract, 18 focused Integration tests on disposable SQL Server, all passing without skips. The SQL fixture used SQL_Latin1_General_CP1_CI_AS; the mixed-case replay reused the original receipt and credit ledger (25 balance, exactly one ledger and receipt, zero Outbox). Oversized direct handler key returned the existing Result error. Existing tagged/untagged, ledger-history, generated event/registration and independent verification-key paths passed focused tests. No test databases remained; fixture container removed. No full concurrency/performance or RabbitMQ suite repeated for this key-only change; no changes to schema, stored keys, fingerprint or public contracts.

## IDEM-02-FIX-02: validation adapter

Use `OrderPro.BuildingBlocks.Application.Validation.IdempotencyKeyValidationExtensions.ValidIdempotencyKey()` (FluentValidation 11.12.0). Required input delegates to the Domain key's `IsPresent` with the original `NotEmptyValidator` error code/localization; native `MaximumLength` uses `IdempotencyKey.MaxLength` (160 UTF-16 units). This is the same two-failure raw rule: a nonblank key within the raw limit is necessarily valid after canonical trim. No additional key policies, extra failure, mutation, normalization, or dependency on FluentValidation in Domain. Runtime `TryCreate`/Identity validation stays mandatory even for direct calls.

All seven direct validators (AdjustCustomerCredit, CreateCustomer, UpdateCustomer, SetCustomerCreditLimit, CreateStore, UpdateStore, MapStoreVendorBranch) and three Imports (ImportCustomers, ImportStores, ImportStoreVendorBranches) use the extension at the original rule position.

```csharp
RuleFor(c => c.IdempotencyKey).ValidIdempotencyKey();
RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
RuleForEach(x => x.Items).ChildRules(item =>
{
    item.RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    // Existing business rules stay in the module.
});
```

All ten key inputs remain required; no new optional key method. Preserve existing conditional rules (for example import action-dependent customer name/code) and nested indexes. FluentValidation raw input and canonical acceptance intentionally differ for overlong padded keys. Generated EventId, OperationId and VerificationId key formats do not acquire a request key. Native two-error behavior for oversized whitespace, attempted values, severity, state, property names and localized messages remain compatible. The existing pipeline maps failures to ProblemDetails codes/descriptions; it does not expose a new indexed JSON error property. Null import collections already throw in their separate Count predicate; this task preserves the non-key collection contract and does not authorize fixing it.

Verification: Debug solution build 0 errors/0 warnings; 292 Unit, 170 Architecture, 29 Contract = 491 passing, no failed or skipped. Shared and all ten consumer validator tests compare against the original native rules for null/empty/long/whitespace/Unicode/padded keys, full failure metadata, localized messages (en-US/fr-FR/fa-IR), cascade modes, conditional rules and first/middle/last/multiple import failures. Real TestServer Customers credit endpoint with actual registered MediatR pipeline returns original HTTP 400 ProblemDetails/validation codes for missing, whitespace and oversized keys, without invoking the business handler; valid padded input reaches the test handler unchanged and returns 204. Oversized technical key cannot inspect/reserve/prepare via the executor. All original golden identity/fingerprint vectors remain green. SQL/RabbitMQ and heavy tests intentionally not rerun for this validation-only task.

## IDEM-02-FIX-03: authoritative technical constraints

| Constraint | Previous active consumers | Authoritative owner and final consumers | Existing physical limit |
| --- | --- | --- | --- |
| Key | Shared Domain key, validator, Identity alias and ledger | `IdempotencyKey.MaxLength`; canonical/optional ledger validation, shared raw validator, receipt and ledger EF mappings (old Identity alias forwards) | 160 UTF-16 units, nvarchar(160) |
| Operation | Identity normalization and model | `IdempotencyIdentity.MaxOperationLength`, unchanged | nvarchar(100) |
| Scope | Identity normalization and model | `IdempotencyIdentity.MaxScopeLength`, unchanged | nvarchar(160), independent from Key |
| Fingerprint | Shared physical maximum, store-private guard, literal Store registration mapping and duplicate format checks | `IdempotencyFingerprintCapacity.MaxLength` and `Validate`, receipt and Store registration mappings, shared exact legacy/current representation validation | receipt varchar(64), registration nvarchar(64) (Unicode unchanged) |
| Payload | Storage, serializers and EF already shared | `IdempotencyCompletion.MaxPayloadLength`, lower operation-specific limits via `IdempotencyPayloadPolicy`, exact completion evidence and EF mapping | nvarchar(2000) |
| Result version | Typed completion constants; literal 1 in SQL reserve and completion | `IdempotencyCompletion.LegacyResourceVersion` for reservation and completion; generated SQL still contains exactly 1 | int, no schema changes |

Before: `builder.Property(x => x.RegistrationFingerprint).HasMaxLength(64)`; after: `HasMaxLength(IdempotencyFingerprintCapacity.MaxLength)`. Store raw fingerprint validation is now the shared `IdempotencyFingerprintCapacity.Validate(fingerprint)` with the same original nonblank/length contract, not strict algorithm validation for unmigrated modules. Typed versioned validation reuses the established current and legacy wire checks; 64 physical capacity is independent of 64 hex characters (SHA-256 bytes * 2), 47 tagged characters, 32 digest bytes and the 3-character tag. The prior BusinessIdempotencyFingerprint.MaxLength constant forwards to the capacity owner; separating storage metadata from algorithm access permits EF mappings without weakening OPP013. Generation, exact bytes and legacy casing remain unchanged; further generation/tag work is FIX-04.

Other numeric literals are deliberately independent: historical migrations, snapshots, reconciliation and deployment SQL preserve their frozen physical schema; golden fingerprint/receipt and physical metadata tests independently assert exact values; JSON MaxDepth=64 and Inbox/Outbox lengths are unrelated; Customer/Store business field lengths, credit business rules and storage policies remain unchanged. The optional empty credit-ledger key remains valid only for historical domain paths (filtered unique index). Dapper reservation parameters are not explicitly narrowed and schema/index/locking/SQL text remain equivalent. Raw legacy completion APIs retain existing compatibility semantics; typed payload storage continues enforcing the exact physical cap and lower policies.

The SQL Server provider-backed Customers model is checked without a connection, both before and after the refactor: schema/table/column types, effective Unicode and nullability, unique identity keys, filtered indexes, registration fingerprint and ledger mappings, independent physical limits, ResultVersion and pending model changes. Changing a shared constant alone is not a deployed schema change; any future physical capacity change requires separately reviewed migrations and historical compatibility.

Verification (FIX-03): provider-backed metadata and `HasPendingModelChanges()` passed before production edits and again after, with connection closed. Final Debug solution build 0 errors/0 warnings; 304 Unit (12 extra constraint cases), 171 Architecture (one extra provider metadata/drift case), 29 Contract = 504 passed, no failed or skipped; all 20 frozen fingerprint vectors remain valid. No migration/snapshot/project/public contract changes. SQL and RabbitMQ were intentionally not executed; no new runtime database claim is made. FIX-02's unrelated null import collection limitation remains. Other modules are not migrated.

## IDEM-02-FIX-04: versioned fingerprint generation and matching

`BusinessIdempotencyFingerprint` owns the current version (2, derived invariant prefix `v2:`), SHA-256 digest size (32 bytes), Base64 size (44), complete current representation (47), and legacy hex size (64). Physical capacity remains separately owned by `IdempotencyFingerprintCapacity.MaxLength` (64). The compatibility API is unchanged. Current/previous JSON digests share one serialization and hash; `FormatCurrent` and `FormatHex` format the original bytes directly. Before: `Convert.ToBase64String(Convert.FromHexString(Compute(values)))`. After: `FormatCurrent(ComputeJsonDigest(values))`; paired generation hashes once, formats both directly. This removes intermediate hex string/decode allocations, not a measured throughput claim. Legacy delimiter/culture projection still hashes independently because its inputs differ.

`IsVersion2` validates exact length/tag and decoded SHA-256 length with a stack buffer/span (no substring or managed digest buffer); `IsPreviousDigest` recognizes existing hex or tagged candidates. No trim, casing conversion, format repair, unknown-version acceptance, or new version. Ordinal `MatchesExact`, `MatchesAny` and `MatchesApproved` are shared by same-identity receipts, historical-identity lookup and versioned/business evidence. They compare only explicitly provided evidence; valid structure is **not** compatibility, nor does it prove actor/resource/RecordId/completion evidence. Unknown/mismatched stored fingerprint conflicts rather than making an available receipt. Legacy raw store contracts remain permissive within the original physical capacity; strict executor validates current and explicit historical candidates.

| Operation | Current/previous captured bytes | Historical identity/evidence | Key/scope/RecordId |
| --- | --- | --- | --- |
| AdjustCustomerCredit | unchanged | ledger evidence preserved | unchanged |
| CreateCustomer | unchanged | actor-bound and historical conflict preserved | unchanged |
| RegisterUnverifiedCustomer | unchanged | EventId/RecordId and historical candidates preserved | unchanged |
| SetCustomerCreditLimit | unchanged | approved historical candidates | unchanged |
| UpdateCustomer | unchanged | approved historical candidates | unchanged |
| CreateMyStore | unchanged | original Store fingerprint and InitialCoverage | unchanged |
| CreateStore | unchanged | actor-bound and historical conflict preserved | unchanged |
| MapStoreVendorBranch | unchanged | approved historical candidates | unchanged |
| UpdateStore | unchanged | approved historical candidates | unchanged |
| ConsumeStoreVerification | unchanged | independent secondary key and shared registration evidence | unchanged |

The prior 20 operation golden vectors were retained and passed before the refactor; 11 additional JSON representation and two culture-specific delimiter vectors were captured from the verified pre-change code. The module still selects ordered business inputs, normalization and ownership evidence. No changes to StoreRegistrationDefinition JSON ordering or its independently calculated legacy business digest. New version adoption requires a separate approval: freeze golden bytes and historical reader/candidate definitions, confirm storage capacity, specify old/new writer-reader coexistence and rolling deployment (old readers must not receive unsupported writes), validate actual SQL replay and actor/resource evidence, and assess migrations/reconciliation before rollout. Do not silently rewrite receipts.

Verification (FIX-04): full Debug build 0 errors/0 warnings; 309 Unit, 171 Architecture, 29 Contract, 11 focused real isolated SQL Server = 520 passing, zero failed/skipped. Twenty original operation vectors and 13 newly captured pre-change wire vectors passed. SQL tests replayed fixed current and untagged receipts and historical registration/credit/event evidence, and rejected unsupported version and differently cased hex candidates without altering the original receipt IDs, fingerprints, resource references or completion timestamps; no duplicate Customer or Outbox effect. Historical actor/resource conflict and registration recheck paths passed. Model metadata and pending model change tests remained green. Disposable SQL fixture had zero remaining user databases; its dedicated read login and exact container were removed. No RabbitMQ/concurrency/performance suite ran, since the change is fingerprint representation only. No schema, public interface removal, other module changes, commit or push.

## IDEM-02-FIX-05: technical enforcement acceptance

Baseline: OPP001–OPP012 protected general persistence, module boundaries and the owning marker; OPP013 already protected raw Store/lifecycle, exact definition owners, direct receipt SQL/DI and named technical hashing. Key transformations, direct FluentValidation chains, local mapping capacity sources and technical representation/matching were not independently guarded. EF model and golden vector tests already verified physical schema/identity compatibility. The same PersistenceAnalyzer now registers four targeted operation/symbol checks only when the existing module executor opt-in is active.

| Requirement | Diagnostic / semantic coverage | Architecture / runtime / compatibility coverage | Limitation |
| --- | --- | --- | --- |
| Key normalization/validation | OPP014: proven module string key property, direct/conditional/coalesced string operations, length, range, local aliases/simple assignments, bounded helper calls and returns | FIX-01 policy and executor reject invalid keys; golden key/identity vectors | bounded lexical provenance, not full CFG or interprocedural dataflow; arbitrary wrappers/reflection/dynamic not guaranteed |
| Shared FluentValidation | OPP015: real AbstractValidator RuleFor selector and exact shared extension symbol, nested ChildRules, direct manual rules, duplicate native length/required and identifiable Must/Custom predicates | required ten actual validator source paths, original raw/error/cascade/locale/HTTP tests | cannot prove a rule for every hypothetical future DTO or indirect builder graph; actual pilot inventory and review are mandatory |
| Physical constraints | OPP016: semantic EF Property selector -> exact constant owner, known data annotation property/constant and explicit Dapper DynamicParameters size tied to technical value | shared EF source constant assertions + independent SQL Server provider model/column/index/Unicode and no pending model change test | unused/unconnected numeric constants, string SQL/runtime-generated SQL, shadow or indirect mappings, external DB changes not globally provable |
| Scope/identity/receipt | OPP010/OPP013 unchanged: owning marker, exact configured definition types, raw request/reservation/receipt types and access, DI and direct receipt SQL | same typed operation metadata, auth/ownership and transaction tests | no assertion that arbitrary reflection/dynamic/generated code or configuration changes are prevented |
| Fingerprint | OPP013 technical hashing/definition boundary; OPP017 identifiable prefix concatenation/interpolation/recognition, encoding calls and ordinal-equivalence bypass on known fingerprint property | shared current/legacy generation, exact match helpers, 20 operation golden and 13 wire vectors; strict runtime rejection and prior isolated SQL replay evidence | explicit fingerprint context heuristic, bounded/local only; not a general cryptography ban or proof of arbitrary hidden digest construction |
| Storage and replay | OPP013 raw completion restrictions; OPP016 mapping ownership | snapshot/evidence, oversized payload, secondary scope, actual FIX-04 SQL compatibility and prior rollback evidence | physical deployed DB must be separately verified |

Examples: `request.IdempotencyKey.Trim()` -> OPP014; use `IdempotencyKey.TryCreate` or the executor. `RuleFor(x => x.IdempotencyKey).MaximumLength(160)` -> OPP015; use `ValidIdempotencyKey()`. `builder.Property(x => x.IdempotencyKey).HasMaxLength(IdempotencyFingerprintCapacity.MaxLength)` -> OPP016; use `IdempotencyKey.MaxLength` directly. `"v2:" + encodedDigest` in a technical IdempotencyFingerprint helper -> OPP017; use the approved shared generation definition. Existing raw identity/reservation direct use -> OPP013. Independent name/description/code strings and limits, business Guid formatting, unrelated hashing/Base64, legitimate extra conditional rules, prior migrations and golden/physical assertions are unaffected.

Enable a future module only after separate authorization using the existing module, executor, exact write marker and reviewed definition-owner globalconfig keys. No new flag or hardcoded Customers type. The technical checks resolve actual shared/library symbols once per opted-in compilation; targeted operations and bounded (five provenance levels, at most 512 operations per local/helper scan), cancellation-aware semantic inspection avoid whole-compilation or unbounded caches. Existing active opt-in covers Application and Infrastructure; Domain protection remains runtime invariants and architecture/EF tests. This is not a security sandbox: neither reflection, deliberate analyzer removal, dynamic code, arbitrary code generation nor external SQL is fully controlled. No broader Analyzer scope or diagnostic suppression. No physical deployment changes or automatic authorization for another module.

Final acceptance (IDEM-02-FIX-05, Customers only): Gates A Key, B FluentValidation, C technical constraints, D versioned fingerprint, E bounded enforcement all PASS within the stated scope. Actual full Debug solution build 0 errors/0 warnings; 223 Customers Architecture (52 new: 47 negative-only specimens, four positive/mixed checks, one production source gate), 309 Customers Unit, 29 Customers Contract, 17 focused central architecture (CommandPersistenceTests/ModuleTests) = 578 distinct passes, zero failed/skipped. Negative fixtures are compilable C# and assert ID, error severity and location; independent enabled/disabled module and old global diagnostic paths pass. No analyzer test project exists separately; these Roslyn compilation tests are the analyzer suite. The model metadata/drift and all frozen fingerprint vectors remain green. No production persistence behavior changes were necessary; real SQL/RabbitMQ suites were not rerun. Prior FIX-04 real SQL verification remains historical evidence, not a fresh run. The separate pre-existing null import collection predicate issue remains outside this scope. No other module, project, schema, public contract, migration or Analyzer configuration changed; no new suppressions. Full build confirms all unmigrated modules compile. This accepts the pilot reference, not blanket migration or production rollout approval.

## IDEM-03: Result Serialization and Versioning hardening

The existing shared storage policies, response versions (1 real resource, 2 no response, >=3 explicit snapshot), fingerprint and physical 2,000 UTF-16 payload capacity remain unchanged. No new version is emitted by the nine current Customers handlers, which still use the existing format 1 and original business evidence. No schema or API contract change.

- Before, a full snapshot could serialize valid-looking JSON but fail to deserialize it, silently change a DTO member (for example, a get-only property not populated by the reader), or return a different wire result. Four focused regression cases reproduced this in the previous code, including an invalid historical conversion.
- The shared serializer now runs the current reader on the actual bounded JSON, validates the typed result, and compares the writer's re-serialized result ordinally with the newly generated JSON. A failure records a bounded reason (including snapshot_roundtrip_mismatch) and throws before any primary or secondary receipt is completed. Compact storage reuses that validated readback, then independently reconstructs and checks its explicit original-response equivalence. Scalar/non-Guid resource snapshots use the same path. No extra SQL round trip or nested transaction is introduced.
- For semantics intentionally not captured by wire equality (for example a custom converter mapping distinct CLR values to the same JSON), opt into a pure WithRoundTripEquivalence comparison. The comparison is preserved by immutable WithValidation/WithHistorical composition. Wire equivalence cannot prove arbitrary converter/business semantics; contract authors must select deterministic, lossless metadata and test semantic equality where necessary.
- Historical response upgrades and explicit previous storage strategies returning a current snapshot value are checked with the current writer and reader. An unsupported version, unreadable result or invalid upgrade fails through the existing conflict path without re-executing the mutation or rewriting the previous result. Existing compatible JSON formatting, approved old property/reader behavior and historical bytes are intentionally preserved; the strict ordinal comparison is of newly generated wire representations, never the raw historical JSON. Arbitrary callback/programming exceptions remain technical failures, not a reason to reserve again. A historical value is not subject to a smaller new write limit because it is not persisted again.
- For each new version or storage-policy change, register distinct earlier readers explicitly; keep approved historic writer bytes and verify the old payload, current payload, unsupported and duplicate versions, converter behavior, source-generated metadata, rollback and concurrency. Deploy compatible readers before enabling a writer with a new result version. Existing rows and their completion timestamps must remain intact.

Verification (IDEM-03): four regression cases initially failed on the pre-change production implementation and passed after the fix. Seven new Unit cases and one new real SQL integration case. Final complete Debug build 0 errors/0 warnings; 316 Customers Unit, 223 Customers Architecture, 29 Customers Contract, five focused Customers SQL (IDEM-01/02/03), one independent two-marker production SQL executor test = 574 distinct passed, 0 failed/skipped. The new SQL test verified failed conversion rolls back both actual receipt reservations, Customer and Outbox; two independent concurrent correct retries commit exactly one effect and two completed receipts; an explicitly compatible v5 storage reader replays a v4 row and an invalid v5 reader conflicts, with unchanged receipt ID, result/version and completion time. Prior SQL tests cover concurrent snapshot/compact replay and historical invalid/unsupported result evidence. Both disposable SQL runs reported zero remaining user databases and containers were removed. RabbitMQ was not rerun (no event/transport change); no benchmark, schema change, other module adoption, commit or push.

## IDEM-04 operation coverage

See [the full 44-command classification and partial-success import receipt protocol](idem-04-operation-coverage.md). Existing nine receipt-bearing commands and ConsumeStoreVerification are retained; three Import commands now use per-item typed version-2 receipts through the same executor. Natural-key/association invariants use the owning Serializable transaction without fabricating client keys or changing historical responses. Read the rollout and historical-import limits before enabling this in production.

## IDEM-PERF-02 advisory batch inspection

Use `IBusinessIdempotency<TModule>.InspectBatchAsync<TResult>(operations, ct)` when a bulk command must inspect receipts before preparing external dependencies. It returns one typed inspection per input, in the same order, including invalid/duplicate inputs. Empty input executes no SQL. The shared executor chunks eligible valid definitions into at most 500 requests, sequentially, and applies the same key, fingerprint, evidence, replay/version and error rules as scalar inspection. The SQL Server store accepts a single bounded simple-identity batch and resolves only persisted matches via parameterized OPENJSON, using the existing unique identity index and the module write-side connection/ambient EF transaction and command timeout. Required database compatibility level: 130+; the Customers acceptance database is 160. Existing EF identity columns are Unicode nvarchar(100/160/160) using database collation. No schema or migrations are required.

Business-reference readers, historical alternate identities, explicit RecordId and callback-bearing definitions preserve scalar inspection; their additional reads are **not** included in the set-based budget. Same-identity approved previous fingerprints, typed snapshots and resource/no-response receipts remain supported by the common mapper. An unsupported store must implement the bounded batch contract explicitly; it must not silently emulate set-based reads with per-item SQL.

Customers' VendorBranch import uses batch inspection only for non-archive items. Use each `HasResult` to decide whether to prepare Pricing; the original deduplicated PublicApi lookup is outside both the owning write transaction and its transaction-owned import application lock. Inspection does not reserve anything, including duplicate/missing keys. Transactional batch reservation, failed-item release, completion and commit remain authoritative, including a concurrent commit after inspection. Customer/Store imports do not add preflight queries. See [the measured acceptance report](idem-perf-02-batch-inspection.md) and [the per-sample evidence](idem-perf-02-batch-inspection-results.csv).

## IDEM-PERF-03A replay identity lookup (before Batch Reservation)

The scalar Reserve SQL remains authoritative and unchanged. After SQL resolves the receipt's primary key under the existing transaction locks, the shared store uses EF's public LocalView.FindEntry keyed identity lookup rather than enumerating DbSet.Local with FirstOrDefault. Automatic detection is temporarily suppressed only during the synchronous lookup and the caller's prior setting is restored in a finally block; no await occurs inside that scope. Deleted/detached entries are excluded, untracked durable receipts remain untracked, and an incomplete persisted receipt with a tracked staged completion remains Incomplete outside its authorized batch. Existing SaveChanges, completion/release, fingerprint/result rules, transaction ownership and the PERF-01/02 paths remain unchanged. See [the replay optimization report](idem-perf-03-replay-optimization.md) and [the measured samples](idem-perf-03-replay-optimization-results.csv). Batch Reservation is a separate follow-up, not part of this change.


## IDEM-PERF-05 replay regression gate

[Replay and DetectChanges acceptance](idem-perf-05-replay-detectchanges.md) verifies the previous PERF-03A optimization across Customers, Stores and VendorBranch imports and records original and augmented measurements. Keep the synchronous PK lookup and narrowly restored ChangeTracker flag inside the shared store. Full detection is transaction-bounded, not item-bounded; committed receipts are not tracked. Keep the normal UnitOfWork/Outbox save pipeline, exact SQL-authoritative reservation and transaction/retry ownership. Batch Reservation remains separate.
## IDEM-PERF-03 authoritative batch reservation

Inside each existing import transaction, use `ExecuteBatchAsync` with ordered module-owned definitions, a staging callback and an outcome observer. The observer runs before the next item stages, including committed replays that claim a customer code or store pair. The executor alone prepares reservations, restores results, releases failed reservations and stages completion. Definitions requiring historical identity, explicit receipt ID or replay callbacks continue to use their existing scalar/prepared paths.

The shared SQL Server store limits each command to 500 candidates and uses the module write transaction. SQL resolves identity equality using the receipt columns' collations. The first occurrence may reserve in the batch. Later equivalent occurrences first see the earlier business outcome and fall back to scalar reservation when necessary. The transaction owner still controls retries, rollback, SaveChanges, and commit. See [implementation and evidence](idem-perf-03-batch-reservation.md).
