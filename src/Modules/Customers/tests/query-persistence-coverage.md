# Customers query persistence coverage (CUST-12E and CUST-12E-FIX)

The inventory has 57 QueryHandler registrations and 72 methods on eight query repository ports. All were executed against the production MediatR registrations. The SQL-backed paths use the production Dapper executor and keyed ReadDatabase. Capability metadata and address suggestion have no SQL repository. Tests use the module's actual UnitOfWork to seed disposable catalogs and compare full Customers schema row snapshots before and after the query calls, including Inbox, Outbox and idempotency records.

## Test environment

`ORDERPRO_READ_TEST_SQL` points to a dedicated SQL Server test instance with permission to create disposable catalogs. Provision the disposable SQL Login `orderpro_cust12e_query` without elevated rights and pass its connection template through `ORDERPRO_CUSTOMERS_TEST_READ_LOGIN_SQL`. The two connection strings use the same test server. The fixture creates a database user for the login and grants SELECT on the Customers schema of each temporary catalog. Catalog names come from the existing fixture. The remaining Customers suite uses its existing disposable QA SQL, LocalDB and RabbitMQ settings.

## Query operations

File names refer to `OrderPro.Modules.Customers.IntegrationTests`. The two category-page query names are distinguished from the identically named aggregate-assignment queries by use case.

