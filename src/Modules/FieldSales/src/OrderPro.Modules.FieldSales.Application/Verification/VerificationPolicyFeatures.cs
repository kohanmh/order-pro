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
using OrderPro.Modules.FieldSales.Domain.Verification;

namespace OrderPro.Modules.FieldSales.Application.Verification;

public sealed record VisitVerificationPolicyResponse(
    Guid Id,
    string Name,
    bool IsDefault,
    bool GpsEnabled,
    int GpsMaxDistanceMeters,
    bool NfcEnabled,
    bool QrEnabled,
    string Mode,
    bool AllowSupervisorOverride,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    string RowVersion);

internal static class VerificationPolicyMapper
{
    internal static VisitVerificationPolicyResponse Map(VisitVerificationPolicy policy) =>
        new(
            policy.Id,
            policy.Name,
            policy.IsDefault,
            policy.GpsEnabled,
            policy.GpsMaxDistanceMeters,
            policy.NfcEnabled,
            policy.QrEnabled,
            policy.Mode.ToString(),
            policy.AllowSupervisorOverride,
            policy.CreatedAtUtc,
            policy.UpdatedAtUtc,
            Convert.ToBase64String(policy.RowVersion ?? []));

    internal static VisitVerificationPolicyResponse Map(PolicyRow row) =>
        new(
            row.Id,
            row.Name,
            row.IsDefault,
            row.GpsEnabled,
            row.GpsMaxDistanceMeters,
            row.NfcEnabled,
            row.QrEnabled,
            row.Mode,
            row.AllowSupervisorOverride,
            row.CreatedAtUtc,
            row.UpdatedAtUtc,
            Convert.ToBase64String(row.RowVersion ?? []));

    internal sealed record PolicyRow(
        Guid Id,
        string Name,
        bool IsDefault,
        bool GpsEnabled,
        int GpsMaxDistanceMeters,
        bool NfcEnabled,
        bool QrEnabled,
        string Mode,
        bool AllowSupervisorOverride,
        DateTime CreatedAtUtc,
        DateTime UpdatedAtUtc,
        byte[] RowVersion);
}

public sealed record GetVerificationPoliciesQuery() : IQuery<IReadOnlyList<VisitVerificationPolicyResponse>>;

