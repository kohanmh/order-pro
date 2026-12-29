# CUST-12D Customers command persistence coverage

The inventory is 44 concrete `ICommandHandler` registrations, 58 methods declared on nine command repository ports, and four reusable `IGenericCommandRepository` operations. Seven ports inherit the generic contract. The vendor request implementation also inherits it internally and exposes only `StageIfEligibleAsync` through its port. The tests use production MediatR registration, SQL Server repositories and the registered Customers UnitOfWork. Test readbacks use new scopes. The postal lookup uses a SQL principal with schema SELECT rights and a fixture cache for the short-lived verification record.

## Command operations

The evidence column gives the test file within `OrderPro.Modules.Customers.IntegrationTests`. The table records the exercised paths. Authorization rules owned by Presentation are outside the MediatR boundary.

| Command | SQL evidence | Scenarios exercised |
| --- | --- | --- |
| AdjustCustomerCredit | CreditAdjustmentIdempotencySqlTests | Concurrent payload conflict, normalized replay, one tracked ledger and committed balance |
| AssignCustomerCategory | CustomerAdministrationCommandSqlTests | Invalid category, duplicate IDs and repeated assignment, one membership |
| AssignStoreCategories | StoreAdministrationCommandSqlTests | Unknown category, repeated assignment, one scoped relationship |
| CreateCity | GeographyCommandSqlTests | Create with province, duplicate name, missing province |
| CreateCountry | GeographyCommandSqlTests | Validation, create, duplicate name and code |
| CreateCustomer | CustomerCommandAtomicitySqlTests, CustomersInboxRemediationSqlTests | Create, actor conflict, replay, duplicate code, invalid categories, exception and cancellation before SQL commit, inactive record |
| CreateCustomerCategory | CustomerAdministrationCommandSqlTests | Validation, create, duplicate slug |
| CreateMyStore | StoreRegistrationSqlTests, CustomersCommandPersistenceSqlTests | Ownership, consumed verification, store/vendor links, competing payloads and operation IDs, replay |
| CreateProvince | GeographyCommandSqlTests | Create with country, scoped duplicate name and code, missing country |
| CreateRegisteredCustomer | CustomerExistingFileSqlTests, CustomersInboxRemediationSqlTests | Match existing file, ownership, persist one membership, replay, identity flow conflicts |
| CreateStore | StoreAdministrationCommandSqlTests | Missing customer, dependency failure, concurrent replay, payload and actor conflicts, relationships and receipt |
| CreateStoreCategory | StoreAdministrationCommandSqlTests | Create restrictions, duplicate name and default |
| CreateVendorBranchAccessRequest | StoreImportAndVendorCommandSqlTests | Missing vendor/customer, reject a store under another customer, one committed pending request under simultaneous calls |
| DeactivateMyStore | StoreRegistrationSqlTests | Scoped deactivation and committed store state |
| DeleteCity | GeographyCommandSqlTests | Physical delete, missing ID, preserve unrelated row |
| DeleteCountry | GeographyCommandSqlTests | Referenced country rejected, physical delete, missing ID |
| DeleteCustomer | CustomersCommandPersistenceSqlTests, CustomerAdministrationCommandSqlTests | Soft delete, deactivate stores, subsequent restore |
| DeleteCustomerCategory | CustomerAdministrationCommandSqlTests | Physical delete, missing ID, preserve customer |
| DeleteCustomerMembership | CustomerAdministrationCommandSqlTests | Physical delete, repeat returns not found |
| DeleteProvince | GeographyCommandSqlTests | Referenced province rejected, physical delete, missing ID |
| DeleteStoreCategory | StoreAdministrationCommandSqlTests | Physical delete, remove owned restrictions, preserve unrelated restrictions and a same-ID store restriction, repeat returns not found |
| GrantCustomerAccess | CustomerAdministrationCommandSqlTests | Reject invalid ownership before committing membership and store grants, persist valid scoped grants |
| GrantCustomerMembership | CustomerAdministrationCommandSqlTests, PostalInquiryCommandSqlTests | Commit first membership, prevent duplicate, enable postal lookup |
| GrantStoreAccess | CustomerAdministrationCommandSqlTests | Prevent duplicate, reject cross-customer store |
| ImportCustomers | CustomersCommandPersistenceSqlTests, CustomerProfileAndImportSqlTests, CustomerCommandAtomicitySqlTests | Chunked commits, archived stores and archive replay, mixed valid/invalid credit, corrected retries, commit interruption |
| ImportStores | StoreImportAndVendorCommandSqlTests, CustomerCommandAtomicitySqlTests | Mixed valid/invalid inputs, preserve owner and profile on rejection, corrected retries, commit interruption, archive by owner/code |
| ImportStoreVendorBranches | StoreImportAndVendorCommandSqlTests | Mixed branch ownership results, repeat, scoped archive |
| InquireMyStorePostalCode | PostalInquiryCommandSqlTests | Validation, nonmember, provider failure, successful SQL city resolution and verification record |
| MapStoreVendorBranch | StoreImportAndVendorCommandSqlTests | Branch-owner mismatch, commit, replay, duplicate mapping |
| RegisterUnverifiedCustomer | CustomersInboxRemediationSqlTests, CustomersMessagingArchiveSqlTests | Persist registration and receipt, identity and fingerprint cases, historical replay |
| RemoveCustomerCategory | CustomerAdministrationCommandSqlTests | Remove association, repeat returns not assigned |
| RemoveStoreCategory | StoreAdministrationCommandSqlTests | Remove association, repeat returns not assigned |
| RemoveStoreVendorBranch | StoreImportAndVendorCommandSqlTests | Reject mismatched store, physical delete only matching mapping |
| RestoreCustomer | CustomerAdministrationCommandSqlTests | Missing, active customer rejected, restore deleted customer, no store reactivation |
| RevokeStoreAccess | CustomerAdministrationCommandSqlTests | Physical delete grant, repeat returns not found |
| SetCustomerCreditLimit | CustomerAdministrationCommandSqlTests | Invalid and stale versions, rollback reservation, commit and replay, conflicting payload |
| StoreActivation | CustomerAdministrationCommandSqlTests | Missing store, deactivate and reactivate |
| UpdateCity | GeographyCommandSqlTests | Track and persist renamed entity, duplicate, missing city or province |
| UpdateCountry | GeographyCommandSqlTests | Track and persist rename, duplicate code, missing ID |
| UpdateCustomer | CustomersCommandPersistenceSqlTests, CustomerProfileAndImportSqlTests | Commit profile mutation, exact replay, invalid and stale RowVersion, missing customer, immutable code, retry with the same key |
| UpdateCustomerCategory | CustomerAdministrationCommandSqlTests | Persist tracked edit and new RowVersion, reject invalid and stale RowVersion |
| UpdateProvince | GeographyCommandSqlTests | Persist rename, reject competing country/code, missing province or country |
| UpdateStore | StoreAdministrationCommandSqlTests | Persist tracked edit and relationship replacement, reject invalid and stale RowVersion, replay |
| UpdateStoreCategory | StoreAdministrationCommandSqlTests | Update restrictions, reject competing default and unavailable provider, preserve prior state |

