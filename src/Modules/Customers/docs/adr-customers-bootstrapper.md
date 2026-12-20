# ADR · Customers module composition

## Status

Accepted for Customers.

## Context

The API host owns the application-wide MediatR pipeline, the event bus and HTTP hosting. Customers previously exposed its module registration from Infrastructure, which also registered the Application facade and Presentation endpoints.

## Decision

The host references `OrderPro.Modules.Customers.Bootstrapper` for module registration and the Customers assembly supplied to the shared MediatR scan. Bootstrapper coordinates layer initialization and consumer configuration.

- Application registers the scoped `CustomerApi` and its contract aliases.
- Infrastructure registers persistence, integrations and Inbox infrastructure. It decorates the concrete handlers registered by Presentation.
- Presentation registers endpoints, versioning and inbound Integration Event handlers. It uses the existing versioning extension.
- The host keeps the shared pipeline and passes the existing consumer registration callback to the shared bus configuration.

Command repository contracts remain in Domain and use Domain types. Query repository contracts remain internal in Application and use Application read models. Infrastructure continues to use the shared command repository, UnitOfWork, transaction executor and module-scoped Dapper executor.

## Remaining dependency

`ProcessInboxJob` passes the Customers Presentation assembly to the handler factory. Keep `Infrastructure → Presentation` while the Inbox dispatch implementation is required to remain in place. In a separate Inbox task, let Bootstrapper supply the handler assembly to the existing dispatch path. Remove the project reference after validating consumer registration, handler identity, receipts and retries.

Other modules continue to use their existing composition. This ADR records the Customers pilot within the [Modular Monolith architecture](../../../../docs/adr/0001-adopt-modular-monolith-architecture.md).
