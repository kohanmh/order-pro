using System.Globalization;

namespace OrderPro.Modules.Identity.Application.Settings;

public sealed record RuntimeSettingDefinition(string Key, string Kind, string Group, string Help, int? Minimum);

public static class RuntimeSettingCatalog
{
    public static readonly IReadOnlyList<RuntimeSettingDefinition> All =
    [
        Def("TIMEZONE", "str", "app", "IANA or Windows timezone id for local business time."),
        Def("APP_LOCALE", "str", "app", "Default UI and formatting locale."),
        Def("APP_CALENDAR", "str", "app", "Calendar: jalali or gregorian."),
        Def("DATE_FORMAT", "str", "app", "Human-readable date format."),
        Def("NUMBER_GROUP_SEPARATOR", "str", "app", "Thousands separator for displayed amounts."),
        Def("COMPANY_NAME", "str", "app", "Legal company name on documents."),
        Def("COMPANY_TRADE_NAME", "str", "app", "Trade name on notifications."),
        Def("COMPANY_LOGO_PATH", "str", "app", "Company logo path."),
        Def("FAVICON_PATH", "str", "app", "Favicon path."),
        Def("BASE_CURRENCY", "str", "app", "Default currency code."),
        Def("MONEY_DECIMAL_PLACES", "int", "app", "Displayed money decimal places.", 0),
        Def("MONEY_ROUNDING", "str", "app", "Money rounding mode."),
        Def("DEFAULT_INVOICE_DUE_DAYS", "int", "app", "Default invoice due days.", 0),
        Def("DEFAULT_CREDIT_ENABLED", "bool", "app", "Allow credit orders by default."),
        Def("CART_PRICE_TTL_MINUTES", "int", "app", "Quoted cart price lifetime in minutes.", 1),
        Def("CART_MAX_LINES", "int", "app", "Maximum lines in one cart.", 1),
        Def("CART_MAX_OPEN_PER_USER", "int", "app", "Maximum open carts per user.", 1),
        Def("ORDER_MIN_TOTAL_MINOR", "int", "app", "Minimum order total in minor units.", 0),
        Def("WORKDAY_START", "str", "app", "Workday start local time HH:mm."),
        Def("WORKDAY_END", "str", "app", "Workday end local time HH:mm."),
        Def("VISIT_MAX_RADIUS_KM", "float", "app", "Maximum visit distance from store in km."),
        Def("VISIT_REQUIRE_GPS", "bool", "app", "Require GPS on field visits."),
        Def("ORDER_NOTIFY_CHANNEL", "str", "app", "Default order notification channel."),
        Def("MAINTENANCE_MODE", "bool", "app", "Block mutating mobile and checkout APIs."),
        Def("MOBILE_MIN_VERSION_ADMIN", "str", "app", "Minimum admin app version."),
        Def("MOBILE_MIN_VERSION_CUSTOMER", "str", "app", "Minimum customer app version."),
        Def("MOBILE_MIN_VERSION_VISITOR", "str", "app", "Minimum visitor app version."),
        Def("MOBILE_MIN_VERSION_DRIVER", "str", "app", "Minimum driver app version."),
        Def("ORDER_DECREMENT_STOCK", "bool", "سفارش", "کسر موجودی انبار هنگام ثبت سفارش."),
        Def("ORDER_ENFORCE_STOCK", "bool", "سفارش", "رد سفارش وقتی موجودی کافی نیست."),
        Def("ORDER_CONSUME_CREDIT", "bool", "سفارش", "افزودن مبلغ سفارش اعتباری به بدهی مشتری."),
        Def("ORDER_ENFORCE_CREDIT", "bool", "سفارش", "رد سفارش وقتی از سقف اعتبار عبور میکند."),
        Def("OTP_EXPIRE_SECONDS", "int", "ورود و پیامک", "مدت اعتبار کد یکبارمصرف (ثانیه).", 1),
        Def("OTP_MAX_ATTEMPTS", "int", "ورود و پیامک", "حداکثر تلاش برای یک کد.", 1),
        Def("OTP_RATE_LIMIT_SECONDS", "int", "ورود و پیامک", "فاصله لازم بین دو درخواست کد (ثانیه).", 1),
        Def("OTP_DAILY_LIMIT", "int", "ورود و پیامک", "سقف درخواست کد برای هر شماره در روز.", 1),
        Def("OTP_LENGTH", "int", "ورود و پیامک", "تعداد ارقام کد.", 4),
        Def("OTP_MAX_ATTEMPTS_PER_SOURCE", "int", "ورود و پیامک", "سقف تلاش از یک IP پیش از فعال شدن چالش.", 1),
        Def("OTP_DAILY_IP_LIMIT", "int", "ورود و پیامک", "سقف درخواست کد از یک IP در روز.", 1),
        Def("OTP_NO_CHALLENGE_ATTEMPTS_PER_SOURCE", "int", "ورود و پیامک", "تعداد تلاش بدون چالش برای هر منبع.", 1),
        Def("DEVICE_MAX_ACTIVE", "int", "ورود و پیامک", "سقف دستگاههای تأییدشده همزمان برای هر کاربر. عدد بزرگ عملا محدودیت را برمیدارد.", 1),
        Def("SMS_ENABLED", "bool", "ورود و پیامک", "ارسال واقعی پیامک. خاموش یعنی فقط لاگ."),
        Def("SMS_PROVIDER", "str", "ورود و پیامک", "ارائه دهنده پیامک: kavenegar، farazsms، melipayamak، smsir، ghasedak یا console."),
        Def("GHASEDAK_VERIFY_URL", "str", "ورود و پیامک", "آدرس سرویس تأیید قاصدک."),
        Def("GHASEDAK_TEMPLATE", "str", "ورود و پیامک", "نام قالب پیامک قاصدک."),
        Def("SHAHKAR_PROVIDER", "str", "استعلام هویت", "ارائه دهنده تطبیق شاهکار موبایل و کد ملی: golrang یا finnotech."),
        Def("IDENTITY_INQUIRY_PROVIDER", "str", "استعلام هویت", "ارائه دهنده استعلام اطلاعات هویتی و کدپستی: finnotech یا none."),
        Def("MARKETING_EVENT_RETENTION_DAYS", "int", "بازاریابی", "مدت نگهداری رویدادهای بازاریابی (روز).", 1),
        Def("MARKETING_WEBHOOK_TIMEOUT", "int", "بازاریابی", "مهلت پاسخ webhook بازاریابی (ثانیه).", 1),
        Def("INTEL_CONVERSION_WINDOW_DAYS", "int", "هوش فروش", "بازه محاسبه تبدیل پس از کمپین (روز).", 1),
        Def("INTEL_ABANDONED_CART_HOURS", "int", "هوش فروش", "پس از چند ساعت، سبد رهاشده حساب شود.", 1),
        Def("INTEL_WINBACK_DAYS", "int", "هوش فروش", "پس از چند روز بی خریدی، مشتری نامزد بازگردانی شود.", 1),
        Def("INTEL_ONBOARDING_DAYS", "int", "هوش فروش", "مدت در نظر گرفتن مشتری به عنوان تازه وارد (روز).", 1),
        Def("INTEL_EMAIL_ENABLED", "bool", "هوش فروش", "ارسال ایمیل هوش فروش."),
        Def("ASSISTANT_ENABLED", "bool", "دستیار هوشمند", "فعال بودن دستیار فروش."),
        Def("LLM_BASE_URL", "str", "دستیار هوشمند", "آدرس سرویس مدل زبانی (سازگار با OpenAI)."),
        Def("LLM_MODEL", "str", "دستیار هوشمند", "نام مدل زبانی، دقیقا همان طور که سرویس آن را میشناسد."),
        Def("LLM_AUTH_MODE", "str", "دستیار هوشمند", "نحوه احراز: bearer یا none."),
        Def("LLM_TIMEOUT_SECONDS", "int", "دستیار هوشمند", "مهلت کل پاسخ مدل (ثانیه).", 1),
        Def("LLM_CONNECT_TIMEOUT_SECONDS", "int", "دستیار هوشمند", "مهلت برقراری اتصال (ثانیه).", 1),
        Def("LLM_MAX_OUTPUT_TOKENS", "int", "دستیار هوشمند", "حداکثر توکن پاسخ.", 1),
        Def("LLM_CONTEXT_WINDOW_TOKENS", "int", "دستیار هوشمند", "پنجره کانتکست مدل.", 1),
        Def("LLM_MAX_RESPONSE_BYTES", "int", "دستیار هوشمند", "سقف حجم پاسخ سرویس (بایت).", 1),
        Def("ASSISTANT_CLAIM_GUARD", "str", "دستیار هوشمند", "enforce یا observe."),
        Def("ASSISTANT_USER_RATE_LIMIT", "int", "دستیار هوشمند", "سقف پیام هر کاربر در بازه.", 1),
        Def("ASSISTANT_CUSTOMER_RATE_LIMIT", "int", "دستیار هوشمند", "سقف پیام هر مشتری در بازه.", 1),
        Def("ASSISTANT_GLOBAL_RATE_LIMIT", "int", "دستیار هوشمند", "سقف کل پیامها در بازه.", 1),
        Def("ASSISTANT_PROVIDER_CALL_LIMIT", "int", "دستیار هوشمند", "سقف فراخوانی سرویس مدل در بازه.", 1),
        Def("ASSISTANT_HISTORY_MESSAGES", "int", "دستیار هوشمند", "تعداد پیام تاریخچه که به مدل داده میشود.", 1),
        Def("ASSISTANT_MAX_TOOL_ROUNDS", "int", "دستیار هوشمند", "حداکثر دور ابزار در یک پیام.", 1),
        Def("ASSISTANT_MAX_TOOL_CALLS_PER_TURN", "int", "دستیار هوشمند", "حداکثر فراخوانی ابزار در یک پیام.", 1),
        Def("ASSISTANT_TURN_DEADLINE_SECONDS", "int", "دستیار هوشمند", "مهلت کل یک نوبت گفتگو (ثانیه).", 1),
        Def("ASSISTANT_RECENT_ORDER_COUNT", "int", "دستیار هوشمند", "تعداد سفارش اخیر که به مدل نشان داده میشود.", 1),
        Def("ASSISTANT_MEMORY_TTL_DAYS", "int", "دستیار هوشمند", "مدت اعتبار حافظه مشتری (روز).", 1),
        Def("ASSISTANT_CONVERSATION_RETENTION_DAYS", "int", "دستیار هوشمند", "مدت نگهداری گفتگوها (روز).", 1),
        Def("ASSISTANT_TOOL_AUDIT_RETENTION_DAYS", "int", "دستیار هوشمند", "مدت نگهداری ردپای ابزارها (روز).", 1),
        Def("ASSISTANT_POLL_INTERVAL_SECONDS", "int", "دستیار هوشمند", "فاصله بررسی آماده شدن پاسخ دستیار (ثانیه).", 1),
        Def("NEIGHBOURHOOD_MIN_STORES", "int", "هوش فروش", "حداقل تعداد مغازه خریدار برای پاسخ دادن به اطرافیان.", 3),
        Def("NEIGHBOURHOOD_RADIUS_KM", "float", "هوش فروش", "شعاع پیش فرض جستجوی مغازه های اطراف (کیلومتر)."),
        Def("NEIGHBOURHOOD_WINDOW_DAYS", "int", "هوش فروش", "بازه بررسی خریدهای اطرافیان (روز).", 7),
        Def("PERF_LOG_SLOW_MS", "int", "عیب یابی", "فقط درخواستهای کندتر از این مقدار لاگ شوند (میلی ثانیه). صفر یعنی همه.", 0),
        Def("PERF_LOG_DUPLICATE_THRESHOLD", "int", "عیب یابی", "از چند تکرار یک کوئری به بعد هشدار داده شود.", 1)
    ];

