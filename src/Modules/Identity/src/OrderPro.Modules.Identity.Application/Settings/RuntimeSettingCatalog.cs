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
        Def("ORDER_DECREMENT_STOCK", "bool", "orders", "Decrement stock when an order is placed."),
        Def("ORDER_ENFORCE_STOCK", "bool", "orders", "Reject the order when stock is insufficient."),
        Def("ORDER_CONSUME_CREDIT", "bool", "orders", "Add credit-order amount to customer debt."),
        Def("ORDER_ENFORCE_CREDIT", "bool", "orders", "Reject the order when the credit limit is exceeded."),
        Def("OTP_EXPIRE_SECONDS", "int", "otp", "OTP lifetime in seconds.", 1),
        Def("OTP_MAX_ATTEMPTS", "int", "otp", "Maximum attempts for one OTP.", 1),
        Def("OTP_RATE_LIMIT_SECONDS", "int", "otp", "Minimum seconds between OTP requests.", 1),
        Def("OTP_DAILY_LIMIT", "int", "otp", "Daily OTP request cap per number.", 1),
        Def("OTP_LENGTH", "int", "otp", "OTP digit count.", 4),
        Def("OTP_MAX_ATTEMPTS_PER_SOURCE", "int", "otp", "Attempt cap per source before a challenge.", 1),
        Def("OTP_DAILY_IP_LIMIT", "int", "otp", "Daily OTP request cap per IP.", 1),
        Def("OTP_NO_CHALLENGE_ATTEMPTS_PER_SOURCE", "int", "otp", "Attempts allowed without a challenge.", 1),
        Def("SMS_ENABLED", "bool", "otp", "Send real SMS messages."),
        Def("SMS_PROVIDER", "str", "otp", "SMS provider name."),
        Def("GHASEDAK_VERIFY_URL", "str", "otp", "Ghasedak verify endpoint."),
        Def("GHASEDAK_TEMPLATE", "str", "otp", "Ghasedak template name."),
        Def("MARKETING_EVENT_RETENTION_DAYS", "int", "marketing", "Marketing event retention in days.", 1),
        Def("MARKETING_WEBHOOK_TIMEOUT", "int", "marketing", "Marketing webhook timeout in seconds.", 1),
        Def("INTEL_CONVERSION_WINDOW_DAYS", "int", "intel", "Conversion window after a campaign in days.", 1),
        Def("INTEL_ABANDONED_CART_HOURS", "int", "intel", "Hours before a cart is abandoned.", 1),
        Def("INTEL_WINBACK_DAYS", "int", "intel", "Idle days before a win-back candidate.", 1),
        Def("INTEL_ONBOARDING_DAYS", "int", "intel", "Days a customer is treated as new.", 1),
        Def("INTEL_EMAIL_ENABLED", "bool", "intel", "Send sales-intel email."),
        Def("ASSISTANT_ENABLED", "bool", "assistant", "Enable the sales assistant."),
        Def("LLM_BASE_URL", "str", "assistant", "Language-model service base address."),
        Def("LLM_MODEL", "str", "assistant", "Language-model name."),
        Def("LLM_AUTH_MODE", "str", "assistant", "Auth mode: bearer or none."),
        Def("LLM_TIMEOUT_SECONDS", "int", "assistant", "Model response timeout in seconds.", 1),
        Def("LLM_CONNECT_TIMEOUT_SECONDS", "int", "assistant", "Connect timeout in seconds.", 1),
        Def("LLM_MAX_OUTPUT_TOKENS", "int", "assistant", "Maximum output tokens.", 1),
        Def("LLM_CONTEXT_WINDOW_TOKENS", "int", "assistant", "Model context window.", 1),
        Def("LLM_MAX_RESPONSE_BYTES", "int", "assistant", "Maximum response size in bytes.", 1),
        Def("ASSISTANT_CLAIM_GUARD", "str", "assistant", "Claim guard: enforce or observe."),
        Def("ASSISTANT_USER_RATE_LIMIT", "int", "assistant", "Per-user message cap.", 1),
        Def("ASSISTANT_CUSTOMER_RATE_LIMIT", "int", "assistant", "Per-customer message cap.", 1),
        Def("ASSISTANT_GLOBAL_RATE_LIMIT", "int", "assistant", "Global message cap.", 1),
        Def("ASSISTANT_PROVIDER_CALL_LIMIT", "int", "assistant", "Model call cap.", 1),
        Def("ASSISTANT_HISTORY_MESSAGES", "int", "assistant", "History messages sent to the model.", 1),
        Def("ASSISTANT_MAX_TOOL_ROUNDS", "int", "assistant", "Maximum tool rounds.", 1),
        Def("ASSISTANT_MAX_TOOL_CALLS_PER_TURN", "int", "assistant", "Maximum tool calls per turn.", 1),
        Def("ASSISTANT_TURN_DEADLINE_SECONDS", "int", "assistant", "Turn deadline in seconds.", 1),
        Def("ASSISTANT_RECENT_ORDER_COUNT", "int", "assistant", "Recent orders shown to the model.", 1),
        Def("ASSISTANT_MEMORY_TTL_DAYS", "int", "assistant", "Customer memory TTL in days.", 1),
        Def("ASSISTANT_CONVERSATION_RETENTION_DAYS", "int", "assistant", "Conversation retention in days.", 1),
        Def("ASSISTANT_TOOL_AUDIT_RETENTION_DAYS", "int", "assistant", "Tool audit retention in days.", 1),
        Def("ASSISTANT_POLL_INTERVAL_SECONDS", "int", "assistant", "Assistant poll interval in seconds.", 1),
        Def("NEIGHBOURHOOD_MIN_STORES", "int", "intel", "Minimum stores for neighbourhood stats.", 3),
        Def("NEIGHBOURHOOD_RADIUS_KM", "float", "intel", "Default neighbourhood radius in km."),
        Def("NEIGHBOURHOOD_WINDOW_DAYS", "int", "intel", "Neighbourhood purchase window in days.", 7),
        Def("PERF_LOG_SLOW_MS", "int", "diagnostics", "Slow-request log threshold in milliseconds.", 0),
        Def("PERF_LOG_DUPLICATE_THRESHOLD", "int", "diagnostics", "Duplicate-query warning threshold.", 1)
    ];

    public static RuntimeSettingDefinition? Find(string key) =>
        All.FirstOrDefault(item => string.Equals(item.Key, key, StringComparison.Ordinal));

    public static bool TryNormalize(string key, string? value, out string normalized)
    {
        normalized = (value ?? string.Empty).Trim();
        RuntimeSettingDefinition? definition = Find(key);
        if (definition is null)
        {
            return false;
        }

        if (definition.Kind == "bool")
        {
            if (!bool.TryParse(normalized, out bool flag))
            {
                return false;
            }

            normalized = flag ? "true" : "false";
            return true;
        }

        if (definition.Kind == "int")
        {
            if (!int.TryParse(normalized, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number)
                || definition.Minimum is int min && number < min)
            {
                return false;
            }

            normalized = number.ToString(CultureInfo.InvariantCulture);
            return true;
        }

        if (definition.Kind == "float")
        {
            if (!decimal.TryParse(normalized, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal number))
            {
                return false;
            }

            normalized = number.ToString(CultureInfo.InvariantCulture);
            return true;
        }

        return normalized.Length <= 4000;
    }

    private static RuntimeSettingDefinition Def(string key, string kind, string group, string help, int? minimum = null) =>
        new(key, kind, group, help, minimum);
}
