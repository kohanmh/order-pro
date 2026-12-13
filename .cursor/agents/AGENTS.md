# OrderPro Service

## Engineering rules

Read the following repository rules before working on this service. The linked files are the shared source for Codex and Cursor.

| Area | Rule |
| --- | --- |
| Core principles | [../rules/00-core.mdc](../rules/00-core.mdc) |
| Architecture | [../rules/01-architecture.mdc](../rules/01-architecture.mdc) |
| Module boundaries | [../rules/02-modules.mdc](../rules/02-modules.mdc) |
| Domain | [../rules/03-domain.mdc](../rules/03-domain.mdc) |
| Application | [../rules/04-application.mdc](../rules/04-application.mdc) |
| Infrastructure | [../rules/05-infrastructure.mdc](../rules/05-infrastructure.mdc) |
| API and presentation | [../rules/06-api.mdc](../rules/06-api.mdc) |
| Database | [../rules/07-database.mdc](../rules/07-database.mdc) |
| Integration events | [../rules/08-integration-events.mdc](../rules/08-integration-events.mdc) |
| Testing | [../rules/09-testing.mdc](../rules/09-testing.mdc) |
| .NET and C# conventions | [../rules/10-dotnet10.mdc](../rules/10-dotnet10.mdc) |

When adding or splitting a C# use case under `src/Modules/**/OrderPro.Modules.*.Application/`, also read [Application slice files](../rules/11-application-slice-files.mdc).

For an Azure DevOps PBI implementation, read [PBI delivery](../rules/pbi-delivery.mdc). For backend mutations and reads, follow the repository's [command](../skills/add-command-use-case/SKILL.md) and [query](../skills/add-query-use-case/SKILL.md) guides respectively.