    public static RuntimeSettingDefinition? Find(string key) =>
        All.FirstOrDefault(item => string.Equals(item.Key, key, StringComparison.Ordinal));

    public static bool TryNormalize(string key, string? value, out string normalized)
    {
        normalized = string.Empty;
        if (!TryParse(key, value, out object? parsed) || parsed is null)
        {
            return false;
        }

        normalized = Format(parsed);
        return true;
    }

    public static bool TryParse(string key, string? value, out object? parsed)
    {
        parsed = null;
        RuntimeSettingDefinition? definition = Find(key);
        if (definition is null || IsCredential(key) || IsBootOnly(key))
        {
            return false;
        }

        string text = (value ?? string.Empty).Trim();
        if (definition.Kind == "bool")
        {
            string lowered = text.ToLowerInvariant();
            if (lowered is "true" or "1" or "yes" or "on" or "بله")
            {
                parsed = true;
                return true;
            }

            if (lowered is "false" or "0" or "no" or "off" or "خیر")
            {
                parsed = false;
                return true;
            }

            return false;
        }

        if (definition.Kind == "int")
        {
            if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number)
                || definition.Minimum is int min && number < min)
            {
                return false;
            }

            parsed = number;
            return true;
        }

        if (definition.Kind == "float")
        {
            if (!decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal number)
                || definition.Minimum is int min && number < min)
            {
                return false;
            }

            parsed = number;
            return true;
        }

        if (text.Length > 4000)
        {
            return false;
        }

        parsed = text;
        return true;
    }

    public static string Accepts(RuntimeSettingDefinition definition)
    {
        string text = definition.Kind switch
        {
            "bool" => "true یا false",
            "int" => "عدد صحیح",
            "float" => "عدد اعشاری",
            _ => "متن"
        };

        if (definition.Kind == "bool")
        {
            return $"{text} (معادلها: 1/0، yes/no، on/off، بله/خیر)";
        }

        if (definition.Minimum is int minimum)
        {
            return $"{text}، حداقل {minimum}";
        }

        return text;
    }

    public static bool IsCredential(string key) =>
        key.Contains("API_KEY", StringComparison.Ordinal)
        || key.Contains("PASSWORD", StringComparison.Ordinal)
        || key.Contains("SECRET", StringComparison.Ordinal)
        || key.Contains("PRIVATE", StringComparison.Ordinal)
        || key.EndsWith("_TOKEN", StringComparison.Ordinal);

    public static bool IsBootOnly(string key) =>
        BootOnlyPrefixes.Any(prefix => key.StartsWith(prefix, StringComparison.Ordinal));

    public static string Format(object value) => value switch
    {
        bool flag => flag ? "true" : "false",
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture) ?? string.Empty,
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty
    };

    private static readonly string[] BootOnlyPrefixes =
    [
        "DB_", "DJANGO_DEBUG", "DJANGO_ALLOWED", "DJANGO_CSRF", "DJANGO_SECURE",
        "DJANGO_SESSION", "DJANGO_USE_X", "REDIS_", "CELERY_", "METRICS_",
        "GUNICORN_", "PROMETHEUS_", "DJANGO_LOG_LEVEL", "VAPID_"
    ];

    private static RuntimeSettingDefinition Def(string key, string kind, string group, string help, int? minimum = null) =>
        new(key, kind, group, help, minimum);
}
