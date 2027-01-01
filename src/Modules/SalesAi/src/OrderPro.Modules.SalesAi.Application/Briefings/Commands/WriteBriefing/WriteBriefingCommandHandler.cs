using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Briefings.Commands.WriteBriefing;

internal sealed class WriteBriefingCommandHandler(IDailySalesBriefingCommandRepository briefings, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<WriteBriefingCommand, Guid>
{
    public async Task<Result<Guid>> Handle(WriteBriefingCommand request, CancellationToken cancellationToken)
    {
        DailySalesBriefingDetails? details = ToDetails(request.Details);
        DailySalesBriefing? existing = await briefings.GetForVisitorAsync(request.VisitorUserId, request.BriefingDate, cancellationToken);
        if (existing is not null)
        {
            existing.Replace(request.Body, clock.UtcNow, details);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return existing.Id;
        }

        Result<DailySalesBriefing> created = DailySalesBriefing.Write(
            request.VisitorUserId,
            request.BriefingDate,
            request.Body,
            clock.UtcNow,
            details);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        briefings.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }

    private static DailySalesBriefingDetails? ToDetails(WriteBriefingDetails? details) =>
        details is null
            ? null
            : new DailySalesBriefingDetails
            {
                CreatedBy = details.CreatedBy,
                Title = details.Title,
                Notes = details.Notes,
                RevenueTarget = details.RevenueTarget,
                MaxDiscountPercent = details.MaxDiscountPercent,
                PushBrandsJson = details.PushBrandsJson,
                PushProductIdsJson = details.PushProductIdsJson,
                MandatoryProductIdsJson = details.MandatoryProductIdsJson,
                PromoOfWeek = details.PromoOfWeek,
                PriorityCustomerIdsJson = details.PriorityCustomerIdsJson,
                PriorityStoreIdsJson = details.PriorityStoreIdsJson,
                IsPublished = details.IsPublished
            };
}
