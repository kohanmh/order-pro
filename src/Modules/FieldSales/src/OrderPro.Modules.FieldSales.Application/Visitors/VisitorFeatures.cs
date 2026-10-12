using System.Data.Common;
using Dapper;
using FluentValidation;
using MediatR;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Concurrency;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesLines;
using OrderPro.Modules.FieldSales.Domain.Visitors;

namespace OrderPro.Modules.FieldSales.Application.Visitors;

public sealed record VisitorProfileResponse(
    Guid Id,
    Guid UserId,
    string Code,
    Guid? SupervisorId,
    Guid? SalesLineId,
    Guid? VendorBranchId,
    bool IsActive,
    DateTime CreatedAtUtc,
    string RowVersion);

public sealed record VisitorMeResponse(
    Guid Id,
    string Code,
    Guid? SupervisorId,
    Guid? SalesLineId,
    Guid? VendorBranchId);

public sealed record VisitorAccessScopeResponse(
    bool IsFieldVisitor,
    bool IsCustomerMember,
    bool CanViewWallet,
    bool CanViewAllFinancials,
    bool CanViewAllOrders,
    IReadOnlyCollection<Guid> CustomerIds,
    IReadOnlyCollection<Guid> StoreIds);

public sealed record SalesLineScopeResponse(
    bool Restricted,
    Guid? SalesLineId,
    IReadOnlyCollection<Guid> ProductIds);

/// <summary>
/// Visitor catalog must call GET fieldsales/sales-line-scope and filter products client-side.
/// Empty ProductIds means unrestricted (Python parity). Use validate to check a candidate set.
/// </summary>
public sealed record ValidateSalesLineScopeResponse(
    bool Restricted,
    Guid? SalesLineId,
    IReadOnlyList<Guid> Allowed,
    IReadOnlyList<Guid> Denied);

public sealed record EffectiveVendorBranchResponse(Guid? VendorBranchId);

internal static class VisitorProfileMapper
{
    internal static VisitorProfileResponse Map(VisitorProfile profile) =>
        new(
            profile.Id,
            profile.UserId,
            profile.Code,
            profile.SupervisorId,
            profile.SalesLineId,
            profile.VendorBranchId,
            profile.IsActive,
            profile.CreatedAtUtc,
            Convert.ToBase64String(profile.RowVersion ?? []));

    internal static VisitorProfileResponse Map(VisitorRow row) =>
        new(
            row.Id,
            row.UserId,
            row.Code,
            row.SupervisorId,
            row.SalesLineId,
            row.VendorBranchId,
            row.IsActive,
            row.CreatedAtUtc,
            Convert.ToBase64String(row.RowVersion ?? []));

    internal sealed record VisitorRow(
        Guid Id,
        Guid UserId,
        string Code,
        Guid? SupervisorId,
        Guid? SalesLineId,
        Guid? VendorBranchId,
        bool IsActive,
        DateTime CreatedAtUtc,
        byte[] RowVersion);

    internal sealed record GrantRow(
        Guid CustomerId,
        Guid StoreId,
        bool ScheduleIsActive,
        bool RouteIsActive,
        bool MembershipIsActive,
        bool StoreIsActive);
}

public sealed record GetVisitorProfileQuery(Guid SubjectId) : IQuery<VisitorMeResponse>;

internal sealed class GetVisitorProfileQueryHandler(IVisitorProfileRepository visitorProfiles)
    : IQueryHandler<GetVisitorProfileQuery, VisitorMeResponse>
{
    public async Task<Result<VisitorMeResponse>> Handle(
        GetVisitorProfileQuery request,
        CancellationToken cancellationToken)
    {
        Result<VisitorProfile> visitor = await VisitorLookup.GetActiveAsync(
            visitorProfiles,
            request.SubjectId,
            cancellationToken);
        if (visitor.IsFailure)
        {
            return Result.Failure<VisitorMeResponse>(visitor.Error);
        }

        VisitorProfile profile = visitor.Value;
        return new VisitorMeResponse(
            profile.Id,
            profile.Code,
            profile.SupervisorId,
            profile.SalesLineId,
            profile.VendorBranchId);
    }
}

public sealed record GetVisitorAccessScopeQuery(Guid SubjectId) : IQuery<VisitorAccessScopeResponse>;

