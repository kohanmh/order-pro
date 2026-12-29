# CUST-12F Customers domain and contract coverage

Baseline was 389 passes on `fix/agents`. This matrix extends the [command persistence matrix](command-persistence-coverage.md) and [query persistence matrix](query-persistence-coverage.md). Database-backed paths use the production Customers registrations and isolated SQL Server 2022. Tests that mutate data verify it through a fresh scope and connection. Query fixtures compare independent readbacks before and after the operation.

## Domain inventory

The 81 declared public methods comprise 60 factories, mutations, rules or observable helpers and 21 parameterized error factories. Overloads count separately. The matrix excludes inherited framework members, accessors, interface declarations and constructors.

| Type | Operations | Count | Evidence |
| --- | --- | ---: | --- |
| `AssistantScopePolicy` | `CanAccess` | 1 | StrictAssistantScopeValidationMigrationTests |
| `CampaignStoreAudiencePolicy` | `SelectCustomers`, `Select` | 2 | StrictPushCampaignAudienceMigrationTests, CustomersCoreQueryCoverageSqlTests |
| `City` | `Create`, `Update`, `SetActive` | 3 | CustomersDomainContractTests, GeographyCommandSqlTests |
| `CityErrors` | `NotFound`, `NameAlreadyExists` | 2 | CustomersDomainContractTests (public error code and category) |
| `Country` | `Create`, `Update`, `SetActive` | 3 | CustomersDomainContractTests, GeographyCommandSqlTests |
| `CountryErrors` | `NotFound`, `HasAssociatedProvinces`, `NameAlreadyExists`, `CodeAlreadyExists` | 4 | CustomersDomainContractTests (public error code and category) |
| `Customer` | `Create` (2 overloads), `UpdateProfile`, `ApplyRegisteredStoreLocation`, `SetCode`, `SetActive`, `Delete`, `Restore`, `SetCreditLimit`, `ApplyCreditMutation`, `ReplaceCategoryMemberships`, `GrantMembership`, `NormalizeCredit`, `ToString` | 14 | CustomersDomainContractTests, CustomerOutSourceFieldsTests, CustomerCreditTests, CustomerAdministrationCommandSqlTests |
| `CustomerAccessPolicy` | `CanAccessCustomer`, `CanAccessFinancialScope`, `CanAccessStore`, `CanManageFinancials`, `CanApproveOrders`, `IsAudienceVisible` | 6 | StrictCustomerScopeMigrationTests, LegacyCustomerBehaviorParityTests |
| `CustomerCategory` | `Create`, `Update`, `SetActive` | 3 | CustomersDomainContractTests, CustomerAdministrationCommandSqlTests |
| `CustomerCategoryErrors` | `NotFound`, `SlugAlreadyExists` | 2 | CustomersDomainContractTests (public error code and category) |
| `CustomerCategoryMembership` | `Create` | 1 | CustomersDomainContractTests, CustomerAdministrationCommandSqlTests |
| `CustomerCreditLedger` | `Create`, `Matches`, `MatchesAdjustment` | 3 | CustomersDomainContractTests, CustomerCreditTests, CreditAdjustmentIdempotencySqlTests |
| `CustomerErrors` | `NotFound`, `NationalCodeAlreadyExists`, `CodeAlreadyExists`, `StoreAccessGrantNotFound`, `MembershipNotFound` | 5 | CustomersDomainContractTests (public error code and category) |
| `CustomerMembership` | `Create` | 1 | CustomersDomainContractTests, CustomerAdministrationCommandSqlTests |
| `Province` | `Create`, `Update`, `SetActive` | 3 | CustomersDomainContractTests, GeographyCommandSqlTests |
| `ProvinceErrors` | `NotFound`, `HasAssociatedCities`, `NameAlreadyExists`, `CodeAlreadyExists` | 4 | CustomersDomainContractTests (public error code and category) |
| `Store` | `RecordRegistration`, `Create` (2 overloads), `Configure`, `UpdateIdentity`, `AssignCustomer`, `ReplaceCategories`, `SetActive` | 8 | CustomersDomainContractTests, CustomerCreditTests, StoreRegistrationSqlTests, StoreAdministrationCommandSqlTests |
| `StoreAccessGrant` | `Create` | 1 | CustomerAdministrationCommandSqlTests, CustomersPublicApiSqlTests |
| `StoreCategory` | `Create`, `Update` | 2 | CustomersDomainContractTests, StoreAdministrationCommandSqlTests |
| `StoreCategoryErrors` | `NotFound`, `NameAlreadyExists` | 2 | CustomersDomainContractTests (public error code and category) |
| `StoreCategoryMembership` | `Create` | 1 | CustomersDomainContractTests, StoreAdministrationCommandSqlTests |
| `StoreErrors` | `NotFound` | 1 | CustomersDomainContractTests (public error code and category) |
| `StoreMethodPolicy` | `Resolve` | 1 | StoreMethodPolicyTests |
| `StoreMethodRestriction` | `Create` | 1 | StoreAdministrationCommandSqlTests, CustomersVendorAndAccessQueryCoverageSqlTests |
| `StoreVendorBranch` | `Create` (2 overloads) | 2 | CustomersDomainContractTests, AdministrationParityTests, StoreImportAndVendorCommandSqlTests |
| `VendorBranchAccessRequest` | `Create`, `Approve`, `Reject`, `Cancel` | 4 | CustomersDomainContractTests, CreateVendorBranchAccessRequestTests, StoreImportAndVendorCommandSqlTests |
| `VendorBranchAccessRequestErrors` | `NotFound` | 1 | CustomersDomainContractTests (public error code and category) |

