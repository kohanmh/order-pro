# Business idempotency in Customers

The Application contract `IBusinessIdempotencyStore` uses the scoped `ModuleIdempotencyStore<CustomersDbContext>` and the existing `customers.IdempotencyRecords` table. Reservations lock the unique operation, scope and key tuple. The command completes its reservation in the same SQL transaction as the business mutation. Rollback releases the reservation and the staged changes together. Outbound lookups for Store commands run before the transaction. An initial replay lookup skips the outbound call for completed requests. The transaction rechecks the reservation before changing business state.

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

- V1 mutation receipts already reconciled into `IdempotencyRecords` keep the `customers-mutation` operation and `module` scope. The compatibility lookup checks the original field list and accepts its process-culture or invariant V1 hash. When the old hash used a different culture, or omitted the original actor, the row itself cannot recover that missing information. Review these cases against the deployment history. A mismatch returns a conflict and leaves the historical row intact.
- Existing self-service Store registrations can replay using the original Store fingerprint and coverage snapshot. Existing credit adjustments validate the request against the original ledger entry. The ledger remains authoritative for the adjustment history.
- Store registration commits both receipts with the Store. Verification consumption receipts have no expiration. The postal inquiry cache uses the `v2` namespace because historical stores have no recoverable VerificationId. After cutover, clients with an outstanding V1 inquiry need a new inquiry. Completed V1 operations still replay. Drain old registration replicas during cutover so they cannot process V1 cache entries alongside the new path.
- Complete the existing receipt reconciliation before deploying against historical data. Stop V1 writers and drain in-flight requests before enabling V2 writers. A V1 process cannot see a receipt recorded under a V2 operation name. Preserve the existing rows during rollback or forward recovery.
