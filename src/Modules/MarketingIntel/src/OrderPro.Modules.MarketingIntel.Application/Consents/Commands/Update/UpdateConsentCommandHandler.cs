using OrderPro.Modules.MarketingIntel.Domain.Consents;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Consents.Commands.Update;

internal sealed class UpdateConsentCommandHandler(
    IConsentRecordCommandRepository consentRecordCommands,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<UpdateConsentCommand>
{
    public async Task<Result> Handle(UpdateConsentCommand request, CancellationToken cancellationToken)
    {
        ConsentRecord? consent = await consentRecordCommands.GetByIdAsync(request.Id, cancellationToken);
        if (consent is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        ConsentRecord? duplicate = await consentRecordCommands.LatestConsentAsync(
            request.UserId,
            request.Destination ?? string.Empty,
            request.Channel,
            request.Purpose,
            cancellationToken);
        if (duplicate is not null && duplicate.Id != request.Id)
        {
            return Result.Failure(MarketingIntelErrors.Conflict);
        }

        Result updated = consent.Update(
            request.UserId,
            request.CustomerId,
            request.Destination,
            request.Channel,
            request.Decision,
            request.Purpose,
            request.Source,
            request.Notes,
            clock.UtcNow);
        if (updated.IsFailure)
        {
            return updated;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
