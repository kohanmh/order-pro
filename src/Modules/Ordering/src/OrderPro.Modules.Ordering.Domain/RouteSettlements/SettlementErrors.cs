namespace OrderPro.Modules.Ordering.Domain.RouteSettlements;

public static class SettlementErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("Settlements.IdentifiersRequired", "شناسه های تسویه الزامی هستند.");

    public static readonly Error OutcomeInconsistent =
        Error.Problem("Settlements.OutcomeInconsistent", "نتیجه تسویه با سایر اطلاعات مطابقت ندارد.");

    public static readonly Error NegativeQuantities =
        Error.Problem("Settlements.NegativeQuantities", "تعداد های تسویه نمی توانند منفی باشند.");

    public static readonly Error ExceedsLoaded =
        Error.Problem("Settlements.ExceedsLoaded", "تعداد تسویه از تعداد بارگیری شده بیشتر است.");

    public static readonly Error InvalidLineOutcome =
        Error.Problem("Settlements.InvalidLineOutcome", "نتیجه تسویه ردیف سفارش نامعتبر است.");

    public static readonly Error ActorRequired =
        Error.Problem("Settlements.ActorRequired", "شناسه کاربر انجام دهنده تسویه الزامی است.");

    public static readonly Error OutcomesInvalid =
        Error.Problem("Settlements.OutcomesInvalid", "نتایج تسویه نامعتبر هستند.");

    public static readonly Error OutcomeNotOnRoute =
        Error.Problem("Settlements.OutcomeNotOnRoute", "نتیجه تسویه به هیچ کالای ارسال شده در این مسیر تعلق ندارد.");

    public static readonly Error CustomerDamageExceedsDelivered =
        Error.Problem("Settlements.CustomerDamageExceedsDelivered", "مقدار خسارت مشتری از مقدار تحویل داده شده بیشتر است.");
}