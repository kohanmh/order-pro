using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Finance.Application.Invoices;
using OrderPro.Modules.Finance.Application.Invoices.Queries.GetInvoice;
using static OrderPro.Modules.Finance.Application.Invoices.Queries.GetInvoice.GetInvoiceQueryHandler;

namespace OrderPro.Modules.Finance.Infrastructure.Invoices.Queries;

internal sealed class GetInvoiceReadRepository(IDapperQueryExecutor<FinanceQueryModule> executor) : IGetInvoiceReadRepository
{
    public Task<GetInvoiceQueryHandler.HeaderRow?> FindAsync(object parameters, CancellationToken cancellationToken)
    {
        const string sql = $"""
            SELECT
                [Id] AS {nameof(HeaderRow.Id)},
                [InvoiceNumber] AS {nameof(HeaderRow.InvoiceNumber)},
                [CustomerId] AS {nameof(HeaderRow.CustomerId)},
                [OrderId] AS {nameof(HeaderRow.OrderId)},
                [Currency] AS {nameof(HeaderRow.Currency)},
                [TotalMinorUnits] AS {nameof(HeaderRow.TotalMinorUnits)},
                [PaidMinorUnits] AS {nameof(HeaderRow.PaidMinorUnits)},
                [CreditedMinorUnits] AS {nameof(HeaderRow.CreditedMinorUnits)},
                [ReversedMinorUnits] AS {nameof(HeaderRow.ReversedMinorUnits)},
                [Status] AS {nameof(HeaderRow.Status)},
                [DocumentStatus] AS {nameof(HeaderRow.DocumentStatus)},
                [IssuedAtUtc] AS {nameof(HeaderRow.IssuedAtUtc)},
                [DueDate] AS {nameof(HeaderRow.DueDate)},
                [CustomerNameSnapshot] AS {nameof(HeaderRow.CustomerNameSnapshot)},
                [StoreNameSnapshot] AS {nameof(HeaderRow.StoreNameSnapshot)},
                [VendorNameSnapshot] AS {nameof(HeaderRow.VendorNameSnapshot)},
                [CustomerNationalCodeSnapshot] AS {nameof(HeaderRow.CustomerNationalCodeSnapshot)},
                [CustomerEconomicCodeSnapshot] AS {nameof(HeaderRow.CustomerEconomicCodeSnapshot)},
                [CustomerAddressSnapshot] AS {nameof(HeaderRow.CustomerAddressSnapshot)},
                [CustomerPostalCodeSnapshot] AS {nameof(HeaderRow.CustomerPostalCodeSnapshot)},
                [StoreAddressSnapshot] AS {nameof(HeaderRow.StoreAddressSnapshot)},
                [RowVersion] AS {nameof(HeaderRow.RowVersion)}
            FROM [finance].[Invoices]
            WHERE [Id] = @Id;
            """;
        return executor.QuerySingleOrDefaultAsync<GetInvoiceQueryHandler.HeaderRow>(QueryConsistency.Strong, "finance.GetInvoice.Find", sql, parameters, cancellationToken);
    }

    public Task<IReadOnlyList<GetInvoiceQueryHandler.LineRow>> ListAsync(object parameters, CancellationToken cancellationToken)
    {
        const string sql = $"""
            SELECT
                [Id] AS {nameof(LineRow.Id)},
                [ProductId] AS {nameof(LineRow.ProductId)},
                [SourceOrderItemId] AS {nameof(LineRow.SourceOrderItemId)},
                [Quantity] AS {nameof(LineRow.Quantity)},
                [UnitPriceMinorUnits] AS {nameof(LineRow.UnitPriceMinorUnits)},
                [DiscountMinorUnits] AS {nameof(LineRow.DiscountMinorUnits)},
                [TaxPercent] AS {nameof(LineRow.TaxPercent)},
                [TaxMinorUnits] AS {nameof(LineRow.TaxMinorUnits)},
                [ProductNameSnapshot] AS {nameof(LineRow.ProductNameSnapshot)},
                [ProductSkuSnapshot] AS {nameof(LineRow.ProductSkuSnapshot)},
                [UnitSnapshot] AS {nameof(LineRow.UnitSnapshot)},
                [VendorNameSnapshot] AS {nameof(LineRow.VendorNameSnapshot)}
            FROM [finance].[InvoiceLines]
            WHERE [InvoiceId] = @Id
            ORDER BY [Id];
            """;
        return executor.QueryAsync<GetInvoiceQueryHandler.LineRow>(QueryConsistency.Strong, "finance.GetInvoice.List", sql, parameters, cancellationToken);
    }

    public Task<IReadOnlyList<GetInvoiceQueryHandler.PaymentRow>> ListDetailsAsync(object parameters, CancellationToken cancellationToken)
    {
        const string sql = $"""
            SELECT
                [Id] AS {nameof(PaymentRow.Id)},
                [InvoiceId] AS {nameof(PaymentRow.InvoiceId)},
                [ParentPaymentId] AS {nameof(PaymentRow.ParentPaymentId)},
                [Type] AS {nameof(PaymentRow.Type)},
                [AmountMinorUnits] AS {nameof(PaymentRow.AmountMinorUnits)},
                [Method] AS {nameof(PaymentRow.Method)},
                [Reference] AS {nameof(PaymentRow.Reference)},
                [OccurredAtUtc] AS {nameof(PaymentRow.OccurredAtUtc)}
            FROM [finance].[PaymentLedger]
            WHERE [InvoiceId] = @Id
              AND [Type] IN (N'Payment', N'Reversal')
            ORDER BY [OccurredAtUtc], [Id]
            """;
        return executor.QueryAsync<GetInvoiceQueryHandler.PaymentRow>(QueryConsistency.Strong, "finance.GetInvoice.ListDetails", sql, parameters, cancellationToken);
    }
}
