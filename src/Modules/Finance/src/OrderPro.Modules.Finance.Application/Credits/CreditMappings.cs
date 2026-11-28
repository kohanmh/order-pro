
using OrderPro.Modules.Finance.Domain.CreditAccounts;
using OrderPro.Modules.Finance.Domain.CreditReservations;
namespace OrderPro.Modules.Finance.Application.Credits;

public sealed record CreditOperationResponse(
    Guid AccountId,
    Guid CustomerId,
    Guid? ReservationId,
    string Operation,
    long LimitMinorUnits,
    long CommittedMinorUnits,
    long ReservedMinorUnits,
    long AvailableMinorUnits,
    bool Replayed);

public sealed record CreditAccountResponse(
    Guid Id,
    Guid CustomerId,
    long LimitMinorUnits,
    long CommittedMinorUnits,
    long ReservedMinorUnits,
    long AvailableMinorUnits);

public sealed record CreditReservationResponse(
    Guid Id,
    Guid AccountId,
    Guid OrderId,
    long AmountMinorUnits,
    string Status);

public sealed record CreditLedgerResponse(
    Guid Id,
    Guid CustomerId,
    Guid? ReservationId,
    Guid? OrderId,
    string Operation,
    long AmountMinorUnits,
    DateTime OccurredAtUtc);

internal static class CreditMappings
{
    public static CreditOperationResponse Operation(
        CreditAccount account,
        CreditReservation? reservation,
        CreditOperationType operation,
        bool replayed) =>
        new(
            account.Id,
            account.CustomerId,
            reservation?.Id,
            operation.ToString(),
            account.LimitMinorUnits,
            account.CommittedMinorUnits,
            account.ReservedMinorUnits,
            account.AvailableMinorUnits,
            replayed);

    public static CreditAccountResponse Account(CreditAccount account) =>
        new(
            account.Id,
            account.CustomerId,
            account.LimitMinorUnits,
            account.CommittedMinorUnits,
            account.ReservedMinorUnits,
            account.AvailableMinorUnits);
}
