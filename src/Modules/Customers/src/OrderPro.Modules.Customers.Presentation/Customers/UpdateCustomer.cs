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
                Code: request.Code,
                Name: request.Name,
                FirstName: request.FirstName,
                LastName: request.LastName,
                NationalCode: request.NationalCode,
                EconomicCode: request.EconomicCode,
                RegistrationNumber: request.RegistrationNumber,
                Phone: request.Phone,
                Address: request.Address,
                PostalCode: request.PostalCode,
                CreditLimit: request.CreditLimit);

            Result result = await sender.Send(command, cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Customers);
    }

    internal sealed class Request
    {
        public string Code { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public string FirstName { get; init; } = string.Empty;
        public string LastName { get; init; } = string.Empty;
        public string NationalCode { get; init; } = string.Empty;
        public string EconomicCode { get; init; } = string.Empty;
        public string RegistrationNumber { get; init; } = string.Empty;
        public string Phone { get; init; } = string.Empty;
        public string Address { get; init; } = string.Empty;
        public string PostalCode { get; init; } = string.Empty;
        public decimal CreditLimit { get; init; }
    }
}