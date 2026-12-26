# Runbook گذار Messaging ماژول Customers

مرجع کار [Cutover #16601](https://azure.pakhshmart.com/GOL_Collection/Simorgh.Pro/_workitems/edit/16601) و [معماری #16560](https://azure.pakhshmart.com/GOL_Collection/Simorgh.Pro/_workitems/edit/16560) است. نسخهٔ گذار روی `fix/agents` از [کامیت 3b72c56d](https://azure.pakhshmart.com/GOL_Collection/Simorgh.Pro/_git/OrderPro.Service/commit/3b72c56de399fa583c81bb19d1905a02e3c83cb8) بررسی شده است. نامزد Unified-only باید از همین مبنا با Patch بازبینی‌شده ساخته و جداگانه نسخه‌گذاری شود. فایل اجرایی نهایی، SHA-256، هویت اجزای استقرار و نسخهٔ قبلی قابل بازگشت را در #16601 ثبت کنید.

## قبل از پنجرهٔ عملیاتی

### اتصال‌های SQL و مجوزها

- Runtime از `ReadDatabase` برای Query و Checkout و از `WriteDatabase` برای EF، Command، Inbox/Outbox و Idempotency استفاده می‌کند. secret store محیط استقرار این دو مقدار را با نام‌های `ModuleConnectionOverrides__customers__ConnectionStrings__ReadDatabase` و `ModuleConnectionOverrides__customers__ConnectionStrings__WriteDatabase` تزریق کند. برای User Secrets در Development، Local و Local-stage از همان نام‌ها با جداکنندهٔ `:` استفاده کنید. اولویت هر کلید از بالا به پایین، آرگومان namespaced، متغیر محیطی namespaced، User Secrets namespaced، JSON ماژول برای محیط، JSON پایهٔ ماژول و سپس تنظیمات میزبان است. برای Credential از آرگومان خط فرمان استفاده نکنید. Redis، RabbitMQ و اتصال‌های سایر ماژول‌ها تنظیمات فعلی خود را دارند.
- Startup نام صریح و یکسان Catalog و Credentialهای جداگانه را بررسی می‌کند. نقطهٔ اتصال Read می‌تواند Listener یا Replica متفاوتی باشد. در شروع API، هر مقصد باید مقدار یکسان `OrderPro.Customers.LogicalDatabaseId` را در metadata مربوط به Schema `customers` برگرداند. Replica باید همین مقدار را از Primary دریافت کند. برای restored clone مستقل، پیش از فعال‌سازی، DBA مقدار جدیدی به آن اختصاص دهد. این کنترل در Startup انجام می‌شود. پس از تغییر مسیر Listener یا جابه‌جایی Replica، هویت مقصد را دوباره بررسی کنید.
- سیاست `Eventual` برای فهرست، جست‌وجو، Lookup نمایشی و گزارش‌های غیرحساس از `ReadDatabase` با تنظیمات فعلی استفاده می‌کند. سیاست `Strong` برای Membership، Authorization، تاریخچه سفارش، وضعیت جاری Store، اعتبارسنجی‌های حساس و Checkout از همان حساب فقط‌خواندنی و Catalog استفاده می‌کند و پیش از اجرای SQL وضعیت `Updateability` را بررسی می‌کند. اگر Primary در دسترس نباشد درخواست با خطا متوقف می‌شود.
- برای Availability Group، در `ReadDatabase` آدرس Listener و در صورت نیاز به Replica مقدار `ApplicationIntent=ReadOnly` را تنظیم کنید. Executor فقط برای `Strong` از `ApplicationIntent=ReadWrite` استفاده می‌کند تا Listener اتصال را به Primary هدایت کند. این گزینه مجوز SQL حساب را تغییر نمی‌دهد. برای نصب تک‌سرور آدرس Primary را تنظیم کنید. آدرس مستقیم Replica برای `Strong` پشتیبانی نمی‌شود. مجوز SELECT حساب Query روی هر مقصد طبق اسکریپت‌های provisioning کنترل شود.
- Migration ماژول Customers در Startup هیچ محیطی اعمال نمی‌شود. حساب DDL جداگانه را فقط در فرایند استقرار و برای اجرای اسکریپت بازبینی‌شده به کار ببرید. برای EF CLI اتصال مجاز Migration را در همان فرایند صریحاً با `--connection` تعیین کنید تا مقصد مستقل از تنظیمات Runtime باشد. Runtime در صورت ناتوانی در خواندن تاریخچه یا تفاوت تاریخچهٔ Customers با نسخهٔ برنامه راه‌اندازی را متوقف می‌کند. سایر ماژول‌ها تابع سیاست فعلی خود هستند.
- DBA سه SQL login و database user مستقل `orderpro_customers_query`، `orderpro_customers_command` و `orderpro_customers_migration` را آماده کند. در استقرار مبتنی بر این اسکریپت‌ها، فقط Query و Command در secret store مربوط به Runtime قرار می‌گیرند. Migration runner با حساب سوم و اتصال مستقل، اسکریپت‌های بازبینی‌شده را اجرا می‌کند. `TRUSTWORTHY` و cross-database ownership chaining باید غیرفعال باشند.
- `customers-persistence-provision.sql` را با حساب DBA در مسیر Fresh یا Existing زیر اجرا کنید. پارامترهای sqlcmd شامل `CustomersDatabase`، `CustomersProvisioningMode` و `CustomersLogicalDatabaseId` هستند. GUID هویت را یک‌بار برای همان دیتابیس منطقی تعیین کنید و در اجرای مجدد حفظ کنید. پس از آماده‌شدن Schemaها و تاریخچه، `customers-persistence-permissions.sql` را با `CustomersDatabase` و `CustomersPermissionDeployment` اجرا کنید. GUID عملیات مجوز را برای Rollback نگه دارید. برای ارتقا از نسخهٔ قبلی مجوزها ابتدا Rollback بازبینی‌شده را با GUID قبلی انجام دهید.
- `customers-persistence-permissions-verify.sql` را برای حساب‌های اختصاصی، پیش از فعال‌سازی Runtime و پس از تغییر مجوزها اجرا کنید و تطابق هویت هر اتصال را جداگانه بررسی کنید. در میزبان مشترک، نقش‌های اختصاصی Customers جایگزین نقش‌های مشترک سایر ماژول‌ها نیستند. تفکیک Query و Command برای حساب‌های مشترک در SQL اعمال می‌شود. Validator و Analyzer مالکیت ارجاع صریح در کد را بررسی می‌کنند. ارجاع داخل View، Function، Synonym یا External Table باید از طریق dependency catalog و بازبینی تعریف SQL بررسی شود. صرف نام schema یا تفاوت Connection String برای ادعای جداسازی مجوز کافی نیست.

### پایگاه تازه و پایگاه موجود

| مسیر | ترتیب آماده‌سازی |
|---|---|
| Fresh | DBA پایگاه مقصد و Loginها را آماده می‌کند و Provision را با `Fresh` اجرا می‌کند. Provision مالک مستقل، Schemaهای `customers` و `customers_messaging_archive`، تاریخچهٔ خالی EF و هویت پایگاه را ایجاد می‌کند. بعد از اعطای مجوزها، Migration runner اسکریپت idempotent بازبینی‌شدهٔ جریان Customers را از `0` تا `20261222115500_CoverUnifiedInboxClaim` اجرا می‌کند. DBA در Session تأییدشدهٔ Archive Review، هفت جدول خالی را منتقل می‌کند. Migration runner سپس Migration نهایی را ثبت می‌کند. |
| Existing | DBA تاریخچهٔ اصلی، Backup و مالکیت Schema را بررسی می‌کند. اگر Schema هنوز مالک اختصاصی ندارد، ابتدا کاربر `orderpro_customers_schema_owner` از نوع `WITHOUT LOGIN` را ایجاد کند و پس از ثبت و بررسی مجوزهای مؤثر، مالکیت `customers` را به آن منتقل کند. Provision با `Existing` تاریخچه را حفظ می‌کند و Schema آرشیو یا هویت را در صورت نبود ایجاد می‌کند. سپس مجوزها و ترتیب گذار زیر اعمال می‌شوند. |

Migration runner برای DDL در Schema `customers` مجوز `CREATE TABLE` در سطح دیتابیس و مجوزهای محدود Schema را از نقش Migration می‌گیرد. مجوز آن در Schema آرشیو محدود به `VIEW DEFINITION` است تا Migration نهایی جدول‌های منتقل‌شده را ببیند. DBA انتقال جدول‌ها را انجام می‌دهد، چون SQL Server برای انتقال، `CONTROL` روی جدول مبدأ و `ALTER` روی Schema مقصد می‌خواهد. پس از انتقال، مجوزهای اشیای منتقل‌شده مطابق سیاست آرشیو بررسی شوند. [مستندات ALTER SCHEMA](https://learn.microsoft.com/en-us/sql/t-sql/statements/alter-schema-transact-sql)

پیش از فعال‌سازی Runtime، تاریخچهٔ نهایی، هویت یکسان Read و Write، قابل مشاهده بودن metadata برای حساب‌های Runtime و مجوزهای سه حساب را تأیید کنید. برای Replica، پس از اعمال تغییر روی Primary صبر کنید تا metadata روی مقصد Read قابل مشاهده باشد. [مستندات مشاهده‌پذیری metadata](https://learn.microsoft.com/en-us/sql/relational-databases/security/metadata-visibility-configuration)

### تنظیمات Unified Messaging

تنظیمات Runtime زیر `Customers:Messaging:Unified` هستند. پیش‌فرض‌ها شامل یک Inbox worker، یک Outbox worker، مهلت تأیید ۶۰ ثانیه، ۶ تلاش تأیید و سقف payload برابر ۲۶۲٬۱۴۴ بایت است. تعداد workerها با `InboxWorkerCount` و `OutboxWorkerCount`، مهلت و تعداد تلاش تأیید با `ConfirmationTimeoutSeconds` و `ConfirmationRetryLimit`، و تنظیمات دریافت با `EnvelopePrefetchCount` و `EnvelopeConcurrentMessageLimit` مدیریت می‌شوند. تنظیمات polling، batch، retry، lease و retention در زیرشاخهٔ `Delivery` هستند. کلیدهای قدیمی `Customers:Inbox`، `Customers:Outbox`، `UseConsumerOutbox`، `TransactionalOutbox:Enabled`، `Unified:Enabled` و `Unified:ReadLegacyReceipts` را از تنظیمات نسخهٔ نهایی حذف کنید. نسخهٔ نهایی همیشه Unified است. Startup فعال‌سازی Consumer Outbox، Transactional Outbox یا خواندن رسیدهای قدیمی و غیرفعال‌کردن Unified را رد می‌کند.

`CustomerCreatedDomainEvent` و `CustomerCreditChangedDomainEvent` در Customers هنوز تولید می‌شوند و هیچ handler یا مسیر عملیاتی ثبت‌شده ندارند. Unified از ذخیرهٔ رویدادهای فاقد handler صرف‌نظر می‌کند. رویدادهای تاریخی موجود طبق فرایند reconciliation حفظ می‌شوند.

| مدرک | ثبت در #16601 |
|---|---|
| مقصد SQL | محیط، نام واقعی SQL Server، پایگاه، Schema `customers`، شناسهٔ آخرین migration و حساب اجرای SQL |
| مقصد RabbitMQ | Cluster، vhost، فهرست و مالک Exchange/Queue/Binding، مجوزهای `configure/write/read`، TLS و حساب‌های Provisioning و Runtime |
| نسخه‌ها و Replicaها | artifact دقیق، نسخهٔ هر Replica، تنظیمات Unified و شواهد اثربخشی روی هر Replica |
| بازیابی | شناسه و زمان UTC آخرین Backup کامل و Log در صورت کاربرد، نتیجهٔ Restore و CHECKDB، RPO/RTO مصوب، مسئول DBA و مسئول Broker |
| زمان و مسوولیت | پنجرهٔ تأییدشده، تخمین مدت بر پایهٔ حجم واقعی، مسئول هر گام، صاحب تصمیم Go/No-Go و نقطهٔ توقف مشاهده‌پذیری |

برای جلوگیری از اتصال اشتباه، نام دقیق SQL Server و پایگاه مصوب را در [اسکریپت موجودی فقط‌خواندنی](customers-messaging-inventory.sql) وارد کنید. گزارش نسخهٔ واقعی، تاریخچهٔ migration و وضعیت جدول‌ها را ثبت کنید. شمارش از کاتالوگ تخمینی است. پس از توقف نویسنده‌ها، برابری داده‌های تاریخی را با شمارش قطعی و تطابق شناسه‌ها ثابت کنید.

تا پیش از نصب staging، فقط موجودی کاتالوگ و پرس‌وجوهای متناسب با مدل قدیمی را اجرا کنید. اسکریپت `20261221120751_CustomersMessaging_cutover_preflight.sql` بعد از نصب staging روی نسخهٔ ایزولهٔ داده یا در پنجرهٔ مجاز قابل اجراست. خروجی آن و `20261221092500_UnifiedCustomersMessaging_reconciliation.sql` را در فضای کنترل‌شده نگه دارید. برای Azure شمارش، دسته، شناسهٔ فنی لازم و تصمیم مالک کافی است. Payload، fingerprint، کلید خام، Connection String و دادهٔ شخصی در گزارش لازم نیست.

## طبقه‌بندی و آشتی‌سازی

| یافته | طبقه‌بندی | اقدام |
|---|---|---|
| ردیف موفق و Receipt هم‌ارز با ID و ResourceId قبلی | SAFE | تعداد و تطابق را ثبت کنید و وضعیت موفق را حفظ کنید. |
| Receipt قدیمی واجد شرایط Backfill با مقصد خالی | REQUIRES RECONCILIATION | Backfill گیت‌دار را پس از تأیید اجرا و تطابق دقیق ID، کلید، fingerprint و تاریخ را داخل SQL کنترل کنید. |
| DeadLetter مستند، Domain Event غیرفعال یا Handler/Contract تاریخی ناشناخته | REQUIRES RECONCILIATION | تاریخچه را نگه دارید. مالک داده تعیین تکلیف را ثبت کند. برای تأییدیهٔ تاریخچهٔ Dormant، دامنهٔ ردیف‌ها مشخص باشد. |
| Pending/Retry/Processing، Lease فعال یا منقضی، تأیید معوق | REQUIRES RECONCILIATION | برای هر مسیر تصمیم تخلیه، حفظ یا بازیابی مجاز ثبت کنید. وجود اقلام حل‌نشده در زمان تغییر ناسازگار، Go را متوقف می‌کند. |
| checkpoint غیرنهایی Native، پاکت بدون نگاشت، Receipt مبهم یا تعارض هویت | BLOCKER | Repair یا Replay خودکار انجام نشود. پس از تأیید مالک داده، plan و نتیجهٔ تطبیق مجدداً بررسی شوند. |
| ناقص بودن backup، تطابق نداشتن مقصد یا ادامهٔ کار نویسندهٔ ناسازگار | BLOCKER | در نسخهٔ کنترل‌شده بمانید و Go ندهید. |

در مرحلهٔ قبل از آرشیو تأیید کنید که هیچ ردیف پردازش‌شده به Pending تغییر نکرده و شناسه‌های پیام و رویداد، handler، نسخه، تلاش‌ها، علت شکست، correlation/causation، Receipt و مرجع حسابداری حفظ شده‌اند. شمارش دقیق جدول‌های قدیمی و مقایسهٔ متناظر به‌صورت امن در SQL انجام شود. Guard آرشیو بازرس نهایی preflight یا مجوز کسب‌وکار محسوب نمی‌شود.

## Go/No-Go برای گذار

- [ ] مقصد و artifact دقیق و همهٔ Replicaها با شواهد تطبیق دارند.
- [ ] Regression و تمرین ایزوله موفق‌اند و نتایج خطای باز در #16601 مرور شده‌اند.
- [ ] Backup واقعی مقصد Restore آزمایشی شده و RPO/RTOِ قابل دستیابی مورد قبول است.
- [ ] اقلام مهم reconciliation مالک و تصمیم مصوب دارند.
- [ ] فهرست و مقصد صف‌ها، backlog، delivery state و ACL بخش Customers تأیید شده‌اند.
- [ ] زمان مصوب، آستانه‌های پایش، مسئول اجرا و مسیر خروج اضطراری ثبت شده‌اند.
- [ ] مالک پروژه مجوز صریح محیط، artifact، پنجره و Runbook همین بازبینی را در #16601 داده است.

## ترتیب اجرا پس از مجوز

1. نویسنده‌ها و Consumerهای ناسازگار Customers را به‌صورت هماهنگ quiesce کنید. اگر میزبان مشترک کنترل مستقل ندارد، توقف کل میزبان به مجوز عملیاتی جداگانه نیاز دارد. به پیام آماده یا unacked دست نزنید تا راهبرد مصوب backlog فعال باشد. Lease، تراکنش جاری و هر Replica را بررسی کنید.
2. Backup و checkpoint عملیاتی بگیرید. فقط migrationهای لازم Customers را به ترتیب `__EFMigrationsHistory` اجرا کنید. فایل‌های بررسی‌شده در `scripts/migrations/Customers/` نگهداری می‌شوند. تا `20261222115500_CoverUnifiedInboxClaim` اختلاف تاریخچه و مدل را بررسی کنید. Migration نهایی پس از مرحلهٔ آرشیو اعمال می‌شود.
3. preflight و reconciliation را اجرا کنید. Backfill با `20261221092500_UnifiedCustomersMessaging_receipt_backfill.sql` و فقط در Session اختصاصی با `ApproveCustomersReceiptBackfill=1` انجام می‌شود. مجوز Session را به اتصال عمومی منتقل نکنید. معادل بودن همهٔ رسیدهای مجاز را بررسی کنید.
4. اگر برای آشتی‌سازی به نسخهٔ گذار نیاز است، فقط روی همان نسخه `Customers:Messaging:UseConsumerOutbox=false`، `Customers:Messaging:TransactionalOutbox:Enabled=false`، `Customers:Messaging:Unified:Enabled=true` و `Customers:Messaging:Unified:ReadLegacyReceipts=true` را همسان اعمال کنید. این کلیدها را از تنظیمات نسخهٔ نهایی و همهٔ Replicaها حذف کنید.
5. پیام‌های واقعی مجاز v1 را مشاهده کنید. وضعیت Inbox قبل از ACK، ایجاد اثر، deduplication و Replay تاریخی را کنترل کنید. آستانه‌ها را از baseline مقصد و معیار مصوب بگیرید. افزایش backlog، سن pending/unconfirmed، Retry، DeadLetter، Lease، SQL deadlock/lock wait، اتصال‌های Pool، Rabbit ready/unacked و خطای برنامه مدنظر است.
6. پس از تثبیت و **مجوز مستقل آرشیو**، fallback را روی همهٔ Replicaها خاموش و Replay را تأیید کنید. با Session اختصاصی `ApproveCustomersMessagingArchive=1` و در صورت نیاز مجوز مکتوب تاریخچهٔ Dormant، اسکریپت Archive Review را اجرا کنید. هر هفت جدول باید در `customers_messaging_archive` حفظ شده باشند. مقصد فعال Messaging باید فقط InboxMessages، OutboxMessages و IdempotencyRecords داشته باشد.
7. پس از تأیید آرشیو و تطابق Receiptها، اسکریپت `20261226071920_FinalizeUnifiedCustomersMessaging_idempotent.sql` را با حساب Migration اجرا کنید. برای هر دو مسیر Fresh و Existing، DBA پیش از این گام هر هفت جدول را منتقل کرده است. ثبت شناسه در تاریخچه، وجود هفت جدول در آرشیو، سه جدول فعال و ایندکس‌های Unified را تأیید کنید. پس از استقرار و راه‌اندازی، Replay تاریخی، ثبت اثر یکتا و وضعیت backlog را دوباره بررسی کنید.

Migration کارایی `20261222115500_CoverUnifiedInboxClaim` به‌صورت مستقل روی جریان فعلی Customers و پس از `20261221120751_IndexUnifiedOutboxClaim` قابل اعمال است. پیش از استقرار نتیجهٔ `customers.__EFMigrationsHistory` را کنترل کنید و اسکریپت idempotent هم‌نام را با حساب Migration در پنجرهٔ مصوب اجرا کنید. این Migration جدول‌های سازگاری را آرشیو نمی‌کند. پس از اجرا وجود `IX_InboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id` و حذف ایندکس claim قبلی را بررسی کنید.

## Backup، Broker و بازگشت

تعریف‌های RabbitMQ شامل تنظیمات topology است. برای پیام‌های آماده، راهبرد مصوب نگه‌داری backlog روی Queueهای durable با جلوگیری از نویسندهٔ ناسازگار، یا راهکار Backup/restore دادهٔ Broker متناسب با نوع صف و نسخه را روی Broker ایزوله راستی‌آزمایی کنید. در صورت نگه‌داری درجا، baseline قبل/بعد شامل پیام‌های ready و unacked و وضعیت Replica/Quorum است. برای انتقال فقط ابزار مجاز با کنترل MessageId، ترتیب و اثر تکرار قابل پذیرش است. purge، auto replay و export definitions به‌عنوان Backup پیام، بخشی از Runbook نیستند.

- **Migration ناموفق یا Replicaهای مخلوط:** توقف rollout، حفظ backlog، بررسی history و Guard. قبل از نخستین نوشتن ناسازگار Unified، بازگشت به artifact قبلی تنها پس از تطبیق SQL/Broker و با مجوز مالک عملیات مجاز است.
- **بعد از نخستین commit ناسازگار Unified:** writerهای معیوب را متوقف کنید و مسیر اصلاح رو به جلو را با همان MessageId، EventId و Receiptها اجرا کنید. نسخهٔ SQL جاری و backlog حفظ می‌شوند. بازگردانی کور Backup قبلی یا EF Down خطر از دست رفتن تراکنش‌های جدید دارد.
- **قطعی RabbitMQ یا SQL:** صف و رکوردها را حفظ کنید. پس از رفع اتصال، وضعیت تأیید، Lease، Retry و deduplication را بررسی کنید. در بازیابی مجاز از OperationId پایدار استفاده کنید.
- **رشد DeadLetter یا شکست تأیید Archive:** به مرحلهٔ بعد نروید. شواهد ردیف‌ها و جدول‌ها را حفظ کنید و با مالک داده reconciliation و تصمیم forward recovery ثبت کنید.

مدت قطعی را پس از اندازه‌گیری زمان quiesce و drain/hold backlog، Backup، migration/backfill، استقرار، Smoke و نقطهٔ تصمیم روی نسخهٔ نمایندهٔ دادهٔ مقصد برآورد کنید. زمان تمرین محلی برآورد محیط عملیاتی نیست.

## بازتولید تمرین ایزوله

بستهٔ پیوست #16601 شامل Patch بازبینی‌شده، برنامه‌های Smoke و `isolated-rehearsal.ps1` است. در محل استخراج بسته، دو کپی از کامیت `3b72c56d` با نام‌های `candidate` و `transition` آماده کنید. Patch را فقط روی `candidate` اعمال کنید. پروژهٔ `OrderPro.Customers.FinalCandidateCheck` را از نامزد به همان مسیر در نسخهٔ گذار کپی کنید. `Program.cs` هر پروژه را با برنامهٔ Smoke همان نسخه از بسته جایگزین کنید و هر دو پروژه را در حالت Debug بسازید. از ریشهٔ Solution نسخهٔ گذار که Build شده است، `isolated-rehearsal.ps1` را فراخوانی کنید. اسکریپت پایگاه‌های LocalDB و RabbitMQ دورریختنی خودش را ایجاد می‌کند. فایل‌های Backup آزمایشی در محیط همان اجرا می‌مانند. این ابزار برای اجرای Runbook عملیاتی طراحی نشده است.