| MediatR operation | SQL or handler evidence | Scenario |
| --- | --- | --- |
| GetCustomer | CustomersCoreQueryCoverageSqlTests | Present and missing ID, remaining credit and RowVersion. |
| GetCustomers | CustomersCoreQueryCoverageSqlTests | Archived rows, category and vendor filters, page counts, rejected sort. |
| SearchCustomers | CustomersCoreQueryCoverageSqlTests, CustomersSearchAuthorizationSqlTests, CustomersSearchCursorSqlTests | Membership, administrator permission, delegated customer, search, malformed cursor and consecutive fractional-timestamp pages. |
| GetAccessibleCustomers | CustomersCoreQueryCoverageSqlTests | Membership and exclusion of inactive and foreign customers. |
| GetCustomersByIds | CustomersCoreQueryCoverageSqlTests | Duplicate, empty, missing and matching IDs. |
| GetIntelligenceCustomers | CustomersCoreQueryCoverageSqlTests | Customer DTO and active-store count. |
| GetIntelligenceCustomer | CustomersCoreQueryCoverageSqlTests | Single customer, active-store count and missing ID. |
| GetCustomerCreditLedger | CustomersCoreQueryCoverageSqlTests | Scoped balance and actor, null order, order filter and archived customer. |
| GetCustomerCategories (customer assignment) | CustomersCoreQueryCoverageSqlTests, CustomersCompositionSqlTests | Assigned active category, empty assignment and missing customer. |
| GetServiceCapabilities | CustomersCoreQueryCoverageSqlTests | Registered MediatR handler returns capability metadata without a SQL port. |
| GetCustomerCategory | CustomersCoreQueryCoverageSqlTests | Category slug and missing ID. |
| GetAllCustomerCategories | CustomersCoreQueryCoverageSqlTests | Active-only and all categories. |
| GetCustomerCategoriesByIds | CustomersCoreQueryCoverageSqlTests | Duplicate and missing IDs, DTO mapping. |
| GetCustomerCategories (category page) | CustomersCoreQueryCoverageSqlTests, CustomersCommandPersistenceSqlTests | Search, count and large offset. |
| GetStoreCategory | CustomersCoreQueryCoverageSqlTests | Detail, empty and populated restriction lists, and missing ID. |
| GetAllStoreCategories | CustomersCoreQueryCoverageSqlTests, CustomersSearchCursorSqlTests | Malformed cursor, adjacent fractional timestamps and timestamp ties across consecutive pages. |
| GetStoreCategoriesByIds | CustomersCoreQueryCoverageSqlTests | Duplicate and missing IDs, DTO mapping. |
| GetStoreCategories (category page) | CustomersCoreQueryCoverageSqlTests, CustomersCommandPersistenceSqlTests | Search, count and large offset. |
| ResolveCampaignUsers | CustomersCoreQueryCoverageSqlTests | Customer and store category joins, distinct users and unrelated member exclusion. |
| ValidateCampaignCategories | CustomersCoreQueryCoverageSqlTests | Active, inactive and missing IDs. |
| GetCountries | CustomersCoreQueryCoverageSqlTests, CustomersCommandPersistenceSqlTests | Code search and large offset. |
| GetProvinces | CustomersCoreQueryCoverageSqlTests, CustomersCommandPersistenceSqlTests | Country filter and search, mapping, large offset. |
| GetCities | CustomersCoreQueryCoverageSqlTests, CustomersCommandPersistenceSqlTests | Country and province filters, multi-mapping, no results and large offset. |
| GetStoreOptions | CustomersStoreQueryCoverageSqlTests | Active stores only. |
| GetStoresByCustomerIds | CustomersStoreQueryCoverageSqlTests | Grouping, duplicate owner IDs and exclusion of unrelated store. |
| GetStoresByIds | CustomersStoreQueryCoverageSqlTests | Matching, duplicate and missing IDs. |
| GetCustomerStores | CustomersStoreQueryCoverageSqlTests | Owner filter, inactive store mapping and missing customer. |
| GetIntelligenceStores | CustomersStoreQueryCoverageSqlTests | Owner filter and mapped store. |
| GetIntelligenceStore | CustomersStoreQueryCoverageSqlTests | Detail, city mapping and missing ID. |
| GetStore | CustomersStoreQueryCoverageSqlTests, CustomersCommandPersistenceSqlTests | Independent header, categories and restrictions grids, nullable city and missing ID. |
| GetStoreCategories (store assignment) | CustomersStoreQueryCoverageSqlTests, CustomersCompositionSqlTests | Assigned category, empty assignment and missing store. |
| GetStores | CustomersStoreQueryCoverageSqlTests | Owner, archived parent, offset, total count and deterministic name ties. |
| SearchStores | CustomersStoreQueryCoverageSqlTests, CustomersSearchAuthorizationSqlTests, CustomersSearchCursorSqlTests | Customer ownership, membership, grants, administrator permission, delegated store, name search and consecutive fractional-timestamp pages. |
| FindNearbyActiveStoreIds | CustomersStoreQueryCoverageSqlTests | Distance filter, coordinates missing and invalid radius. |
| GetMyStores | CustomersVendorAndAccessQueryCoverageSqlTests, StoreRegistrationSqlTests | Membership, grants, branch join, pricing enrichment and outsider exclusion. |
| GetAssignedVendorIdsForStore | CustomersVendorAndAccessQueryCoverageSqlTests | Mapped vendor ID. |
| GetStoreVendorBranchIds | CustomersVendorAndAccessQueryCoverageSqlTests | Mapped branch and empty store. |
| IsVendorAssignedToStore | CustomersVendorAndAccessQueryCoverageSqlTests | Matching and non-matching store. |
| GetStoreVendorBranches | CustomersVendorAndAccessQueryCoverageSqlTests | SQL associations and foreign pricing names, existing empty and missing store. |
| GetStoreVendorsWithActivation | CustomersVendorAndAccessQueryCoverageSqlTests | Assigned and unassigned catalog vendors. |
| GetStoreVendors | CustomersVendorAndAccessQueryCoverageSqlTests, CustomersCommandPersistenceSqlTests | Scoped page count and large offset. |
| GetAdminStoreVendorBranches | CustomersVendorAndAccessQueryCoverageSqlTests, CustomersCommandPersistenceSqlTests | Scope filters, customer join, count and large offset. |
| GetLatestVendorBranchAccessRequestStatus | CustomersVendorAndAccessQueryCoverageSqlTests | Matching tuple and cross-customer null. |
| GetVendorBranchAccessRequests | CustomersVendorAndAccessQueryCoverageSqlTests, CustomersCommandPersistenceSqlTests | Status, vendor code, tag, Persian and Arabic normalization. |
| CanAccessFinancialScope | CustomersVendorAndAccessQueryCoverageSqlTests, CustomersReadPolicyCoverageSqlTests | Current membership, nonmember and SQL connection failure. |
| CanAccessStoreOrderHistory | CustomersVendorAndAccessQueryCoverageSqlTests | Membership, restricted grant and cross-owner denial. |
| ValidateActiveResourceScope | CustomersVendorAndAccessQueryCoverageSqlTests, CustomersPublicApiSqlTests | Active, inactive, archived and cross-owner resources. |
| CheckStoreAccess | CustomersVendorAndAccessQueryCoverageSqlTests, CustomersPublicApiSqlTests | Membership, store grants, cross-owner, inactive and missing store. |
| GetAccessibleStores | CustomersVendorAndAccessQueryCoverageSqlTests, CustomersPublicApiSqlTests | Restriction and current delegated session. |
| EnsureCurrentPricingScope | CustomersVendorAndAccessQueryCoverageSqlTests, CustomersPublicApiSqlTests | Valid scope, mismatched grant and identifier checks. |
| GetCurrentStorefront | CustomersVendorAndAccessQueryCoverageSqlTests, CustomersPublicApiSqlTests | Member, nonmember, current and stale delegation. |
| GetStoreAccessGrants | CustomersVendorAndAccessQueryCoverageSqlTests | Customer membership and explicit store grant DTOs. |
| GetDiscountCategories | CustomersVendorAndAccessQueryCoverageSqlTests, CustomersPublicApiSqlTests | Authorized category lookup. |
| GetDiscountAudience | CustomersVendorAndAccessQueryCoverageSqlTests | Payment and delivery restriction mapping and cross-owner rejection. |
| GetOrderableBranches | CustomersVendorAndAccessQueryCoverageSqlTests, CustomersCommandPersistenceSqlTests | Grant-scoped branch and denied second store. |
| ExportCustomersMasterData | CustomersExportQueryCoverageSqlTests | All eight CSV projections, Cities contract with Persian text and CSV escaping, header-only empty export, unknown resource. |
| SuggestStoreAddress | CustomersExportQueryCoverageSqlTests, NeshanAddressLookupTests | Coordinates, cancellation and result through MediatR. External adapter uses a controlled provider fixture. |

