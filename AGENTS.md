# OrderPro Service

This is the repository entry point for AI tools working on the backend. `docs/ai/` is the single editable source for shared Rules, Skills, and Workflows. Read [the guidance index](docs/ai/README.md).

## Always

Read [Core Engineering Principles](docs/ai/rules/00-core.mdc) for every code task. Inspect the owning Module, nearby code, and applicable tests before changing implementation.

All 14 modules now follow the shared BuildingBlocks architecture. Read the [shared infrastructure baseline](docs/ai/rules/12-customers-reference.mdc) for every task that changes architecture, a use case, persistence, messaging, or composition. Customers is the reference implementation, not the only authorized module. Inspect and reuse the existing shared contracts and owner-scoped discovery before writing code; do not recreate infrastructure locally. Use the [validated Customers architecture and testing reference](src/Modules/Customers/docs/reference-architecture.md) for examples and enforcement limits. Apply the [testing rule](docs/ai/rules/09-testing.mdc) to each new or changed production operation and the [verification workflow](docs/ai/workflows/verification.md) before reporting results.

## Select Rules by task

Read only the Rules whose scope matches the work; each Rule begins with an explicit scope statement.

| Work | Rule |
|---|---|
| Project/layer architecture, Module boundaries, or cross-Module contracts | [01-architecture](docs/ai/rules/01-architecture.mdc), [02-modules](docs/ai/rules/02-modules.mdc) |
| Domain model, Entity creation, Aggregate, invariant, or Domain Event | [03-domain, including mandatory Entity inheritance](docs/ai/rules/03-domain.mdc#entities-and-aggregate-roots) |
| Application Command, Query, validation, or PublicApi facade | [04-application](docs/ai/rules/04-application.mdc); also [11-application-slice-files](docs/ai/rules/11-application-slice-files.mdc) when creating/moving/splitting slice files |
| Infrastructure, HTTP adapter, configuration, worker, Outbox/Inbox | [05-infrastructure](docs/ai/rules/05-infrastructure.mdc); [08-integration-events](docs/ai/rules/08-integration-events.mdc) for event processing |
| HTTP endpoint, authorization, response, or OpenAPI | [06-api](docs/ai/rules/06-api.mdc) |
| Schema, EF, Dapper, or migration | [07-database](docs/ai/rules/07-database.mdc); follow the [database migration workflow](docs/ai/workflows/database-migration.md) for migrations |
| Test selection or test implementation | [09-testing](docs/ai/rules/09-testing.mdc) |
| SDK, C#, package, compiler, or analyzer setting | [10-dotnet10](docs/ai/rules/10-dotnet10.mdc) |

## Skills

| Work | Guidance |
|---|---|
| Add a backend Command | [add-command-use-case](docs/ai/skills/add-command-use-case/SKILL.md) |
| Add a backend Query | [add-query-use-case](docs/ai/skills/add-query-use-case/SKILL.md) |
| Change Domain modeling | [domain-modeling](docs/ai/skills/domain-modeling/SKILL.md) |
Skills are conditional on their stated trigger. Do not load every Skill for an unrelated task.

## Workflows

Use the workflow whose trigger matches the request; it supplements the applicable Rules and Skill. Do not load every Workflow for an unrelated task.

| Work | Workflow |
|---|---|
| Add a module or reconcile an explicitly authorized architecture gap | [Module migration](docs/ai/workflows/module-migration.md) |
| Diagnose or fix incorrect behavior | [Bug fix](docs/ai/workflows/bug-fix.md) |
| Add or change an Application Command | [Command](docs/ai/workflows/command.md) |
| Add or change an Application Query | [Query](docs/ai/workflows/query.md) |
| Change a synchronous in-process Module contract | [PublicApi](docs/ai/workflows/public-api.md) |
| Change asynchronous cross-Module delivery | [Integration Events](docs/ai/workflows/integration-events.md) |
| Change EF schema or migrations | [Database migration](docs/ai/workflows/database-migration.md) |
| Implement/deliver an Azure DevOps PBI | [PBI delivery](docs/ai/workflows/pbi-delivery.md) |
| Select and report checks before completion | [Verification](docs/ai/workflows/verification.md) |

## All AI tools

This `AGENTS.md` is the shared entry point for every AI coding tool used with this repository, including Cursor, Codex, and cloud agents. Read the applicable guidance directly from `docs/ai/` using the links above. Do not depend on tool-specific project files or duplicate these instructions in another location.
