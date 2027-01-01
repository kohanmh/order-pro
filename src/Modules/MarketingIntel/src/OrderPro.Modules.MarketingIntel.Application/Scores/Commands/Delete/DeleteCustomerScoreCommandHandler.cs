using OrderPro.Modules.MarketingIntel.Domain.Scores;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Scores.Commands.Delete;

internal sealed class DeleteCustomerScoreCommandHandler(ICustomerScoreCommandRepository customerScoreCommands, IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteCustomerScoreCommand>
{
    public async Task<Result> Handle(DeleteCustomerScoreCommand request, CancellationToken cancellationToken)
    {
        CustomerScore? score = await customerScoreCommands.GetByIdAsync(request.Id, cancellationToken);
        if (score is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        customerScoreCommands.Delete(score);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
