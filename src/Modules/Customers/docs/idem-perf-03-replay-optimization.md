# IDEM-PERF-03A — Replay ChangeTracker optimization (before Batch Reservation)

## محدوده

به درخواست محمد ابتدا هزینه DetectChanges در مسیر scalar Reserve اصلاح شد، پیش از Batch Reservation. فایل تسک جداگانه Batch Reservation برای مرحله بعد محفوظ است. شاخه `fix/agents`، HEAD `13a3d77e03c0e1ac1554b23916c192cdfa7db0d2`؛ تمام تغییرات ثبت‌نشده پیشین PERF-01/02 و کارهای مستقل Customers حفظ شدند. فقط زیرساخت مشترک و تست مرتبط تغییر کرد. SQL رزرو، هیچ Handler، قرارداد، Migration، Retry، Isolation، app lock و رفتار بیزینسی تغییر نکردند. Commit، Push و Deploy انجام نشد.

## علت و اصلاح

در `ModuleIdempotencyStore.ReserveCoreAsync` SQL قبلاً هویت موجود را با UPDLOCK/HOLDLOCK و کلید یکتا به PK معتبر تبدیل می‌کند. مسیر قدیمی `db.Set<IdempotencyRecord>().Local.FirstOrDefault(row => row.Id == persisted.Id)` برای هر item، DetectChanges کل tracker و سپس پیمایش local را ایجاد می‌کرد، حتی وقتی رسید durable replay اصلاً track نشده بود. برای ۵۰۰۰ item که mappingهای کسب‌وکار قبلاً بارگذاری شده‌اند، هزینه پردازشی به‌شکل تکراری با اندازه tracker رشد می‌کرد.

پیاده‌سازی جدید `FindTrackedRecord(Guid id)` فقط با همان PK به `LocalView.FindEntry` عمومی EF Core مراجعه می‌کند (بدون query یا attach یا استفاده از API داخلی). برای جلوگیری از DetectChanges ضمن getter مربوط به Local، مقدار قبلی AutoDetectChangesEnabled فقط داخل scope هم‌زمان و بدون await ذخیره و موقتاً خاموش و با finally برگردانده می‌شود. هیچ تغییر سراسری در EF policy، زمان SaveChanges یا تشخیص تغییرات مالک تراکنش داده نشده است. رکورد Deleted/Detached مانند Local قبلی از نتیجه حذف می‌شود، و اگر tracked receipt معتبر وجود نداشته باشد همان نتیجه SQL بدون tracking استفاده می‌شود.

SQL همچنان مرجع برابری collation و هویت receipt است. Fingerprint و conflict و replay version مشترک ثابت‌اند. اگر SQL هنوز CompletedAtUtc ندارد، حتی وقتی completion در tracker staged باشد، نتیجه در store همچنان Incomplete است؛ فقط batch مالک با هویت resolved مجاز به استفاده از staged evidence است. هیچ owner جدید یا bypass برای Reserve اضافه نشده است.

## مقایسه SQL Server واقعی

Baseline دارای تمام تغییرات PERF-01 و PERF-02، قبل از تغییر Store دوباره Build و اجرا شد. Candidate همان fixture و workload و instrumentation؛ SQL Server 2022 Developer در کانتینر موقت، .NET Release، ۱۷ Migration، compatibility 160، RCSI روشن و تراکنش Serializable. سه تکرار در هر اندازه و سناریو، میانه هر metric مستقل؛ ۱۲ نمونه قبل و ۱۲ بعد. همه ۲۴ نمونه verified. تخصیص حافظه GC.GetTotalAllocatedBytes در کل process طی آزمون است؛ retained RAM یا peak working set نیست.

| تعداد | سناریو | زمان میانه قبل → بعد (ms) | نرخ قبل → بعد (item/s) | تخصیص قبل → بعد (MiB) | DetectChanges قبل → بعد |
|---:|---|---:|---:|---:|---:|
| 200 | Fresh | 237.53 → 253.35 | 842.02 → 789.43 | 9.22 → 9.21 | 6 → 6 |
| 200 | Replay | 335.36 → 351.30 | 596.38 → 569.31 | 26.06 → 6.15 | 206 → 6 |
| 5000 | Fresh | 4425.24 → 4428.67 | 1129.88 → 1129.01 | 203.61 → 203.65 | 6 → 6 |
| 5000 | Replay | 9523.43 → 3762.85 | 525.02 → 1328.78 | 12534.04 → 133.88 | 5006 → 6 |

### Replay پنج هزار آیتم

| معیار | قبل | بعد |
|---|---:|---:|
| مدت تجمعی DetectChanges (ms) | 5061.01 | 2.34 |
| مدت تراکنش (ms) | 9446.17 | 3695.34 |
| دستور SQL Reserve | 5000 | 5000 |
| دستور SQL Inspection | 10 | 10 |
| SQL Client round trips | 5017 | 5017 |
| XE logical reads | 72544 | 72546 |
| Peak tracked entities | 5000 | 5000 |
| Pricing PublicApi calls | 0 | 0 |

