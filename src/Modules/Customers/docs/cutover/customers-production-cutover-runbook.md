# Runbook گذار Messaging ماژول Customers

مرجع کار [Cutover #16601](https://azure.pakhshmart.com/GOL_Collection/Simorgh.Pro/_workitems/edit/16601) و [معماری #16560](https://azure.pakhshmart.com/GOL_Collection/Simorgh.Pro/_workitems/edit/16560) است. مبنای تأییدشدهٔ سورس انتشار Customers روی `fix/agents` کامیت [27387b41e6a46daf2deb665df724d65aa22bab75](https://github.com/kohanmh/order-pro/commit/27387b41e6a46daf2deb665df724d65aa22bab75) است. نسخهٔ اجرایی را از همین کامیت و بستهٔ SQL را از فایل‌های بازبینی‌شدهٔ جدول زیر تهیه کنید.

| مدرک انتشار فعلی | وضعیت |
|---|---|
| شناسهٔ artifact اجرایی، SHA Git، SHA-256 فایل اجرایی و فایل‌های SQL بسته‌شده، و نسخهٔ قابل بازگشت | در انتظار تهیه و ثبت در #16601 |
| شواهد Runtime، تمرین Fresh و Existing، مجوز SQL، RabbitMQ و بازیابی برای همین artifact و محیط | در انتظار اجرا و ثبت در #16601 |
| مجوز صریح محیط، artifact، پنجره، آرشیو و تصمیم Go/No-Go | در انتظار تأیید در #16601 |

تصمیم انتشار تا تکمیل این شواهد و مجوزها **NO-GO** است.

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

### فایل‌های بستهٔ SQL

| فایل | کاربرد |
|---|---|
| [Provision](../../../../../scripts/migrations/Customers/customers-persistence-provision.sql) | آماده‌سازی `Fresh` یا `Existing` با حساب DBA |
| [Permissions](../../../../../scripts/migrations/Customers/customers-persistence-permissions.sql) · [Verify](../../../../../scripts/migrations/Customers/customers-persistence-permissions-verify.sql) · [Rollback](../../../../../scripts/migrations/Customers/customers-persistence-permissions-rollback.sql) | اعطا، کنترل و بازگشت مجوزهای اختصاصی |
| [جریان idempotent از 0 تا CoverUnifiedInboxClaim](../../../../../scripts/migrations/Customers/0_to_20261222115500_CoverUnifiedInboxClaim_idempotent.sql) | نصب Fresh یا تکمیل Migrationهای باقی‌ماندهٔ Existing پس از کنترل تاریخچه |
| [Preflight](../../../../../scripts/migrations/Customers/20261221120751_CustomersMessaging_cutover_preflight.sql) · [Reconciliation](../../../../../scripts/migrations/Customers/20261221092500_UnifiedCustomersMessaging_reconciliation.sql) · [Receipt Backfill](../../../../../scripts/migrations/Customers/20261221092500_UnifiedCustomersMessaging_receipt_backfill.sql) | بررسی داده‌های تاریخی و Backfill فقط پس از تأیید |
| [Archive Review](../../../../../scripts/migrations/Customers/20261221092500_UnifiedCustomersMessaging_archive_review.sql) · [FinalizeUnifiedCustomersMessaging](../../../../../scripts/migrations/Customers/20261226071920_FinalizeUnifiedCustomersMessaging_idempotent.sql) | انتقال هفت جدول با حساب DBA و ثبت Migration نهایی با حساب Migration |

اسکریپت کامل با EF Core SQL Server از Migrationهای موجود `CustomersDbContext` و بدون Connection String تولید شده است. ۱۳ Migration را به ترتیب در `[customers].[__EFMigrationsHistory]` ثبت می‌کند و قبل از آرشیو متوقف می‌شود. در زمان اجرای مجاز، مقصد SQL را صریحاً تعیین کنید. در نسخهٔ ODBC ابزار `sqlcmd`، برای اجرای فایل‌های Migration از `-I` برای فعال‌کردن `QUOTED_IDENTIFIER` و `-b` برای توقف روی خطا استفاده کنید. در ابزارهای دیگر، پشتیبانی از `GO` و همین تنظیمات نشست را بررسی کنید.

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

### نصب Fresh

1. DBA مقصد، Backup موردنیاز، خالی‌بودن Schemaهای Customers و آرشیو و سه Login را تأیید کند. Provision را با `Fresh` اجرا کند تا مالک مستقل، Schemaها، تاریخچهٔ خالی و شناسهٔ منطقی ایجاد شوند. سپس Permissions را اعمال کند.
2. Migration runner روی پایگاه مقصد اسکریپت کامل `0` تا `20261222115500_CoverUnifiedInboxClaim` را اجرا کند. ثبت هر ۱۳ Migration، ایندکس پوششی Inbox و وضعیت خالی هفت جدول سازگاری را بررسی کنید. پیش از آرشیو، Preflight را اجرا کنید.
3. DBA پس از مجوز مستقل، Archive Review را با `ApproveCustomersMessagingArchive=1` در Session اختصاصی اجرا کند. مسیر Fresh به Receipt Backfill نیاز ندارد. سپس مراحل مشترک نهایی‌سازی را اجرا کنید.

### ارتقای Existing

1. مقصد و تاریخچهٔ اصلی را با موجودی فقط‌خواندنی بررسی کنید. نویسنده‌ها و Consumerهای ناسازگار را هماهنگ متوقف کنید. Lease، تراکنش جاری، همهٔ Replicaها و وضعیت پیام‌های ready و unacked را ثبت کنید. اگر میزبان مشترک کنترل مستقل ندارد، توقف کل میزبان به مجوز جداگانه نیاز دارد. قبل از تغییر SQL، Backup و checkpoint عملیاتی بگیرید.
2. DBA مالکیت `customers` را تأیید کند. اگر مالک اختصاصی وجود ندارد، کاربر `orderpro_customers_schema_owner` از نوع `WITHOUT LOGIN` را ایجاد کند و پس از بررسی مجوزهای مؤثر، مالکیت Schema را منتقل کند. Provision را با `Existing` اجرا کند تا تاریخچه حفظ و Schema آرشیو و هویت در صورت نبود ایجاد شوند. سپس Permissions را اعمال کند.
3. تاریخچه را به‌عنوان پیشوند مورد انتظار جریان Customers و با مدل مقصد تطبیق دهید و در صورت اختلاف متوقف شوید. Migration runner برای مقصدی که هنوز به `20261222115500_CoverUnifiedInboxClaim` نرسیده است، اسکریپت کامل را اجرا کند. Guardهای EF مرحله‌های ثبت‌شده را رد می‌کنند. اگر فقط Migration ایندکس باقی مانده، پس از بررسی همهٔ پیش‌نیازها می‌توان از [اسکریپت مستقل CoverUnifiedInboxClaim](../../../../../scripts/migrations/Customers/20261222115500_CoverUnifiedInboxClaim_idempotent.sql) استفاده کرد. وجود `IX_InboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id` و حذف ایندکس claim قبلی را تأیید کنید.
4. Preflight و Reconciliation را اجرا کنید. Receipt Backfill فقط برای ردیف‌های مصوب و با `ApproveCustomersReceiptBackfill=1` در Session اختصاصی انجام شود. هم‌ارزی رسیدها و تصمیم برای backlog و تاریخچهٔ Dormant را ثبت کنید. اقلام حل‌نشده، تعارض هویت یا پیام‌های فاقد نگاشت، گذار را متوقف می‌کنند.
5. توقف Replicaهای ناسازگار و حذف تنظیمات قدیمی از همهٔ Replicaهای نسخهٔ نهایی را تأیید کنید. DBA پس از **مجوز مستقل آرشیو**، Archive Review را با `ApproveCustomersMessagingArchive=1` در Session اختصاصی اجرا کند. برای تاریخچهٔ Dormant، در صورت نیاز مجوز مکتوب و `ApproveCustomersDormantDomainHistory=1` لازم است. اگر آرشیو انجام شده است، تطابق کامل هفت جدول و داده‌هایشان را تأیید کنید. سپس مراحل مشترک نهایی‌سازی را اجرا کنید.

### نهایی‌سازی مشترک و شروع Runtime

1. پس از تأیید انتقال هر هفت جدول به `customers_messaging_archive`، Migration runner اسکریپت Finalize را اجرا کند. ثبت `20261226071920_FinalizeUnifiedCustomersMessaging`، سه جدول فعال `InboxMessages`، `OutboxMessages` و `IdempotencyRecords`، ایندکس‌های Unified و مجوز اشیای منتقل‌شده را تأیید کنید.
2. Verify مجوزها، شناسهٔ منطقی روی هر دو اتصال و اتصال `Strong` به Primary را بررسی کنید. قبل از فعال‌سازی، topology و ACL حساب RabbitMQ، وضعیت backlog، artifact و تنظیمات Unified را با مجوز محیط تطبیق دهید.
3. پس از راه‌اندازی کنترل‌شده، دریافت پیام v1 مجاز، ثبت Inbox پیش از ACK، اثر یکتا و Replay تاریخی را بررسی کنید. آستانه‌های توقف را از baseline مصوب مقصد بگیرید و backlog، سن pending/unconfirmed، Retry، DeadLetter، Lease، deadlock و lock wait، Pool، RabbitMQ ready/unacked و خطاهای برنامه را پایش کنید.

### ترتیب Migration ایندکس‌ها برای نامزد `c1b45bdd`

این بخش برای نامزد تمرین‌شدهٔ [`c1b45bdd`](https://github.com/kohanmh/order-pro/commit/c1b45bddc53885e27f66ff4cb51fd8cbe37da205) است. مالک پروژه باید انتخاب این نامزد و بستهٔ دقیق آن را در #16601 تأیید کند.

پس از Finalize و پیش از Verify نهایی و راه‌اندازی API، Migration runner با حساب Migration روی مقصد مصوب این دو اسکریپت را به‌ترتیب اجرا کند.

1. `20261226213624_IndexUnifiedNonConfirmPendingClaim` و ایندکس `IX_OutboxMessages_NonConfirmPendingClaim`. [اسکریپت نصب](../../../../../scripts/migrations/Customers/20261226213624_IndexUnifiedNonConfirmPendingClaim_idempotent.sql)
2. `20261227093545_IndexUnifiedOutboxEventKindClaim` و ایندکس `IX_OutboxMessages_EventKindActiveClaim`. [اسکریپت نصب](../../../../../scripts/migrations/Customers/20261227093545_IndexUnifiedOutboxEventKindClaim_idempotent.sql)

برای هر ایندکس، تطابق تعریف ایندکس و سطر تاریخچه را بررسی کنید. اگر تاریخچه و ایندکس با هم تطابق ندارند، متوقف شوید. برای `sqlcmd`، گزینه‌های `-I` و `-b` را به‌کار ببرید تا `QUOTED_IDENTIFIER` فعال باشد و اجرا روی خطا متوقف شود.

پیش از بازگشت، نویسنده‌ها را طبق برنامهٔ مصوب متوقف کنید و نسخهٔ قابل بازگشت را با تاریخچهٔ هدف تطبیق دهید. فقط ایندکس‌های خارج از تاریخچهٔ هدف را برگردانید. قبل از هر مرحله، بررسی کنید Migration همان مرحله آخرین Migration اعمال‌شده است. ابتدا [بازگشت EventKindActiveClaim](../../../../../scripts/migrations/Customers/20261227093545_IndexUnifiedOutboxEventKindClaim_rollback.sql)، سپس در صورت نیاز [بازگشت NonConfirmPendingClaim](../../../../../scripts/migrations/Customers/20261226213624_IndexUnifiedNonConfirmPendingClaim_rollback.sql). هر اسکریپت فقط ایندکس و سطر تاریخچهٔ خودش را حذف می‌کند. بازگردانی داده و Broker تابع برنامهٔ زیر است.

## Backup، Broker و بازگشت

تعریف‌های RabbitMQ شامل تنظیمات topology است. برای پیام‌های آماده، راهبرد مصوب نگه‌داری backlog روی Queueهای durable با جلوگیری از نویسندهٔ ناسازگار، یا راهکار Backup/restore دادهٔ Broker متناسب با نوع صف و نسخه را روی Broker ایزوله راستی‌آزمایی کنید. در صورت نگه‌داری درجا، baseline قبل/بعد شامل پیام‌های ready و unacked و وضعیت Replica/Quorum است. برای انتقال فقط ابزار مجاز با کنترل MessageId، ترتیب و اثر تکرار قابل پذیرش است. purge، auto replay و export definitions به‌عنوان Backup پیام، بخشی از Runbook نیستند.

- **Migration ناموفق یا Replicaهای مخلوط:** توقف rollout، حفظ backlog، بررسی history و Guard. قبل از نخستین نوشتن ناسازگار Unified، بازگشت به artifact قبلی تنها پس از تطبیق SQL/Broker و با مجوز مالک عملیات مجاز است.
- **بعد از نخستین commit ناسازگار Unified:** writerهای معیوب را متوقف کنید و مسیر اصلاح رو به جلو را با همان MessageId، EventId و Receiptها اجرا کنید. نسخهٔ SQL جاری و backlog حفظ می‌شوند. بازگردانی کور Backup قبلی یا EF Down خطر از دست رفتن تراکنش‌های جدید دارد.
- **قطعی RabbitMQ یا SQL:** صف و رکوردها را حفظ کنید. پس از رفع اتصال، وضعیت تأیید، Lease، Retry و deduplication را بررسی کنید. در بازیابی مجاز از OperationId پایدار استفاده کنید.
- **رشد DeadLetter یا شکست تأیید Archive:** به مرحلهٔ بعد نروید. شواهد ردیف‌ها و جدول‌ها را حفظ کنید و با مالک داده reconciliation و تصمیم forward recovery ثبت کنید.

مدت قطعی را پس از اندازه‌گیری زمان quiesce و drain/hold backlog، Backup، migration/backfill، استقرار، Smoke و نقطهٔ تصمیم روی نسخهٔ نمایندهٔ دادهٔ مقصد برآورد کنید. زمان تمرین محلی برآورد محیط عملیاتی نیست.

## شواهد تاریخی و تمرین انتشار فعلی

بستهٔ تمرین ایزولهٔ قبلی در #16601 مربوط به کامیت `3b72c56d` و نسخهٔ گذار است. آن شواهد فقط برای سابقهٔ آشتی‌سازی و مقایسهٔ رفتار همان نسخه ثبت شده‌اند.

تمرین تکمیلی نامزد `c1b45bdd` در [#16601](https://azure.pakhshmart.com/GOL_Collection/Simorgh.Pro/_workitems/edit/16601#comment-3690) ثبت شده است. Fresh و Existing، رفت‌وبرگشت هر دو Migration ایندکس، Restore و ۱۳ تست هدفمند روی SQL Server و RabbitMQ ایزوله موفق بودند. دادهٔ تمرین مصنوعی بود و هش‌های ثبت‌شده به بستهٔ تمرین تعلق دارند.

برای پذیرش محیط مقصد، artifact رسمی و SHA-256 آن، نسخهٔ مجاز داده، تطبیق صف‌ها و Replicaها، تأیید Backup و RPO/RTO، مجوز مستقل آرشیو و تصمیم Go/No-Go را در #16601 ثبت کنید. اجرای Cutover و بررسی‌های پس از راه‌اندازی به پنجرهٔ مصوب وابسته است.
