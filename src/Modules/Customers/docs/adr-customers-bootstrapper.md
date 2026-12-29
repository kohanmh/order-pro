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

## Resolution

The temporary Infrastructure-to-Presentation project dependency was removed when Unified Inbox replaced the legacy dispatch path. Bootstrapper now supplies the Presentation handler assembly to Customers Infrastructure through AddCustomersInboxHandlers. Infrastructure depends on the permitted event contracts and shared infrastructure, and the composition Architecture tests enforce the current dependency list. See the [Customers reference](reference-architecture.md) for current wiring.

Other modules continue to use their existing composition. This ADR records the Customers pilot within the [Modular Monolith architecture](../../../../docs/adr/0001-adopt-modular-monolith-architecture.md).
