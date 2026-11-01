using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Customers.Application.Customers.Commands.UpdateCustomer;

namespace OrderPro.Modules.Customers.Presentation.Customers;

internal sealed class UpdateCustomer : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("customers/{id:guid}", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new UpdateCustomerCommand(
                Id: id,
                Name: request.Name,
                IsActive: request.IsActive,
                RowVersion: request.RowVersion,
                IdempotencyKey: request.IdempotencyKey,
                OutSourceID: request.OutSourceID,
                OutSourceStatusID: request.OutSourceStatusID,
                FirstName: request.FirstName,
                LastName: request.LastName,
                NationalCode: request.NationalCode,
                EconomicCode: request.EconomicCode,
                RegistrationNumber: request.RegistrationNumber,
                Phone: request.Phone,
                Address: request.Address,
                PostalCode: request.PostalCode,
                Code: request.Code,
                OutSourceCompanyID: request.OutSourceCompanyID);

            Result result = await sender.Send(command, cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Manage)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Customers);
    }

    internal sealed class Request
    {
        public string Name { get; init; } = string.Empty;
        public bool IsActive { get; init; } = true;
        public string RowVersion { get; init; } = string.Empty;
        public string IdempotencyKey { get; init; } = string.Empty;
        public string? FirstName { get; init; }
        public string? LastName { get; init; }
        public string? NationalCode { get; init; }
        public string? EconomicCode { get; init; }
        public string? RegistrationNumber { get; init; }
        public string? Phone { get; init; }
        public string? Address { get; init; }
        public string? PostalCode { get; init; }
        public string? Code { get; init; }
        public string OutSourceID { get; init; } = string.Empty;
        public string OutSourceStatusID { get; init; } = string.Empty;
        public int? OutSourceCompanyID { get; init; }
    }
}
