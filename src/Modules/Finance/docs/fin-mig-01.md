# FIN-MIG-01 — مهاجرت معماری Finance

شاخهٔ `fix/agents`، مبنای `6e912e16`. مهاجرت معماری و زیرساخت Finance پیاده شده است. پذیرش فنی مهاجرت زیرساخت Finance **PASS** است. ریسک‌های قبلی ماژول و محدودهٔ آزمون جداگانه ثبت شده‌اند. شواهد و موارد باز در ادامه آمده‌اند.

## فهرست ۲۷ فرمان

| دسته | عملیات | مرجع دوام و بازپخش |
| --- | --- | --- |
| اعتبار | OpenCreditAccount، AdjustCustomerCredit، ReserveCredit، CommitCredit، ReleaseCredit | قید حساب یا وضعیت رزرو و کلیدهای موجود CreditLedger |
| کیف پول | OpenWallet، DepositWallet، DebitWallet، WithdrawWallet، RefundWallet | WalletLedger و WalletTransactions و قواعد موجود توازن |
| شارژ | SubmitWalletTopUp، SubmitPortalWalletTopUp، ReviewWalletTopUp، BulkReviewWalletTopUps | رکورد درخواست شارژ، رسید فایل و دفتر کیف پول. Bulk به مسیر موجود هر درخواست تفویض می‌شود و کلید تازه‌ای ایجاد نشده است. |
| فاکتور و پرداخت | IssueInvoice، RecordPayment، ReversePayment، ReverseInvoicePayments، RecordInvoiceIssuanceFailure | شناسهٔ سفارش، PaymentLedger و قیدهای جبران. ثبت شکست، رویداد موجود را منتشر می‌کند. |
| رسید جهش قدیمی | IssueCreditNote، VoidCreditNote، VoidInvoice | GenericBusinessIdempotency با هویت Operation + IdempotencyKey، ScopeKey=global و ResourceId و هش JSON تاریخی |
| تطبیق | StartReconciliationRun، AssignReconciliationIssue، AcknowledgeReconciliationIssue، ResolveReconciliationIssue | سند تطبیق و گذارهای وضعیت موجود |
| فایل | UploadWalletReceipt | ذخیره‌ساز رسید، بدون ردیف IdempotencyRecords |

## مسیر اجرا و سازگاری