## Validator inventory

`CustomersValidatorContractTests` calls all 39 actual validators with valid inputs and invalid inputs that assert the exact property path and FluentValidation error code. It covers the inclusive limits on discount and import batch size, conditional profile validation and assignment uniqueness. Format and concurrency-token parsing owned by handlers retain their existing command coverage. The nullable-owner gap is listed below.

| Area | Command validators | Count |
| --- | --- | ---: |
| Customers, credit and membership | `AdjustCustomerCredit`, `CreateCustomer`, `DeleteCustomer`, `DeleteCustomerMembership`, `GrantCustomerMembership`, `RegisterUnverifiedCustomer`, `RestoreCustomer`, `SetCustomerCreditLimit`, `UpdateCustomer` | 9 |
| Category management and assignments | `AssignCustomerCategory`, `AssignStoreCategories`, `CreateCustomerCategory`, `CreateStoreCategory`, `DeleteCustomerCategory`, `DeleteStoreCategory`, `RemoveCustomerCategory`, `RemoveStoreCategory`, `UpdateCustomerCategory`, `UpdateStoreCategory` | 10 |
| Geography | `CreateCity`, `CreateCountry`, `CreateProvince`, `DeleteCity`, `DeleteCountry`, `DeleteProvince`, `UpdateCity`, `UpdateCountry`, `UpdateProvince` | 9 |
| Stores and vendor relationships | `CreateStore`, `CreateVendorBranchAccessRequest`, `GrantStoreAccess`, `MapStoreVendorBranch`, `RemoveStoreVendorBranch`, `StoreActivation`, `UpdateStore` | 7 |
| Nested collections and conditional rules | `GrantCustomerAccess`, `ImportCustomers`, `ImportStores`, `ImportStoreVendorBranches` | 4 |

## PublicApi inventory

PublicApi SQL evidence comes from `CustomersPublicApiContractSqlTests`, `CustomersPublicApiSqlTests` and the Checkout lease fixture. The import compatibility tests also retain the existing action-mapping tests in `PublicApiFacadeTests`.

