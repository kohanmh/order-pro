using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Offers.Commands.DeleteOffer;

internal sealed class DeleteOfferCommandHandler(ISalesAiRepository store, IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteOfferCommand>
{
    public async Task<Result> Handle(DeleteOfferCommand request, CancellationToken cancellationToken)
    {
        PersonalizedOffer? offer = await store.GetOfferAsync(request.Id, cancellationToken);
        if (offer is null)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

        store.RemoveOffer(offer);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
