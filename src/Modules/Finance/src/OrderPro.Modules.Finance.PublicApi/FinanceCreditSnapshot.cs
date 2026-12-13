namespace OrderPro.Modules.Finance.PublicApi;

public sealed record FinanceCreditSnapshot(
    Guid Id,
    Guid CustomerId,
    long LimitMinorUnits,
    long CommittedMinorUnits,
    long ReservedMinorUnits,
    long AvailableMinorUnits);
