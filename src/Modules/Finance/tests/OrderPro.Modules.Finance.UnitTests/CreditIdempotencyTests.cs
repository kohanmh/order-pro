using OrderPro.Modules.Finance.Domain.CreditAccounts;
using OrderPro.Modules.Finance.Domain.CreditLedgers;
using OrderPro.Modules.Finance.Domain.CreditReservations;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Credits;
using OrderPro.Modules.Finance.Application.Credits.Commands.ReserveCredit;

namespace OrderPro.Modules.Finance.UnitTests;

public sealed class CreditIdempotencyTests
{
    [Fact]
    public async Task ExactReserveReplayReturnsOriginalReservationWithoutWriting()
    {
        var customerId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        CreditAccount account = FinanceFactory.Credit(customerId, 1_000);
        FinanceFactory.Ok(account.Reserve(200));
        CreditReservation reservation = FinanceFactory.Value(CreditReservation.Create(account.Id, orderId, 200));
        CreditLedger ledger = FinanceFactory.Value(CreditLedger.Record(
            customerId,
            reservation.Id,
            orderId,
            CreditOperationType.Reserved,
            200,
            "order:1:reserve",
            DateTime.UtcNow,
            null));
        var repository = MemoryCredits.With(account, reservation, ledger);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new ReserveCreditCommandHandler(repository, repository, repository, new FakeClock(), unitOfWork);

        Result<CreditOperationResponse> result = await handler.Handle(
            new ReserveCreditCommand(customerId, orderId, 200, " order:1:reserve "),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.Replayed);
        Assert.Equal(reservation.Id, result.Value.ReservationId);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task ReusingKeyForDifferentAmountIsRejected()
    {
        var customerId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        CreditAccount account = FinanceFactory.Credit(customerId, 1_000);
        FinanceFactory.Ok(account.Reserve(200));
        CreditReservation reservation = FinanceFactory.Value(CreditReservation.Create(account.Id, orderId, 200));
        CreditLedger ledger = FinanceFactory.Value(CreditLedger.Record(
            customerId,
            reservation.Id,
            orderId,
            CreditOperationType.Reserved,
            200,
            "same-key",
            DateTime.UtcNow,
            null));
        var repository = MemoryCredits.With(account, reservation, ledger);
        var handler = new ReserveCreditCommandHandler(
            repository,
            repository,
            repository,
            new FakeClock(),
            new FakeUnitOfWork());

        Result<CreditOperationResponse> result = await handler.Handle(
            new ReserveCreditCommand(customerId, orderId, 201, "same-key"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal(CreditErrors.IdempotencyConflict.Code, result.Error.Code);
    }
}