internal sealed class GetVerificationPoliciesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetVerificationPoliciesQuery, IReadOnlyList<VisitVerificationPolicyResponse>>
{
    public async Task<Result<IReadOnlyList<VisitVerificationPolicyResponse>>> Handle(
        GetVerificationPoliciesQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT p.Id, p.Name, p.IsDefault, p.GpsEnabled, p.GpsMaxDistanceMeters, p.NfcEnabled, p.QrEnabled,
                   p.Mode, p.AllowSupervisorOverride, p.CreatedAtUtc, p.UpdatedAtUtc, p.RowVersion
            FROM [fieldsales].VisitVerificationPolicies AS p
            ORDER BY p.IsDefault DESC, p.Name;
            """;

        List<VerificationPolicyMapper.PolicyRow> rows =
            (await connection.QueryAsync<VerificationPolicyMapper.PolicyRow>(sql)).AsList();
        return rows.Select(row => VerificationPolicyMapper.Map(row)).ToList();
    }
}

public sealed record CreateVerificationPolicyCommand(
    string Name,
    bool GpsEnabled,
    int GpsMaxDistanceMeters,
    bool NfcEnabled,
    bool QrEnabled,
    string Mode,
    bool AllowSupervisorOverride,
    bool IsDefault) : ICommand<VisitVerificationPolicyResponse>;

internal sealed class CreateVerificationPolicyCommandValidator : AbstractValidator<CreateVerificationPolicyCommand>
{
    public CreateVerificationPolicyCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Mode).NotEmpty().MaximumLength(4);
    }
}

internal sealed class CreateVerificationPolicyCommandHandler(
    IVisitVerificationPolicyRepository policies,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateVerificationPolicyCommand, VisitVerificationPolicyResponse>
{
    public async Task<Result<VisitVerificationPolicyResponse>> Handle(
        CreateVerificationPolicyCommand request,
        CancellationToken cancellationToken)
    {
        if (!Enum.TryParse(request.Mode, true, out VerificationMode mode))
        {
            return Result.Failure<VisitVerificationPolicyResponse>(VerificationErrors.InvalidMode);
        }

        if (request.IsDefault && await policies.HasDefaultAsync(null, cancellationToken))
        {
            return Result.Failure<VisitVerificationPolicyResponse>(VerificationErrors.DefaultAlreadyExists);
        }

        Result<VisitVerificationPolicy> create = VisitVerificationPolicy.Create(
            request.Name,
            request.GpsEnabled,
            request.GpsMaxDistanceMeters,
            request.NfcEnabled,
            request.QrEnabled,
            mode,
            request.AllowSupervisorOverride,
            request.IsDefault,
            clock.UtcNow);
        if (create.IsFailure)
        {
            return Result.Failure<VisitVerificationPolicyResponse>(create.Error);
        }

        VisitVerificationPolicy policy = create.Value;
        if (await policies.IsNameTakenAsync(policy.Name, null, cancellationToken))
        {
            return Result.Failure<VisitVerificationPolicyResponse>(VerificationErrors.NameAlreadyExists);
        }

        policies.Insert(policy);
        Result save = await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            VerificationErrors.NameAlreadyExists,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<VisitVerificationPolicyResponse>(save.Error)
            : VerificationPolicyMapper.Map(policy);
    }
}

public sealed record UpdateVerificationPolicyCommand(
    Guid PolicyId,
    string Name,
    bool GpsEnabled,
    int GpsMaxDistanceMeters,
    bool NfcEnabled,
    bool QrEnabled,
    string Mode,
    bool AllowSupervisorOverride,
    bool IsDefault,
    string RowVersion) : ICommand<VisitVerificationPolicyResponse>;

internal sealed class UpdateVerificationPolicyCommandValidator : AbstractValidator<UpdateVerificationPolicyCommand>
{
    public UpdateVerificationPolicyCommandValidator()
    {
        RuleFor(x => x.PolicyId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Mode).NotEmpty().MaximumLength(4);
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}

internal sealed class UpdateVerificationPolicyCommandHandler(
    IVisitVerificationPolicyRepository policies,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateVerificationPolicyCommand, VisitVerificationPolicyResponse>
{
    public async Task<Result<VisitVerificationPolicyResponse>> Handle(
        UpdateVerificationPolicyCommand request,
        CancellationToken cancellationToken)
    {
        if (!Enum.TryParse(request.Mode, true, out VerificationMode mode))
        {
            return Result.Failure<VisitVerificationPolicyResponse>(VerificationErrors.InvalidMode);
        }

        Result<byte[]> version = RowVersionParser.Parse(request.RowVersion);
        if (version.IsFailure)
        {
            return Result.Failure<VisitVerificationPolicyResponse>(version.Error);
        }

        VisitVerificationPolicy? policy = await policies.GetAsync(request.PolicyId, cancellationToken);
        if (policy is null)
        {
            return Result.Failure<VisitVerificationPolicyResponse>(VerificationErrors.NotFound(request.PolicyId));
        }

        if (request.IsDefault && await policies.HasDefaultAsync(policy.Id, cancellationToken))
        {
            return Result.Failure<VisitVerificationPolicyResponse>(VerificationErrors.DefaultAlreadyExists);
        }

        Result configured = policy.Configure(
            request.Name,
            request.GpsEnabled,
            request.GpsMaxDistanceMeters,
            request.NfcEnabled,
            request.QrEnabled,
            mode,
            request.AllowSupervisorOverride,
            request.IsDefault,
            clock.UtcNow);
        if (configured.IsFailure)
        {
            return Result.Failure<VisitVerificationPolicyResponse>(configured.Error);
        }

        if (await policies.IsNameTakenAsync(policy.Name, policy.Id, cancellationToken))
        {
            return Result.Failure<VisitVerificationPolicyResponse>(VerificationErrors.NameAlreadyExists);
        }

        policies.SetOriginalRowVersion(policy, version.Value);
        Result save = await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            VerificationErrors.NameAlreadyExists,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<VisitVerificationPolicyResponse>(save.Error)
            : VerificationPolicyMapper.Map(policy);
    }
}