- Bootstrapper ثبت ماژول و Endpointها را انجام می‌دهد. هر ۱۱ پورت دامنه مستقیماً از IGenericCommandRepository<TEntity, Guid> و هر ۱۱ پیاده‌سازی از GenericCommandRepository<TEntity, Guid, FinanceDbContext> استفاده می‌کند. مسیرهای عمومی GetByIdAsync، Add و Delete از قرارداد مشترک می‌آیند. FinanceUnitOfWork قفل Wallet، تراکنش Serializable، RowVersion، نگاشت خطا و محافظ تغییرناپذیری دفتر را حفظ می‌کند. جمع برگشت پرداخت در SQL از نوع bigint باقی مانده است.
- ۲۳ QueryHandler و scanner تطبیق بررسی شدند. ۱۶ Query Repository از Executor نوع‌دار `FinanceQueryModule` استفاده می‌کنند. ۱۳ Repository جدید، دو Repository قبلی برای پرداخت و سابقهٔ اعتبار، و یک Repository برای scanner. SQL و نگاشت داده در Infrastructure هستند. خواندن اعتبار بر اساس CustomerId و یافتن رسید شارژ بر اساس شناسه یا مسیر نیز از EF فرمان به مخازن Query موجود منتقل شدند. مسیرهای PublicApi، قابلیت‌ها و محتوای فایل نقش قبلی را دارند. GetWalletPortal همچنان پس از احراز دسترسی می‌تواند کیف پول را در اولین درخواست ایجاد کند.
- ReadDatabase و WriteDatabase جداگانه اعتبارسنجی می‌شوند. Executor مالکیت schema Finance را اعمال می‌کند. خواندن‌هایی که پیش‌تر از Primary استفاده می‌کردند با Strong همان مسیر را نگه می‌دارند. خواندن حساب محدود در آزمون، دستور UPDATE را با خطای 229 رد کرد.
- سه فرمان IssueCreditNote، VoidCreditNote و VoidInvoice به GenericBusinessIdempotency، تعاریف نوع‌دار و FinanceIdempotencyPolicy منتقل شدند. هویت و نتیجهٔ تاریخی از روی Operation، کلید trim‌شده، هش JSON و ResourceId بازسازی می‌شوند. ردیف‌های قدیمی V1 دست‌نخورده خوانده می‌شوند. ثبت تازه از fingerprint نسخه‌دار استفاده می‌کند. کلیدهای دفتر حسابداری، پرداخت و جبران در همان جداول باقی ماندند. هیچ عملیات مستقل دارای کلید سطری برای Batch Reservation شناسایی نشد.
- Actor بخشی از هویت یا JSON تاریخی این سه رسید نبوده است. در IssueCreditNote بررسی scope قبلی برای اجرای جدید پس از بررسی replay انجام می‌شود. Endpoint همچنان شناسهٔ کاربر و مجوز CreditNotesWrite را لازم می‌داند. تغییر این سیاست و تعیین مالکِ رسیدهای فاقد شواهد به تصمیم جداگانه نیاز دارد.
- Finance از Customers.PublicApi استفاده می‌کند و مسیر HTTP بین ماژول‌ها در سورس Finance پیدا نشد. قرارداد IFinanceApi در پوشهٔ Portal باقی ماند. هر دو متد snapshot با عضویت مالی یکسان اجرا می‌شوند و تنها مصرف‌کنندهٔ فعلی، Assistant، آن‌ها را با هم فراخوانی می‌کند. Facade در Application قرار دارد و Bootstrapper آن را scoped ثبت می‌کند. namespace و قراردادهای پیام حفظ شدند.
- مسیر Ordering با مصرف‌کنندهٔ typed و Envelope مشترک Finance کار می‌کند. ثبت SQL فاکتور، اقلام، دفتر و رکورد domain Outbox در یک تراکنش اتفاق می‌افتد. پیام RabbitMQ با همان EventId و DeliveryId مستقل منتشر می‌شود. اجرای مجدد و شکست صدور از publisher تراکنشی و ذخیرهٔ UnitOfWork در تراکنش Inbox استفاده می‌کنند. مسیر قدیمی هم از Domain Handler و هم از Inbox Handler موفقیت تازه را منتشر می‌کرد. اکنون در اجرای تازه، از جمله اجرای موفق پس از conflict، فقط Domain Handler پیام را ثبت می‌کند. تنظیم poll و batch هر شش محیط به Finance:Messaging:Unified منتقل شد.

### ۵۳ نقطهٔ ورودی HTTP

| حوزه | نام Endpointها در سورس |
| --- | --- |
| Capabilities | GetServiceCapabilities |
| CreditNotes | GetAdminCreditNotes، PostVoidCreditNote، PostIssueCreditNote |
| Credits | PostReserveCredit، PostReleaseCreditReservation، PostOpenCreditAccount، PostCommitCreditReservation، PostAdminAdjustCustomerCredit، GetCreditAccountByCustomer، GetAdminCreditReservations، GetAdminCreditLedger، GetAdminCreditAccounts، GetAdminCreditAccountById |
| Invoices | GetAdminInvoice، GetAdminInvoices، PostIssueInvoice، PostVoidInvoice |
| Mobile | GetMobileCredit، GetMobileWallet، PostMobileUploadWalletReceipt، PostMobileWalletTopUp |
| Payments | GetAdminPayment، GetAdminPayments، GetAdminReversals، PostRecordPayment، PostReverseInvoicePayments، PostReversePayment |
| Reconciliation | GetAdminReconciliation، GetAdminReconciliationRun، GetAdminReconciliationRunExport، GetAdminReconciliationRuns، PostAdminAcknowledgeReconciliationIssue، PostAdminAssignReconciliationIssue، PostAdminResolveReconciliationIssue، PostAdminStartReconciliationRun |
| Wallets | GetAdminWalletById، GetAdminWalletLedger، GetAdminWalletTopUps، GetAdminWallets، GetWalletPortal، GetWalletReceiptByPath، GetWalletTopUpReceipt، PostAdminBulkReviewWalletTopUps، PostAdminDepositWallet، PostAdminReviewWalletTopUp، PostAdminSubmitWalletTopUp، PostAdminUploadWalletReceipt، PostDebitWallet، PostOpenWallet، PostPortalWalletTopUp، PostAdminWithdrawWallet، PostRefundWallet |