## Repository operations

Methods on each row share the listed SQL evidence. Evidence marked indirect comes from the actual registered repository used by the command.

| Port | Methods | Evidence |
| --- | --- | --- |
| Customer | GetWithCreditAsync, GetLedgerByIdempotencyKeyAsync | CreditAdjustmentIdempotencySqlTests. Included ledger and balance on a fresh context. The handler calls the ledger lookup during replay |
| Customer | GetForUpdateAsync, GetByIdsForUpdateAsync, GetByCodesForUpdateAsync, GetCodeOwnersAsync, GetExistingIdsAsync, ExistsUndeletedAsync, IsCodeTakenAsync | CommandRepositoryBulkSqlTests and its DeleteCustomer call. Tracked identity, empty and missing inputs, soft-delete filtering and scoped code exclusion |
| Customer | FindForRegistrationAsync | CustomerExistingFileSqlTests and CustomersInboxRemediationSqlTests. Existing-file match, membership and identity conflict |
| Customer | LoadStoresForArchiveAsync | CustomerProfileAndImportSqlTests. Load only the archived customer's stores before applying the aggregate transition |
| Customer | SetOriginalRowVersion | CustomerAdministrationCommandSqlTests and CustomersCommandPersistenceSqlTests. Stale and valid versions in actual commands |
| Customer | HasCategoryMembershipAsync, GetAssignedCategoryIdsAsync, AddCategoryMembership, RemoveCategoryMembership, GetCategoryMembershipAsync | CustomerAdministrationCommandSqlTests. Direct existence and indirect duplicate assignment/removal |
| CustomerAccess | IsMemberAsync, GrantMembershipAsync, GrantStoreAccessAsync, RevokeMembershipAsync, RevokeStoreAccessAsync, GetStoreGrantIdsAsync | CustomerAdministrationCommandSqlTests. Direct authorization queries and commands for each relationship mutation |
| Store | GetForUpdateAsync, SetOriginalRowVersion, ReplaceMethodRestrictionsAsync, ReplaceCategories | StoreAdministrationCommandSqlTests. Registered UpdateStore with included children, stale version and actual scope replacement |
| Store | GetByIdsForUpdateAsync, GetByCustomerCodePairsForUpdateAsync, GetCustomerCodeOwnersAsync, GetExistingIdsAsync | CommandRepositoryBulkSqlTests. Empty inputs, exact tuple matching and tracked edits |
| Store | InsertVendorBranch, GetVendorBranchesByIdsAsync, GetVendorBranchesByPairsAsync, GetVendorBranchAsync, ListVendorBranchesAsync, RemoveVendorBranch | StoreImportAndVendorCommandSqlTests. Mapping, import by ID/pair, replay and scoped removals |
| Store | ExistsStoreVendorBranchAsync | StoreImportAndVendorCommandSqlTests. Indirect check before staging the vendor access request |
| Store | ExistsForCustomerAsync, GetCategoryMembershipAsync, GetAssignedCategoryIdsAsync, AddCategoryMembership, RemoveCategoryMembership | CustomerAdministrationCommandSqlTests and StoreAdministrationCommandSqlTests. Ownership and relationship round trip |
| StoreCategory | IsNameUniqueAsync, HasDefaultCategoryAsync, ExistAllAsync, ReplaceMethodRestrictionsAsync | StoreAdministrationCommandSqlTests. Duplicate/default checks, unknown category and replacement |
| CustomerCategory | IsSlugUniqueAsync, AreAllActiveAsync, SetOriginalRowVersion | CustomerAdministrationCommandSqlTests and CustomerCommandAtomicitySqlTests. Duplicate slug, valid/missing membership target, conflict |
| Country | IsNameUniqueAsync, IsCodeUniqueAsync | GeographyCommandSqlTests. Duplicate and self exclusion |
| Province | HasProvincesInCountryAsync, IsNameUniqueAsync, IsCodeUniqueAsync | GeographyCommandSqlTests. Both dependency outcomes and country-scoped uniqueness |
| City | HasCitiesInProvinceAsync, IsDuplicateAsync | GeographyCommandSqlTests. Both dependency outcomes and duplicate city |
| VendorBranchAccessRequest | StageIfEligibleAsync | StoreImportAndVendorCommandSqlTests. Serializes the eligibility scan and insert in the caller's transaction |

