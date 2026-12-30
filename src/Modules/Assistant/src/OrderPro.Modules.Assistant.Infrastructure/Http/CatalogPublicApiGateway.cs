using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Primitives;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Catalog.PublicApi;

namespace OrderPro.Modules.Assistant.Infrastructure.Http;

/// <summary>
/// Compatibility boundary for the existing Assistant tool protocol. The five known Catalog
/// reads invoke typed in-process contracts; no HTTP client, bearer forwarding, or arbitrary route execution.
/// The tool JSON shape stays local to Assistant until that consumer module is migrated.
/// </summary>
internal sealed class CatalogPublicApiGateway(ICatalogStorefrontApi catalog, IHttpContextAccessor accessor)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result<string>> SendAsync(string method, string path, string bearer, string? jsonBody, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!TryActor(bearer, out Guid userId))
        {
            return Result.Failure<string>(AssistantHttpStatus.Map("Assistant.Catalog", 401));
        }

        string[] parts = path.Split('?', 2);
        Dictionary<string, StringValues> query = QueryHelpers.ParseQuery(parts.Length == 2 ? parts[1] : "");
        bool get = string.Equals(method, "GET", StringComparison.OrdinalIgnoreCase);
        if (get && parts[0] == "v1/catalog/brands")
        {
            Result<IReadOnlyList<CatalogBrandDirectoryItem>> result =
                await catalog.SearchBrandsAsync(userId, query.GetValueOrDefault("searchTerm").ToString(), cancellationToken);
            return result.IsFailure ? Fail(result.Error) : JsonSerializer.Serialize(new { items = result.Value }, Json);
        }

        if (!Guid.TryParse(query.GetValueOrDefault("customerId"), out Guid customerId)
            || !Guid.TryParse(query.GetValueOrDefault("storeId"), out Guid storeId))
        {
            return Result.Failure<string>(AssistantErrors.Invalid);
        }

        var scope = new CatalogStorefrontRequest(userId, customerId, storeId);
        if (get && parts[0] == "v1/catalog/products")
        {
            if (!int.TryParse(query.GetValueOrDefault("page"), out int page)
                || !int.TryParse(query.GetValueOrDefault("pageSize"), out int pageSize))
            {
                return Result.Failure<string>(AssistantErrors.Invalid);
            }

            var request = new CatalogStorefrontSearch(page, pageSize, query.GetValueOrDefault("searchTerm").ToString(),
                query.GetValueOrDefault("category").ToString(), ReadIds(query.GetValueOrDefault("brandIds")),
                ReadIds(query.GetValueOrDefault("vendorIds")));
            Result<IReadOnlyList<CatalogStorefrontCard>> result = await catalog.SearchAsync(scope, request, cancellationToken);
            return result.IsFailure ? Fail(result.Error) : JsonSerializer.Serialize(new { items = result.Value }, Json);
        }

        if (string.Equals(method, "POST", StringComparison.OrdinalIgnoreCase) && parts[0] == "v1/catalog/products/by-ids")
        {
            ProductIdsBody? body;
            try
            {
                body = JsonSerializer.Deserialize<ProductIdsBody>(jsonBody ?? "", Json);
            }
            catch (JsonException)
            {
                return Result.Failure<string>(AssistantErrors.Invalid);
            }

            Result<IReadOnlyList<CatalogStorefrontCard>> result =
                await catalog.GetByIdsAsync(scope, body?.ProductIds ?? [], cancellationToken);
            return result.IsFailure ? Fail(result.Error) : JsonSerializer.Serialize(result.Value, Json);
        }

        string[] segments = parts[0].Split('/');
        if (get && segments.Length is 4 or 5 && segments[0] == "v1" && segments[1] == "catalog"
            && segments[2] == "products" && Guid.TryParse(segments[3], out Guid id))
        {
            if (segments.Length == 4)
            {
                Result<CatalogStorefrontCard> result = await catalog.GetProductAsync(scope, id, cancellationToken);
                return result.IsFailure ? Fail(result.Error) : JsonSerializer.Serialize(result.Value, Json);
            }

            if (segments[4] == "substitutes")
            {
                int limit = int.TryParse(query.GetValueOrDefault("limit"), out int parsed) ? parsed : 6;
                Result<IReadOnlyList<CatalogStorefrontCard>> result = await catalog.GetSubstitutesAsync(scope, id, limit, cancellationToken);
                return result.IsFailure ? Fail(result.Error) : JsonSerializer.Serialize(result.Value, Json);
            }
        }

        return Result.Failure<string>(AssistantErrors.Invalid);
    }

    private bool TryActor(string bearer, out Guid userId)
    {
        userId = Guid.Empty;
        if (accessor.HttpContext is not { User.Identity.IsAuthenticated: true } context)
        {
            return false;
        }

        string header = context.Request.Headers.Authorization.ToString();
        return header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(bearer)
            && string.Equals(header["Bearer ".Length..].Trim(), bearer.Trim(), StringComparison.Ordinal)
            && Guid.TryParse(context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? context.User.FindFirst("sub")?.Value, out userId)
            && userId != Guid.Empty;
    }

    private static Guid[] ReadIds(StringValues values) =>
        [.. values.Select(value => Guid.TryParse(value, out Guid id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty).Distinct()];

    private static Result<string> Fail(Error error) => Result.Failure<string>(AssistantHttpStatus.Map("Assistant.Catalog", error.Type switch
    {
        ErrorType.Validation or ErrorType.Problem => 400,
        ErrorType.NotFound => 404,
        ErrorType.Conflict => 409,
        ErrorType.Unauthorized => 401,
        ErrorType.Forbidden => 403,
        _ => 500
    }));

    private sealed record ProductIdsBody(Guid[]? ProductIds);
}
