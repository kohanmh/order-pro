using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Catalog;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Visits.Commands.PrepareVisitDraft;

internal sealed class PrepareVisitDraftCommandHandler(
    IDailySalesBriefingCommandRepository briefings, ISalesOpportunityCommandRepository opportunities, IVisitSlotCommandRepository visits,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    ICatalogProductClient catalog)
    : ICommandHandler<PrepareVisitDraftCommand>
{
    public async Task<Result> Handle(PrepareVisitDraftCommand request, CancellationToken cancellationToken)
    {
        VisitSlot? visit = await visits.GetByIdAsync(request.Id, cancellationToken);
        if (visit is null)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

        if (request.VisitorUserId is Guid visitorUserId && visit.VisitorUserId != visitorUserId
            || request.CustomerId is Guid expectedCustomerId && visit.CustomerId != expectedCustomerId
            || request.StoreId is Guid storeId && visit.StoreId != storeId)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

        var candidates = new List<(Guid ProductId, string Reason, string Source)>();
        if (request.BriefingId is Guid briefingId)
        {
            DailySalesBriefing? briefing = await briefings.GetByIdAsync(briefingId, cancellationToken);
            if (briefing is not null)
            {
                foreach (Guid productId in ParseIds(briefing.Body))
                {
                    candidates.Add((productId, "briefing", "briefing"));
                }

                foreach (Guid productId in ParseIds(briefing.MandatoryProductIdsJson))
                {
                    candidates.Add((productId, "mandatory", "briefing"));
                }

                foreach (Guid productId in ParseIds(briefing.PushProductIdsJson))
                {
                    candidates.Add((productId, "push", "briefing"));
                }
            }
        }

        if (visit.CustomerId is Guid customerId)
        {
            foreach (SalesOpportunity opportunity in await opportunities.ListOpenOpportunitiesAsync(customerId, cancellationToken))
            {
                if (opportunity.ProductId is Guid productId)
                {
                    candidates.Add((productId, opportunity.Title, "opportunity"));
                }
            }
        }

        Guid[] productIds = [.. candidates.Select(item => item.ProductId).Distinct()];
        IReadOnlySet<Guid> orderable = await catalog.FindExistingProductIdsAsync(productIds, cancellationToken);
        var lines = new List<string>();
        foreach ((Guid productId, string reason, string source) in candidates.Where(item => orderable.Contains(item.ProductId)).Take(60))
        {
            lines.Add(JsonSerializer.Serialize(new
            {
                productId,
                quantity = 1,
                reason,
                source,
                listPriceMinorUnits = 0,
                orderable = true
            }));
        }

        string json = "[" + string.Join(',', lines) + "]";
        Result ready = visit.MarkDraftReady(json, clock.UtcNow);
        if (ready.IsFailure)
        {
            return ready;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    private static IEnumerable<Guid> ParseIds(string body)
    {
        body = body.Trim();
        if (!body.StartsWith('{') && !body.StartsWith('['))
        {
            yield break;
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(body);
        }
        catch (JsonException)
        {
            yield break;
        }

        using (document)
        {
            if (document.RootElement.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in document.RootElement.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.String
                        && Guid.TryParse(item.GetString(), out Guid arrayId)
                        && arrayId != Guid.Empty)
                    {
                        yield return arrayId;
                    }
                }

                yield break;
            }

            foreach (string name in new[] { "mandatoryProductIds", "pushProductIds" })
            {
                if (document.RootElement.ValueKind == JsonValueKind.Object
                    && document.RootElement.TryGetProperty(name, out JsonElement array)
                    && array.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement item in array.EnumerateArray())
                    {
                        if (item.ValueKind == JsonValueKind.String
                            && Guid.TryParse(item.GetString(), out Guid id)
                            && id != Guid.Empty)
                        {
                            yield return id;
                        }
                    }
                }
            }
        }
    }
}
