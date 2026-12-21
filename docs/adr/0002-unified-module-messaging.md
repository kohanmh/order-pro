# 0002. Own the messaging and idempotency lifecycle per module

Status: Accepted design for OrderPro task 16560. Runtime and migration acceptance are tracked separately.

## Context

Customers has a Legacy Inbox with a Quartz processor, a Native MassTransit EF Consumer Outbox, a module-specific transactional publisher and dispatcher, and domain-event storage. The existing receipt and credit ledger paths use different keys. The Native consumer owns the broker consumption transaction and uses three extra EF tables. A dispatcher acknowledgement only proves that publication completed at the broker boundary. None of these receipts alone demonstrates durable reception in another module.

The inventory includes InboxMessages, InboxMessageConsumers, OutboxMessages, OutboxMessageConsumers, ModuleOutboxMessages, InboxState, OutboxState, OutboxMessage and CustomerMutationReceipts. CreateCustomer, UpdateCustomer, SetCustomerCreditLimit, the administrative Store commands, CreateMyStore and UserRegistered reuse mutation receipts. Credit adjustments and order-related credit mutations also use the business ledger. The reviewed AdjustCustomerCredit replay compares only the CustomerId even though the ledger stores the resulting balance and operation type. Identity still publishes its existing typed contracts and is outside the change.

## Decision

BuildingBlocks provides the active InboxMessages, OutboxMessages and IdempotencyRecords models. Each adopting module owns its DbContext, schema, keys, contracts, migrations and handler identities. No shared DbContext or global Bus Outbox is introduced. Existing modules keep their registrations. The Customers runtime transition is explicit and disallows simultaneous processing modes.

A trusted contract or explicitly addressed envelope is persisted first. Inbox identities are MessageId and stable HandlerKey, with EventId, source and payload comparison across duplicates. Broker ACK occurs after commit. A SQL worker separately claims and invokes the handler. It owns the surrounding local transaction. The existing UnitOfWork saves staged business changes. The worker conditionally marks the Inbox processed before committing, after checking ownership and expiry again. Handler failure, including a failed Result, rolls back that transaction. A separate conditional update records retry or dead letter.

The typed publisher stages Integration Event delivery records on the scoped module DbContext. The same normal save commits business data and Outbox rows. A delivery Id is the stable transport MessageId. Per-destination rows share an EventId. The dispatcher takes a short SQL lease and releases its connection before transport I/O. Only a valid lease can record a publish outcome. Internal Domain Events may be handled locally and must never be published automatically. For Customers, the two unhandled Domain Events are not enqueued by the new runtime. Historical rows are preserved.

None is the default confirmation mode. InboxPersisted snapshots explicit destinations at staging. Each destination commits its Inbox rows and a confirmation Outbox row together. Duplicate originals may cause the same confirmation to be sent again without invoking a business handler. The source matches the confirmation to the original EventId, MessageId and destination. Confirmed is monotonic. Confirmation traffic does not require confirmation. Transport authorization depends on RabbitMQ endpoint and virtual-host permissions, provisioned before release. Application identity checks do not replace broker permissions.

Inbox states proceed from Pending or RetryScheduled to Processing, then Processed, RetryScheduled or DeadLetter. Expired claims can be reclaimed. Outbox states proceed from Pending or RetryScheduled to Publishing, then Published, AwaitingConfirmation, RetryScheduled, Confirmed or DeadLetter. An AwaitingConfirmation timeout affects only that delivery. The SQL clock governs timestamps and leases. Delivery is at-least-once within the bounded recovery policy. Neither FIFO across workers nor exactly-once external effects is promised.

Idempotency uses an explicit operation, non-null scope and key with fingerprint validation, alongside the local transaction. A MediatR behavior would compete with accepted transaction-owning handlers, so handlers use a scoped store where operations are migrated. Existing receipt keys and results must remain readable. The credit ledger remains authoritative for credit movements. No global user uniqueness rule is inferred.

## Migration and compatibility

Protect the original nine tables in a separate archive schema or as a separately reviewed staged operation. The final target schema is independently verifiable. Preserve original IDs, handler identities, states, counters, routing metadata and previous business resources. In particular, processed rows never become pending. Native rows whose consumer identity and serialized envelope cannot be matched reliably, ambiguous receipts and incompatible transport addresses stay intact for reconciliation. No historical message is automatically replayed.

Coordinate queue drain and database mode changes in a separate operational release. Verify the isolated SQL artifact, exact catalog, indexes, transition flags and application compatibility before any rollout. Keep cleanup scripts apart from migration and do not run destructive rollback after target writes. Synthetic contracts can validate cross-module behavior without editing another business module.

## Isolated hardening and archive gate

Keep settlement of historical data outside startup and the EF deployment stream. The read-only reconciliation script reports source row identities and provenance before archival. It deliberately does not guess original transport IDs for classic receipts or stable handler identities from native MassTransit checkpoints. Legacy Inbox and Domain Outbox rows remain inert in the two shared tables. The archive transfers seven compatibility tables with their original rows intact. Unresolved deliverable work and non-equivalent receipts block the transfer. Dormant domain history requires a separate operator attestation.

A guarded, repeatable backfill handles receipts written after the staging migration. It preserves both IDs and the fingerprint and refuses to overwrite a target ID or key. Switch off legacy receipt fallback on all replicas before transferring the tables. EF retains compatibility mappings during the rollout. After unified writes, rollback requires preserving and reconciling the new-format state and broker backlog. A configuration reversal alone is unsafe.

An authenticated RabbitMQ connection is the deployment trust boundary. A received envelope's SourceModule and headers are data claims. Limit write permissions to approved producers on application exchanges, separate topology management from runtime access, and isolate vhosts and credentials. A shared destination exchange cannot distinguish allowed producers solely by the payload's source field. Deployments with different producer trust levels need source-specific broker authorization before enabling confirmation across those boundaries. See [RabbitMQ access control](https://www.rabbitmq.com/docs/access-control).

## Technical closure evidence

A routed confirmation must match an existing integration delivery in the receiving module's Outbox before its Inbox identity is staged. The claim checks the original MessageId, EventId, source, destination, mode and eligible delivery state. The receiver performs this check in the same SQL batch as its Inbox lookup. The confirmation processor validates the original delivery again during its state update.

A matching late confirmation can move a DeadLetter delivery to Confirmed. It preserves DeadLetteredAtUtc as historical evidence, clears retry scheduling and the current failure, and does not requeue the delivery. A repeated confirmation for the already confirmed delivery is harmless. The normal retention policy applies after confirmation.

Autocommit Inbox and Outbox claims establish Read Committed explicitly because a pooled SQL Server session can retain Serializable from a preceding transaction. The durable receiver and local business transaction remain Serializable. Claim SQL continues to use its conditional update and ownership lease.

The optional EnvelopePrefetchCount, EnvelopeConcurrentMessageLimit and InboxWorkerCount configure the existing worker and transport; defaults retain the previous topology and counts. Only one Inbox lane per worker host runs maintenance. Local benchmarks identified durable Inbox contention and confirmation backlog under burst load. Per-stage timing and the companion benchmark JSONL support environment-specific tuning; an agreed operational target is still required.
