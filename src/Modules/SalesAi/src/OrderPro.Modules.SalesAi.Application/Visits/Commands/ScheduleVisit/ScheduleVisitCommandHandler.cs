using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Visits.Commands.ScheduleVisit;

internal sealed class ScheduleVisitCommandHandler(ISalesAiRepository store, IUnitOfWork unitOfWork)
    : ICommandHandler<ScheduleVisitCommand, Guid>
{
    public async Task<Result<Guid>> Handle(ScheduleVisitCommand request, CancellationToken cancellationToken)
    {
        Result<VisitSlot> created = VisitSlot.Schedule(request.VisitorUserId, request.CustomerId, request.StartsAtUtc, request.EndsAtUtc);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        store.AddVisit(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}
