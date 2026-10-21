using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Consents.Commands;

public sealed record RecordConsentCommand(
    Guid? UserId,
    string? Destination,
    IntelChannel Channel,
    ConsentDecision Decision,
    ConsentPurpose Purpose = ConsentPurpose.Marketing,
    Guid? CustomerId = null,
    string? Source = null,
    string? Notes = null) : ICommand<Guid>;

internal sealed class RecordConsentCommandHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<RecordConsentCommand, Guid>
{
    public async Task<Result<Guid>> Handle(RecordConsentCommand request, CancellationToken cancellationToken)
    {
        if (request.UserId is null && string.IsNullOrWhiteSpace(request.Destination))
        {
            return Result.Failure<Guid>(MarketingIntelErrors.Invalid);
        }

        DateTime now = clock.UtcNow;
        ConsentRecord? existing = await store.LatestConsentAsync(
            request.UserId,
            request.Destination ?? string.Empty,
            request.Channel,
            request.Purpose,
            cancellationToken);
        if (existing is not null)
        {
            existing.ApplyDecision(request.Decision, now);
            if (request.CustomerId is Guid customerId && customerId != Guid.Empty)
            {
                existing.SetCustomer(customerId);
            }

            if (request.Source is not null)
            {
                existing.SetSource(request.Source);
            }

            if (request.Notes is not null)
            {
                existing.SetNotes(request.Notes);
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
            return existing.Id;
        }

        var consent = ConsentRecord.Record(
            request.UserId,
            request.Destination,
            request.Channel,
            request.Decision,
            now,
            request.Purpose,
            request.CustomerId,
            request.Source,
            request.Notes);
        store.AddConsent(consent);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return consent.Id;
    }
}
