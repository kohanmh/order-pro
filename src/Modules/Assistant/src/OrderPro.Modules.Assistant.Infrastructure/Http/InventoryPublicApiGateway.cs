using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Inventory.PublicApi;

namespace OrderPro.Modules.Assistant.Infrastructure.Http;

internal sealed class InventoryPublicApiGateway(IInventoryAssistantApi inventory, IHttpContextAccessor accessor)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result<string>> SendAsync(string method, string path, string bearer, string? jsonBody, CancellationToken cancellationToken)
    {
        if (accessor.HttpContext is not { User.Identity.IsAuthenticated: true } context)
        {
            return Result.Failure<string>(AssistantHttpStatus.Map("Assistant.Inventory", 401));
        }
        string header = context.Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(bearer)
            || !string.Equals(header["Bearer ".Length..].Trim(), bearer.Trim(), StringComparison.Ordinal))
        {
            return Result.Failure<string>(AssistantHttpStatus.Map("Assistant.Inventory", 401));
        }
        string[] parts = path.Split('?', 2);
        if (string.Equals(method, "GET", StringComparison.OrdinalIgnoreCase) && parts[0] == "v1/inventory/assistant/customer/incoming")
        {
            Dictionary<string, Microsoft.Extensions.Primitives.StringValues> query = QueryHelpers.ParseQuery(parts.Length == 2 ? parts[1] : string.Empty);
            Guid? productId = Guid.TryParse(query.GetValueOrDefault("productId"), out Guid id) ? id : null;
            Result<InventoryAssistantIncoming> result = await inventory.GetCustomerIncomingAsync(productId, cancellationToken);
            return result.IsFailure ? Fail(result.Error) : JsonSerializer.Serialize(result.Value, Json);
        }
        if (string.Equals(method, "POST", StringComparison.OrdinalIgnoreCase) && parts[0] == "v1/inventory/assistant/customer/products/availability")
        {
            AvailabilityBody? body;
            try
            {
                body = JsonSerializer.Deserialize<AvailabilityBody>(jsonBody ?? string.Empty, Json);
            }
            catch (JsonException)
            {
                return Result.Failure<string>(AssistantErrors.Invalid);
            }
            if (body is null || body.StoreId == Guid.Empty)
            {
                return Result.Failure<string>(AssistantErrors.Invalid);
            }
            Result<IReadOnlyList<InventoryCustomerAvailability>> result = await inventory.GetCustomerAvailabilityAsync(body.StoreId, body.VendorBranchId,
                body.ProductIds ?? [], cancellationToken);
            return result.IsFailure ? Fail(result.Error) : JsonSerializer.Serialize(new
            {
                body.StoreId, body.VendorBranchId,
                items = result.Value.Select(item => new { item.ProductId, item.StoreId, inStock = item.Available > 0, item.Available, item.WarehouseCount })
            }, Json);
        }
        return Result.Failure<string>(AssistantErrors.Invalid);
    }

    private static Result<string> Fail(Error error) => Result.Failure<string>(AssistantHttpStatus.Map("Assistant.Inventory", error.Type switch
    {
        ErrorType.Validation or ErrorType.Problem => 400,
        ErrorType.NotFound => 404,
        ErrorType.Conflict => 409,
        ErrorType.Unauthorized => 401,
        ErrorType.Forbidden => 403,
        _ => 500
    }));

    private sealed record AvailabilityBody(Guid StoreId, Guid? VendorBranchId, Guid[]? ProductIds);
}
