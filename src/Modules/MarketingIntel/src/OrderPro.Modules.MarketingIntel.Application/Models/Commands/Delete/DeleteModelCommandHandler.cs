using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Models.Commands.Delete;

internal sealed class DeleteModelCommandHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteModelCommand>
{
    public async Task<Result> Handle(DeleteModelCommand request, CancellationToken cancellationToken)
    {
        ModelRegistry? model = await store.GetModelAsync(request.Id, cancellationToken);
        if (model is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        store.RemoveModel(model);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
