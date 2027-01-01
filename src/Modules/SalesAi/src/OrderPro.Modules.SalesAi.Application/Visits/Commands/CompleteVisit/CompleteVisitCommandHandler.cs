using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Visits.Commands.CompleteVisit;

internal sealed class CompleteVisitCommandHandler(IVisitSlotCommandRepository visits, IUnitOfWork unitOfWork)
    : ICommandHandler<CompleteVisitCommand>
{
    public async Task<Result> Handle(CompleteVisitCommand request, CancellationToken cancellationToken)
    {
        VisitSlot? visit = await visits.GetByIdAsync(request.Id, cancellationToken);
        if (visit is null)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

        if (request.VisitorUserId is Guid visitorUserId && visit.VisitorUserId != visitorUserId
            || request.CustomerId is Guid customerId && visit.CustomerId != customerId
            || request.StoreId is Guid storeId && visit.StoreId != storeId)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

        Result changed = visit.Complete();
        if (changed.IsFailure)
        {
            return changed;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
