using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.Modules.Customers.Application.Customers.Commands.CreateCustomer;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace OrderPro.Modules.Customers.Presentation.Customers;

internal sealed class CreateCustomer : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("customers", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid userId))
            {
                return Results.Unauthorized();
            }

            var command = new CreateCustomerCommand(
                ActorUserId: userId,
                Code: request.Code,
                Name: request.Name,
                IdempotencyKey: request.IdempotencyKey,
                request.OutSourceID,
                request.OutSourceStatusID,
                FirstName: request.FirstName,
                LastName: request.LastName,
                NationalCode: request.NationalCode,
                EconomicCode: request.EconomicCode,
                RegistrationNumber: request.RegistrationNumber,
                Phone: request.Phone,
                Address: request.Address,
                PostalCode: request.PostalCode,
                CreditLimit: request.CreditLimit,
                CategoryIds: request.CategoryIds,
                request.OutSourceCompanyID,
                IsActive: request.IsActive);

            Result<Guid> result = await sender.Send(command, cancellationToken);

            return result.Match(id => Results.Created($"/customers/{id}", new { id }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Manage)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Customers);
    }

    internal sealed class Request
    {
        public string? Code { get; init; }
        public string Name { get; init; } = string.Empty;
        public string IdempotencyKey { get; init; } = string.Empty;
        public string? FirstName { get; init; }
        public string? LastName { get; init; }
        public string? NationalCode { get; init; }
        public string? EconomicCode { get; init; }
        public string? RegistrationNumber { get; init; }
        public string? Phone { get; init; }
        public string? Address { get; init; }
        public string? PostalCode { get; init; }
        public decimal CreditLimit { get; init; }
        public IReadOnlyList<Guid>? CategoryIds { get; init; }
        public bool IsActive { get; init; } = true;
         public string OutSourceID { get; init; }
        public string OutSourceStatusID { get; init; }
        public int? OutSourceCompanyID { get; init; }
    }
}