## مهاجرت و بازگشت

[مهاجرت EF و Snapshot](../src/OrderPro.Modules.Finance.Infrastructure/Database/Migrations/20261231052000_UnifyFinanceInfrastructure.cs) و [اسکریپت idempotent](../../../../scripts/migrations/Finance/20261231052000_UnifyFinanceInfrastructure_idempotent.sql) برای بررسی انتشار آماده‌اند. Up در صورت پیام pending، هویت مبهم، اثرانگشت نامعتبر یا شناسهٔ رویداد ناسازگار متوقف می‌شود. جدول قدیمی رسید و شواهد مصرف Inbox/Outbox در `finance_messaging_archive` حفظ می‌شوند. Down پیش از ثبت تاریخچهٔ جدید در آزمایش SQL موفق بود. پس از ثبت تاریخچهٔ Unified، 51306 بازگشت خودکار را متوقف می‌کند تا عملیات reconcile شود. اجرای واقعی انتشار نیازمند توقف workerهای قدیمی، بررسی وضعیت پیام‌های ناموفق تاریخی و drain کردن صف‌ها پیش از cutover است. هیچ پایگاه دادهٔ مشترک یا تولید در این مرحله استفاده نشد.

## شواهد آزمون

| بررسی | پاس |
| --- | ---: |
| Finance Unit | ۱۳۹ |
| Finance Architecture | ۴۵ |
| Finance Contract | ۹ |
| Finance Integration | ۱۰ |
| مجموع Finance | ۲۰۳ |
| مرز ماژول و اجرای دو ماژول مستقل Host با SQL واقعی | ۱۴ |
| تست مشترک خواندن و SQL BuildingBlocks در Host | ۲۲ |
| رگرسیون واحد مصرف‌کنندهٔ Assistant | ۳۶۷ + ۲۸ |
| Architecture Customers / Catalog / Pricing / Inventory | ۲۲۶ / ۶۷ / ۴۲ / ۳۷ |

