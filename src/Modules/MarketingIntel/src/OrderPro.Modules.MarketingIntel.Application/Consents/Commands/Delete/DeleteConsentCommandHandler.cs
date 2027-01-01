using OrderPro.Modules.MarketingIntel.Domain.Consents;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Consents.Commands.Delete;

internal sealed class DeleteConsentCommandHandler(IConsentRecordCommandRepository consentRecordCommands, IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteConsentCommand>
{
    public async Task<Result> Handle(DeleteConsentCommand request, CancellationToken cancellationToken)
    {
        ConsentRecord? consent = await consentRecordCommands.GetByIdAsync(request.Id, cancellationToken);
        if (consent is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        consentRecordCommands.Delete(consent);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