| Contract | Method | Behavioral evidence |
| --- | --- | --- |
| `ICustomerCheckoutApi` | `GetCheckoutSnapshotAsync` | Checkout projection and authorization |
| `ICustomerCheckoutApi` | `WithActiveStoreAsync` | Checkout facade and CheckoutStoreLeaseSqlTests |
| `ICustomerDirectoryApi` | `EnsureRegisteredCustomerAsync` | Registration facade, conflict and independent SQL read |
| `ICustomerDirectoryApi` | `FindNearbyActiveStoreIdsAsync` | Directory facade with real SQL and empty or missing cases |
| `ICustomerDirectoryApi` | `GetAssignedCustomerCategoryIdsAsync` | Directory facade with real SQL and empty or missing cases |
| `ICustomerDirectoryApi` | `GetAssignedStoreCategoryIdsAsync` | Directory facade with real SQL and empty or missing cases |
| `ICustomerDirectoryApi` | `GetAssignedVendorIdsForStoreAsync` | Directory facade with real SQL and empty or missing cases |
| `ICustomerDirectoryApi` | `GetCustomerCategoryNamesAsync` | Directory facade with real SQL and empty or missing cases |
| `ICustomerDirectoryApi` | `GetCustomerNamesAsync` | Directory facade and CustomersPublicApiSqlTests |
| `ICustomerDirectoryApi` | `GetStoreCategoryNamesAsync` | Directory facade with real SQL and empty or missing cases |
| `ICustomerDirectoryApi` | `GetStoreNamesAsync` | Directory facade with real SQL and empty or missing cases |
| `ICustomerDirectoryApi` | `GetStoreVendorBranchIdsAsync` | Directory facade with real SQL and empty or missing cases |
| `ICustomerDirectoryApi` | `IsVendorAssignedToStoreAsync` | Directory facade with real SQL and empty or missing cases |
| `ICustomerDirectoryApi` | `LookupCustomerNamesAsync` | Directory facade and CustomersPublicApiSqlTests |
| `ICustomerDirectoryApi` | `LookupStoreNamesAsync` | Directory facade with real SQL and empty or missing cases |
| `ICustomerDirectoryApi` | `LookupStoreVendorBranchIdsAsync` | Directory facade with real SQL and empty or missing cases |
| `ICustomersImportApi` | `ApplyCustomersImportAsync` | Import facade, independent SQL state and PublicApiFacadeTests |
| `ICustomersImportApi` | `ApplyStoresImportAsync` | Import facade, independent SQL state and PublicApiFacadeTests |
| `ICustomersImportApi` | `ApplyStoreVendorBranchesImportAsync` | Import facade, independent SQL state and PublicApiFacadeTests |
| `ICustomersImportApi` | `ImportCustomersAsync` | Import facade, independent SQL state and PublicApiFacadeTests |
| `ICustomersImportApi` | `ImportStoresAsync` | Import facade, independent SQL state and PublicApiFacadeTests |
| `ICustomersImportApi` | `ImportStoreVendorBranchesAsync` | Import facade, independent SQL state and PublicApiFacadeTests |
| `ICustomerStoreAccessApi` | `CanAccessFinancialScopeAsync` | Store-access facade with real SQL |
| `ICustomerStoreAccessApi` | `CanAccessStoreOrderHistoryAsync` | Store-access facade with real SQL |
| `ICustomerStoreAccessApi` | `CheckStoreAccessAsync` | CustomersPublicApiSqlTests |
| `ICustomerStoreAccessApi` | `EnsurePricingScopeAsync` | Store-access facade and CustomersPublicApiSqlTests |
| `ICustomerStoreAccessApi` | `GetDiscountAudienceAsync` | Store-access facade with real SQL |
| `ICustomerStoreAccessApi` | `GetDiscountCategoriesAsync` | CustomersPublicApiSqlTests |
| `ICustomerStoreAccessApi` | `GetLatestVendorBranchAccessRequestStatusAsync` | Store-access facade with real SQL |
| `ICustomerStoreAccessApi` | `GetOrderableBranchesAsync` | Store-access facade with real SQL |
| `ICustomerStoreAccessApi` | `GetOrderableVendorBranchIdsAsync` | Store-access facade with real SQL |
| `ICustomerStoreAccessApi` | `GetStorefrontAudienceAsync` | Store-access facade with real SQL |
| `ICustomerStoreAccessApi` | `GetStorefrontAudienceForUserAsync` | CustomersPublicApiSqlTests including current and stale session |
| `ICustomerStoreAccessApi` | `IsStoreAccessibleAsync` | CustomersPublicApiSqlTests including visitor delegation |
| `ICustomerStoreAccessApi` | `LookupVendorBranchAccessRequestStatusAsync` | Store-access facade with real SQL |
| `ICustomerStoreAccessApi` | `ValidateActiveResourceScopeAsync` | CustomersPublicApiSqlTests |

### PublicApi failure semantics

