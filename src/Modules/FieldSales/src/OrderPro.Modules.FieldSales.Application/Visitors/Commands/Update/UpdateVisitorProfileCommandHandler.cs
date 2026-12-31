using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Concurrency;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesLines;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetVisitorProfile;
using OrderPro.Modules.FieldSales.Domain.Visitors;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Commands.UpdateVisitor;

internal sealed class UpdateVisitorProfileCommandHandler(
    IVisitorProfileCommandRepository visitorProfiles,
    ISalesLineCommandRepository salesLines,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateVisitorProfileCommand, VisitorProfileResponse>
{
    public async Task<Result<VisitorProfileResponse>> Handle(
        UpdateVisitorProfileCommand request,
        CancellationToken cancellationToken)
    {
        Result<byte[]> version = RowVersionParser.Parse(request.RowVersion);
        if (version.IsFailure)
        {
            return Result.Failure<VisitorProfileResponse>(version.Error);
        }

        VisitorProfile? profile = await visitorProfiles.GetByIdAsync(request.VisitorId, cancellationToken);
        if (profile is null)
        {
            return Result.Failure<VisitorProfileResponse>(VisitorErrors.NotFound(request.VisitorId));
        }

        if (request.SupervisorId.HasValue
            && !await visitorProfiles.ExistsAsync(request.SupervisorId.Value, cancellationToken))
        {
            return Result.Failure<VisitorProfileResponse>(VisitorErrors.NotFound(request.SupervisorId.Value));
        }

        if (request.SalesLineId.HasValue && !await salesLines.ExistsAsync(request.SalesLineId.Value, cancellationToken))
        {
            return Result.Failure<VisitorProfileResponse>(SalesLineErrors.NotFound(request.SalesLineId.Value));
        }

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

        if (await visitorProfiles.IsUserTakenAsync(profile.UserId, profile.Id, cancellationToken))
        {
            return Result.Failure<VisitorProfileResponse>(VisitorErrors.UserAlreadyExists);
        }

        if (await visitorProfiles.IsCodeTakenAsync(profile.Code, profile.Id, cancellationToken))
        {
            return Result.Failure<VisitorProfileResponse>(VisitorErrors.CodeAlreadyExists);
        }

        visitorProfiles.SetOriginalRowVersion(profile, version.Value);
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
