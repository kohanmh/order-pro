# IDEM-MIG-CAT-01 — مهاجرت Business Idempotency کاتالوگ

وضعیت **PASS** است. مبنای مقایسه شاخهٔ `fix/agents` در کامیت `6e912e16` است. ۲۴ مسیر کلیددار از ۴۰ CommandHandler کاتالوگ از `IBusinessIdempotency<CatalogWriteModule>` و پیاده‌سازی مشترک `GenericBusinessIdempotency` استفاده می‌کنند. ثبت DI از عمر همان Scope تراکنش استفاده می‌کند. ساخت هویت، نوع نتیجه و انتخاب قالب رسید در `CatalogIdempotencyPolicy` و `CatalogOperations` تعریف شده‌اند.

## فهرست ۴۰ عملیات

| گروه | تعداد | عملیات و رفتار |
| --- | ---: | --- |
| برند | ۳ | `CreateBrand`، `UpdateBrand`، `ArchiveBrand`، رسید مشترک |
| دسته‌بندی | ۳ | `CreateCategory`، `UpdateCategory`، `ArchiveCategory`، رسید مشترک |
| مالیات | ۳ | `CreateTaxRate`، `UpdateTaxRate`، `ArchiveTaxRate`، رسید مشترک |
| صفحهٔ اصلی | ۴ | `CreateHomepageSection`، `UpdateHomepageSection`، `DeleteHomepageSection`، `HomepageSectionActivation`، رسید مشترک |
| محصول | ۶ | `CreateProduct`، `UpdateProduct`، `ArchiveProduct`، `ProductActivation`، `BulkArchiveProducts`، `ImportAdminProducts`، رسید مشترک |
| تصاویر محصول | ۵ | `CreateProductImage`، `UpdateProductImage`، `ArchiveProductImage`، `CreateGlobalProductImage`، `UpdateGlobalProductImage`، رسید مشترک |
| هشدار و علاقه‌مندی | ۳ | `CreateProductStockAlert` با قید هشدار در انتظار، `DeleteAdminWishlistItem` با رفتار حذف وابسته به وضعیت، `ToggleWishlist` با تغییر وضعیت در هر درخواست |
| رویداد ورودی | ۳ | `CreateVendorProductReadModel`، `UpdateVendorProductReadModel`، `ArchiveVendorProductReadModel` با Inbox و کنترل نسخهٔ رویداد |
| Importهای موجود | ۴ | `ImportBrands`، `ImportCategories`، `ImportProducts`، `ImportProductCategories` با Upsert، قیدهای کسب‌وکار یا بررسی رابطه و اعتبارسنجی کلیدهای سطری |
| نگه‌داری | ۲ | `RepairProductsWithoutCategory` و `RebuildSearchIndex` با رفتار Preview و Apply موجود |
| فایل | ۴ | `UploadFile`، `UploadBrandImage`، `UploadCatalogImage`، `DeleteTempFile` با اثر ذخیره‌ساز فایل و بدون رسید SQL |

`BulkArchiveProducts` و `ImportAdminProducts` هرکدام یک کلید برای کل درخواست دارند. در آزمون HTTP با دو ردیف، هر عملیات یک رسید نسخهٔ ۱ ساخت و بازپخش اثر دوم ایجاد نکرد. هیچ‌کدام کلید مستقل سطری برای Batch Reservation ندارند. شمارش یا بنچمارک ۵۰۰۰ کلید per-item برای این مسیرها نمایندهٔ رفتار واقعی نیست.

## سازگاری داده و تراکنش

- هویت ذخیره‌شده همان `catalog-mutation / global / key.Trim()` است. کلید بین تمام عملیات Catalog مشترک است. هش داخلی JSON در همان هش نسخهٔ ۲ وابسته به Actor قرار می‌گیرد. ۲۴ بردار از اجرای Handlerهای کامیت مبنا استخراج و در fixture ثابت شده‌اند.
- قالب رسید جدید و قابل بازپخش همان نسخهٔ ۱ با `ResourceId` قبلی است. پاسخ‌های بدون داده، شناسهٔ اثر را در رسید نگه می‌دارند. `ArchiveCategory` در اجرای تازه تعداد دسته‌های آرشیوشده را برمی‌گرداند و در Replay مقدار صفر را مانند قبل برمی‌گرداند. مقادیر قدیمی تکمیل، انقضا و payload هنگام بازپخش تغییر نمی‌کنند.
- رسید پیش از Actor کلید را اشغال می‌کند و در همان مسیر تعارض باقی می‌ماند. Actor نامعتبر، Actor متفاوت و اثرانگشت متفاوت تعارض‌اند. فرم تاریخی نسخه‌دار با دادهٔ صحیح و Actor معتبر بازپخش می‌شود. نسخهٔ نتیجهٔ ناشناخته یا رسید فاقد شناسهٔ معتبر به تعارض ختم می‌شود و کلید همچنان اشغال می‌ماند.
- تراکنش همچنان متعلق به `CatalogUnitOfWork` است. رزرو، تغییر کسب‌وکار، Outbox و تکمیل رسید در همان تراکنش انجام می‌شوند. انتقال فایل پس از commit به همان ترتیب قبلی ادامه دارد. کلید، نرمال‌سازی شناسه‌ها، شروط RowVersion و ترتیب اعتبارسنجی با آزمون‌های موجود و بردارهای ثبت‌شده بررسی شدند.
- برای OPP013 فقط دو نماد تعریف عملیات و policy کاتالوگ به فهرست مجاز اضافه شدند. آزمون مثبت الگوی مجاز را کامپایل می‌کند و الگوهای غیرمجاز خطاهای OPP010 و OPP013 تا OPP017 را تولید می‌کنند. آزمون اسمبلی ۴۰ Handler، ۲۴ مصرف‌کنندهٔ نوع‌دار و سطح ممنوع دسترسی به store را بررسی می‌کند.

