# PublicApi workflow

**Use when:** A co-hosted Module needs an immediate synchronous capability from another Module in the Modular Monolith.

## 1. Confirm the boundary

Use PublicApi for an in-process synchronous call. If the caller can react after a committed fact, consider an Integration Event instead. Use HTTP only when there is an actual network/deployment boundary. Read `01-architecture.mdc`, `02-modules.mdc`, and `04-application.mdc`; inspect the existing contracts, facades, composition roots, and ArchitectureTests.

## 2. Keep the provider contract narrow

Place the consumer-facing contract in `OrderPro.Modules.<Provider>.PublicApi`. Expose only stable operations and minimum contract DTOs/results. Do not expose provider Entities, repository, DbContext, EF types, HTTP types, internal Commands/Queries, or implementation classes.

Consumers add a project reference only to the provider's PublicApi contract. Do not reference the provider's Application, Domain, Infrastructure, or Presentation. Pass no HTTP bearer token through this in-process contract.

## 3. Implement the provider facade

Implement the facade in the provider's `Application/PublicApi/` folder, one type per file. Keep it thin: translate the PublicApi call into one existing provider Command or Query through `ISender`, then return the shared `Result` contract. Do not duplicate validation, business logic, or persistence in the facade, and do not dispatch a second request from inside a use-case handler.

Register the facade from the provider's composition root as specified by `04-application.mdc`. Keep transport and HTTP status mapping out of the contract and facade.

## 4. Check dependency graph and contract behavior

Before adding the reference, inspect direct and transitive Module dependencies. The graph must remain acyclic. If two Modules need synchronous calls to each other, redesign ownership or use an asynchronous event for a committed fact; do not move a business contract into BuildingBlocks to hide a cycle.

Keep expected failures as `Result` / `Error` values with stable contract semantics. Preserve cancellation and make latency/failure behavior clear to the caller. Do not create a distributed transaction; the provider owns its local persistence boundary.

## 5. Verify

Update/add ArchitectureTests for the allowed contract reference and acyclic Module graph. Add provider ContractTests for the interface, facade mapping, and registration, plus consumer tests for behavior/failure handling as selected by `09-testing.mdc`. Do not test this in-process contract by routing through HTTP.

### PublicApi registration

Provider implementations opt in to the shared `ModulePublicApiRegistration.AddModulePublicApis` discovery with `[ModulePublicApi(typeof(IContract))]` in their owning Application layer (or an existing reviewed Infrastructure adapter). Register only the exact owned contract. To preserve an existing shared scoped instance, declare its primary registration and specify the alias target explicitly, e.g. `[ModulePublicApi(typeof(IReadApi), typeof(IPrimaryApi))]`. A concrete primary key is permitted only as an alias anchor. For explicit construction from options or other provider dependencies, declare a provider-owned Bootstrapper factory implementing `IModulePublicApiFactory<TContract>` with a public static `Create(IServiceProvider)`; discovery preserves scoped factory semantics. The composition root invokes the scanner on its own layer; do not add manual per-contract registrations, scan unrelated assemblies, register every implemented interface, or change consumer contracts or authorization. Duplicate exports and invalid ownership or alias targets fail startup.
