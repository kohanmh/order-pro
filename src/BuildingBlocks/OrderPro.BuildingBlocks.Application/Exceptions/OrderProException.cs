using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Application.Exceptions;

public sealed class OrderProException : Exception
{
    public OrderProException(string requestName, Error? error = default, Exception? innerException = default)
        : base("Application exception", innerException)
    {
        RequestName = requestName;
        Error = error;
    }

    public string RequestName { get; }

    public Error? Error { get; }
}
