# Customers reference architecture

Customers is the validated OrderPro reference module on fix/agents after CUST-13A. Use the existing implementation when choosing a pattern. This reference does not authorize migration of another module. [Repository Rules](../../../../docs/ai/README.md) remain the normative entry point for agents.

## Ownership and composition

The table lists direct production project dependencies, excluding compiler-only analyzer references. Customers denotes the owning module and BB denotes BuildingBlocks. Layer names match the corresponding project suffix.

| Project | Responsibility | Allowed direct references in the Customers reference |
| --- | --- | --- |
| Domain | Entities, aggregates, invariants, domain events and aggregate persistence ports | BB.Domain |
| Application | MediatR commands and queries, validation, coordination, query ports, PublicApi implementation and transaction contracts | Customers.Domain, Customers.PublicApi, BB.Application, Identity.PublicApi, Pricing.PublicApi |
| Infrastructure | EF and Dapper implementations, connection policy, adapters, authorization context and shared messaging registration | Customers.Application, Customers.Domain, BB.Infrastructure, Identity.IntegrationEvents, Ordering.PublicApi |
| Presentation | Routes, API authorization, request/result mapping and inbound event handlers | Customers.Application, BB.Presentation, Identity.IntegrationEvents |
| PublicApi | Specialized consumer-facing contracts and DTOs | BB.Domain |
| IntegrationEvents | Versioned integration contracts owned by the module | No direct project reference |
| Bootstrapper | Assemble layer registrations and provide consumer configuration | Customers.Application, Customers.Infrastructure, Customers.Presentation |

The host registers the shared MediatR pipeline, bus, versioning and global exception handling. [CustomersModule](../src/OrderPro.Modules.Customers.Bootstrapper/CustomersModule.cs) composes Application, Infrastructure and Presentation and passes the handler assembly to Unified Inbox setup. Application owns one scoped facade aliased to the four specialized contracts. Infrastructure never imports Presentation. The [composition ADR](adr-customers-bootstrapper.md) explains the former dependency and its resolution.

At the HTTP boundary Presentation maps expected Results and Errors to the established responses. Unexpected exceptions pass through the host [GlobalExceptionHandler](../../../../src/API/OrderPro.Api/Middleware/GlobalExceptionHandler.cs). Persistence owners classify known provider errors at the approved boundary. Avoid converting arbitrary infrastructure failures into business conflicts or exposing secrets in errors.

## Required rules and enforcement

| Rule | Required pattern and real example | Prohibited pattern | Rationale and practical effect | Enforcement and limits |
| --- | --- | --- | --- | --- |
| Internal HTTP | Customers Pricing and Ordering adapters call PublicApi. [NeshanStoreAddressLookup](../src/OrderPro.Modules.Customers.Infrastructure/Geography/NeshanStoreAddressLookup.cs) is a genuine external HTTP client. | Loopback or gateway HTTP between modules in the host, including forwarding bearer tokens to simulate a boundary. | Preserve explicit ownership and avoid network failure modes in local calls. | Customers LayerTests inspect compiled senders and known inbound routes. Dynamic URL construction can evade route-literal checks. |
| Synchronous communication | [CustomerApi](../src/OrderPro.Modules.Customers.Application/PublicApi/CustomerApi.cs) serves ICustomerDirectoryApi, ICustomerStoreAccessApi, ICustomerCheckoutApi and ICustomersImportApi. Carry the actor or validated session where required. | Referencing the provider implementation, returning EF entities, reviving ICustomerApi or treating inter-module calls as authorization. | Stable DTOs and owner-controlled authorization let providers evolve independently. | Layer and contract checks cover references, facade registration and selected caller gates. Resource semantics require behavioral tests. |
| Asynchronous communication | Bootstrapper wires versioned Identity.IntegrationEvents to Presentation handlers through AddCustomersInboxHandlers. [CustomerMobileConfirmedIntegrationEventHandler](../src/OrderPro.Modules.Customers.Presentation/Customers/Events/CustomerMobileConfirmedIntegrationEventHandler.cs) is an inbound adapter. | Invoking another module's internal handler directly, or publishing around the shared transactional boundary. | Durable enqueue and owned processing let producers and consumers deploy changes safely. | OPP012, composition tests and broker/SQL scenarios cover the known paths. Compatibility and crash windows still require integration checks. |
| Cross-module data ownership | Resolve another module's data through contracts. [StoreQueryRepository](../src/OrderPro.Modules.Customers.Infrastructure/Stores/Queries/StoreQueryRepository.cs) owns Customers reads. | Another module's DbContext, repository, SQL tables, provider connection or internal persistence type. | Avoid coupling to private state and bypassing its policies. | OPP011, project/assembly checks and SQL schema checks guard known paths. SQL grants are an independent deployment control. |
| Save ownership | Repositories using GenericCommandRepository stage changes. [CustomersUnitOfWork](../src/OrderPro.Modules.Customers.Infrastructure/Database/Commands/CustomersUnitOfWork.cs) is the ICustomersUnitOfWork implementation on EfUnitOfWork. | Calling any DbContext SaveChanges overload, a state-manager save, or managing a repository transaction. | One transaction owner commits related changes and handles failure consistently. | OPP001–OPP008 as applicable, compiled persistence checks and ModuleDbContext runtime overrides. Static checks do not prove absence of reflection or external suppression. |
| Read-only Dapper | Query repositories pass explicit Strong or Eventual to IDapperQueryExecutor of CustomersQueryModule. The shared executor validates statement shape and schema. | SQL in handlers, direct Dapper/EF SQL bypass, write SQL on Query paths or downgrading an authorization read. | Preserve data ownership and separate read intent, replica eligibility and write privileges. | OPP003/004/006/009, compiled adapter checks, SQL validator tests and keyed DI. Parser checks complement database grants and deployment verification. |
| Project cycles | Bootstrapper is the composition edge. Customers references provider contracts only. Providers may consume Customers contracts. | Reference cycles, implementation dependencies and recursive PublicApi call chains. | Acyclic project ownership keeps builds and composition deterministic. | Project graph and layer checks guard compile-time edges. Review runtime call paths separately when wiring contracts. |
| Schema isolation | [CustomersDbContext](../src/OrderPro.Modules.Customers.Infrastructure/Database/CustomersDbContext.cs) owns the customers schema and write connection. Keyed read factories own query execution. | Cross-schema Query SQL, shared unrestricted application queries, querying with Write credentials to bypass read policy. | Least privilege and independent migrations protect module persistence. | Startup connection checks, SQL validator and tests verify configuration shape. Destination, grants and replication topology require deployment verification. |
| Unified messaging and business idempotency | Use shared Unified registrations and `IBusinessIdempotency<CustomersWriteModule>` inside the existing business transaction. `GenericBusinessIdempotency<TModule>` owns reservation/completion and explicit resource, void or typed replay; `CustomersOperations` and `CustomersIdempotencyPolicy` own business metadata. See [business idempotency](business-idempotency.md). | Classic Inbox, native MassTransit EF consumer outbox, additional live receipt tables, cache-only receipts or replay by repeating a mutation. | Durable effects, receipt identity, retries and recovery share a predictable lifecycle. | OPP010/012/013, EF model and registration checks, and SQL/RabbitMQ tests. Transport assertions alone do not prove exactly-once external side effects. |

