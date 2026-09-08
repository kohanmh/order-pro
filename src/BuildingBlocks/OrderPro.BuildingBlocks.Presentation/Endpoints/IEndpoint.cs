using Microsoft.AspNetCore.Routing;

namespace OrderPro.BuildingBlocks.Presentation.Endpoints;

public interface IEndpoint
{
    void MapEndpoint(IEndpointRouteBuilder app);
}