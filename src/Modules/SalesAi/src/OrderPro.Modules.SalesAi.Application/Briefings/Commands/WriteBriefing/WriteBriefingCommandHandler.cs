using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Briefings.Commands.WriteBriefing;

internal sealed class WriteBriefingCommandHandler(ISalesAiRepository store, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<WriteBriefingCommand, Guid>
{
    public async Task<Result<Guid>> Handle(WriteBriefingCommand request, CancellationToken cancellationToken)
    {
        DailySalesBriefing? existing = await store.GetBriefingAsync(request.VisitorUserId, request.BriefingDate, cancellationToken);
        if (existing is not null)
        {
            existing.Replace(request.Body);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return existing.Id;
        }

        Result<DailySalesBriefing> created = DailySalesBriefing.Write(request.VisitorUserId, request.BriefingDate, request.Body, clock.UtcNow);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        store.AddBriefing(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}