- بیلد `dotnet build OrderPro.slnx -c Debug --no-restore` با صفر خطا و هشدار.
- [تست SQL و MediatR](../tests/OrderPro.Modules.Finance.IntegrationTests/FinanceCommandPersistenceSqlTests.cs) مقاومت cutover در برابر Outbox پردازش‌نشده، backfill و Down/Up، رسیدهای تاریخی هر سه فرمان، هم‌زمانی، تضاد payload، RowVersion، پرداخت و برگشت، ماندهٔ Wallet و Ledger و readback مستقل را پوشش می‌دهد. BulkReview اثر یک ردیف موفق در کنار یک خط شکست‌خورده، کلید ترتیبی و وضعیت skipped روی replay را بررسی می‌کند. RecordPayment روی handler به کلید مشتق از Reference قدیمی سازگار است. MediatR مثل قبل کلید صریح می‌خواهد.
- [تست Saga واقعی](../tests/OrderPro.Modules.Finance.IntegrationTests/FinanceOrderingMessagingTests.cs) مسیر Ordering → RabbitMQ → Finance SQL Inbox → Invoice/Outbox → RabbitMQ → Ordering Saga را اجرا می‌کند. خرابی یک‌باره پس از اجرای دستور SQL و ورود دوبارهٔ همان رویداد، retry و یک اثر ماندگار را بررسی می‌کند. شناسهٔ فاکتور در Outbox با SQL تطبیق داده می‌شود. وضعیت تأیید broker از SQL مستقل خوانده می‌شود. برای فاکتور نامعتبر نیز Ordering درخواست آزادسازی موجودی صادر می‌کند و Finance فاکتوری ثبت نمی‌کند. Worker یک lease رهاشده با payload نامعتبر را پس گرفت و وضعیت و زمان DeadLetter را در SQL ثبت کرد.
- [تست‌های Roslyn](../tests/OrderPro.Modules.Finance.ArchitectureTests/Layers/FinancePersistenceAnalyzerTests.cs) کد سالم و نقض SaveChanges، اتصال خام، Dapper غیرمجاز، Inbox/Outbox Legacy و سیاست‌های idempotency را با تنظیم واقعی Finance می‌سازند. تست اسمبلی نشانگر خواندن هر ۱۶ مخزن را بررسی می‌کند.
- Integration با `ORDERPRO_FINANCE_TEST_SQLSERVER`، `ORDERPRO_FINANCE_TEST_RABBITMQ` و `ORDERPRO_FINANCE_TEST_REDIS` روی loopback اجرا می‌شود. آزمون مستقل Host از `ORDERPRO_PERSISTENCE_TEST_SQL` استفاده می‌کند. cleanup در finally اجرا شد. شمار پایگاه‌ها و loginهای آزمایشی در پایان صفر بود. هیچ کانتینر نام‌گذاری‌شده برای این مرحله باقی نماند. هش هر ۱۸۵ فایل محلی پیشین برابر بود.

## تطبیق مرحله‌به‌مرحله با چک‌لیست Customers

| مرحله | شاهد در Finance | نتیجه |
| --- | --- | --- |
| ۰ و ۱، مبنا و مرز | موجودی ۲۷ CommandHandler، ۲۳ QueryHandler، ۵۳ Endpoint و هفت پروژهٔ تولید. گراف واقعی ProjectReference برای هر لایه آزموده شد. تنها مرجع خارجی Application پروژهٔ Customers.PublicApi است. | گیت ساختاری پاس |
| ۱A، مدل و پوشه‌ها | ۱۴ نوع generic با شناسهٔ Guid شامل هفت AggregateRoot و هفت Entity. پورت‌های هر ۱۱ مخزن و پیاده‌سازی scoped و پوشه Commands بررسی شدند. ساختار Aggregate برای Invoice، CreditNote و ReconciliationRun، فرزندان در مفهوم مربوط و قراردادهای رویداد در مفهوم Invoices. مفهوم‌های ساده سطح تخت خود را نگه داشتند. | پاس |
| ۲ و ۳، ثبت فرمان و تراکنش | مدل EF با migrationها هم‌خوان است. پورت generic و ثبت scoped فقط از طریق FinanceUnitOfWork. SQL مستقل، درج، خواندن، به‌روزرسانی و void، رد حذف WalletLedger از پورت generic و rollback را بررسی کرد. WalletPortal فقط پس از احراز عضویت، رفتار موجود ایجاد کیف پول را اجرا می‌کند. | پاس در مسیرهای اجراشده، ایراد قدیمی Debit جدا |
| ۴، Query | ۱۶ مخزن typed، SQL فقط در Infrastructure، اعتبارسنجی مالکیت finance و مسیر Strong سازگار با خواندن موجود. Query رسید و اعتبار از پورت خواندن استفاده می‌کنند. خطای ۲۲۹ نوشتن با حساب Read را رد کرد. | پاس در مسیرهای اجراشده |
| ۵، پیام‌رسانی | مصرف typed موجود و Envelope مشترک، SQL Inbox/Outbox، فاکتور واحد، retry، رسید broker و گذار واقعی Saga ثبت‌شده در Redis. آرشیو تاریخچه و guard بازگشت روی SQL بررسی شد. | بازیابی lease منقضی، DeadLetter دائمی، بازیابی عملیاتی پیام معتبر با شناسهٔ ثابت و گذار نهایی Ordering در SQL پاس شدند |
| ۶A، Business Idempotency | سه عملیات رسیددار، marker و policy Finance، GenericBusinessIdempotency، هویت و عکس‌العمل تاریخی، SQL replay و conflict، محدودیت OPP010/013–017 و تست‌های مثبت/منفی. سایر عملیات بر اساس ledger و natural key در فهرست دسته‌بندی شده‌اند. Bulk Review واحدهای مستقل با رسید مشترک ندارد. | پاس برای مسیرهای رسیددار |
| ۶ و ۷، PublicApi و خطاها | Finance Portal در Application و DI در Bootstrapper. SQL Integration هر دو متد با نتیجهٔ موفق و رد عضویت را از قرارداد تولید اجرا کرد. خطاهای غیرمنتظره از GlobalExceptionHandler و PersistenceExceptionClassifier مشترک عبور می‌کنند. نگاشت conflict تاریخی UnitOfWork حفظ شد. | پاس در مسیرهای اجراشده |
| ۸، پذیرش | Debug صفر خطا و هشدار، اجرای کامل چهار پروژهٔ Finance، تست‌های Host/BuildingBlocks و Assistant، حفظ ۱۸۵ فایل و صفر منابع موقت. | PASS برای مهاجرت زیرساخت |

