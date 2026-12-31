using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Discounts.Commands.CreateDiscount;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Presentation.Discounts;

internal sealed class CreateDiscount : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("engagement/admin/discounts", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new CreateDiscountCommand(
                request.Name,
                request.Code,
                request.Category,
                request.ValueKind,
                request.Value,
                request.MinimumCartAmount,
                request.MaximumDiscountAmount,
                request.MinimumQuantity,
                request.IsExclusive,
                request.RequiresCode,
                request.Priority,
                request.UsageLimit,
                request.MaximumDiscountedQuantity,
                request.QuantityUnit,
                request.PaymentMethodId,
                request.StartsAtUtc,
                request.EndsAtUtc,
                request.IsActive,
                request.IdempotencyKey,
                request.CategoryIds,
                request.ProductIds,
                request.CustomerIds,
                request.CustomerCategoryIds,
                request.StoreCategoryIds,
                request.VendorIds,
                request.Tiers,
                request.ProductRequirements,
                request.OutsourceId,
                request.OutsourceProductDiscountGroupId,
                request.ComboRules,
                request.ImagePath);

            Result<Guid> result = await sender.Send(command, cancellationToken);

            if (result.IsFailure && result.Error == DiscountErrors.StorageSchemaOutOfDate)
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status500InternalServerError,
                    title: result.Error.Code,
                    detail: result.Error.Description);
            }

            return result.Match(id => Results.Created($"/engagement/admin/discounts/{id}", new { id }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Manage)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Discounts);
    }

    internal sealed class Request
    {
        public string Name { get; init; } = string.Empty;
        public string Code { get; init; } = string.Empty;
        public string Category { get; init; } = string.Empty;
        public string ValueKind { get; init; } = string.Empty;
        public decimal Value { get; init; }
        public decimal MinimumCartAmount { get; init; }
        public decimal MaximumDiscountAmount { get; init; }
        public int MinimumQuantity { get; init; }
        public bool IsExclusive { get; init; }
        public bool RequiresCode { get; init; }
        public int Priority { get; init; }
        public int UsageLimit { get; init; }
        public int MaximumDiscountedQuantity { get; init; }
        public string QuantityUnit { get; init; } = string.Empty;
        public Guid? PaymentMethodId { get; init; }
        public DateTime? StartsAtUtc { get; init; }
        public DateTime? EndsAtUtc { get; init; }
        public bool IsActive { get; init; } = true;
        public string IdempotencyKey { get; init; } = string.Empty;
        public IReadOnlyList<Guid>? CategoryIds { get; init; }
        public IReadOnlyList<Guid>? ProductIds { get; init; }
        public IReadOnlyList<Guid>? CustomerIds { get; init; }
        public IReadOnlyList<Guid>? CustomerCategoryIds { get; init; }
        public IReadOnlyList<Guid>? StoreCategoryIds { get; init; }
        public IReadOnlyList<Guid>? VendorIds { get; init; }
        public IReadOnlyList<DiscountTierInput>? Tiers { get; init; }
        public IReadOnlyList<DiscountProductRequirementInput>? ProductRequirements { get; init; }
        public decimal? OutsourceId { get; init; }
        public decimal? OutsourceProductDiscountGroupId { get; init; }
        public ComboDiscountRules? ComboRules { get; init; }
        public string? ImagePath { get; init; }
    }
}