`GetByIdAsync`, `ExistsAsync`, `Add`, and `Delete` are one shared implementation. The existing generic country test and new hierarchy/category tests verify tracked retrieval, predicate existence, INSERT and physical DELETE. Customer and Store are preserved by the command lifecycle through soft delete and deactivation. Raw physical removal of those aggregates and calls to the vendor implementation's internal generic API would bypass that contract.

`ICustomersUnitOfWork.SaveChangesAsync` is exercised by the registered handlers and direct repository scopes. Shared concurrency mapping is exercised by stale row versions and the existing unique-index test. The customer-create commit interceptor sees customer, membership and receipt rows on the actual transaction before injecting an exception or cancellation. An independent connection then sees no such rows. The live Customers messaging suite supplies separate Inbox/Outbox atomicity and retry evidence. Customer creation has no registered domain route for `CustomerCreatedDomainEvent`; its production write path leaves Outbox empty.

## CUST-12D-FIX regressions

The tests use disposable SQL Server databases. Committed or rolled-back state is read from independent DbContext scopes.

| Defect | Cause and prior SQL state | Regression expectation |
| --- | --- | --- |
| BUG-01 | Customer and Store were checked independently so a cross-owner request could be committed | Validate ownership inside the transaction. A mismatch leaves request, Outbox and idempotency tables empty |
| BUG-02 | Customer profile and restore ran before validating the credit limit. A valid sibling caused the rejected profile change to commit | Check credit before changing profile or archive state. Claim the code only after success. The valid insert commits, the rejected row retains its state, and a corrected item can retry |
| BUG-03 | Store reassignment and rename ran before validating the configuration. A valid sibling caused the rejected owner or identity change to commit | Validate the configuration before applying any field changes, including ownership. Claim the pair only after success. The valid row commits and a corrected item can retry |
| BUG-04 | Two baseline SQL Server deadlock graphs show `RangeS-S` on `PK_VendorBranchAccessRequests` with competing `RangeI-N` conversions at INSERT. The only secondary index starts with requester and timestamp, so it cannot seek on StoreId/VendorId/Status | Acquire a database-scoped, transaction-owned exclusive application lock before scanning pending requests. The lock covers the request aggregate because the unindexed range scan is shared across stores. Use the existing single retry for SQL error 1205. Repeated starts with two and four scopes produce one committed request and expected pending conflicts |
| BUG-05 | Bulk lookup omitted stores, so soft delete left dependent stores active | Load stores in one query for the resolved archive candidates, then use `Customer.Delete` in the same chunk. Replay repairs an active store on a previously archived customer while preserving archive metadata |
| BUG-06 | The polymorphic method restriction has a scope discriminator and no category-only FK, so category deletion left an orphan | Stage removal by category scope and identifier in the same UnitOfWork save as the category delete. Restrictions for other scopes remain |

The import interruption cases inspect the actual open transaction after EF has written its rows. They inject an exception or cancellation before commit, verify rollback and tracker cleanup, and retry with the same scope. There is one save for the successful chunk. The test for cancellation at entry enumerates all 44 registered request types and verifies an empty database from a fresh scope.

The SQL Server lock operation runs through the shared `GenericCommandRepository` and uses the existing transaction executor and schema. Previously orphaned restrictions and mismatched requests require a separate data repair. The SQL fixtures simulate external providers at their contract boundary.

Verification finished with 136 integration, 101 unit, 27 contract and 110 architecture cases passing. There were zero failures and zero skips in the final results. The SQL Server deadlock log contained only the two pre-fix graphs for this table. SQL Server and LocalDB each reported zero disposable databases before teardown. The dedicated RabbitMQ vhost, containers and broker volume were removed.
