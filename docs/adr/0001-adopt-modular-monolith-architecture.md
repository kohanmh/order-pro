# 0001. Adopt Modular Monolith Architecture

Date: 2026-11-22

## Status

Accepted

## Context

OrderPro is a multi-module business platform (Identity, Catalog, Pricing, Ordering, Customers, Inventory, and related areas). We need one deployable backend that still keeps clear module boundaries, supports async workflows, and stays testable as the product grows.

We considered a distributed microservices split early, a classic layered monolith with shared models, and a modular monolith. Microservices would add operational cost before the domain boundaries are stable enough. A classic layered monolith would make cross-feature coupling easy and hard to reverse. A modular monolith gives us module ownership today and leaves a path to extract services later if needed.

Inside each module we also need a consistent internal style: Clean Architecture & Slice Architecture layers, enforced dependency rules, and a practical stack for persistence, cache, messaging, identity, and observability.

## Decision

We will build OrderPro as a **Modular Monolith**.

### System shape
- One solution and one primary API host, composed of vertical modules.
- Each module owns its domain, application use cases, infrastructure, and presentation/endpoints.
- Modules communicate through explicit contracts (application APIs / integration events), not by reaching into another module’s database or internals.
- We will keep **Enforcement Architecture** rules so illegal dependencies are caught in CI and reviews (module boundaries, layer direction, no cross-module infrastructure shortcuts).

### Style inside each module
- We will follow **Clean Architecture** inside modules:
  - Domain at the center
  - Application around it (commands, queries, handlers)
  - Infrastructure and Presentation/API at the edges
- Dependencies point inward. Domain does not depend on EF Core, Dapper, Redis, or HTTP.

### Platform stack
- **SQL Server** as the system of record.
- **EF Core** for writes, domain mapping, and schema ownership.
- **Dapper** for focused read queries and reporting-style handlers where a thin SQL path is clearer.
- **Redis** for cache and short-lived shared state.
- **RabbitMQ** for asynchronous messaging and integration events (**Event-Driven** flows between modules).
- **Seq** for structured log search and operational diagnostics.
- **Keycloak** for authentication and identity provider concerns.

### Event-driven behavior
- Cross-module side effects that can be eventual use integration events over RabbitMQ.
- Critical hand-offs stay reliable with outbox/inbox (or equivalent) patterns where the module already requires them.
- Synchronous calls stay limited to cases that must complete in the same user request.

## Consequences

### Positive
- Teams can own modules without splitting deployables too early.
- Clean Architecture keeps business rules testable and free of framework noise.
- Enforcement rules reduce accidental coupling between modules and layers.
- EF Core + Dapper lets us choose the right tool for writes vs reads.
- RabbitMQ supports async workflows without forcing a full microservices network.
- Redis, Seq, and Keycloak cover cache, observability, and identity with clear roles.

### Negative
- A modular monolith still shares one release train; a bad deploy can affect all modules.
- Boundary discipline requires ongoing enforcement; without it the codebase drifts into a distributed ball of mud.
- Running both EF Core and Dapper means two data-access styles to learn and review.
- Event-driven flows add eventual consistency and harder end-to-end debugging.
- Keycloak and RabbitMQ add operational dependencies beyond the database.

### Neutral
- This ADR records the baseline system style. Later ADRs should cover narrower choices (for example API style, outbox details, module extraction criteria, or specific caching policies).
- The previous working title “traditional layered architecture” does not describe this decision; Modular Monolith is the accepted system style.
