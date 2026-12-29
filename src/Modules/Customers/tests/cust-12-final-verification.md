# CUST-12H final Customers verification

**Technical PASS · Business policy DEFERRED**

The Debug build of OrderPro.slnx on fix/agents completed with zero errors and warnings. Customers passed 470 tests with zero failures and zero skips. Unit passed 153, Architecture passed 119, Contract passed 28 and Integration passed 170. Integration used SQL Server 2022 and RabbitMQ in dedicated Docker containers plus an exclusive SQL Server LocalDB instance. The three disjoint integration batches contained one pooled-connection case, 157 Docker cases and 12 LocalDB cases. Each baseline test ran once. The result XML test names matched all 470 baseline cases.

## Production coverage

| Layer | Lines | Branches | Methods |
| --- | ---: | ---: | ---: |
| Domain | 97.25% (1097/1128) | 88.01% (257/292) | 96.11% (272/283) |
| Application | 90.77% (4890/5387) | 74.10% (1136/1533) | 98.84% (1362/1378) |
| Infrastructure | 93.21% (2634/2826) | 82.08% (261/318) | 94.85% (276/291) |
| Presentation | 97.28% (1934/1988) | 63.22% (110/174) | 100.00% (316/316) |
| PublicApi | 70.00% (91/130) | N/A (0 points) | 70.00% (91/130) |
| Bootstrapper | 100.00% (12/12) | N/A (0 points) | 100.00% (3/3) |

Line counts use distinct source lines per assembly. Method coverage counts instrumentable methods with a sequence point. A method hit establishes execution and does not establish a behavioral assertion. Source-mapped async state machines and lambdas remain attributed to their original source, even when their IL names differ. PublicApi measures executable default bodies and DTO code. Application owns the implementation coverage. PublicApi and Bootstrapper have zero instrumentable branch points. The Customers IntegrationEvents assembly has zero instrumentable points and is outside the six requested rows.

## Behavioral evidence reconciled with the inventories

| Area | Evidence from this run |
| --- | --- |
| Commands and write repositories | The [command matrix](command-persistence-coverage.md) indexes 44 handlers, 58 declared command-port methods and four GenericCommandRepository operations. Existing SQL assertions cover committed mutations and rollback, cancellation and replay using independent readback. The inventory describes approved scenarios by operation. |
| Queries and read repositories | The [query matrix](query-persistence-coverage.md) indexes 57 handlers and 72 methods on eight query ports. The real SQL tests cover visible and missing rows, membership, grants, Strong reads, deduplication, cursor precision and no unintended writes. |
| Domain and validators | The [domain and contract matrix](domain-public-api-http-coverage.md) indexes 81 declared public domain methods and maps the validator contracts. Unit and integration tests passed. A hit on an error factory does not establish that every caller branch was exercised. |
| PublicApi and HTTP | The same matrix indexes the specialized contracts and their SQL/TestServer evidence. Contract and integration logs matched all 89 manifest routes. Route execution includes permission-denial responses and does not imply full payload/permission combinations. The production DI and target-handler evidence for the four Pricing and Ordering adapters comes from CUST-12F-FINAL. This run used the existing Customers fixtures. |
| Integration events | UserRegistered and CustomerMobileConfirmed broker tests passed, including repeated delivery, dead-letter and rollback cases. Malformed mobile and national-code rejection remains a separate contract decision. |
| Transaction and recovery | Existing COMMIT and rollback tests, duplicate request and replay tests, Business Idempotency receipts, Unified Inbox/Outbox and broker/SQL outage and process-termination cases passed. Shared BuildingBlocks implementation coverage is outside the Customers percentages. |
| Architecture and analyzers | All 119 [architecture cases](architecture-enforcement-coverage.md) passed, including the Roslyn valid and invalid specimens, transaction ownership and the inbound/outbound HTTP guards. |

## Uncovered code and technical risk

The coverage inventory records 81 executable method entries with zero hits and 5 source types with no executable hits. The latter are `CachedMyStorePostalInquiryStore`, `ICustomerStoreAccessApi`, `DirectoryCustomer`, `DirectoryStore`, `ICustomerDirectoryApi`. The companion CSV lists every fully uncovered method and every partially covered method with missed lines or branch points. IL names identify async and lambda entries. Default compatibility bodies on interfaces and unused DTO accessors account for part of the PublicApi gap.

