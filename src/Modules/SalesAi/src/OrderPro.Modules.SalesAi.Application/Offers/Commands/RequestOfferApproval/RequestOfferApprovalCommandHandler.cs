using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Offers.Commands.RequestOfferApproval;

internal sealed class RequestOfferApprovalCommandHandler(IPersonalizedOfferCommandRepository offers, IUnitOfWork unitOfWork)
    : ICommandHandler<RequestOfferApprovalCommand>
{
    public async Task<Result> Handle(RequestOfferApprovalCommand request, CancellationToken cancellationToken)
    {
        PersonalizedOffer? offer = await offers.GetByIdAsync(request.Id, cancellationToken);
        if (offer is null)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

        Result changed = offer.RequestManagerApproval();
        if (changed.IsFailure)
        {
            return changed;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
