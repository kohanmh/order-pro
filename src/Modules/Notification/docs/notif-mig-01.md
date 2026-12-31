# NOTIF-MIG-01 — مهاجرت Notification

**Final acceptance: PASS (infrastructure migration only).** All nine Notification-related inter-module HTTP calls have been replaced with typed PublicApi. Existing business semantics are preserved; no real recipient traffic or production deployment.

## مبنا و دامنه

شاخهٔ `fix/agents` روی `597c6486` مبنای کار بود. پیش از شروع تغییر محلی وجود نداشت. ورودی‌ها شامل ۱۰ Endpoint، چهار فرمان enqueue، فرمان ProcessDueDeliveries، Query فهرست Delivery، facade موجود OTP و یک قرارداد ورودی از Ordering هستند. Endpointهای VAPID از تنظیمات می‌خوانند. تنها aggregate ذخیره‌شونده Delivery است. کانال‌ها شامل SMS (Ghasedak/Fava)، SMTP Email و WebPush هستند. ارسال، timeout و تنظیمات retry/عدم retry HTTP این ارائه‌دهنده‌ها دست‌نخورده‌اند.

| مرحله | نتیجه و شاهد |
| --- | --- |
| مدل، پوشه و Bootstrapper | Delivery از AggregateRoot<Guid> و پورت فرمان از IGenericCommandRepository<Delivery, Guid> ارث می‌برند. پوشه‌های Aggregate، Commands، Queries، Authorization، Composition و قراردادهای رویداد و OTP با حفظ namespace مرتب شدند. ۱۰ مسیر نسخه‌دار از Bootstrapper ثبت شدند. |
| ثبت فرمان و UnitOfWork | ModuleDbContext بدون DbSet و ذخیره مستقیم، EfUnitOfWork و ثبت scoped. SQL پارامتری lease و شرط دوبارهٔ وضعیت در `NotificationDbContext.ClaimDueAsync` قرار دارند. OPP006 فقط همان دستور و context مالک را مجاز می‌داند. تست منفی، SQL متفاوت در همان متد را رد می‌کند. عملیات provider بیرون از تراکنش ارسال می‌شود و زمان lease همان ۱۰ دقیقه است. |
| Query | GetAdminDeliveries از DeliveryAdminQueryRepository و NotificationQueryModule با policy Eventual استفاده می‌کند. CountAsync و ListAsync روی SQL واقعی اجرا شدند. فیلتر، جست‌وجو، ترتیب، صفحه‌بندی و ماسک گیرنده حفظ شدند. حساب Read با SQL 229 مجوز UPDATE نداشت. |
| مرحلهٔ ۶A | عملیات receipt-backed تجاری مستقلی در Notification وجود ندارد. enqueueهای SMS/Email/Push/OTP کلید طبیعی هر گیرنده را در Delivery ثبت می‌کنند. قواعد مقایسهٔ کانال، مقصد و payload و بازپخش قبلی حفظ شدند. ProcessDueDeliveries از lease و وضعیت همان رکورد استفاده می‌کند. IdempotencyRecords مشترک برای ثبت عملیات بازیابی پیام استفاده می‌شود. |
| پیام‌رسانی | تنها قرارداد OrderPlacedNotificationRequestedIntegrationEvent از Ordering است. مسیر typed قدیمی با EventId پایدار و مسیر Envelope مشترک ثبت شدند. در RabbitMQ واقعی تحویل تکراری یک Inbox و یک Delivery ایجاد کرد. دو dispatch هم‌زمان فقط یک فراخوانی sink ثبت کردند. خرابی موقت Directory به Dead Letter رسید، بازیابی مشترک همان شناسه را دوباره اجرا کرد و عملیات recovery تکراری اثر دوم نداشت. تست ناشر، state machine واقعی Ordering را با state repository درون‌حافظه اجرا می‌کند و اثر مقصد را از SQL می‌خواند. |
| ارائه‌دهنده‌ها | fixture به جای هر IChannelSender و adapter بیرونی از sink/دادهٔ ساختگی استفاده کرد. OTP از INotificationApi، SMS از RabbitMQ و Email/Push از MediatR اجرا شدند. Email پس از Retry و گذشت زمان fixture به Sent رسید. هیچ عرضه‌کننده، گیرنده، ایمیل، SMS یا push واقعی استفاده نشد. |
| خروجی و خطا | مدل EF و OPP001 مثبت و منفی بررسی شدند. OPP006 اعمال SQL متفاوت را حتی در متد lease رد می‌کند. خطای تعارض write مثل قبل نگاشت می‌شود. مجوزهای موجود HTTP و کلید داخلی حفظ شدند. |
| مرز PublicApi | OTP و پنج عملیات ورودی از قراردادهای متمرکز و handlerهای Application استفاده می‌کنند. پنج فراخوانی خروجی نیز به قراردادهای مالک منتقل شدند. |