## Repository operations

The following operations execute indirectly through the named MediatR fixture. The existing `CustomerQueryPersistenceSqlTests` and `CustomersCommandPersistenceSqlTests` also exercise the underlying repositories directly for the pilot, store detail, and vendor-request cases.

| Port and operation | Evidence | Scenario |
| --- | --- | --- |
| `IVendorBranchAccessRequestsQueryRepository.GetLatestVendorBranchAccessRequestStatusAsync` | CustomersVendorAndAccessQueryCoverageSqlTests | Latest status by customer/store/vendor |
| `IVendorBranchAccessRequestsQueryRepository.GetVendorBranchAccessRequestsAsync` | CustomersVendorAndAccessQueryCoverageSqlTests | Request listing, normalization and filtering |
| `IExportQueryRepository.GetCountriesForExportAsync` | CustomersExportQueryCoverageSqlTests | Country CSV |
| `IExportQueryRepository.GetProvincesForExportAsync` | CustomersExportQueryCoverageSqlTests | Province-country CSV join |
| `IExportQueryRepository.GetCitiesForExportAsync` | CustomersExportQueryCoverageSqlTests | City key, name, province code and active flag from migrated SQL tables |
| `IExportQueryRepository.GetCustomerCategoriesForExportAsync` | CustomersExportQueryCoverageSqlTests | Customer category CSV |
| `IExportQueryRepository.GetStoreCategoriesForExportAsync` | CustomersExportQueryCoverageSqlTests | Store category CSV |
| `IExportQueryRepository.GetCustomersForExportAsync` | CustomersExportQueryCoverageSqlTests | Customer export excludes archived parents |
| `IExportQueryRepository.GetStoresForExportAsync` | CustomersExportQueryCoverageSqlTests | Stores export verifies owner-code join |
| `IExportQueryRepository.GetStoreVendorBranchesForExportAsync` | CustomersExportQueryCoverageSqlTests | Vendor branch CSV link |
| `ICategoryQueryRepository.GetCustomerCategoryAsync` | CustomersCoreQueryCoverageSqlTests | Customer category detail |
| `ICategoryQueryRepository.GetAllCustomerCategoriesAsync` | CustomersCoreQueryCoverageSqlTests | Customer categories active filter |
| `ICategoryQueryRepository.GetCustomerCategoriesByIdsAsync` | CustomersCoreQueryCoverageSqlTests | Customer category IDs and DTO |
| `ICategoryQueryRepository.GetStoreCategoriesByIdsAsync` | CustomersCoreQueryCoverageSqlTests | Store category IDs and DTO |
| `ICategoryQueryRepository.SearchStoreCategoriesAsync` | CustomersCoreQueryCoverageSqlTests, CustomersSearchCursorSqlTests | Store category search and datetime2 cursor precision |
| `ICategoryQueryRepository.GetStoreCategoryAsync` | CustomersCoreQueryCoverageSqlTests | Store category header |
| `ICategoryQueryRepository.GetStoreCategoryRestrictionsAsync` | CustomersCoreQueryCoverageSqlTests | Category-specific delivery restriction |
| `ICategoryQueryRepository.GetCustomerCategoryPageAsync` | CustomersCoreQueryCoverageSqlTests | Customer category page search/count |
| `ICategoryQueryRepository.GetStoreCategoryPageAsync` | CustomersCoreQueryCoverageSqlTests | Store category page search/count |
| `ICategoryQueryRepository.GetCustomerCampaignUsersAsync` | CustomersCoreQueryCoverageSqlTests | Campaign user resolution by customer categories |
| `ICategoryQueryRepository.GetStoreCampaignUsersAsync` | CustomersCoreQueryCoverageSqlTests | Campaign user resolution by store categories |
| `ICategoryQueryRepository.GetActiveCustomerCampaignCategoryIdsAsync` | CustomersCoreQueryCoverageSqlTests | Active customer campaign category validation |
| `ICategoryQueryRepository.GetExistingStoreCampaignCategoryIdsAsync` | CustomersCoreQueryCoverageSqlTests | Existing store campaign category validation |
| `IGeographyQueryRepository.GetCountryPageAsync` | CustomersCoreQueryCoverageSqlTests | Country page code filter |
| `IGeographyQueryRepository.GetCityPageAsync` | CustomersCoreQueryCoverageSqlTests | City page parent filters and multi-map |
| `IGeographyQueryRepository.GetProvincePageAsync` | CustomersCoreQueryCoverageSqlTests | Province page parent filter and multi-map |
| `ICustomerQueryRepository.GetByIdAsync` | CustomersCoreQueryCoverageSqlTests | Customer detail and missing ID |
| `ICustomerQueryRepository.GetAccessibleAsync` | CustomersCoreQueryCoverageSqlTests | Accessible active customers scoped by member |
| `ICustomerQueryRepository.GetPageAsync` | CustomersCoreQueryCoverageSqlTests | Customer page including archived selection and filters |
| `ICustomerQueryRepository.SearchAsync` | CustomersCoreQueryCoverageSqlTests, CustomersSearchAuthorizationSqlTests, CustomersSearchCursorSqlTests | Customer scope applied before ordered datetime2 pagination |
| `ICustomerQueryRepository.GetCustomersByIdsAsync` | CustomersCoreQueryCoverageSqlTests | Bulk names and missing IDs |
| `ICustomerQueryRepository.GetIntelligenceCustomersAsync` | CustomersCoreQueryCoverageSqlTests | Intelligence list and active store aggregation |
| `ICustomerQueryRepository.GetIntelligenceCustomerAsync` | CustomersCoreQueryCoverageSqlTests | Intelligence detail and missing ID |
| `ICustomerQueryRepository.CustomerExistsAsync` | CustomersCoreQueryCoverageSqlTests | Customer-category parent existence |
| `ICustomerQueryRepository.GetAssignedCustomerCategoriesAsync` | CustomersCoreQueryCoverageSqlTests | Assigned active customer categories |
| `ICustomerQueryRepository.GetCustomerCreditLedgerPageAsync` | CustomersCoreQueryCoverageSqlTests | Scoped credit ledger and query filters |
| `ICustomerQueryRepository.CustomerExistsForCreditLedgerAsync` | CustomersCoreQueryCoverageSqlTests | Credit-ledger owner existence excluding archived |
| `IStoreQueryRepository.GetStoreOptionsAsync` | CustomersStoreQueryCoverageSqlTests | Active store options |
| `IStoreQueryRepository.GetStoresByCustomerIdsAsync` | CustomersStoreQueryCoverageSqlTests | Grouped stores by owner |
| `IStoreQueryRepository.GetStoresByIdsAsync` | CustomersStoreQueryCoverageSqlTests | Store lookup by IDs |
| `IStoreQueryRepository.GetIntelligenceStoresAsync` | CustomersStoreQueryCoverageSqlTests | Intelligence store list filter |
| `IStoreQueryRepository.GetIntelligenceStoreAsync` | CustomersStoreQueryCoverageSqlTests | Intelligence store detail |
| `IStoreQueryRepository.SearchStoresAsync` | CustomersStoreQueryCoverageSqlTests, CustomersSearchAuthorizationSqlTests, CustomersSearchCursorSqlTests | Store ownership, membership and grant scope applied before ordered datetime2 pagination |
| `IStoreQueryRepository.ExistsForCustomerLookupAsync` | CustomersStoreQueryCoverageSqlTests | Customer existence for store list |
| `IStoreQueryRepository.GetCustomerStoresAsync` | CustomersStoreQueryCoverageSqlTests | Stores scoped by customer |
| `IStoreQueryRepository.StoreExistsForCategoriesAsync` | CustomersStoreQueryCoverageSqlTests | Parent existence for category list |
| `IStoreQueryRepository.GetAssignedStoreCategoriesAsync` | CustomersStoreQueryCoverageSqlTests | Assigned store categories |
| `IStoreQueryRepository.GetStoreCoordinatesAsync` | CustomersStoreQueryCoverageSqlTests | Origin coordinates and missing-origin branch |
| `IStoreQueryRepository.FindNearbyStoreCandidatesAsync` | CustomersStoreQueryCoverageSqlTests | Nearby bounding-box candidates |
| `IStoreQueryRepository.GetMyStoresAsync` | CustomersVendorAndAccessQueryCoverageSqlTests | Current user store list |
| `IStoreQueryRepository.GetMyStoreBranchLinksAsync` | CustomersVendorAndAccessQueryCoverageSqlTests | Current user store vendor link lookup |
| `IStoreQueryRepository.GetStorePageAsync` | CustomersStoreQueryCoverageSqlTests | Store page count, scope and offsets |
| `IStoreQueryRepository.GetStoreAsync` | CustomersStoreQueryCoverageSqlTests | Store detail header, categories and method restrictions |
| `IStoreVendorQueryRepository.GetAssignedVendorIdsForStoreAsync` | CustomersVendorAndAccessQueryCoverageSqlTests | Assigned vendor list |
| `IStoreVendorQueryRepository.GetStoreVendorBranchIdsAsync` | CustomersVendorAndAccessQueryCoverageSqlTests | Branch identifier list |
| `IStoreVendorQueryRepository.IsVendorAssignedToStoreAsync` | CustomersVendorAndAccessQueryCoverageSqlTests | Vendor assignment existence |
| `IStoreVendorQueryRepository.StoreExistsAsync` | CustomersVendorAndAccessQueryCoverageSqlTests | Existing store and missing store branch paths |
| `IStoreVendorQueryRepository.GetStoreVendorBranchesAsync` | CustomersVendorAndAccessQueryCoverageSqlTests | Store vendor branch joins |
| `IStoreVendorQueryRepository.GetActiveStoreVendorIdsAsync` | CustomersVendorAndAccessQueryCoverageSqlTests | Active vendor catalog assignments |
| `IStoreVendorQueryRepository.GetStoreVendorPageAsync` | CustomersVendorAndAccessQueryCoverageSqlTests | Vendor page count and store filter |
| `IStoreVendorQueryRepository.GetAdminStoreVendorBranchPageAsync` | CustomersVendorAndAccessQueryCoverageSqlTests | Admin branch page count and customer join |
| `IAccessQueryRepository.IsMemberAsync` | CustomersVendorAndAccessQueryCoverageSqlTests | Financial membership check |
| `IAccessQueryRepository.CanAccessStoreOrderHistoryAsync` | CustomersVendorAndAccessQueryCoverageSqlTests | Order history access predicates |
| `IAccessQueryRepository.GetCurrentCustomerAccessAsync` | CustomersVendorAndAccessQueryCoverageSqlTests | Customer lifecycle, membership and grant state |
| `IAccessQueryRepository.GetCurrentStoresAsync` | CustomersVendorAndAccessQueryCoverageSqlTests | Read stores and grant state for requested scope |
| `IAccessQueryRepository.GetStoreAccessGrantsAsync` | CustomersVendorAndAccessQueryCoverageSqlTests | Store access grant projection |
| `IAccessQueryRepository.GetDiscountCustomerAsync` | CustomersVendorAndAccessQueryCoverageSqlTests | Discount customer projection |
| `IAccessQueryRepository.GetDiscountStoreAsync` | CustomersVendorAndAccessQueryCoverageSqlTests | Discount store projection |
| `IAccessQueryRepository.GetDiscountCustomerCategoryIdsAsync` | CustomersVendorAndAccessQueryCoverageSqlTests | Discount customer categories |
| `IAccessQueryRepository.GetDiscountStoreCategoryIdsAsync` | CustomersVendorAndAccessQueryCoverageSqlTests | Discount store categories |
| `IAccessQueryRepository.GetDiscountStoreRestrictionsAsync` | CustomersVendorAndAccessQueryCoverageSqlTests | Discount method restrictions |
| `IAccessQueryRepository.GetOrderableBranchLinksAsync` | CustomersVendorAndAccessQueryCoverageSqlTests | Orderable branch links |

