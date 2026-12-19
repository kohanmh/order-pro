using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.ArchitectureTests.Layers;

public sealed class ExceptionPropagationTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Mediator_propagates_the_original_failure_to_the_calling_boundary(bool cancel)
    {
        using var source = new CancellationTokenSource();
        if (cancel)
        {
            await source.CancelAsync();
        }

        Exception original = cancel
            ? new OperationCanceledException(source.Token)
            : new InvalidOperationException("test failure");
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication([typeof(ExceptionPropagationTests).Assembly]);
        services.Replace(ServiceDescriptor.Transient<IRequestHandler<FailingRequest, Result>, FailingHandler>());
        await using ServiceProvider provider = services.BuildServiceProvider();

        ISender sender = provider.GetRequiredService<ISender>();
        Exception? observed = await Record.ExceptionAsync(() => sender.Send(new FailingRequest(original), source.Token));

        Assert.NotNull(observed);
        Assert.Same(original, observed);
        Assert.Contains(nameof(FailingHandler.Handle), observed.StackTrace);
        if (observed is OperationCanceledException cancellation)
        {
            Assert.Equal(source.Token, cancellation.CancellationToken);
        }
    }

    private sealed record FailingRequest(Exception Failure) : IRequest<Result>;

    private sealed class FailingHandler : IRequestHandler<FailingRequest, Result>
    {
        public Task<Result> Handle(FailingRequest request, CancellationToken cancellationToken) =>
            throw request.Failure;
    }
}
