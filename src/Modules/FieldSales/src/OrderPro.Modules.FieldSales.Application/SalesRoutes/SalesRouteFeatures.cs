using System.Data.Common;
using Dapper;
using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Concurrency;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesLines;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Verification;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Domain.Visitors;

namespace OrderPro.Modules.FieldSales.Application.SalesRoutes;

public sealed record FieldSalesResourceResponse(Guid Id, bool IsReplay);

public sealed record VisitorSalesRouteResponse(Guid Id, string Name, string Code);

public sealed record SalesRouteResponse(
    Guid Id,
    string Name,
    string Code,
    bool IsActive,
    Guid? CityId,
    Guid? SalesLineId,
    Guid? VerificationPolicyId,
    DateTime CreatedAtUtc,
    string RowVersion);

internal static class SalesRouteMapper
{
    internal static SalesRouteResponse Map(SalesRoute route) =>
        new(
            route.Id,
            route.Name,
            route.Code,
            route.IsActive,
            route.CityId,
            route.SalesLineId,
            route.VerificationPolicyId,
            route.CreatedAtUtc,
            Convert.ToBase64String(route.RowVersion ?? []));

    internal static SalesRouteResponse Map(SalesRouteRow row) =>
        new(
            row.Id,
            row.Name,
            row.Code,
            row.IsActive,
            row.CityId,
            row.SalesLineId,
            row.VerificationPolicyId,
            row.CreatedAtUtc,
            Convert.ToBase64String(row.RowVersion ?? []));

    internal sealed record SalesRouteRow(
        Guid Id,
        string Name,
        string Code,
        bool IsActive,
        Guid? CityId,
        Guid? SalesLineId,
        Guid? VerificationPolicyId,
        DateTime CreatedAtUtc,
        byte[] RowVersion);
}

public sealed record GetVisitorSalesRoutesQuery(Guid SubjectId) : IQuery<IReadOnlyList<VisitorSalesRouteResponse>>;

