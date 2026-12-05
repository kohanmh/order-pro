using OrderPro.Modules.Engagement.Domain.Discounts;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.ValidateCoupon;

internal sealed class ValidateCouponQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<ValidateCouponQuery, CouponValidationResponse>
{
    public async Task<Result<CouponValidationResponse>> Handle(
        ValidateCouponQuery request,
        CancellationToken cancellationToken)
    {
        DateTime now = dateTimeProvider.UtcNow;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        string sql =
            $"""
            SELECT {DiscountSchemeLoader.DiscountColumns}
            FROM [engagement].Discounts AS d;
            """;
        List<DiscountDataRow> rows = (await connection.QueryAsync<DiscountDataRow>(
            new CommandDefinition(sql, cancellationToken: cancellationToken))).AsList();
        IReadOnlyList<DiscountCandidate> candidates =
            await DiscountSchemeLoader.AttachCandidatesAsync(
                connection,
                rows,
                cancellationToken: cancellationToken);
        CouponValidation value = CouponValidationPolicy.Validate(
            request.Code,
            candidates.Select(x => x.Scheme),
            now);
        return new CouponValidationResponse(value.Valid, value.DiscountId, value.Message);
    }
}