Legacy directory methods return an empty collection for certain ordinary result failures. Typed counterparts can preserve a failure, while some missing records naturally produce a successful empty result. The existing SQL failure regression verifies that a provider exception escapes both lookup shapes. A canceled directory SQL request throws cancellation, and the checkout lease cancellation is exercised separately. `IsVendorAssignedToStoreAsync` and the legacy vendor-branch status wrapper throw `InvalidOperationException` when their delegated result is a failure. The typed status wrapper preserves a result or successful null. `GetOrderableBranchesAsync` surfaces denial as `Customers.NotFound`, whereas `CheckStoreAccessAsync` and the checkout snapshot preserve the access error. The legacy storefront and discount wrappers expose status or a failed lookup with an empty audience.

## HTTP registrations

The [HTTP manifest](OrderPro.Modules.Customers.ContractTests/customers-http-contract.txt) is the operation-level matrix for all 89 method/path combinations from 88 endpoint classes. `MyStoreMutations` registers two paths. The TestServer surface test asserts exactly those routes, v1, and required policies. It sends HTTP requests for all 88 authenticated routes and tests authenticated callers without the applicable permission on the 75 named-policy routes. The existing Neshan contract test executes the one anonymous route.

The SQL-backed HTTP tests use the same endpoint registrations, real MediatR and persistence, and fixture authentication claims. Controlled provider fixtures handle Pricing, Ordering and postal or address lookups. TestServer request logs confirmed execution of all 89 routes, including the anonymous Neshan route. Business behavior underneath is indexed in the existing command and query matrices.

| SQL-backed evidence | HTTP operations |
| --- | --- |
| CustomersHttpContractSqlTests | Customer and store search; admin customer detail and permitted admin search; accessible stores; create city; Cities CSV export and denied export |
| CustomersHttpDirectorySqlTests | Customer, store, geography and category lists/details; lookups by IDs; profile, finance, pricing audience and branch reads; credit ledger; store grants; intelligence; campaign requests |
| CustomersHttpLifecycleSqlTests | Country, province and city creation/update/delete; customer create/replay/update/concurrency/archive/restore; admin archive detail and search exclusion |
| CustomersHttpAdministrationSqlTests | Customer and store category CRUD and links; membership and store grant assignment/revocation; credit limit and adjustment; store create/edit/activation and vendor mapping |
| CustomersHttpProfileSqlTests | Address suggestion, postal verification, store registration/replay/deactivation, vendor access request and XLSX export |
| NeshanStoreMapTests | Anonymous iframe response and unavailable key configuration |

## Integration Event Handlers

| Handler | Evidence |
| --- | --- |
| `UserRegisteredIntegrationEventHandler` | `CustomersInboxRemediationSqlTests` verifies provisional customer and membership, repeated transport and business IDs, invalid payload dead-letter, retry limit, rollback after save, and durable receipt. `UnifiedCustomersReplaySqlTests` verifies replay after host restart and Inbox retention. |
| `CustomerMobileConfirmedIntegrationEventHandler` | `CustomersInboxRemediationSqlTests` verifies confirmed customer and unique membership, repeated delivery, real SQL deadlock retry, rollback after save, and invalid ID dead-letter without business data. `UnifiedCustomersMessagingSqlTests` covers the broker/Inbox/Outbox path. |

## Findings recorded in CUST-12F

- **Store import city linkage.** The Cities CSV serializes the existing integer city identifier under the approved `code` header. The store import facade accepts that integer as `CityId`, but `ImportStoresCommandHandler` explicitly sets the FK to null during staging, including when a matching city exists. SQL readback verified that behavior after a successful import and replay. The consumer path supplies the integer city ID. A round trip that preserves the relationship is unverified.
- **Store update validator.** The nullable `CustomerId` rule applies `NotEmpty` to a `Guid?`. A focused test supplied `Guid.Empty` and received no validation failures. The Store aggregate rejects this identifier during configuration, and the separate command tests preserve state. The validator itself does not emit the expected property error for this input.
- **Cross-customer lookup policies.** The manifest confirms authentication-only metadata on by-ID and Intelligence routes. The corresponding handlers take resource IDs and have no requesting user or row-level authorization check. This leaves an unresolved authorization contract for these endpoints. The member, restricted user, delegated user and administrator search policies are covered independently. The [existing Customers QA report](../../../../scripts/qa/reports/customers-current-20261114.md) also records the earlier by-ID scope concern.
- **Vendor access request scope.** Source review shows the endpoint requires `customer-profile:read` and the command validates the target customer, target store ownership and vendor. The command does not verify the requester's membership or grant. The TestServer workflow verifies the member success and duplicate paths, and denial for actors outside the target scope remains unresolved.
- **HTTP error and payload depth.** Every route has an executed response contract. Negative input, authorization and serialization combinations are covered where established, including search scope, credit and membership operations, stale RowVersion, unavailable map configuration and cross-customer store deactivation. The unresolved resource permissions above prevent a blanket cross-customer denial claim.
- **Mobile event validation.** The broker test verifies rejection of an empty user identifier. The confirmed registration path has no command validator for malformed mobile or national code. Those payload rules require an approved Identity-to-Customers contract before they can be asserted as rejection behavior.

