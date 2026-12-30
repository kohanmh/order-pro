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

The operation names above select the V2 fingerprint. V2 uses SHA-256 over an ordered UTF-8 JSON sequence. JSON preserves value boundaries and distinguishes null from empty text. Numeric fields use invariant formatting and equivalent decimal scales are normalized for the mutation commands. Keep the order and meaning of fields stable. For a future incompatible fingerprint change, record the new version and keep the previous identity and comparator available during replay. `ResultVersion` currently describes the stored result format and stays at 1.

## Historical replay and rollout

- V1 mutation receipts already reconciled into `IdempotencyRecords` keep the `customers-mutation` operation and `module` scope. For commands without an actor-bound result, the compatibility lookup accepts the original field list with its process-culture or invariant V1 hash. A receipt produced under a different culture can still conflict. A mismatch keeps the original row intact.
- V1 admin CreateCustomer and CreateStore receipts omitted the actor. Current membership, access grants and current resource state cannot prove who submitted the original request. If one of these commands finds a V1 receipt for its key, it returns `Customers.IdempotencyConflict` even when the remaining payload matches. The existing row is preserved and the mutation is never repeated to infer ownership. This remains unresolved for those historical keys.
- V1 unverified registration includes the original user in its fingerprint. Replay requires the original event ID, the exact event key and the matching user-bound fingerprint. An existing historical key with a different record ID is a conflict.
- Existing self-service Store registrations can replay using the original Store fingerprint and coverage snapshot. Existing credit adjustments validate the request against the original ledger entry. The ledger remains authoritative for the adjustment history.
- Store registration commits both receipts with the Store. Verification consumption receipts have no expiration. The postal inquiry cache uses the `v2` namespace because historical stores have no recoverable VerificationId. After cutover, clients with an outstanding V1 inquiry need a new inquiry. Completed V1 operations still replay. Drain old registration replicas during cutover so they cannot process V1 cache entries alongside the new path.
- Complete the existing receipt reconciliation before deploying against historical data. Stop V1 writers and drain in-flight requests before enabling V2 writers. A V1 process cannot see a receipt recorded under a V2 operation name. Preserve the existing rows during rollback or forward recovery.