| Priority | Observed gap | Evidence |
| --- | --- | --- |
| P1 | The identity-mismatch alternatives in customer/visitor scope resolution did not both execute. Authorization coverage already includes ordinary cross-resource, revoked-session and delegated cases. | CustomerSearchAuthorization.cs lines 25 and 38 |
| P1 | Reserving a verification ID and a registration operation has residual branch gaps around competing receipts, replay after a rejected attempt, and rechecking customer membership and expiry before persisting. Existing SQL cases verify clean rollback and supported replay behavior. | CreateMyStoreCommandHandler.cs lines 66, 78, 95, 100, 150, 157, 167, 175 and 187 |
| P1 | Some authenticated caller-facing PublicApi variants have no direct execution evidence here. Campaign category validation, customer directory listing and authorized store-category lookup entered through HTTP or fixture contracts do not prove execution through the migrated in-process facade. | CustomerApi.CallerDirectory.cs lines 53, 98 and 111 |
| P2 | The production postal-inquiry cache adapter was not exercised. Its use-case tests use a fixture cache or substitute store. | CachedMyStorePostalInquiryStore.cs lines 9–18 |
| P2 | Some dependency failure outcomes on the Pricing/Ordering adapter paths remained unhit. The successful production handlers and permission decisions were previously verified in CUST-12F-FINAL. | PricingClient.cs lines 26 and 48; OrderingMethodsClient.cs line 42 |

These are coverage gaps. No critical technical regression was observed. FieldSales pre-Visit authorization remains a deferred business policy decision.

## Reproduction and exclusions

Use Coverlet console 10.1.1 and the Debug test executable of each Customers project. Pass the corresponding test DLL as the instrumenting input and its same-directory EXE as the target. For each run pass an XML result path through targetargs, set a unique output prefix, and request JSON and OpenCover output. Merge each JSON into the next with --merge-with. Run Unit, Architecture, Contract, pooled Integration, Docker Integration and LocalDB Integration in that order. For the last two batches reuse the existing SQL fault and process-termination split. The test result XML files and pooled-methods.txt and localdb-methods.txt record the filters. Pass -method for each included case or -method- for each excluded case through Coverlet targetargs. Use the pooled and LocalDB exclusions for the Docker batch. The SQL fixtures require ORDERPRO_READ_TEST_SQL and ORDERPRO_CUSTOMERS_TEST_READ_LOGIN_SQL. The QA paths require ORDERPRO_COVERAGE_QA_SQL. Set ORDERPRO_CUSTOMERS_TEST_RABBITMQ and its OUTAGE, CONTAINER and MANAGEMENT companion variables for the disposable broker. Point the LocalDB batch at the exclusive LocalDB instance through ORDERPRO_READ_TEST_SQL. Run the pooled case separately before resetting the dedicated RabbitMQ vhost. Use fixed loopback RabbitMQ ports for the restart scenarios.

Coverage flags are include [OrderPro.Modules.Customers.*]*, exclude [*.Tests]* and [*Tests]*, exclude-by-file **/*.Designer.cs, **/*ModelSnapshot.cs and **/obj/**, and exclude-by-attribute GeneratedCodeAttribute. These filters remove test assemblies, foreign modules and generated source. Handwritten migrations, framework adapter code and uncovered methods retain their instrumentable points. No coverage threshold or automatic property exclusion was applied. SQL text branches and external provider behavior are evaluated through test assertions rather than CLR coverage probes.

CUST-12G enforcement remains static and scoped to checked-in code. Manifest-based inbound route checks cannot prove the absence of dynamically constructed HTTP paths. The analyzer suppression guard checks repository settings and source. An external build invocation can disable or suppress analysis outside that guard.

## Resource cleanup

After all test processes ended, SQL Server and LocalDB each reported zero user databases and zero test logins. The exclusive LocalDB instance was deleted. Removing the task's RabbitMQ vhost removed its queues and bindings, and the vhost list was empty before teardown. The two dedicated containers, the broker's anonymous volume and the temporary credential file were removed. The final counts for those containers and the broker volume were zero.
