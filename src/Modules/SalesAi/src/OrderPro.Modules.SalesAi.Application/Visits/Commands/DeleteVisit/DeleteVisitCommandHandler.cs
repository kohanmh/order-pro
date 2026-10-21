using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Domain;
using OrderPro.Modules.SalesAi.Domain.Visits;

namespace OrderPro.Modules.SalesAi.Application.Visits.Commands.DeleteVisit;

internal sealed class DeleteVisitCommandHandler(ISalesAiRepository store, IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteVisitCommand>
{
    public async Task<Result> Handle(DeleteVisitCommand request, CancellationToken cancellationToken)
    {
        VisitSlot? visit = await store.GetVisitAsync(request.Id, cancellationToken);
        if (visit is null)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

        store.RemoveVisit(visit);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