## Persistence and messaging standards

**Command path.** An endpoint, PublicApi or inbound adapter dispatches to the Application handler. Validate input, authorize the requested resource and call Domain behavior. Generic command repositories load and stage tracked changes. Use ICustomersUnitOfWork for ordinary saves and the shared ITransactionExecutor of ICustomersUnitOfWork for explicit, multi-step transactions. Apply authorization checks inside the transaction where the use case requires current write-side state. Keep eligible external lookups outside the transaction, honor cancellation, and repeat mutable checks as required. Rollback undoes changes staged in the transaction, including business receipts and transaction-owned messaging rows.

**Query path.** The handler calls an Application query port. Infrastructure repositories issue parameterized SQL through [DapperQueryExecutor](../../../../src/BuildingBlocks/OrderPro.BuildingBlocks.Infrastructure/Data/Queries/DapperQueryExecutor.cs). The executor validates SQL with ReadOnlySqlValidator and uses the named ReadDatabase route. Strong requires Primary and fails if Primary is unavailable. Use it for current membership, ownership, store grants, order history, eligibility and scoped authorization. Eventual fits non-sensitive directory/reporting paths when the existing policy permits stale data. Checkout is a reviewed read transaction through IReadTransactionExecutor with fixed SQL and lock hints. It still uses ReadDatabase. Query handlers do not depend on write ports.

**Startup and deployment.** Customers Infrastructure validates the required ReadDatabase and WriteDatabase configuration before registering keyed CustomersQueryModule and CustomersWriteModule connections. The catalog must match. Read and Write endpoints may differ and a shared User ID is currently accepted. Dedicated runtime principals and grants are verified operationally. Query and Checkout use Read. EF, Commands, Unified Messaging and Idempotency use Write. In the committed host baseline at 17920549, Local applies Customers migrations and other environments verify the Customers migration history. Follow the [cutover runbook](cutover/customers-production-cutover-runbook.md) for controlled deployment and validate the actual host startup code if an environment-specific override differs.

**Three active tables.**

| Table | Responsibility and transaction boundary |
| --- | --- |
| InboxMessages | Persist the destination delivery and its stable identity before broker ACK. Worker effects and Inbox completion commit together. Duplicate delivery reuses the durable receipt. |
| OutboxMessages | Stage business/domain or integration publication in the same source transaction as the mutation. Dispatch after commit. Broker acceptance and source status updates can be separated by a crash, so delivery may repeat. |
| IdempotencyRecords | Reserve the operation, scope and key; validate the applicable actor, target and fingerprint; then persist completion and the result reference with the mutation. Rollback releases the reservation. Replay returns the established result and avoids repeat effects or lookups where the use case requires it. Postal VerificationId consumption uses its own key. |