## دادهٔ تاریخی و Cutover

مهاجرت جدید پس از `20261129052903_AddRetryAndDeadLetterFieldsToInbox` اجرا می‌شود. آن مهاجرت تاریخی جدول Outbox قدیمی را قبلاً حذف کرده است. Outbox غیرمنتظره در schema، Inbox معوق و شناسهٔ قدیمی نامعتبر Cutover را متوقف می‌کنند. InboxMessageConsumers و نوع و شناسهٔ قدیمی پیام‌ها به `notification_messaging_archive` منتقل می‌شوند. ثبت موفق قبلی به هویت پایدار Unified نگاشت می‌شود. آزمون رفت‌وبرگشت روی SQL، guard پیام معوق و حذف نشدن سابقه را بررسی کرد. پس از ثبت تاریخچهٔ Unified، Down با خطای 51404 متوقف می‌شود. نسخهٔ idempotent در `scripts/migrations/Notification` قرار دارد. در تولید هیچ migration اجرا نشده است.

## مسیرهای PublicApi

| جهت و مصرف‌کننده | قرارداد و عملیات | کنترل دسترسی و نتیجه |
| --- | --- | --- |
| Notification → Identity | `IIdentityNotificationDirectoryApi`، `GetContactsAsync`، `GetActiveSubscriptionsAsync`، `DeactivateSubscriptionAsync` | کلید داخلی در Identity بررسی می‌شود. خطای خواندن به DirectoryUnavailable نگاشت می‌شود. غیرفعال‌سازی پس از ثبت نتیجهٔ Delivery و در scope مستقل انجام می‌شود. |
| Notification → MarketingIntel | `IMarketingDeliveryApi.EvaluateAsync`، `RecordOutcomeAsync` | کلید داخلی در MarketingIntel بررسی می‌شود. پیام Transactional و OTP از gate عبور می‌کنند. عدم رضایت باعث رد می‌شود و عدم دسترسی به gate باعث retry می‌شود. ثبت نتیجه best-effort، بعد از ذخیرهٔ Delivery و در scope مستقل است. |
| FieldSales → Notification | `INotificationReminderApi.EnqueueGpsReminderAsync` | کلید داخلی و actor ثابت `fieldsales-gps-reminder` با همان Push غیر Broadcast و Transactional. |
| SalesAi → Notification | `INotificationSendApi.EnqueueVisitSmsAsync` | همان policy `notification-send` و نوع Marketing. نتیجهٔ ناموفق همچنان به false نگاشت می‌شود. |
| Engagement → Notification | `INotificationSendApi.EnqueueCampaignPushAsync` | همان policy `notification-send`، Broadcast/گیرندگان و کلید قبلی. نبود توکن همچنان AccessTokenRequired است. |
| Assistant → Notification | `INotificationSelfFollowupApi.EnqueueAsync` | هویت Bearer معتبر درخواست با policy پیش‌فرض. شناسهٔ گیرنده باید با subject برابر باشد. ترتیب SMS و سپس Push و پسوندهای قبلی کلید حفظ شدند. |

۹ مسیر HTTP حذف شدند. Endpointهای پیشین، ثبت HTTP ارائه‌دهنده‌های مجاز و نام کلیدهای داخلی باقی مانده‌اند. برای سازگاری با رفتار fail-closed، `Notification:MarketingIntel:BaseUrl` صرفاً شرط فعال‌بودن تنظیمات قدیمی است و مقصد شبکه ایجاد نمی‌کند. محدودکنندهٔ نرخ HTTP روی Endpointهای موجود برقرار است. فراخوانی درون‌پردازه‌ای درخواست HTTP دوم و مصرف سهمیهٔ مجزای آن را حذف می‌کند.

## محدودیت‌های رفتاری موجود
- کلید طبیعی Delivery در مدل موجود قید UNIQUE ندارد. رفتار replay ترتیبی و dedup تحویل تکراری از Inbox تأیید شد. این شواهد پوشش هم‌زمانی enqueue مستقل با یک کلید یا تضمین exactly-once در صورت موفقیت شبکه و از دست رفتن ثبت نتیجهٔ provider را ایجاد نمی‌کنند. هر دو محدودیت پیش از مهاجرت وجود داشتند.