## Read boundaries and specialized services

| Operation | Evidence |
| --- | --- |
| Keyed ReadDatabase | CustomersReadPolicyCoverageSqlTests connects as the dedicated SQL principal. SQL permits SELECT and rejects INSERT, UPDATE, DELETE, CREATE TABLE and reads on the foreign fixture schema. The same SQL is rejected at the centralized validator boundary. |
| Eventual and Strong | CustomersReadPolicyCoverageSqlTests toggles a disposable catalog to READ_ONLY. Eventual succeeds and Strong rejects it, including both scoped searches. Bad read credentials propagate SQL error 18456 through MediatR and Checkout while the write credentials remain valid. |
| IReadTransactionExecutor and CheckoutStoreLease | CustomersReadPolicyCoverageSqlTests observes the dedicated SQL session at isolation level 4, cancels the Checkout continuation, and verifies that the session and its transaction are gone. It also checks denial for a mismatched store. CheckoutStoreLeaseSqlTests verifies that store deactivation waits until the lease exits and that a later checkout is denied. |
| Query timeout and cancellation under a SQL lock | CustomerQueryPersistenceSqlTests exercises the SQL command timeout, in-flight cancellation and safe telemetry. |
| StorePostalGeographyReader | PostalInquiryCommandSqlTests resolves a persisted city and province through the production Strong query executor under a restricted database principal. |
| Store delegation, SQL schema and registration policy | CustomersPublicApiSqlTests covers current and stale delegation and SQL failure propagation. CustomerQueryPersistenceSqlTests covers registration key isolation and prohibited normalization. CustomersConnectionPolicyTests retain the approved Startup policy for a shared SQL Login. |

