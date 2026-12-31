using OrderPro.Modules.Ordering.Domain.Methods;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using MediatR;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Methods.Commands.SaveOrderMethod;

namespace OrderPro.Modules.Ordering.Application.Methods.Commands.ImportOrderMethods;

internal sealed class ImportOrderMethodsCommandHandler(ISender sender, IUnitOfWork unitOfWork)
    : ICommandHandler<ImportOrderMethodsCommand, ImportOrderMethodsResponse>
{
    public async Task<Result<ImportOrderMethodsResponse>> Handle(
        ImportOrderMethodsCommand request,
        CancellationToken cancellationToken)
    {
        string kind = request.Kind.Trim().ToLowerInvariant();
        if (kind is not ("payment" or "delivery"))
        {
            return Result.Failure<ImportOrderMethodsResponse>(MethodErrors.KindInvalid);
        }

        var lines = new List<ImportOrderMethodResultLine>();
        int created = 0, failed = 0, index = 0;
        bool creditSeen = false, walletSeen = false;
        foreach (ImportOrderMethodRow row in request.Rows ?? [])
        {
            index++;
            if (kind == "payment" && row.UsesCustomerCredit && row.UsesWallet)
            {
                failed++;
                lines.Add(new ImportOrderMethodResultLine(row.Code, "failed", "credit_wallet_conflict"));
                continue;
            }

            if (kind == "payment" && row.UsesCustomerCredit)
            {
                if (creditSeen)
                {
                    failed++;
                    lines.Add(new ImportOrderMethodResultLine(row.Code, "failed", "duplicate_credit"));
                    continue;
                }

                creditSeen = true;
            }

            if (kind == "payment" && row.UsesWallet)
            {
                if (walletSeen)
                {
                    failed++;
                    lines.Add(new ImportOrderMethodResultLine(row.Code, "failed", "duplicate_wallet"));
                    continue;
                }

                walletSeen = true;
            }

            if (request.Preview)
            {
                created++;
                lines.Add(new ImportOrderMethodResultLine(row.Code, "preview", null));
                continue;
            }

            Result<OrderPro.Modules.Ordering.Application.Methods.OrderMethodResponse> saved = await sender.Send(
                new SaveOrderMethodCommand(
                    request.ActorId,
                    kind,
                    null,
                    row.Code,
                    row.Name,
                    row.Description,
                    row.SortOrder,
                    row.IsDefault,
                    row.IsActive,
                    row.UsesCustomerCredit,
                    row.UsesWallet,
                    null,
                    $"{request.IdempotencyKey}:{index:D4}"),
                cancellationToken);
            // The child command owns its transaction; avoid O(n²) EF tracking across committed rows.
            unitOfWork.ReleaseCommittedTracking();

            if (saved.IsFailure)
            {
                failed++;
                lines.Add(new ImportOrderMethodResultLine(row.Code, "failed", saved.Error.Description));
                continue;
            }

            created++;
            lines.Add(new ImportOrderMethodResultLine(row.Code, "created", null));
        }

        return new ImportOrderMethodsResponse(created, failed, lines);
    }
}
