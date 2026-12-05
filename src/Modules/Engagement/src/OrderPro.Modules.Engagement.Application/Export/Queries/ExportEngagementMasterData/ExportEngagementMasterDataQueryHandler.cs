using System.Data.Common;
using System.Globalization;
using System.Text;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
namespace OrderPro.Modules.Engagement.Application.Export.Queries.ExportEngagementMasterData;

internal sealed class ExportEngagementMasterDataQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<ExportEngagementMasterDataQuery, EngagementExportResponse>
{
    public async Task<Result<EngagementExportResponse>> Handle(
        ExportEngagementMasterDataQuery request,
        CancellationToken cancellationToken)
    {
        string resource = (request.Resource ?? string.Empty).Trim().ToLowerInvariant();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        (string name, IReadOnlyList<string> lines) = resource switch
        {
            "discounts" => await ExportDiscounts(connection, request.ActiveOnly, cancellationToken),
            "banners" => await ExportBanners(connection, request.ActiveOnly, cancellationToken),
            _ => (string.Empty, Array.Empty<string>())
        };

        if (string.IsNullOrEmpty(name))
        {
            return Result.Failure<EngagementExportResponse>(
                Error.Problem("Engagement.Export.UnknownResource", $"Unknown export resource '{request.Resource}'"));
        }

        var builder = new StringBuilder();
        builder.AppendLine(lines[0]);
        foreach (string line in lines.Skip(1))
        {
            builder.AppendLine(line);
        }

        return new EngagementExportResponse(name, builder.ToString());
    }

    private static async Task<(string, IReadOnlyList<string>)> ExportDiscounts(
        DbConnection connection,
        bool activeOnly,
        CancellationToken cancellationToken = default)
    {
        const string sql =
            """
            SELECT d.Code, d.Name, d.Category, d.ValueKind, d.Value, d.IsActive, d.StartsAtUtc, d.EndsAtUtc
            FROM [engagement].Discounts AS d
            WHERE (@ActiveOnly = 0 OR d.IsActive = 1)
            ORDER BY d.Code;
            """;
        List<DiscountRow> rows = (await connection.QueryAsync<DiscountRow>(new CommandDefinition(sql, new { ActiveOnly = activeOnly ? 1 : 0 }, cancellationToken: cancellationToken))).AsList();
        List<string> lines =
        [
            "code,name,category,valueKind,value,isActive,startsAtUtc,endsAtUtc",
            .. rows.Select(x =>
                $"{Csv(x.Code)},{Csv(x.Name)},{Csv(x.Category)},{Csv(x.ValueKind)},{Convert.ToString(x.Value, CultureInfo.InvariantCulture)},{x.IsActive},{Csv(x.StartsAtUtc)},{Csv(x.EndsAtUtc)}")
        ];
        return ("discounts", lines);
    }

    private static async Task<(string, IReadOnlyList<string>)> ExportBanners(
        DbConnection connection,
        bool activeOnly,
        CancellationToken cancellationToken = default)
    {
        const string sql =
            """
            SELECT b.Title, b.MediaObjectKey, b.TargetPath, b.SortOrder, b.IsActive, b.StartsAtUtc, b.EndsAtUtc,
                   (SELECT STRING_AGG(CONVERT(nvarchar(36), bc.CustomerId), ',')
                    FROM [engagement].BannerCustomers AS bc
                    WHERE bc.BannerId = b.Id) AS CustomerIds,
                   (SELECT STRING_AGG(CONVERT(nvarchar(36), bcc.CustomerCategoryId), ',')
                    FROM [engagement].BannerCustomerCategories AS bcc
                    WHERE bcc.BannerId = b.Id) AS CustomerCategoryIds
            FROM [engagement].Banners AS b
            WHERE (@ActiveOnly = 0 OR b.IsActive = 1)
            ORDER BY b.SortOrder, b.CreatedAtUtc DESC;
            """;
        List<BannerRow> rows = (await connection.QueryAsync<BannerRow>(new CommandDefinition(sql, new { ActiveOnly = activeOnly ? 1 : 0 }, cancellationToken: cancellationToken))).AsList();
        List<string> lines =
        [
            "title,mediaObjectKey,targetPath,sortOrder,isActive,startsAtUtc,endsAtUtc,customerIds,customerCategoryIds",
            .. rows.Select(x =>
                $"{Csv(x.Title)},{Csv(x.MediaObjectKey)},{Csv(x.TargetPath)},{x.SortOrder},{x.IsActive},{Csv(x.StartsAtUtc)},{Csv(x.EndsAtUtc)},{Csv(x.CustomerIds)},{Csv(x.CustomerCategoryIds)}")
        ];
        return ("banners", lines);
    }

    private static string Csv(object? value)
    {
        string raw = value switch
        {
            null => string.Empty,
            DateTime dt => dt.ToString("O", CultureInfo.InvariantCulture),
            _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty
        };
        if (raw.Contains('"') || raw.Contains(',') || raw.Contains('\n') || raw.Contains('\r'))
        {
            return $"\"{raw.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
        }

        return raw;
    }

    private sealed record DiscountRow(
        string Code,
        string Name,
        string Category,
        string ValueKind,
        decimal Value,
        bool IsActive,
        DateTime? StartsAtUtc,
        DateTime? EndsAtUtc);

    private sealed record BannerRow(
        string Title,
        string MediaObjectKey,
        string TargetPath,
        int SortOrder,
        bool IsActive,
        DateTime? StartsAtUtc,
        DateTime? EndsAtUtc,
        string? CustomerIds,
        string? CustomerCategoryIds);
}