## شواهد اجرای Query Repository روی SQL واقعی

آزمون FinanceCommandPersistenceSqlTests از DI و MediatR تولید و یک پایگاه موقت استفاده می‌کند. دادهٔ لازم با فرمان واقعی ساخته می‌شود. برای اثبات نگاشت اختلاف تطبیق، یک مقدار cache فقط در همان پایگاه موقت عمداً با دفتر ناسازگار شد. در مجموع ۳۶ متد از ۱۶ Repository در ۲۲ Query داده‌محور اجرا شدند. Query بیست‌وسوم، GetServiceCapabilities، دسترسی SQL ندارد و خروجی آن از MediatR بررسی شد.

| Query Repository | متدهای اجراشده | مسیر و شاهد |
| --- | --- | --- |
| GetWalletByIdReadRepository | FindAsync | GetWalletById، ماندهٔ کیف پول ثبت‌شده |
| GetWalletsReadRepository | CountAsync، ListAsync | GetWallets، count و شناسه در فیلتر مشتری |
| GetWalletLedgerReadRepository | CountAsync، ListAsync | GetWalletLedger، تطابق کل شناسه‌های دفتر با اتصال SQL مستقل |
| GetWalletTopUpsReadRepository | CountAsync، ListAsync، FindReceiptAsync، FindReceiptByPathAsync | GetWalletTopUps، GetWalletTopUpReceipt، GetWalletReceiptByPath، وضعیت، شناسه، مسیر، نبود رسید و رد عضویت |
| GetWalletPortalReadRepository | ListAsync، ListDetailsAsync | GetWalletPortal، تراکنش شارژ ثبت‌شده، مانده و وضعیت شارژ تأییدشده |
| GetCreditAccountByIdReadRepository | FindAsync، FindByCustomerAsync | GetCreditAccountById، GetCreditAccount، GetMobileCredit، حساب ایجادشده و عضویت مالی |
| GetCreditAccountsReadRepository | ListAsync | GetCreditAccounts، شناسه حساب در فیلتر مشتری |
| CreditHistoryQueryRepository | LedgerAsync، ReservationsAsync | GetCreditLedger و GetCreditReservations، مقدار و شناسه رزرو با فیلتر OrderId |
| GetCreditNotesReadRepository | CountAsync، ListAsync | GetCreditNotes، count و وضعیت نامهٔ بستانکاری پس از void از اتصال مستقل |
| GetInvoiceReadRepository | FindAsync، ListAsync، ListDetailsAsync | GetInvoice، اقلام، پرداخت و برگشت، شناسهٔ ناموجود فاکتور و وضعیت void از اتصال مستقل |
| GetInvoicesReadRepository | ListAsync | GetInvoices، فیلتر فاکتور مشتری و شناسه ثبت‌شده |
| PaymentQueryRepository | FindAsync، ListAsync | GetPayment و GetPayments، شناسه، مبلغ و Reference و رکورد غایب |
| ReconciliationScanRepository | AccountsAsync، CreditLedgerAsync، WalletsAsync، WalletLedgerAsync، InvoicesAsync، PaymentsAsync | ReconcileFinance و StartReconciliationRun، اختلاف ۷ واحدی cache و دفتر روی fixture |
| GetReconciliationRunReadRepository | FindAsync، ListAsync | GetReconciliationRun، خواندن سطر واقعی اختلاف قبل و بعد از تخصیص و شناسه اجرای غایب |
| GetReconciliationRunsReadRepository | CountAsync، ListAsync | GetReconciliationRuns، count و شناسه اجرای ثبت‌شده |
| ExportReconciliationRunReadRepository | CountAsync، ListAsync | ExportReconciliationRun، سطر واقعی اختلاف در CSV و نبود اجرا |

