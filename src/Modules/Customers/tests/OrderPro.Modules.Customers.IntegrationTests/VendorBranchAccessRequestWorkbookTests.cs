using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using DocumentFormat.OpenXml.Validation;
using OrderPro.BuildingBlocks.Presentation.Files;
using OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Queries.GetVendorBranchAccessRequests;
using OrderPro.Modules.Customers.Presentation.VendorBranchAccessRequests;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed class VendorBranchAccessRequestWorkbookTests
{
    [Fact]
    public void WritesNamesAndCodesAsInlineText()
    {
        var item = new VendorBranchAccessRequestItem(
            Guid.NewGuid(), "Store & Co", "=Customer", "Vendor", "0007", "0012", "در انتظار بررسی",
            "1405/09/11 11:30:00");

        byte[] bytes = ExcelWorkbook.Write(
            [item], ExportVendorBranchAccessRequests.Columns, "Access Requests", TestContext.Current.CancellationToken);
        using var buffer = new MemoryStream(bytes);
        using var document = SpreadsheetDocument.Open(buffer, isEditable: false);
        Assert.Empty(new OpenXmlValidator().Validate(document, TestContext.Current.CancellationToken));
        WorkbookPart workbook = Assert.IsType<WorkbookPart>(document.WorkbookPart);
        Sheet sheet = Assert.Single(workbook.Workbook.Descendants<Sheet>());
        Assert.Equal("Access Requests", sheet.Name?.Value);
        WorksheetPart part = Assert.IsType<WorksheetPart>(workbook.GetPartById(sheet.Id!));
        Row[] rows = [.. part.Worksheet.Descendants<Row>()];

        Assert.Equal(2, rows.Length);
        Assert.Equal(
            [item.Id.ToString("D"), "Store & Co", "=Customer", "Vendor", "0007", "0012", "در انتظار بررسی", "1405/09/11 11:30:00"],
            rows[1].Elements<Cell>().Select(cell => cell.InnerText));
        Assert.All(rows[1].Elements<Cell>(), cell => Assert.Equal(CellValues.InlineString, cell.DataType?.Value));
    }
}
