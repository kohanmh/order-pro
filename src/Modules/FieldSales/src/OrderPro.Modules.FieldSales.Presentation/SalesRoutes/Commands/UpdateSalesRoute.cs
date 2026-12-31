using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.FieldSales.Application.SalesRoutes;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Commands.Update;

namespace OrderPro.Modules.FieldSales.Presentation.SalesRoutes;

internal sealed class UpdateSalesRoute : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("fieldsales/admin/routes/{id:guid}", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<SalesRouteResponse> result = await sender.Send(
                new UpdateSalesRouteCommand(
                    id,
                    request.Name,
                    request.Code,
                    request.CityId,
                    request.SalesLineId,
                    request.VerificationPolicyId,
                    request.IsActive,
                    request.RowVersion),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageFieldSales)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesRoutes);
    }

    internal sealed class Request
    {
        public string Name { get; init; } = string.Empty;
        public string Code { get; init; } = string.Empty;
        public int? CityId { get; init; }
        public Guid? SalesLineId { get; init; }
        public Guid? VerificationPolicyId { get; init; }
        public bool IsActive { get; init; } = true;
        public string RowVersion { get; init; } = string.Empty;
    }
}
