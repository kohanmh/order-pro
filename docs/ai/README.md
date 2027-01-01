# Shared AI guidance

`docs/ai` is the single source for repository-specific engineering guidance. The repository-root `AGENTS.md` is the shared entry point for AI tools; it directs each task to the relevant Rule, Skill, and Workflow here. Keep tool-specific copies out of the source of truth.

## How to use this guidance

1. Start with the repository-root `AGENTS.md`.
2. Read `00-core.mdc` for every code task and the Rules whose scopes match the change.
3. Use a Skill for its stated implementation task and a Workflow for its stated sequence. They supplement Rules; they do not replace them.
4. Inspect the owning Module, nearest correct example, and applicable tests. Existing code records current behavior but does not automatically authorize repeating a defect.
5. If applicable instructions conflict, follow the user's explicit scope first and report unresolved conflicts rather than silently choosing one.

Rules are stable engineering constraints. Skills provide focused implementation guidance and examples. Workflows sequence recurring tasks. Avoid loading every document for an unrelated task; follow the triggers below.

## Rules

| Topic | Rule |
|---|---|
| Core principles and guidance precedence | [00-core.mdc](rules/00-core.mdc) |
| Layers, project references, and architecture tests | [01-architecture.mdc](rules/01-architecture.mdc) |
| Module ownership and communication | [02-modules.mdc](rules/02-modules.mdc) |
| Domain models and invariants | [03-domain.mdc](rules/03-domain.mdc) |
| Application use cases and entry paths | [04-application.mdc](rules/04-application.mdc) |
| Persistence, workers, resilience, and configuration | [05-infrastructure.mdc](rules/05-infrastructure.mdc) |
| HTTP, authorization, responses, and OpenAPI | [06-api.mdc](rules/06-api.mdc) |
| EF, Dapper, schemas, and migrations | [07-database.mdc](rules/07-database.mdc) |
| Domain/Integration Events, Inbox/Outbox, and idempotency | [08-integration-events.mdc](rules/08-integration-events.mdc) |
| Test selection and design | [09-testing.mdc](rules/09-testing.mdc) |
| .NET and C# conventions | [10-dotnet10.mdc](rules/10-dotnet10.mdc) |
| Application slice layout | [11-application-slice-files.mdc](rules/11-application-slice-files.mdc) |
| Mandatory shared infrastructure baseline; Customers examples | [12-customers-reference.mdc](rules/12-customers-reference.mdc) |

## Skills

| Task | Skill |
|---|---|
| Add a backend state-changing Command | [add-command-use-case](skills/add-command-use-case/SKILL.md) |
| Add a backend read-only Query | [add-query-use-case](skills/add-query-use-case/SKILL.md) |
| Add or change Domain modeling | [domain-modeling](skills/domain-modeling/SKILL.md) |

Use only the Skill matching the requested work. A Skill's HTTP, PublicApi, or event guidance is conditional on the requested entry path.

## Workflows

| Workflow | Use when |
|---|---|
| [Module migration](workflows/module-migration.md) | Add a module or reconcile an explicitly authorized architecture gap using the Customers reference. |
| [Bug fix](workflows/bug-fix.md) | Diagnose or fix incorrect backend behavior or a regression. |
| [Command](workflows/command.md) | Add or change an Application Command. |
| [Database migration](workflows/database-migration.md) | Change an EF model, database schema, or migration. |
| [Integration Events](workflows/integration-events.md) | Change an asynchronous cross-Module event, Inbox, Outbox, or delivery behavior. |
| [Azure DevOps PBI delivery](workflows/pbi-delivery.md) | Implement or deliver an Azure DevOps PBI. |
| [PublicApi](workflows/public-api.md) | Add or change a synchronous in-process Module contract. |
| [Query](workflows/query.md) | Add or change a read-only Application Query. |
| [Verification](workflows/verification.md) | Select and report checks before completing implementation or documentation work. |

## Shared architecture baseline (all modules)

All 14 existing modules have adopted the shared architecture. New work must preserve it; do not treat the earlier Customers pilot or legacy direct registrations as an alternative. The [validated reference architecture](../../src/Modules/Customers/docs/reference-architecture.md) records the current source, allowed dependencies, examples, behavior evidence and limitations. Use the [migration checklist](../../src/Modules/Customers/docs/module-migration-checklist.md) only for an authorized target module.

## Source of truth

Edit shared guidance under `docs/ai`. The root `AGENTS.md` is the repository-wide entry point and links directly to the applicable guidance. Update this index when a Rule, Skill, or Workflow is added, removed, renamed, or its trigger changes.
