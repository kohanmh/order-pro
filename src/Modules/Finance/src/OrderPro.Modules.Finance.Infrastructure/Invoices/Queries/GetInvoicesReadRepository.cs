using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Finance.Application.Invoices;
using OrderPro.Modules.Finance.Application.Invoices.Queries.GetInvoices;
using static OrderPro.Modules.Finance.Application.Invoices.Queries.GetInvoices.GetInvoicesQueryHandler;

namespace OrderPro.Modules.Finance.Infrastructure.Invoices.Queries;

internal sealed class GetInvoicesReadRepository(IDapperQueryExecutor<FinanceQueryModule> executor) : IGetInvoicesReadRepository
{
    public Task<IReadOnlyList<GetInvoicesQueryHandler.Row>> ListAsync(object parameters, CancellationToken cancellationToken)
    {
        const string sql = $"""
            SELECT TOP (@Take)
                [Id] AS {nameof(Row.Id)},
                [InvoiceNumber] AS {nameof(Row.InvoiceNumber)},
                [CustomerId] AS {nameof(Row.CustomerId)},
                [OrderId] AS {nameof(Row.OrderId)},
                [Currency] AS {nameof(Row.Currency)},
                [TotalMinorUnits] AS {nameof(Row.TotalMinorUnits)},
                [PaidMinorUnits] AS {nameof(Row.PaidMinorUnits)},
                [CreditedMinorUnits] AS {nameof(Row.CreditedMinorUnits)},
                [ReversedMinorUnits] AS {nameof(Row.ReversedMinorUnits)},
                [Status] AS {nameof(Row.Status)},
                [DocumentStatus] AS {nameof(Row.DocumentStatus)},
                [IssuedAtUtc] AS {nameof(Row.IssuedAtUtc)},
                [DueDate] AS {nameof(Row.DueDate)},
                [CustomerNameSnapshot] AS {nameof(Row.CustomerNameSnapshot)},
                [StoreNameSnapshot] AS {nameof(Row.StoreNameSnapshot)},
                [VendorNameSnapshot] AS {nameof(Row.VendorNameSnapshot)},
                [RowVersion] AS {nameof(Row.RowVersion)}
            FROM [finance].[Invoices]
            WHERE [Id] > @After
              AND (@CustomerId IS NULL OR [CustomerId] = @CustomerId)
              AND (@Status IS NULL OR [Status] = @Status)
              AND (@IssuedFromUtc IS NULL OR [IssuedAtUtc] >= @IssuedFromUtc)
              AND (@IssuedToUtc IS NULL OR [IssuedAtUtc] <= @IssuedToUtc)
              AND (
                    @Search IS NULL
                    OR [InvoiceNumber] LIKE N'%' + @Search + N'%'
                    OR [CustomerNameSnapshot] LIKE N'%' + @Search + N'%'
                    OR [StoreNameSnapshot] LIKE N'%' + @Search + N'%'
                    OR [VendorNameSnapshot] LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), [Id]) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), [OrderId]) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), [CustomerId]) LIKE N'%' + @Search + N'%'
                  )
            ORDER BY [Id]
            """;
        return executor.QueryAsync<GetInvoicesQueryHandler.Row>(QueryConsistency.Strong, "finance.GetInvoices.List", sql, parameters, cancellationToken);
    }
}