## CUST-12E-FIX regressions

- **Search authorization.** Both handlers previously ignored `UserId`. The handlers now resolve the requesting identity and reuse the authenticated `customers-read` permission used by the administrative lists. Unprivileged searches use current customer membership and, for stores, current grants within each store's owning customer. When a visitor session is present, the existing delegation validator binds it to the caller, customer and store. Delegation takes precedence over directory access and honors grant restrictions. The Strong SQL reads combine these predicates with the term filters before lookahead and limits. Both response contracts expose `HasNextPage` and a cursor and have no total-count field. Regressions verify visible items and the lookahead count, including foreign records interleaved between allowed rows.
- **Cursor precision.** These three searches are the module's timestamp-cursor paths. Their columns use `datetime2` and their existing cursors round-trip the timestamp. A SQL probe returned `08:00:00.0000000` for the inferred Dapper parameter and `08:00:00.0010000` when explicitly bound as `DateTime2`. Module repositories now send a seven-digit invariant ISO 8601 parameter through the centralized executor and convert the parameter to `datetime2(7)` in SQL. The comparisons use the original column and the existing descending `CreatedAt, Id` order. Four single-row pages verify adjacent 100 ns ticks, identical timestamps, exact cursor values and the final-page flag. These cursor APIs offer descending order. Existing offset-query tests continue to cover their ascending and descending options.
- **City CSV export.** `Cities.Code` was absent from the model and migrated SQL schema, so the former projection failed with SQL error 207. The projection uses the stable integer City ID, as exposed by the geography API, in the existing `code` CSV column. The header remains `code,name,provinceCode,isActive`. Real SQL tests verify the exact header and row, Persian text, comma and quote escaping, and the empty export.

