using OrderPro.Modules.MarketingIntel.Domain.Scores;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Scores.Commands.RecordCustomerScore;

internal sealed class RecordCustomerScoreCommandHandler(
    ICustomerScoreCommandRepository customerScoreCommands,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<RecordCustomerScoreCommand, Guid>
{
    public async Task<Result<Guid>> Handle(RecordCustomerScoreCommand request, CancellationToken cancellationToken)
    {
        DateTime now = clock.UtcNow;
        CustomerScore? existing = await customerScoreCommands.GetScoreAsync(request.UserId, request.ScoreName.Trim(), cancellationToken);
        if (existing is not null)
        {
            existing.Replace(request.Value, now, request.CustomerId);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return existing.Id;
        }

        Result<CustomerScore> created = CustomerScore.Record(
            request.UserId,
            request.ScoreName,
            request.Value,
            now,
            request.CustomerId);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        customerScoreCommands.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}
