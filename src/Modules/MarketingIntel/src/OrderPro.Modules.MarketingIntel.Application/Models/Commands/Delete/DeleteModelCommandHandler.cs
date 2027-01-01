using OrderPro.Modules.MarketingIntel.Domain.Models;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Models.Commands.Delete;

internal sealed class DeleteModelCommandHandler(IModelRegistryCommandRepository modelRegistryCommands, IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteModelCommand>
{
    public async Task<Result> Handle(DeleteModelCommand request, CancellationToken cancellationToken)
    {
        ModelRegistry? model = await modelRegistryCommands.GetByIdAsync(request.Id, cancellationToken);
        if (model is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        modelRegistryCommands.Delete(model);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
