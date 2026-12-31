using System.Globalization;
using System.Text;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
namespace OrderPro.Modules.Engagement.Application.Export.Queries.ExportEngagementMasterData;

internal sealed class ExportEngagementMasterDataQueryHandler(IEngagementExportQueryRepository queries)
    : IQueryHandler<ExportEngagementMasterDataQuery, EngagementExportResponse>
{
    public async Task<Result<EngagementExportResponse>> Handle(
        ExportEngagementMasterDataQuery request,
        CancellationToken cancellationToken)
    {
        string resource = (request.Resource ?? string.Empty).Trim().ToLowerInvariant();

        (string name, IReadOnlyList<string> lines) = resource switch
        {
            "discounts" => await ExportDiscounts(request.ActiveOnly, cancellationToken),
            "banners" => await ExportBanners(request.ActiveOnly, cancellationToken),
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

    private async Task<(string, IReadOnlyList<string>)> ExportDiscounts(
        bool activeOnly,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<DiscountExportRow> rows = await queries.GetDiscountsAsync(activeOnly, cancellationToken);
        List<string> lines =
        [
            "code,name,category,valueKind,value,isActive,startsAtUtc,endsAtUtc",
            .. rows.Select(x =>
                $"{Csv(x.Code)},{Csv(x.Name)},{Csv(x.Category)},{Csv(x.ValueKind)},{Convert.ToString(x.Value, CultureInfo.InvariantCulture)},{x.IsActive},{Csv(x.StartsAtUtc)},{Csv(x.EndsAtUtc)}")
        ];
        return ("discounts", lines);
    }

    private async Task<(string, IReadOnlyList<string>)> ExportBanners(
        bool activeOnly,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<BannerExportRow> rows = await queries.GetBannersAsync(activeOnly, cancellationToken);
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

}