کاهش ۹۸٫۹۳٪ تخصیص تجمعی (۱۲٫۲۴ GiB → ۱۳۳٫۸۸ MiB) و ۶۰٫۵٪ زمان Replay، افزایش ۲٫۵۳ برابری throughput مشاهده شد. هزینه‌های SQL تقریباً ثابت ماندند، زیرا هدف این مرحله حذف سربار EF در process است نه کاهش تعداد Reserve. تخصیص و DetectChanges در ۲۰۰ Replay هم کاهش یافتند، اما میانه زمان کمی بیشتر بود (نمونه کوچک و نوسان I/O؛ این تغییر را به عنوان افزایش سرعت همه اندازه‌ها معرفی نمی‌کنیم). در Fresh بزرگ نرخ تقریباً ثابت ماند. هیچ P95/P99 یا نتیجه تضمین‌شده Production از سه نمونه گزارش نمی‌شود.

## اعتبارسنجی

Build کامل Release: صفر خطا/هشدار. ۱۱۵ تست Unit (Generic/Typed/Preflight) + ۱۵۸ آزمون معماری (PersistenceEnforcement، CommandPersistence) + ۲۹ تست SQL واقعی Customers (Perf03 مستقیم، Perf02، Idem04، Idem07 و آزمون قفل تراکنش) و ۱ تست SQL استقلال دو module marker، مجموع ۳۰۳ تست متمایز موفق. تست تازه Perf03 در تراکنش حقیقی با receiptهای durable، unfinished و staged و alias SQL، تطبیق fingerprint، conflict، replay، ۶ دستور Reserve، صفر DetectChanges در بخش اندازه‌گیری، عدم attach رسید replay و حفظ تنظیم AutoDetectChanges قبل و بعد را اثبات می‌کند. تغییر unrelated Country نیز در همان تراکنش پس از lookup ذخیره و مستقل readback شد. IDEM-04/07 نیز correction-after-rejection، rollback، failure windows، compatibility، replay، conflict و ownership را پوشش دادند.

## شواهد و بازتولید

- [24 samples CSV](idem-perf-03-replay-optimization-results.csv)
- Baseline: `%TEMP%/OrderPro-Perf03-replay-baseline-bd4c0ff7f60d46528bcada85d29771d5`
- Candidate: `%TEMP%/OrderPro-Perf03-replay-candidate-a87daf54c09c4cf9b87cf2dcb380113b`
- Focused SQL logs: `%TEMP%/OrderPro-Perf03-replay-tests-b5d4dbdbc8514dbd9f682fbf8a474b49`
- Reproduce: `Run-ImportBenchmark.ps1 -Sizes '200,5000' -Repeats 3 -Operations 'vendor' -Scenarios 'fresh,replay'` پس از Build Release، روی baseline و candidate جداگانه. هر دو اجرای performance صفر XE drops و صفر catalog باقی‌مانده داشتند.

## فایل‌ها و مرحله بعد

Production: فقط `ModuleIdempotencyStore.cs` (shared BuildingBlocks). تست: `IdemPerf03ReplaySqlTests.cs` (جدید)، فیلتر اختیاری scope/database برای observer موجود در `IdemFinal01AImportBenchmark.cs` تا تست شمارش SQL و EF با سایر fixtureهای موازی مخلوط نشود؛ harness benchmark بدون فیلتر همان رفتار اندازه‌گیری قبلی را دارد. مستندات Business Idempotency، این گزارش و CSV.

پیشنهاد بعدی: Batch Reservation (تسک پیوست‌شده) با طراحی و اعتبارسنجی مالکیت، correction-after-rejection، SQL collation و mixed scalar/batch writers. این مرحله عمداً تعداد ۵۰۰۰ Reserve را تغییر نداده و هیچ Batch Reservation اضافه نشده است.

## رگرسیون هم‌زمانی

**PASS محیط ایزوله:** VerifyConcurrency پس از اصلاح روی ۷۲/۷۲ سناریو، هر سه Import (۲۴/۲۴ برای هر کدام)، ۲۰۰ و ۱۰۰۰ آیتم، ۱/۲/۴ درخواست موازی با independent/identical/conflicting/overlap: صفر deadlock اندازه‌گیری‌شده، صفر failed requests، صفر incomplete غیرمنتظره، در کنار تست مالکیت و آزادسازی application lock در commit/rollback. کد PERF-01 و PERF-02 فعال و ثابت است. ۷۲ سناریو + ۲۴ نمونه A/B = ۹۶ سناریوی verified؛ از تست‌های xUnit جدا شمارش شدند. هر دو performance run و concurrency run صفر XE drop و صفر catalog باقی‌مانده داشتند؛ کانتینرهای ایزوله حذف شدند. این تضمین مطلق نبود deadlock در Production نیست.

- [72 concurrency samples CSV](idem-perf-03-replay-concurrency-results.csv)
- raw: `%TEMP%/OrderPro-Perf03-replay-concurrency-d099cd250c2240aab7fb3854a603b023`