internal sealed class GetVisitorAccessScopeQueryHandler(
    IVisitorProfileRepository visitorProfiles,
    IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetVisitorAccessScopeQuery, VisitorAccessScopeResponse>
{
    public async Task<Result<VisitorAccessScopeResponse>> Handle(
        GetVisitorAccessScopeQuery request,
        CancellationToken cancellationToken)
    {
        VisitorProfile? profile = await visitorProfiles.GetBySubjectAsync(request.SubjectId, cancellationToken);
        if (profile is null || !profile.IsActive)
        {
            return Empty();
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT stop.CustomerId, stop.StoreId, schedule.IsActive AS ScheduleIsActive,
                   route.IsActive AS RouteIsActive, stop.IsActive AS MembershipIsActive, stop.StoreIsActive
            FROM [fieldsales].RouteSchedules AS schedule
            INNER JOIN [fieldsales].SalesRoutes AS route ON route.Id = schedule.RouteId
            INNER JOIN [fieldsales].RouteStores AS stop ON stop.RouteId = schedule.RouteId
            WHERE schedule.VisitorId = @VisitorId;
            """;

        List<VisitorProfileMapper.GrantRow> rows = (await connection.QueryAsync<VisitorProfileMapper.GrantRow>(
            sql,
            new { VisitorId = profile.Id })).AsList();

        VisitorRouteAccessScope scope = VisitorRouteAccessPolicy.Resolve(
            true,
            rows.Select(row => new VisitorRouteGrant(
                row.CustomerId,
                row.StoreId,
                row.ScheduleIsActive,
                row.RouteIsActive,
                row.MembershipIsActive,
                row.StoreIsActive)));

        return new VisitorAccessScopeResponse(
            scope.IsFieldVisitor,
            scope.IsCustomerMember,
            scope.CanViewWallet,
            scope.CanViewAllFinancials,
            scope.CanViewAllOrders,
            scope.CustomerIds.ToArray(),
            scope.StoreIds.ToArray());
    }

    private static VisitorAccessScopeResponse Empty() =>
        new(false, false, false, false, false, [], []);
}

public sealed record GetSalesLineScopeQuery(Guid SubjectId) : IQuery<SalesLineScopeResponse>;

internal sealed class GetSalesLineScopeQueryHandler(
    IVisitorProfileRepository visitorProfiles,
    ISalesLineRepository salesLines,
    IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetSalesLineScopeQuery, SalesLineScopeResponse>
{
    public async Task<Result<SalesLineScopeResponse>> Handle(
        GetSalesLineScopeQuery request,
        CancellationToken cancellationToken)
    {
        VisitorProfile? profile = await visitorProfiles.GetBySubjectAsync(request.SubjectId, cancellationToken);
        if (profile is null || !profile.IsActive || !profile.SalesLineId.HasValue)
        {
            return new SalesLineScopeResponse(false, null, []);
        }

        SalesLine? line = await salesLines.GetAsync(profile.SalesLineId.Value, cancellationToken);
        Guid? resolved = SalesLineAccessPolicy.ResolveLineId(true, true, profile.SalesLineId, line?.IsActive == true);
        if (!resolved.HasValue)
        {
            return new SalesLineScopeResponse(false, null, []);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT DISTINCT p.ProductId
            FROM [fieldsales].SalesLineProducts AS p
            WHERE p.SalesLineId = @SalesLineId;
            """;

        Guid[] products = (await connection.QueryAsync<Guid>(sql, new { SalesLineId = resolved.Value })).ToArray();
        return products.Length == 0
            ? new SalesLineScopeResponse(false, null, [])
            : new SalesLineScopeResponse(true, resolved, products);
    }
}

public sealed record ValidateSalesLineScopeQuery(Guid SubjectId, IReadOnlyList<Guid> ProductIds)
    : IQuery<ValidateSalesLineScopeResponse>;

internal sealed class ValidateSalesLineScopeQueryHandler(ISender sender)
    : IQueryHandler<ValidateSalesLineScopeQuery, ValidateSalesLineScopeResponse>
{
    public async Task<Result<ValidateSalesLineScopeResponse>> Handle(
        ValidateSalesLineScopeQuery request,
        CancellationToken cancellationToken)
    {
        Result<SalesLineScopeResponse> scope =
            await sender.Send(new GetSalesLineScopeQuery(request.SubjectId), cancellationToken);
        if (scope.IsFailure)
        {
            return Result.Failure<ValidateSalesLineScopeResponse>(scope.Error);
        }

        Guid[] candidates = (request.ProductIds ?? [])
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToArray();

        if (!scope.Value.Restricted)
        {
            return new ValidateSalesLineScopeResponse(false, scope.Value.SalesLineId, candidates, []);
        }

        var allowedSet = scope.Value.ProductIds.ToHashSet();
        Guid[] allowed = candidates.Where(allowedSet.Contains).ToArray();
        Guid[] denied = candidates.Where(id => !allowedSet.Contains(id)).ToArray();
        return new ValidateSalesLineScopeResponse(true, scope.Value.SalesLineId, allowed, denied);
    }
}

public sealed record GetEffectiveVendorBranchQuery(Guid SubjectId) : IQuery<EffectiveVendorBranchResponse>;

internal sealed class GetEffectiveVendorBranchQueryHandler(
    IVisitorProfileRepository visitorProfiles,
    ISalesLineRepository salesLines)
    : IQueryHandler<GetEffectiveVendorBranchQuery, EffectiveVendorBranchResponse>
{
    public async Task<Result<EffectiveVendorBranchResponse>> Handle(
        GetEffectiveVendorBranchQuery request,
        CancellationToken cancellationToken)
    {
        VisitorProfile? profile = await visitorProfiles.GetBySubjectAsync(request.SubjectId, cancellationToken);
        if (profile is null || !profile.IsActive)
        {
            return new EffectiveVendorBranchResponse(null);
        }

        Guid? lineBranch = null;
        if (profile.SalesLineId is Guid salesLineId)
        {
            SalesLine? line = await salesLines.GetAsync(salesLineId, cancellationToken);
            if (line is { IsActive: true })
            {
                lineBranch = line.VendorBranchId;
            }
        }

        return new EffectiveVendorBranchResponse(lineBranch ?? profile.VendorBranchId);
    }
}

public sealed record GetVisitorProfilesQuery() : IQuery<IReadOnlyList<VisitorProfileResponse>>;

internal sealed class GetVisitorProfilesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetVisitorProfilesQuery, IReadOnlyList<VisitorProfileResponse>>
{
    public async Task<Result<IReadOnlyList<VisitorProfileResponse>>> Handle(
        GetVisitorProfilesQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT p.Id, p.UserId, p.Code, p.SupervisorId, p.SalesLineId, p.VendorBranchId,
                   p.IsActive, p.CreatedAtUtc, p.RowVersion
            FROM [fieldsales].VisitorProfiles AS p
            ORDER BY p.Code;
            """;

        List<VisitorProfileMapper.VisitorRow> rows =
            (await connection.QueryAsync<VisitorProfileMapper.VisitorRow>(sql)).AsList();
        return rows.Select(row => VisitorProfileMapper.Map(row)).ToList();
    }
}

public sealed record CreateVisitorProfileCommand(
    Guid UserId,
    string Code,
    Guid? SupervisorId,
    Guid? SalesLineId,
    Guid? VendorBranchId,
    bool IsActive) : ICommand<VisitorProfileResponse>;

internal sealed class CreateVisitorProfileCommandValidator : AbstractValidator<CreateVisitorProfileCommand>
{
    public CreateVisitorProfileCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
    }
}

internal sealed class CreateVisitorProfileCommandHandler(
    IVisitorProfileRepository visitorProfiles,
    ISalesLineRepository salesLines,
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
            clock.UtcNow);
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
            request.IsActive);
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

        visitorProfiles.Insert(profile);
        Result save = await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            VisitorErrors.CodeAlreadyExists,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<VisitorProfileResponse>(save.Error)
            : VisitorProfileMapper.Map(profile);
    }
}

public sealed record UpdateVisitorProfileCommand(
    Guid VisitorId,
    Guid UserId,
    string Code,
    Guid? SupervisorId,
    Guid? SalesLineId,
    Guid? VendorBranchId,
    bool IsActive,
    string RowVersion) : ICommand<VisitorProfileResponse>;

internal sealed class UpdateVisitorProfileCommandValidator : AbstractValidator<UpdateVisitorProfileCommand>
{
    public UpdateVisitorProfileCommandValidator()
    {
        RuleFor(x => x.VisitorId).NotEmpty();
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}

internal sealed class UpdateVisitorProfileCommandHandler(
    IVisitorProfileRepository visitorProfiles,
    ISalesLineRepository salesLines,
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

        VisitorProfile? profile = await visitorProfiles.GetAsync(request.VisitorId, cancellationToken);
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
            request.IsActive);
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
            : VisitorProfileMapper.Map(profile);
    }
}
