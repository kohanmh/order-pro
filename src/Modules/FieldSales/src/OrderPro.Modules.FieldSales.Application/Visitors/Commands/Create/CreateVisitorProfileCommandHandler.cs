using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesLines;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetVisitorProfile;
using OrderPro.Modules.FieldSales.Domain.Visitors;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Commands.Create;

internal sealed class CreateVisitorProfileCommandHandler(
    IVisitorProfileCommandRepository visitorProfiles,
    ISalesLineCommandRepository salesLines,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateVisitorProfileCommand, VisitorProfileResponse>
{
    public async Task<Result<VisitorProfileResponse>> Handle(
        CreateVisitorProfileCommand request,
        CancellationToken cancellationToken)
    {
        if (request.SupervisorId.HasValue
            && !await visitorProfiles.ExistsAsync(request.SupervisorId.Value, cancellationToken))
        {
            return Result.Failure<VisitorProfileResponse>(VisitorErrors.NotFound(request.SupervisorId.Value));
        }

        if (request.SalesLineId.HasValue && !await salesLines.ExistsAsync(request.SalesLineId.Value, cancellationToken))
        {
            return Result.Failure<VisitorProfileResponse>(SalesLineErrors.NotFound(request.SalesLineId.Value));
        }

        Result<VisitorProfile> create = VisitorProfile.Create(
            request.UserId,
            request.Code,
            request.SupervisorId,
            request.SalesLineId,
            request.VendorBranchId,
            clock.UtcNow,
            request.OutSourceId);
        if (create.IsFailure)
        {
            return Result.Failure<VisitorProfileResponse>(create.Error);
        }

        VisitorProfile profile = create.Value;
        Result configured = profile.Configure(
            request.UserId,
            request.Code,
            request.SupervisorId,
            request.SalesLineId,
            request.VendorBranchId,
            request.IsActive,
            request.OutSourceId);
        if (configured.IsFailure)
        {
            return Result.Failure<VisitorProfileResponse>(configured.Error);
        }

        if (await visitorProfiles.IsUserTakenAsync(profile.UserId, null, cancellationToken))
        {
            return Result.Failure<VisitorProfileResponse>(VisitorErrors.UserAlreadyExists);
        }

        if (await visitorProfiles.IsCodeTakenAsync(profile.Code, null, cancellationToken))
        {
            return Result.Failure<VisitorProfileResponse>(VisitorErrors.CodeAlreadyExists);
        }

        visitorProfiles.Add(profile);
        Result save = await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            VisitorErrors.CodeAlreadyExists,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<VisitorProfileResponse>(save.Error)
            : Map(profile);
    }

    private static VisitorProfileResponse Map(VisitorProfile profile) =>
        new(
            profile.Id,
            profile.UserId,
            profile.Code,
            profile.SupervisorId,
            profile.SalesLineId,
            profile.VendorBranchId,
            profile.OutSourceId,
            profile.IsActive,
            profile.CreatedAtUtc,
            Convert.ToBase64String(profile.RowVersion ?? []));
}