## Verification

All four Customers test projects built with zero warnings and zero errors. The isolated suite passed 455 distinct cases with zero failures and zero skips. Integration cases ran across SQL Server 2022 and RabbitMQ containers and a dedicated LocalDB instance for SQL outage scenarios. The 151 baseline integration cases passed, and all 15 added integration tests passed together from the final project build.

| Suite | Baseline | Final |
| --- | ---: | ---: |
| Unit | 101 | 151 |
| Architecture | 110 | 110 |
| Contract | 27 | 28 |
| Integration | 151 | 166 |
| Total | 389 | 455 |

Acceptance remains partial because of the recorded scope, validation and city linkage findings.

Independent checks in both dedicated SQL instances returned zero user databases. The SQL test login was dropped and its server login count was zero. RabbitMQ returned zero vhosts after removing the task vhost. The task cleanup inventory confirmed zero matching containers and volumes, and zero remaining dedicated LocalDB instances or instance data files.

## Changed files

| Test project | Files |
| --- | --- |
| Unit | `CustomersDomainContractTests.cs`, `CustomersValidatorContractTests.cs` |
| Contract | `CustomersEndpointSurfaceTests.cs`, `customers-http-contract.txt`, project file |
| Integration | `CustomersPublicApiContractSqlTests.cs`, `CustomersHttpContractSqlTests.cs`, `CustomersHttpDirectorySqlTests.cs`, `CustomersHttpLifecycleSqlTests.cs`, `CustomersHttpAdministrationSqlTests.cs`, `CustomersHttpProfileSqlTests.cs`, `CustomersInboxRemediationSqlTests.cs`, project file |
| Documentation | `domain-public-api-http-coverage.md` |

## CUST-12F-FIX

### Store import and optional owner

The public import DTO and facade forwarded `CityId` to the command. The Store aggregate and EF relationship were already nullable. The bulk handler replaced the supplied value with null to support staging before geography import. It now resolves referenced city keys using the existing City command repository in each save chunk and passes the verified value to the same create/update mapping. An omitted or explicit null remains null. An unknown or nonpositive ID yields the existing `Stores.CityNotFound` per row. Archive acts on store identity and leaves its city relationship intact. Geography master data must exist before a non-null city reference can be imported.

| SQL scenario | Before | Verified after |
| --- | --- | --- |
| Insert with exported city code | Store absent | The CSV `code` parses as the City ID and the imported store has that FK. |
| Update and replay | Store linked to first city | The next valid city replaces the first. Replayed imports converge on the same store identity and relationship. The bulk path retains its existing ID/customer-code upsert semantics. |
| Omitted or explicit null | Store absent or linked | Insert remains unlinked. Explicit null on update clears a committed relationship. |
| Mixed valid and invalid rows | No new stores | Valid rows commit. Invalid inserts are absent and invalid updates preserve the previous name and city. |
| Interrupted chunk | Existing row has null CityId, new row absent | The in-transaction check observes both pending city links. Independent reads observe neither change after an exception or cancellation, and both links after retry. |

The optional owner validator now rejects the explicit nullable-Guid value `Guid.Empty` with the existing validation code. Null and valid owner IDs continue to pass. Other Customers command validators did not have the same optional Guid rule. The HTTP regression checks the validation response and a full SQL snapshot to confirm rejection precedes any business effect.

### Authorization matrix

