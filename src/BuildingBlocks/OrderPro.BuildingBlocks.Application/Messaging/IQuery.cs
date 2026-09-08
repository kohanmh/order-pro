using MediatR;

using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Application.Messaging;

public interface IQuery<TResponse> : IRequest<Result<TResponse>>;