The shared claim machinery assigns bounded leases, fences stale completions, and allows expired work to recover. Transient errors retry under the configured policy. Exhausted or permanent failures enter DeadLetter for reviewed recovery. Keep stable MessageId, EventId, contract version, source, destination and handler identity. Default confirmation is None. InboxPersisted confirms durable destination receipt and may precede the business handler's completion. Broker acceptance, destination durability and business completion are distinct. See [Unified messaging ADR](../../../../docs/adr/0002-unified-module-messaging.md) and [operational runbook](cutover/customers-production-cutover-runbook.md).

## Testing evidence and placement

| Customers project | Current inventory | Responsibilities |
| --- | ---: | --- |
| UnitTests | 153 | Domain behavior/invariants, Application decisions, validators, errors and isolated business rules. Keep independent of external processes or infrastructure. |
| ArchitectureTests | 119 | Project/layer edges and cycles, CQRS and repository ownership, DbContext and UnitOfWork, Dapper and read/write policies, PublicApi and HTTP boundaries, Unified messaging and positive/negative Roslyn fixtures. |
| ContractTests | 28 | HTTP body/status/auth, PublicApi and event compatibility, request/response serialization and required permissions. |
| IntegrationTests | 172 | Production DI and real Application handlers, isolated SQL CRUD and independent commit readback, Rollback, authorization, idempotency, deterministic concurrency, RabbitMQ delivery and recovery where applicable. |
| Total | 472 | Inventory after CUST-13A. |

CUST-12H executed all 470 baseline cases once with zero fail/skip. CUST-13A executed seven affected SQL integration cases with zero fail/skip. It added two cases and strengthened the existing registration race assertions. The 472-case inventory has no full-run claim. Coverage below is the original [CUST-12H measurement](../tests/cust-12-final-verification.md), with its original exclusions and no new measurement or threshold.

| Layer | Lines | Branches | Methods |
| --- | ---: | ---: | ---: |
| Domain | 97.25% | 88.01% | 96.11% |
| Application | 90.77% | 74.10% | 98.84% |
| Infrastructure | 93.21% | 82.08% | 94.85% |
| Presentation | 97.28% | 63.22% | 100.00% |
| PublicApi | 70.00% | N/A | 70.00% |
| Bootstrapper | 100.00% | N/A | 100.00% |

Use the [command](../tests/command-persistence-coverage.md), [query](../tests/query-persistence-coverage.md), [Domain, PublicApi and HTTP](../tests/domain-public-api-http-coverage.md) and [enforcement](../tests/architecture-enforcement-coverage.md) matrices to check what each test actually proves. Instrumentation measures execution, not outcome coverage. PublicApi measures executable default bodies and DTO code; implementations are in Application. Shared BuildingBlocks implementation coverage is outside these layer counts.

## Known limitations and technical backlog

- Dynamic inbound HTTP paths and suppression through an external compiler/MSBuild invocation are outside the current static guards. Keep these limitations visible during boundary review.
- Keep production postal cache adapter testing and unexercised provider failure outcomes as follow-up coverage from CUST-12H. The CUST-13A tests reduce identified P1 risk without remeasuring coverage.
- FieldSales route-assignment access before a validated Visit and the Identity malformed mobile/national-code contract require business or provider decisions. Preserve the current authorization and payload behavior until a decision is approved.
- Deployment verification includes SQL principals, correct environment targets, migration history, broker configuration and any outstanding reconciliation. Local test acceptance is not evidence of production deployment.

For another module use the [migration checklist](module-migration-checklist.md) after explicit authorization.

### Strict business idempotency enforcement

See [business idempotency enforcement matrix](business-idempotency.md#idem-01-fix-06-enforcement-matrix) for OPP013/OPP010, exact module opt-in, actual scoped DI, and remaining runtime/integration responsibilities.

## Final Idempotency reference acceptance

The [FIX-08 final architecture audit](idem-01-fix-08-reference-audit.md) supersedes preliminary acceptance/inventory counts. It records exact evidence, 44-command classification, module readiness, verified developer guide and constraints; the nine protected Customers mutations are the reference, not blanket production deployment approval.

IDEM-02 technical policy enforcement: see [Business Idempotency enforcement matrix](business-idempotency.md#idem-02-fix-05-technical-enforcement-acceptance) for OPP014–OPP017, exact symbol ownership, production validation and mapping gates, runtime protection, and bounded semantic limitations. Customers is the technical reference for the shared architecture now adopted across all 14 modules; modules with receipt-backed operations use the shared executor according to their own policy. This document records Customers-specific evidence, not other modules' test results.

The current 44-command Idempotency/state-guard acceptance and per-item import protocol is documented in [IDEM-04 operation coverage](idem-04-operation-coverage.md); the prior nine-command audit is historical evidence, not the current coverage count. The split between stable-key replay, natural-state invariants and non-durable inquiry must be preserved in future migrations.

See the [final idempotency review](idem-final-review.md) for import SQL costs, registration replay checks, capacity estimates and rollout gates.