| Operation | Explicit directory permission | Member and restricted member | Delegated identity | In-process service |
| --- | --- | --- | --- | --- |
| `POST customers/by-ids` | `customers-read` permits directory reads. | Active, non-archived member customers only. | Active customer of the verified visit and allowed store only. | Existing `ICustomerDirectoryApi` and typed lookup retain caller-owned authorization and directory behavior. |
| `POST stores/by-ids` and `stores/by-customer-ids` | `customers-read` permits directory reads. | Active stores of active, non-archived member customers. Explicit grant lists restrict each customer; grouped results exclude out-of-scope groups. | Verified active visit store only. Stale or invalid sessions fail closed. | The directory facade retains its existing store lookup, with no membership requirement for the calling module. |
| Four Intelligence customer/store reads | The existing Customers administrative read permission is required, following the Inventory and Ordering Intelligence endpoints' use of their own administrative read permissions. | Membership alone does not grant aggregate directory projections. | A visit session does not grant Intelligence access. | No separate HTTP service identity or approved grant was found in the repository. An authenticated identity which already carries `customers-read` follows the same directory policy. |
| Create vendor branch access request | A directory permission does not substitute for the customer-profile operation and membership. | An active customer membership and an active store owned by that customer are required. A nonempty grant list must contain the selected store. | The existing customer mutation boundary rejects delegated sessions, including stale or malformed evidence. | No internal service caller for this customer-initiated mutation was found. |

The by-ID HTTP entry points forward the authenticated subject to the query handlers. Current membership, grants and lifecycle predicates are part of the Strong SQL read and use the same predicates as search. Intelligence requires its permission at the endpoint and applies the existing authenticated scope policy in Application, including fail-closed delegation. The vendor request performs ownership, membership and grant reads inside the existing serializable write transaction. TestServer and independent SQL snapshots verify denied requests leave the Customers tables, Outbox and idempotency records unchanged.

SalesAi forwards bearer tokens, FieldSales passes the originating caller token, and Engagement uses a caller token for admin directory enrichment. No approved broad HTTP privilege was found for forwarded callers lacking `customers-read`, including FieldSales route-assignment enrichment outside membership with no validated visit session. That entitlement remains a design decision. The approved in-process directory contracts remain available to Finance, Ordering, Pricing, Catalog, Assistant and other consumers that own their authorization.

The Identity mobile-confirmation format contract remains outside the three authorized fixes. The existing malformed-identifier broker regression still exercises rejection.

### CUST-12F-FIX verification

| Suite | Baseline | Passed | Failed | Skipped |
| --- | ---: | ---: | ---: | ---: |
| Unit | 151 | 151 | 0 | 0 |
| Architecture | 110 | 110 | 0 | 0 |
| Contract | 28 | 28 | 0 | 0 |
| Integration | 166 | 169 | 0 | 0 |
| Total | 455 | 458 | 0 | 0 |

All four test projects built with zero warnings and errors. The integration total includes 156 Docker cases, one isolated pooled-connection case and 12 LocalDB cases. Focused reruns are excluded. The xUnit comparison found three additions and one renamed facade regression replacing the previous staging characterization. The executed Customers HTTP method and route pairs matched all 89 manifest entries.

Run `83654ee9f03c` used dedicated SQL Server, LocalDB and RabbitMQ instances. After dropping the QA database and read login, SQL Server reported zero user databases and zero test logins. LocalDB had no user databases or test logins before instance deletion. Deleting the isolated RabbitMQ vhost removed its queues, including the error queue. No vhosts remained. Both labeled containers and the broker volume were removed. The forwarded-caller entitlement described above remains open.

### CUST-12F-FIX changed files

| Area | Files |
| --- | --- |
| Application | `ImportStoresCommandHandler.cs`, `UpdateStoreCommandValidator.cs`, `CreateVendorBranchAccessRequestCommandHandler.cs`, `ICustomerSearchScope.cs`, `ICustomerQueryRepository.cs`, `IStoreQueryRepository.cs`, the existing Query and Handler files for `GetCustomersByIds`, `GetStoresByIds`, `GetStoresByCustomerIds`, `GetIntelligenceCustomers` and `GetIntelligenceStores` |
| Domain and Infrastructure | `ICityCommandRepository.cs`, `CityCommandRepository.cs`, `CustomerQueryRepository.cs`, `StoreQueryRepository.cs`, `CustomerSearchAccessSql.cs` |
| Presentation | The existing endpoint files for `GetCustomersByIds`, `GetStoresByIds`, `GetStoresByCustomerIds`, `GetIntelligenceCustomer`, `GetIntelligenceCustomers`, `GetIntelligenceStore` and `GetIntelligenceStores` |
| Tests | `CustomersValidatorContractTests.cs`, `CreateVendorBranchAccessRequestTests.cs`, `customers-http-contract.txt`, `CustomersImportCitySqlTests.cs`, `CustomerCommandAtomicitySqlTests.cs`, `CustomersPublicApiContractSqlTests.cs`, `CustomersScopeFixSqlTests.cs`, `CustomersReadPolicyCoverageSqlTests.cs`, `StoreImportAndVendorCommandSqlTests.cs`, `CustomersHttpDirectorySqlTests.cs`, `CustomersHttpContractSqlTests.cs`, `CustomersHttpProfileSqlTests.cs` |
| Documentation | `domain-public-api-http-coverage.md` |

