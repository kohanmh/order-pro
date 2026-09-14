using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Domain.Orders;

namespace OrderPro.Modules.Ordering.Domain.Returns;

public sealed class ReturnRequest : Entity
{
    private readonly List<ReturnLine> _lines = [];

    private ReturnRequest()
    {
    }

    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }
    public Guid CustomerId { get; private set; }
    public string IdempotencyKey { get; private set; } = null!;
    public string Status { get; private set; } = "requested";
    public DateTime CreatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public Order Order { get; private set; } = null!;
    public IReadOnlyCollection<ReturnLine> Lines => _lines.AsReadOnly();

    public static Result<ReturnRequest> Create(
        Guid orderId,
        Guid customerId,
        string key,
        IEnumerable<ReturnLine> lines,
        DateTime now)
    {
        if (orderId == Guid.Empty || customerId == Guid.Empty || string.IsNullOrWhiteSpace(key))
        {
            return Result.Failure<ReturnRequest>(ReturnErrors.InvalidRequest);
        }

        var request = new ReturnRequest
        {
            Id = Guid.NewGuid(),
            OrderId = orderId,
            CustomerId = customerId,
            IdempotencyKey = key.Trim(),
            CreatedAtUtc = now
        };

        request._lines.AddRange(lines);
        if (request._lines.Count == 0)
        {
            return Result.Failure<ReturnRequest>(ReturnErrors.LinesRequired);
        }

        foreach (ReturnLine line in request._lines)
        {
            line.Attach(request.Id);
        }

        return request;
    }

    public Result Transition(string action)
    {
        if (action == "refund-request" && !_lines.Any(x => x.Resolution == "credit"))
        {
            return Result.Failure(ReturnErrors.NoFinancialLines);
        }

        string? next = (Status, action) switch
        {
            ("requested", "approve") => "approved",
            ("requested", "reject") => "rejected",
            ("approved", "receive") => "received",
            ("received", "refund-request") => "refund_requested",
            _ => null
        };

        if (next is null)
        {
            return Result.Failure(ReturnErrors.InvalidTransition);
        }

        Status = next;
        return Result.Success();
    }
}