## آزمون و پاک‌سازی

بیلد `dotnet build OrderPro.slnx -c Debug` بدون خطا یا هشدار پایان یافت. برای هر پروژه از `dotnet test --project <project> -c Debug --no-build` استفاده شد.

| پروژه‌های بررسی‌شده | شمارش |
| --- | ---: |
| Notification Unit / Architecture / Contract / Integration | ۵۳ / ۱۰ / ۳ / ۴ |
| Identity / MarketingIntel / FieldSales | ۹۹ / ۳۷ / ۲۱۶ |
| SalesAi / Assistant / Engagement | ۶۰ / ۶۰۶ / ۲۹۳ |
| Customers Architecture | ۲۲۶ |
| Host Module / CommandPersistence / SMS / Shared SQL | ۱۳ / ۴ / ۳ / ۱ |

`NotificationPublicApiSqlTests` ثبت‌های تولیدی شش ماژول مرتبط و handlerهای واقعی را روی SQL ایزوله اجرا می‌کند. Bearer آزمایشی هویت با و بدون مجوز را مشخص می‌کند. کلید اشتباه و subject نامرتبط هیچ Delivery ثبت نمی‌کنند. پنج Delivery به‌طور مستقل از SQL خوانده شدند. چهار مورد به sink رسیدند، رضایت‌نداشتن یکی را رد کرد، وضعیت کمپین در MarketingIntel ثبت شد و PushSubscription در Identity غیرفعال شد. `NotificationProviderTests` قرارداد واقعی Ordering را روی RabbitMQ به گیرندهٔ Notification تحویل داد و ادامهٔ پردازش و recovery را با SQL مستقل بررسی کرد. پوشش Saga مربوط به ناشر و مصرف‌کننده است و ذخیره‌سازی Redis سفارش در این fixture اجرا نمی‌شود.

برای بازاجرا، `ORDERPRO_NOTIFICATION_TEST_SQLSERVER` و `ORDERPRO_NOTIFICATION_TEST_RABBITMQ` را روی Docker اختصاصی و loopback تنظیم کنید. SQL به ساخت DB و login موقت نیاز دارد. آزمون shared SQL از همان اتصال اختصاصی با `ORDERPRO_PERSISTENCE_TEST_SQL` استفاده می‌کند. اجرای نهایی هیچ شکست یا Skip نداشت. شمارش DB و login باقی‌مانده صفر بود. کانتینرهای اختصاصی حذف شدند. ارسال به ارائه‌دهنده یا گیرندهٔ واقعی، commit، push، deploy و ثبت Azure انجام نشدند.

## فایل‌های اصلی

- `Notification.Infrastructure/Database/NotificationDbContext.cs` و `PersistenceAnalyzer.cs` برای مالکیت lease و گیت OPP006.
- `Notification.Application/Deliveries/PublicApi`، `Notification.PublicApi/DeliveryEnqueue` و `Notification.Bootstrapper` برای ورودی‌های درون‌پردازه‌ای و ثبت آن‌ها.
- `Identity.Application/PushSubscriptions/PublicApi` و `MarketingIntel.Application/Deliveries/PublicApi` همراه قراردادها، ثبت‌های DI و adapterهای خواندن و callback.
- adapterهای Notification در FieldSales، SalesAi، Engagement و Assistant و تنظیمات محیطی URLهای حذف‌شده.
- `NotificationPublicApiSqlTests.cs`، `NotificationProviderTests.cs`، `NotificationPersistenceTests.cs` و `MarketingGateOptionsTests.cs` برای رفتار، ناشر و کنترل‌های معماری.

## Independent acceptance (2026-12-31)
Independently reviewed the actual source: generic Domain/Command ports and implementation, ModuleDbContext with no declared DbSets, EfUnitOfWork, typed read-only Dapper repository, seven projects including Bootstrapper, Unified messaging and technical migration, nine PublicApi compatibility routes, scoped parameterized delivery lease, and existing natural Delivery idempotency keys (no separate receipt-backed command to migrate under 6A). Full Debug solution build: 0 warnings, 0 errors. Independently reran 10 Architecture and 4 Integration tests on newly provisioned disposable loopback SQL Server and RabbitMQ; all passed, zero skips or failures. The tests use synthetic channel sinks and actual in-process adapters/Ordering event publication; saga state in the fixture remains in memory. SQL teardown reported zero remaining user databases and fixture logins, and both temporary containers were removed. These 14 repeated tests are not added to the 70 distinct Notification tests. No commit/push/deploy/Azure write.
