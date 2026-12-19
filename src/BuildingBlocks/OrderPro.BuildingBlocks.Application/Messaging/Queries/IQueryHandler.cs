using MediatR;

using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Application.Messaging;

public interface IQueryHandler<in TQuery, TResponse> : IRequestHandler<TQuery, Result<TResponse>>
    where TQuery : IQuery<TResponse>;