internal sealed class GetVisitorSalesRoutesQueryHandler(
    IVisitorProfileRepository visitorProfiles,
    IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetVisitorSalesRoutesQuery, IReadOnlyList<VisitorSalesRouteResponse>>
{
    public async Task<Result<IReadOnlyList<VisitorSalesRouteResponse>>> Handle(
        GetVisitorSalesRoutesQuery request,
        CancellationToken cancellationToken)
    {
        Result<VisitorProfile> visitor = await VisitorLookup.GetActiveAsync(
            visitorProfiles,
            request.SubjectId,
            cancellationToken);
        if (visitor.IsFailure)
        {
            return Result.Failure<IReadOnlyList<VisitorSalesRouteResponse>>(visitor.Error);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT DISTINCT r.Id, r.Name, r.Code
            FROM [fieldsales].SalesRoutes AS r
            INNER JOIN [fieldsales].RouteVisits AS v ON v.RouteId = r.Id
            WHERE v.VisitorId = @VisitorId AND r.IsActive = 1
            ORDER BY r.Code;
            """;

        List<VisitorSalesRouteResponse> rows = (await connection.QueryAsync<VisitorSalesRouteResponse>(
            sql,
            new { VisitorId = visitor.Value.Id })).AsList();
        return rows;
    }
}

public sealed record GetSalesRoutesQuery() : IQuery<IReadOnlyList<SalesRouteResponse>>;

internal sealed class GetSalesRoutesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetSalesRoutesQuery, IReadOnlyList<SalesRouteResponse>>
{
    public async Task<Result<IReadOnlyList<SalesRouteResponse>>> Handle(
        GetSalesRoutesQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT r.Id, r.Name, r.Code, r.IsActive, r.CityId, r.SalesLineId, r.VerificationPolicyId,
                   r.CreatedAtUtc, r.RowVersion
            FROM [fieldsales].SalesRoutes AS r
            ORDER BY r.Code;
            """;

        List<SalesRouteMapper.SalesRouteRow> rows =
            (await connection.QueryAsync<SalesRouteMapper.SalesRouteRow>(sql)).AsList();
        return rows.Select(row => SalesRouteMapper.Map(row)).ToList();
    }
}

public sealed record CreateSalesRouteCommand(
    string Name,
    string Code,
    Guid? CityId,
    Guid? SalesLineId,
    Guid? VerificationPolicyId,
    bool IsActive) : ICommand<FieldSalesResourceResponse>;

internal sealed class CreateSalesRouteCommandValidator : AbstractValidator<CreateSalesRouteCommand>
{
    public CreateSalesRouteCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
    }
}

internal sealed class CreateSalesRouteCommandHandler(
    ISalesRouteRepository routes,
    ISalesLineRepository salesLines,
    IVisitVerificationPolicyRepository policies,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateSalesRouteCommand, FieldSalesResourceResponse>
{
    public async Task<Result<FieldSalesResourceResponse>> Handle(
        CreateSalesRouteCommand request,
        CancellationToken cancellationToken)
    {
        if (request.SalesLineId.HasValue && !await salesLines.ExistsAsync(request.SalesLineId.Value, cancellationToken))
        {
            return Result.Failure<FieldSalesResourceResponse>(SalesLineErrors.NotFound(request.SalesLineId.Value));
        }

        if (request.VerificationPolicyId.HasValue
            && !await policies.ExistsAsync(request.VerificationPolicyId.Value, cancellationToken))
        {
            return Result.Failure<FieldSalesResourceResponse>(
                VerificationErrors.NotFound(request.VerificationPolicyId.Value));
        }

        Result<SalesRoute> create = SalesRoute.Create(request.Name, request.Code, clock.UtcNow);
        if (create.IsFailure)
        {
            return Result.Failure<FieldSalesResourceResponse>(create.Error);
        }

        SalesRoute route = create.Value;
        Result configured = route.Configure(
            request.Name,
            request.Code,
            request.CityId,
            request.SalesLineId,
            request.VerificationPolicyId,
            request.IsActive);
        if (configured.IsFailure)
        {
            return Result.Failure<FieldSalesResourceResponse>(configured.Error);
        }

        if (await routes.IsCodeTakenAsync(route.Code, null, cancellationToken))
        {
            return Result.Failure<FieldSalesResourceResponse>(SalesRouteErrors.CodeAlreadyExists);
        }

        routes.Insert(route);
        Result save = await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            SalesRouteErrors.CodeAlreadyExists,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<FieldSalesResourceResponse>(save.Error)
            : new FieldSalesResourceResponse(route.Id, false);
    }
}

public sealed record UpdateSalesRouteCommand(
    Guid RouteId,
    string Name,
    string Code,
    Guid? CityId,
    Guid? SalesLineId,
    Guid? VerificationPolicyId,
    bool IsActive,
    string RowVersion) : ICommand<SalesRouteResponse>;

internal sealed class UpdateSalesRouteCommandValidator : AbstractValidator<UpdateSalesRouteCommand>
{
    public UpdateSalesRouteCommandValidator()
    {
        RuleFor(x => x.RouteId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}

internal sealed class UpdateSalesRouteCommandHandler(
    ISalesRouteRepository routes,
    ISalesLineRepository salesLines,
    IVisitVerificationPolicyRepository policies,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateSalesRouteCommand, SalesRouteResponse>
{
    public async Task<Result<SalesRouteResponse>> Handle(
        UpdateSalesRouteCommand request,
        CancellationToken cancellationToken)
    {
        Result<byte[]> version = RowVersionParser.Parse(request.RowVersion);
        if (version.IsFailure)
        {
            return Result.Failure<SalesRouteResponse>(version.Error);
        }

        SalesRoute? route = await routes.GetAsync(request.RouteId, cancellationToken);
        if (route is null)
        {
            return Result.Failure<SalesRouteResponse>(SalesRouteErrors.NotFound(request.RouteId));
        }

        if (request.SalesLineId.HasValue && !await salesLines.ExistsAsync(request.SalesLineId.Value, cancellationToken))
        {
            return Result.Failure<SalesRouteResponse>(SalesLineErrors.NotFound(request.SalesLineId.Value));
        }

        if (request.VerificationPolicyId.HasValue
            && !await policies.ExistsAsync(request.VerificationPolicyId.Value, cancellationToken))
        {
            return Result.Failure<SalesRouteResponse>(VerificationErrors.NotFound(request.VerificationPolicyId.Value));
        }

        Result configured = route.Configure(
            request.Name,
            request.Code,
            request.CityId,
            request.SalesLineId,
            request.VerificationPolicyId,
            request.IsActive);
        if (configured.IsFailure)
        {
            return Result.Failure<SalesRouteResponse>(configured.Error);
        }

        if (await routes.IsCodeTakenAsync(route.Code, route.Id, cancellationToken))
        {
            return Result.Failure<SalesRouteResponse>(SalesRouteErrors.CodeAlreadyExists);
        }

        routes.SetOriginalRowVersion(route, version.Value);
        Result save = await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            SalesRouteErrors.CodeAlreadyExists,
            cancellationToken);

        return save.IsFailure ? Result.Failure<SalesRouteResponse>(save.Error) : SalesRouteMapper.Map(route);
    }
}

public sealed record AssignRouteVerificationPolicyCommand(Guid RouteId, Guid? VerificationPolicyId)
    : ICommand<SalesRouteResponse>;

internal sealed class AssignRouteVerificationPolicyCommandValidator
    : AbstractValidator<AssignRouteVerificationPolicyCommand>
{
    public AssignRouteVerificationPolicyCommandValidator()
    {
        RuleFor(x => x.RouteId).NotEmpty();
    }
}

internal sealed class AssignRouteVerificationPolicyCommandHandler(
    ISalesRouteRepository routes,
    IVisitVerificationPolicyRepository policies,
    IUnitOfWork unitOfWork) : ICommandHandler<AssignRouteVerificationPolicyCommand, SalesRouteResponse>
{
    public async Task<Result<SalesRouteResponse>> Handle(
        AssignRouteVerificationPolicyCommand request,
        CancellationToken cancellationToken)
    {
        SalesRoute? route = await routes.GetAsync(request.RouteId, cancellationToken);
        if (route is null)
        {
            return Result.Failure<SalesRouteResponse>(SalesRouteErrors.NotFound(request.RouteId));
        }

        if (request.VerificationPolicyId.HasValue
            && !await policies.ExistsAsync(request.VerificationPolicyId.Value, cancellationToken))
        {
            return Result.Failure<SalesRouteResponse>(VerificationErrors.NotFound(request.VerificationPolicyId.Value));
        }

        Result assigned = route.AssignVerificationPolicy(request.VerificationPolicyId);
        if (assigned.IsFailure)
        {
            return Result.Failure<SalesRouteResponse>(assigned.Error);
        }

        Result save = await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            FieldSalesErrors.ConcurrencyConflict,
            cancellationToken);

        return save.IsFailure ? Result.Failure<SalesRouteResponse>(save.Error) : SalesRouteMapper.Map(route);
    }
}
