<div dir="rtl" lang="fa">

# معماری رزرو تخفیف هنگام ثبت سفارش

تاریخ: ۲۹ دسامبر ۲۰۲۶  
برنچ بک‌اند: `dev/mr-hashemi-prompts`  
HEAD اولیه: `94f42c0747c08962cdc753a148195f02e2ac8cb0`  
Commit و Push انجام نشده است. گزارش‌های قبلی بازنویسی نشده‌اند.

## مسیر قبلی

1. Checkout سبد را اعتبارسنجی و قیمت‌گذاری می‌کرد.
2. `ReserveDiscountsCommandHandler` تراکنش Serializable باز می‌کرد.
3. قفل سراسری `engagement-discount-reserve` با مهلت ۴۰۰۰ میلی‌ثانیه گرفته می‌شد.
4. `GetRunningForUpdateAsync` همه طرح‌های فعال را با مخاطبان، کالاها و پله‌ها بارگذاری می‌کرد.
5. موتور تخفیف روی همان مجموعه کامل اجرا می‌شد.
6. شکست رزرو در Ordering به `Ordering.DiscountReservationFailed` تبدیل می‌شد.

علت خطای Stage با مهلت حدود ۴۰۰۰ میلی‌ثانیه با همین قفل سراسری سازگار است. این گزارش ادعا نمی‌کند هر `Discounts.ConcurrencyConflict` فقط از همان قفل آمده است. در تست LocalDB، تراکنش Serializable روی سفارش‌های مستقل هم `Discounts.ConcurrencyConflict` تولید کرد.

## مسیر جدید

1. اعتبارسنجی اندازه سبد و کلید تکرار.
2. بازپخش رزرو قبلی اگر کلید و اثرانگشت یکی باشند.
3. ارزیابی با `DiscountQuoteEvaluator` و `DiscountSchemeLoader.LoadRunningAsync` خارج از تراکنش نوشتن.
4. شروع تراکنش کوتاه.
5. قفل `engagement:reservation:{orderId}` و سپس `engagement:discount:{discountId}` با ترتیب پایدار.
6. بازبینی کلید تکرار و سفارش.
7. ارزیابی دوباره. اگر مبلغ، طرح، پله یا تخصیص عوض شده باشد، `DiscountReservations.SchemeChanged` برمی‌گردد و مبلغ تأییدشده بی‌اطلاع جایگزین نمی‌شود.
8. بارگذاری فقط هدر طرح‌های انتخاب‌شده با `GetManyForReservationAsync`.
9. `Discount.Reserve` و ثبت رزرو و ردیف‌های رزرو.
10. Commit.

Quote و Preview همچنان فقط‌خواندنی هستند و بودجه یا سهمیه رزرو نمی‌کنند. سفارش بدون طرح قابل استفاده هم رزرو ثبت می‌کند تا قرارداد Ordering و تکرارپذیری حفظ شود، ولی هیچ هدر تخفیفی را تغییر نمی‌دهد.

## محدوده کاندیدا

فیلتر SQL همان `DiscountCandidateSql` است:

- طرح فعال و داخل بازه `StartsAtUtc` / `EndsAtUtc`
- کالا، دسته، شرکت پخش، گروه مشتری و گروه فروشگاه
- عضویت مشتری با `EXISTS` روی `DiscountCustomers`
- پرچم `HasCustomerRestrictions` تا طرح محدود با مجموعه خالی، عمومی تشخیص داده نشود
- کالای پله حجمی از مسیر بارگذاری جزئیات طرح‌های کاندیدا پوشش داده می‌شود

طرح واجد شرایط به‌خاطر بهینه‌سازی از مجموعه کاندیدا حذف نمی‌شود. ارزیابی نهایی با همان موتور Quote انجام می‌شود.

## آنچه تغییر نکرد

- معماری Modular Monolith
- قواعد مالی، گرد کردن، مالیات، انحصار و ترکیب طرح‌ها
- جدول بودجه جدا برای Discount وجود ندارد. سهمیه واقعی روی هدر طرح است: `UsageLimit` و `MaximumDiscountedQuantity`
- ایندکس جدید ساخته نشد
- Migration اضافه نشد
- Redis یا سرویس مستقل اضافه نشد

</div>