## شواهد آزمون و پاک‌سازی

| بررسی | پاس | شکست | ردشده |
| --- | ---: | ---: | ---: |
| Catalog Unit | ۱۷۸ | ۰ | ۰ |
| Catalog Architecture | ۶۷ | ۰ | ۰ |
| Catalog Contract | ۱۱ | ۰ | ۰ |
| Catalog Integration | ۸۶ | ۰ | ۰ |
| مجموع | ۳۴۲ | ۰ | ۰ |

- `dotnet build OrderPro.slnx -c Debug --no-restore` با صفر خطا و هشدار تکمیل شد. هر چهار پروژهٔ آزمون با `dotnet test --project … -c Debug --no-build` اجرا شدند. تست تراکنش پس از افزودن سناریوی لغو در یک اجرای متمرکز مستقل هم پاس شد و دوباره در مجموع جدول شمرده نشده است.
- تست سازگاری SQL هر ۲۴ رسید تاریخی نسخهٔ ۱ را با MediatR و DI واقعی بازپخش کرد. خواندن مستقل SQL بدون تغییر در RowVersion، payload، زمان‌ها و Outbox را نشان داد. رسید تاریخی و ورودی‌های ثابت در این تست از اعتبارسنجی HTTP مستقل‌اند. موفقیت تازه و اعتبارسنجی HTTP با TestServer در آزمون‌های موجود پوشش داده شدند.
- آزمون‌های SQL وضعیت commit، تعارض Actor و payload، رقابت درخواست یکسان و متعارض، rollback پس از نوشتن، و retry پس از rollback را مستقل بازخوانی کردند. سناریوی لغو پس از نوشتن و پیش از commit هم بخش صفحهٔ اصلی، رسید و Outbox را بررسی می‌کند. آزمون‌های broker با RabbitMQ واقعی تحویل، retry، deduplication و سازگاری cutover را آزمودند.
- SQL Server 2022 و RabbitMQ 4.1 در کانتینرهای اختصاصی متصل به loopback اجرا شدند. خروجی SQL پیش از توقف، `RemainingUserDatabases = 0` و `RemainingFixtureLogins = 0` داشت. کانتینر broker با volumeهایش حذف شد. بررسی پایانی Docker کانتینر، volume و شبکه‌ای با پیشوند آزمون نشان نداد.
- شواهد به محیط ایزوله و سناریوهای ثبت‌شده محدود است. ماتریس همهٔ خطاها و وضعیت‌های ممکن برای تک‌تک فرمان‌ها یا رفتار محیط مستقر اندازه‌گیری نشده است.

برای تکرار اجرای Integration، `ORDERPRO_CATALOG_COMMAND_TEST_SQL`، `ORDERPRO_CATALOG_COUNT_TEST_SQLSERVER`، `ORDERPRO_CATALOG_MESSAGING_TEST_SQL` و `ORDERPRO_CATALOG_POLICY_ADMIN_TEST_SQL` را به SQL Server اختصاصی متصل کنید. تست policy دو حساب اختصاصی Read و Write را از `ORDERPRO_CATALOG_POLICY_READ_TEST_SQL` و `ORDERPRO_CATALOG_POLICY_WRITE_TEST_SQL` می‌خواند. `ORDERPRO_CATALOG_MESSAGING_TEST_RABBIT` باید به broker اختصاصی اشاره کند. Fixtureهای SQL پایگاه‌های نام‌گذاری‌شدهٔ موقت را می‌سازند و حذف می‌کنند.

## فایل‌های تغییرکرده

- Application و تنظیمات analyzer شامل ۲۴ Handler، ۲۸ Validator، خانوادهٔ `CatalogOperations`، `CatalogIdempotencyPolicy`، حذف سازندهٔ مستقیم رسید و `CatalogPersistence.globalconfig`.
- Infrastructure شامل ثبت policy در `Composition/CatalogInfrastructure.cs`.
- آزمون‌ها شامل `CatalogIdempotencyGoldenTests.cs`، `CatalogReceiptVectors.cs`، `CatalogIdempotencyCompatibilitySqlTests.cs`، آزمون‌های معماری و analyzer، fixtureهای SQL و آزمون‌های تراکنش و HTTP.
