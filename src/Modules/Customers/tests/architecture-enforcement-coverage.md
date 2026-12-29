# Customers architectural enforcement and Roslyn coverage

## CUST-12G coverage matrix

| Rule | Existing enforcement | Gap found in review | Test or enforcement added |
| --- | --- | --- | --- |
| Layer dependencies | Layer and Customers composition tests check compiled references and project boundaries. | | Existing tests retained. |
| GenericCommandRepository | Command persistence tests check aggregate ports, adapters and shared generic repository. | | Existing tests retained. |
| UnitOfWork-only persistence | Command persistence tests inspect transaction owner calls, handler saves and repository IL. | | Existing tests retained. |
| Direct DbContext SaveChanges overloads | The runtime guard denies all four calls through the EF base class. OPP001 already checks direct calls and method groups. | The analyzer fixture exercised fewer overloads than the runtime fixture. | One compilation fixture exercises all four overloads and two interface calls. |
| Direct and indirect DbContext access | OPP002 checks context types and approved owners. | EF exposes context and state manager service interfaces separately from DbContext inheritance. | OPP002 now recognizes these interfaces under pilot opt-in. The same fixture verifies the interface cast and OPP001 diagnostics. |
| QueryHandler repository boundaries | Query handler tests prohibit provider-level dependencies. | Write ports were absent from the query handler dependency assertion. | Extended the existing assertion to cover command persistence, GenericCommandRepository and the transaction executor. |
| Dapper executor | OPP003 blocks direct Dapper. OPP009 requires explicit consistency. Query repositories depend on the scoped executor. | Executor calls from unrelated Infrastructure types and markers other than CustomersQueryModule lacked a compiled check. | Inspect compiled call sites, including async state machines. Allow query repositories and the approved postal reader. |
| ReadOnlySqlValidator | Existing parser fixtures cover DML, DDL, stateful SELECT, transaction commands, remote tables, cross-schema references and valid SELECT forms. The executor invokes validation. | | Existing fixtures retained. |
| ReadDatabase and WriteDatabase | Composition and query tests cover keyed factories, read connection policy and Strong read sites. OPP005 restricts connection-string access. | | Existing tests retained. |
| Startup connection validation | Connection policy tests cover missing and malformed settings, catalogs, and diagnostic redaction. | | Existing tests retained. |
| Specialized PublicApi | Composition and layer tests cover contract assemblies, facade ownership, caller authorization and legacy facade absence. | | Existing tests retained. |
| Internal HTTP in both directions | Customers layer tests check known inbound routes and compiled HTTP call sites. Neshan is the approved external sender. | | Existing guard retained. Dynamic inbound route construction remains outside the route-literal check. |
| Direct cross-module persistence | OPP011 enforces PublicApi or IntegrationEvents dependencies. Layer checks cover Customers references and common direct SQL forms. | | Existing tests retained. |
| Circular project dependencies | Debug build fails on project-reference cycles. | No dedicated Customers graph test. | Walk ProjectReference XML from all Customers production projects with active-path cycle detection. |
| Unified Inbox/Outbox | Composition tests cover scoped publisher, routes, handler identity, transactional publishing and active EF mappings. | | Existing tests retained. |
| Business Idempotency boundaries | OPP010 checks the module contract marker. Existing composition tests verify scoped registration and duplicate rejection. | The prior mixed analyzer fixture did not assert zero diagnostics for the valid case in isolation. | Compile a valid specimen with explicit query policies, the owning idempotency marker and the UnitOfWork interface. |
| Legacy messaging | OPP012 and composition tests forbid old registration APIs, active table mappings, modes and workers. | | Existing tests retained. |
| Diagnostic suppression | Production Customers projects opt into the analyzer with CustomersPersistence.globalconfig. | No test guarded the source-controlled suppression settings. | Inspect pragma and suppression attribute syntax and check module and inherited settings for common disable and downgrade forms. |

## Confirmed bypass and scope limits

Before the fix, the Roslyn fixture produced four OPP001 errors for the direct EF base-class calls and none for either IStateManager save call. The same compilable specimen now produces six OPP001 errors. The context service interface cast produces OPP002. Both semantic checks use the pilot opt-in for the additional EF service restrictions. The existing base-cast runtime fixture and OPP001–OPP012 tests remain active.

The suppression guard covers the checked-in source and settings. It cannot police an external MSBuild invocation that deliberately disables analyzers or a modified compiler. Static checks do not prove the absence of reflection or dynamically constructed inbound HTTP routes. Existing runtime context guards and database grants remain relevant for those deployment boundaries.

## Verification

Debug Solution build completed with zero warnings and errors. The Customers Architecture suite passed 119 cases, including all 39 cases in the focused PersistenceEnforcementTests run. Six architecture cases were added to the 464-case baseline. Unit, Contract and Integration projects retain their previous 153, 28 and 170 cases. SQL Server and RabbitMQ were not started for this task.
