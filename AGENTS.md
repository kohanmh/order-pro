# OrderPro Service

## Engineering rules

Read the following repository rules before working on this service. The linked files are the shared source for Codex and Cursor.

| Area | Rule |
| --- | --- |
| Core principles | [.cursor/rules/00-core.mdc](.cursor/rules/00-core.mdc) |
| Architecture | [.cursor/rules/01-architecture.mdc](.cursor/rules/01-architecture.mdc) |
| Module boundaries | [.cursor/rules/02-modules.mdc](.cursor/rules/02-modules.mdc) |
| Domain | [.cursor/rules/03-domain.mdc](.cursor/rules/03-domain.mdc) |
| Application | [.cursor/rules/04-application.mdc](.cursor/rules/04-application.mdc) |
| Infrastructure | [.cursor/rules/05-infrastructure.mdc](.cursor/rules/05-infrastructure.mdc) |
| API and presentation | [.cursor/rules/06-api.mdc](.cursor/rules/06-api.mdc) |
| Database | [.cursor/rules/07-database.mdc](.cursor/rules/07-database.mdc) |
| Integration events | [.cursor/rules/08-integration-events.mdc](.cursor/rules/08-integration-events.mdc) |
| Testing | [.cursor/rules/09-testing.mdc](.cursor/rules/09-testing.mdc) |
| .NET and C# conventions | [.cursor/rules/10-dotnet10.mdc](.cursor/rules/10-dotnet10.mdc) |

When adding or splitting a C# use case under `src/Modules/**/OrderPro.Modules.*.Application/`, also read [Application slice files](.cursor/rules/11-application-slice-files.mdc).

For an Azure DevOps PBI implementation, read [PBI delivery](.cursor/rules/pbi-delivery.mdc). For backend mutations and reads, follow the repository's [command](.cursor/skills/add-command-use-case/SKILL.md) and [query](.cursor/skills/add-query-use-case/SKILL.md) guides respectively.