## شواهد قراردادهای پیام

| قرارداد Finance | مسیر واقعی و نتیجه |
| --- | --- |
| InvoiceIssuanceRequestedIntegrationEvent | Saga واقعی Ordering → RabbitMQ → مصرف‌کننده Finance → Inbox SQL. تحویل تکراری و شکست پس از اجرای INSERT یک اثر ثبت‌شده داشتند. یک پیام معتبر جدا با قطع موقت خواندن، سه تلاش و Dead Letter داشت. UnifiedMessagingRecovery همان ردیف و EventId و MessageId را با شناسهٔ عملیات ثبت‌شده بازگرداند و تکرار درخواست بازیابی انتقال دوم ایجاد نکرد. |
| InvoiceIssuedIntegrationEvent | فاکتور، Outbox و شمارهٔ فاکتور از اتصال مستقل خوانده شدند. رسید broker با وضعیت تأییدشده و Saga در OrderCompletionPending در Redis ثبت شد. مصرف‌کننده و Job واقعی Ordering رأی Approved، یک سطر history و یک OrderCompletedDomainEvent در Outbox مقصد ثبت کردند. همین شواهد برای فاکتور بازیابی‌شده نیز برقرار بود. |
| InvoiceIssuanceFailedIntegrationEvent | ورودی نامعتبر در Finance فاکتور ثبت نکرد. شکست از Outbox تأیید شد و Saga واقعی در Redis به InventoryReleasePending رسید. |

یک پیام عمداً خراب نیز با lease منقضی توسط worker گرفته و در حالت دائمی Dead Letter ثبت شد. پس از پایان، هیچ پیام معتبر حل‌نشده‌ در Inbox/Outbox Finance باقی نماند. Jobهای نامرتبط Ordering از جمله انتشار Outbox مقصد در fixture متوقف ماندند. تحویل اعلان Notification و پردازش زنجیرهٔ پس از ثبت OrderCompleted جزو مسیر مستقیم Finance نیستند.

## حدود پذیرش

ثبت، نسخه‌بندی و مجوز ۵۳ Endpoint تأیید شد. این پذیرش شامل اجرای همهٔ شاخه‌های HTTP و همهٔ ترکیب‌های تجاری Commandها نیست. توقف و راه‌اندازی مجدد میزبان در حین عملیات recovery در این سناریو اجرا نشد. GetWalletById برای شناسهٔ ناموجود، سیاست replay رسیدهای فاقد Actor و هم‌زمانی Wallet رفتارهای قبلی‌اند و جداگانه پیگیری می‌شوند.