The targeted regressions close the four remaining QueryHandler and four repository-method scenarios. Verified behavior is 57 of 57 QueryHandlers and 72 of 72 repository methods. The fixes require no schema change and use the existing read and write separation, SQL validator, and centralized executor.

## Final verification

The CUST-12E baseline was 147 integration, 101 unit, 110 architecture and 27 contract passes. The CUST-12E-FIX focused run passed 11 SQL cases, including four added cases, with zero failures or skips.

The final run passed 151 distinct integration, 101 unit, 110 architecture and 27 contract cases (389 total), with zero failures and skips. The four test projects built with zero warnings and errors. Integration execution used isolated SQL Server 2022 and RabbitMQ containers and a dedicated LocalDB instance for the SQL outage cases.

After dropping the fixture QA catalog and read login, the SQL Server and LocalDB catalog checks each returned zero user databases. Broker verification found zero vhosts after removing the task vhost. The task inventory returned zero containers, volumes, LocalDB instances and LocalDB instance data files after teardown.

## Files changed in CUST-12E-FIX

| Area | Files |
| --- | --- |
| Application | `CustomerDirectoryPermissions.cs`, `CustomerSearchScope.cs`, `ICustomerSearchScope.cs`, `ICustomerQueryRepository.cs`, `IStoreQueryRepository.cs`, `SearchCustomersQueryHandler.cs`, `SearchStoresQueryHandler.cs`, `CityExportRow.cs`, `ExportCustomersMasterDataQueryHandler.cs` |
| Infrastructure | `CustomerSearchAuthorization.cs`, `CustomerSearchAccessSql.cs`, `CustomerCursorTimestamp.cs`, `CustomerQueryRepository.cs`, `StoreQueryRepository.cs`, `CategoryQueryRepository.cs`, `ExportQueryRepository.cs`, `DependencyInjection.cs` |
| Presentation | `Permissions.cs` |
| Integration tests | `CustomerQueryPersistenceSqlTests.cs`, `CustomersCoreQueryCoverageSqlTests.cs`, `CustomersQueryCoverageFixture.cs`, `CustomersExportQueryCoverageSqlTests.cs`, `CustomersReadPolicyCoverageSqlTests.cs`, `CustomersSearchAuthorizationSqlTests.cs`, `CustomersSearchCursorSqlTests.cs` |
| Test documentation | `query-persistence-coverage.md` |