## CUST-12F-AUTH

The audit found 15 Customers HTTP call sites in five module adapters in revision `1db29b4c`. Four adapters served active consumers. Ordering's fifth adapter was registered but its cart implementation already used PublicApi. The production-source audit after migration found zero remaining internal HTTP calls to Customers.

| Consumer and infrastructure file at the audited revision | Lines | Replacement |
| --- | --- | --- |
| FieldSales, `Http/Customers/CustomerStoreDirectoryClient.cs` | 16, 22 | Caller-scoped customer and store name lookups on `ICustomerDirectoryApi` |
| SalesAi, `Http/CustomerDirectoryClient.cs` | 14, 19, 34 | The same two directory lookups and `ICustomerStoreAccessApi.CanCurrentUserAccessStoreAsync` |
| Engagement, `Customers/CustomersHttpClient.cs` | 35, 109, 155, 161, 167 | Campaign category validation, audience resolution, scoped customer names and permission-checked category names on `ICustomerDirectoryApi` |
| MarketingIntel, `Http/HttpHostDirectory.cs` | 23, 31, 46, 54 | Four directory list/detail operations with the existing Customers read permission. Other targets continue through the shared host client. |
| Ordering, `Http/CustomerRuleClient.cs` | 22 | Removed the unused HTTP implementation and registration. The cart read model calls `ICustomerStoreAccessApi.GetDiscountAudienceAsync` with its actor. |

Customers derives the actor from the authenticated request. Bulk names use existing Strong membership, store grant and delegated-visit queries. Store access also requires the existing profile read permission. Campaign audience operations require an authenticated subject. Category names and administrative directory reads use the existing master-data and read permissions respectively. The model does not grant FieldSales pre-visit access to names based solely on a route assignment. A business decision is still required if that access is expected.

The test run passed 153 Customers unit tests, 112 architecture tests, 28 Customers contract tests and 17 consumer contract tests. The host, five consumer infrastructure projects and four Customers test projects built without warnings or errors. The 169 Customers integration cases belong to the previous verified baseline. This run built their project only.

### Files changed for CUST-12F-AUTH

- Customers PublicApi and Application: `ICustomerDirectoryApi.cs`, `ICustomerStoreAccessApi.cs`, `DirectoryCustomer.cs`, `DirectoryStore.cs`, `DirectoryPage.cs`, `ICustomerCaller.cs`, `CustomerApi.cs`, `CustomerApi.CallerDirectory.cs` and `CustomerDirectoryPermissions.cs`.
- Customers Infrastructure and Presentation: `CustomerSearchAuthorization.cs`, `Composition/DependencyInjection.cs` and `Authorization/Permissions.cs`.
- Customers tests: `LayerTests.cs`, `PublicApiFacadeTests.cs` and this report.
- FieldSales: `CustomerStoreDirectoryClient.cs`, `FieldSalesModule.cs` and the Infrastructure project file.
- SalesAi: `CustomerDirectoryClient.cs`, `SalesAiModule.cs` and the Infrastructure project file.
- Engagement: `EngagementModule.cs`, new `CustomersDirectoryClient.cs`, removed `CustomersHttpClient.cs` and `CustomersClientOptions.cs`.
- MarketingIntel: `HttpHostDirectory.cs` and the Infrastructure project file.
- Ordering: `OrderingModule.cs` and removed `CustomerRuleClient.cs`.
- API host: removed the Customers base URL from the base, Development, Local, Local-stage, Stage and Production module settings for Engagement, FieldSales, Ordering and SalesAi.
