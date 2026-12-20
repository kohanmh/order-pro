namespace OrderPro.Modules.Customers.Application.Integrations.Ordering;

public sealed record OrderingMethodValidationResult(
    bool Succeeded,
    bool PaymentValid,
    bool DeliveryValid);
