namespace OrderPro.Modules.Identity.Infrastructure.Settings.Configurations;

/// <summary>
/// Deterministic EF <c>HasData</c> rows for <c>identity.RuntimeSettings</c>.
/// </summary>
internal static class RuntimeSettingSeedData
{
    private static readonly DateTime SeededAtUtc = new(2026, 10, 10, 5, 53, 17, 641, DateTimeKind.Utc);

    internal static object[] All { get; } = DataSeed();

    private static object[] DataSeed() =>
    [
        Row("d735b5b7-9289-4aa6-9da5-0f0db6d4d0b2", "TIMEZONE", "Iran Standard Time", "منطقه زمانی"),
        Row("fe69597e-470e-4a05-af2b-205dd6e4e916", "CART_PRICE_TTL_MINUTES", "30", "مدت اعتبار قیمت سبد خرید (دقیقه)"),
        Row("e9cddc67-0049-4bf4-a54a-20936f6049f9", "MAINTENANCE_MODE", "false", "حالت تعمیرات"),
        Row("edfdc5a2-62da-484d-adc9-34f3ff666a1e", "ORDER_MIN_TOTAL_MINOR", "0", "حداقل مبلغ سفارش"),
        Row("ac9ac35a-7abc-4ca0-9132-4157e8140f47", "LLM_TIMEOUT_SECONDS", "180", "LLM_TIMEOUT_SECONDS"),
        Row("ddebf20d-6ae0-4491-9b70-4183ba9ac736", "DATE_FORMAT", "yyyy/MM/dd", "قالب نمایش تاریخ"),
        Row("d899d851-5c4e-4eef-b5b7-42ff9bd4513d", "MONEY_DECIMAL_PLACES", "0", "تعداد اعشار مبالغ"),
        Row("754e4a59-d579-43d3-8230-43074781148e", "VISIT_MAX_RADIUS_KM", "0.2", "حداکثر شعاع مجاز بازدید (کیلومتر)"),
        Row("a6a54bcd-b746-4a1b-88b1-512cc799c079", "DEFAULT_INVOICE_DUE_DAYS", "7", "مهلت پیش\u200Cفرض پرداخت فاکتور (روز)"),
        Row("55d6d622-3004-4e52-afc0-5453d5287b4c", "WORKDAY_END", "18:00", "ساعت پایان کار"),
        Row("91343e76-b31c-4319-b448-57c073f2287d", "NUMBER_GROUP_SEPARATOR", ",", "جداکننده هزارگان اعداد"),
        Row("54858d4b-3f04-443b-bcac-59440d4d26e4", "MOBILE_MIN_VERSION_VISITOR", "1.0.0", "حداقل نسخه اپ ویزیتور"),
        Row("00fd7908-f83a-4ae4-b7a2-6496f17e5e40", "COMPANY_NAME", "سیمرغ", "نام شرکت"),
        Row("75b5685e-f1b2-4a78-971a-67c2eb788bce", "COMPANY_LOGO_PATH", "", "مسیر لوگوی شرکت"),
        Row("d55b4a4d-9cce-4374-804c-696fc61f5fe4", "VISIT_REQUIRE_GPS", "true", "الزام GPS برای بازدید"),
        Row("1ab3f5a0-6b2d-4c2b-9744-75c1b495222a", "MOBILE_MIN_VERSION_CUSTOMER", "1.0.0", "حداقل نسخه اپ مشتری"),
        Row("94bb4beb-1f8c-4821-b33f-77ca6ec53abd", "LLM_CONNECT_TIMEOUT_SECONDS", "180", "LLM_CONNECT_TIMEOUT_SECONDS"),
        Row("2c6fad62-e79f-410d-9d44-875f52b2dc69", "MOBILE_MIN_VERSION_DRIVER", "1.0.0", "حداقل نسخه اپ راننده"),
        Row("ba425fe9-3e85-47dc-9962-8bd2c4d75249", "ORDER_NOTIFY_CHANNEL", "sms", "کانال اطلاع\u200Cرسانی سفارش"),
        Row("6e87677a-d2b2-4db5-acb0-93fb87a13c33", "CART_MAX_OPEN_PER_USER", "20", "حداکثر سبد باز برای هر کاربر"),
        Row("006cfc59-ed28-4552-8fcf-974587d1ab8a", "MOBILE_MIN_VERSION_ADMIN", "1.0.0", "حداقل نسخه اپ ادمین"),
        Row("241a3f0e-3cc5-4b57-bbc2-b40b8ab73c48", "DEVICE_MAX_ACTIVE", "10", "DEVICE_MAX_ACTIVE"),
        Row("464bc0e2-38a8-40b4-aa78-b72f4c30e648", "CART_MAX_LINES", "200", "حداکثر تعداد اقلام سبد خرید"),
        Row("a645299e-2d0b-4954-a01d-ba4bf1e19161", "WORKDAY_START", "08:00", "ساعت شروع کار"),
        Row("3624cfb1-9aa2-4963-bbef-bf8ba98f531e", "BASE_CURRENCY", "IRR", "واحد پول پایه"),
        Row("d1392522-03e7-406a-8628-c9c24c31ab40", "DEFAULT_CREDIT_ENABLED", "true", "فعال بودن اعتبار پیش\u200Cفرض"),
        Row("d84d1630-54ac-4295-8f60-cae759e96635", "OTP_EXPIRE_SECONDS", "90", "OTP_EXPIRE_SECONDS"),
        Row("4b3db9b8-83cc-4792-9482-d2e3b713de98", "OTP_DAILY_LIMIT", "200", "OTP_DAILY_LIMIT"),
        Row("25374d01-46b1-4d15-9793-ddb33c7f43fc", "FAVICON_PATH", "", "مسیر فاوآیکون"),
        Row("f7ab7d65-09b0-4b23-8225-dfbde101c26d", "APP_LOCALE", "fa-IR", "زبان پیش\u200Cفرض برنامه"),
        Row("a49cbd7e-b91c-4871-a6e1-dfcbed1dd2dd", "OTP_MAX_ATTEMPTS", "12", "OTP_MAX_ATTEMPTS"),
        // Source dump had a trailing Persian glyph on the value; keep the rounding mode only.
        Row("f5a7bfb8-5b49-4257-b141-e0d47fffd2a7", "MONEY_ROUNDING", "awayFromZero", "روش ر\u064Fند کردن مبالغ"),
        Row("0cfb5220-f4ed-4260-96ba-f73a92c67dae", "APP_CALENDAR", "jalali", "تقویم پیش\u200Cفرض"),
    ];

    private static object Row(string id, string key, string value, string title) =>
        new
        {
            Id = Guid.Parse(id),
            Key = key,
            Value = value,
            Title = title,
            Autoload = false,
            UpdatedBy = (Guid?)null,
            UpdatedAtUtc = SeededAtUtc
        };
}