- **P1، ایراد قبلی هم‌زمانی Wallet** — [تست قطعی SQL](../tests/OrderPro.Modules.Finance.IntegrationTests/WalletDebitConcurrencySqlTests.cs) اولین Debit را بعد از خواندن دفتر و قبل از خواندن Wallet متوقف کرد. Debit دوم ثبت شد و سپس درخواست نخست ادامه یافت. پایگاه‌های مستقل نسخهٔ پایهٔ `6e912e16` و نسخهٔ مهاجرت‌یافته نتیجهٔ یکسانی داشتند. مانده‌ها به ترتیب ۱۲۵۵، ۱۱۵۵، ۱۰۵۵ و پس از Refund دوباره ۱۱۵۵ بودند. دو سطر Debit با کلید `race-debit` و مبلغ ۱۰۰ و یک سطر Refund با کلید `race-refund` و مبلغ ۱۰۰ ثبت شدند. RowVersion پس از Debitها و Refund تغییر کرد و replay بعدی آن را تغییر نداد. خواندن کلید پیش از ثبت و نبود قید یکتایی در مسیر موجود عامل اجازهٔ ثبت دوباره است. اصلاح جداگانه باید ثبت اتمیک کلید و اثر مالی را با حفظ تاریخچه و رسیدگی به ردیف‌های تکراری موجود بررسی کند. Worktree موقت حذف شد.
- **اثر پیام صدور** — در مبنا، Handler رویداد دامنه و Handler درخواست Inbox هر دو می‌توانستند برای یک صدور موفق Publish کنند. Ordering پس از ورود به OrderCompletionPending پیام اضافهٔ InvoiceIssued را نادیده می‌گیرد. در نسخهٔ مهاجرت‌یافته، SQL یک فاکتور و یک تحویل ثبت‌شده برای درخواست بازپخش‌شده نشان می‌دهد و محتوای پیام همان شناسهٔ فاکتور را دارد. ثبت نهایی سفارش و یک اثر ماندگار در SQL مالک Ordering جداگانه آزمایش شد. ارسال اعلان به سرویس Notification در این دامنه نیست.
- **۵۳ Endpoint** — ثبت واقعی Bootstrapper تعداد ۴۹ مسیر Finance و چهار مسیر Mobile Portal را با نسخه‌بندی، سیاست مجوز و ترکیب یکتای روش HTTP و مسیر تأیید کرد. کد HTTP Endpointها نسبت به مبنا تغییری نکرد. شمار Handlerها با اسمبلی، ۲۷ فرمان و ۲۳ Query، تطبیق داده شد.

## فایل‌های تغییرکرده

- `src/Modules/Finance/src` شامل Bootstrapper، Domain، Application، مخازن Infrastructure، migration و ثبت رویدادهای Presentation است.
- `src/Modules/Finance/tests` شامل شواهد SQL و RabbitMQ، تست مرزهای معماری و تست‌های موجود بررسی SQL است.
- `src/API/OrderPro.Api`، `OrderPro.slnx` و `tests/OrderPro.ArchitectureTests/Layers/ModuleTests.cs` شامل ثبت و راستی‌آزمایی Bootstrapper در Host هستند.
- تغییرهای مشترک این مهاجرت در `BusinessIdempotencyFingerprint.cs` برای سازگاری با JSON قدیمی و `GenericCommandRepository.cs` برای خواندن قفل‌شده، جمع bigint و اتصال دادهٔ وابسته باقی می‌مانند.

## متن پیشنهادی Azure DevOps

**عنوان** — FIN-MIG-01 — Migrate Finance to the Customers reference architecture

**جزئیات** — Bootstrapper، مخازن فرمان و Query، Unified Messaging و Business Idempotency با cutover برگشت‌پذیر و شواهد SQL Server/RabbitMQ ایزوله. لینک شواهد و حدود پذیرش در همین گزارش ثبت‌اند.
