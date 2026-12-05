namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotionStatus;

public static class MobilePromotionStatusCodes
{
    public const string Applied = "applied";
    public const string ProgressIncomplete = "progress_incomplete";
    public const string QuantityMetPaymentPending = "quantity_met_payment_pending";
    public const string QuantityMetCodePending = "quantity_met_code_pending";
    public const string ConditionsMetNotApplied = "conditions_met_not_applied";
    public const string NotMeasurable = "not_measurable";
    public const string Unknown = "unknown";
    public const string Unavailable = "unavailable";
}
