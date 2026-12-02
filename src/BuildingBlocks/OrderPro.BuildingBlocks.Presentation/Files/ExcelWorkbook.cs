using System.IO.Compression;
using System.Xml;

namespace OrderPro.BuildingBlocks.Presentation.Files;

public static class ExcelWorkbook
{
    private const string SpreadsheetNamespace = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string RelationshipsNamespace = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string SchemasOpenxmlformats = "http://schemas.openxmlformats.org/package/2006";

    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public static byte[] Write<T>(
        IEnumerable<T> items,
        IReadOnlyList<(string Header, Func<T, string?> Value)> columns,
        string sheetName = "Sheet1",
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentException.ThrowIfNullOrWhiteSpace(sheetName);
        if (sheetName.Length > 31 || sheetName.IndexOfAny([':', '\\', '/', '?', '*', '[', ']']) >= 0
            || sheetName.StartsWith('\'') || sheetName.EndsWith('\''))
        {
            throw new ArgumentException("The worksheet name is invalid.", nameof(sheetName));
        }

        cancellationToken.ThrowIfCancellationRequested();
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            WritePart(archive, "[Content_Types].xml",
                $"""
                <Types xmlns="{SchemasOpenxmlformats}/content-types">
                  <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
                  <Default Extension="xml" ContentType="application/xml"/>
                  <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
                  <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
                </Types>
                """);
            WritePart(archive, "_rels/.rels",                
                $"""
                <Relationships xmlns="{SchemasOpenxmlformats}/relationships">
                  <Relationship Id="rId1" Type="{RelationshipsNamespace}/officeDocument" Target="xl/workbook.xml"/>
                </Relationships>
                """);
            WriteWorkbookPart(archive, sheetName);
            WritePart(archive, "xl/_rels/workbook.xml.rels",
               $"""
                <Relationships xmlns="{SchemasOpenxmlformats}/relationships">
                  <Relationship Id="rId1" Type="{RelationshipsNamespace}/worksheet" Target="worksheets/sheet1.xml"/>
                </Relationships>
                """);

            using Stream sheet = archive.CreateEntry("xl/worksheets/sheet1.xml").Open();
            using var writer = XmlWriter.Create(sheet);
            writer.WriteStartElement("worksheet", SpreadsheetNamespace);
            writer.WriteStartElement("sheetData", SpreadsheetNamespace);
            writer.WriteStartElement("row", SpreadsheetNamespace);
            foreach ((string header, _) in columns)
            {
                WriteCell(writer, header);
            }

            writer.WriteEndElement();

            foreach (T item in items)
            {
                cancellationToken.ThrowIfCancellationRequested();
                writer.WriteStartElement("row", SpreadsheetNamespace);
                foreach ((_, Func<T, string?> value) in columns)
                {
                    WriteCell(writer, value(item));
                }

                writer.WriteEndElement();
            }

            writer.WriteEndElement();
            writer.WriteEndElement();
        }

        return buffer.ToArray();
    }

    private static void WritePart(ZipArchive archive, string name, string content)
    {
        using var writer = new StreamWriter(archive.CreateEntry(name).Open());
        writer.Write(content);
    }

    private static void WriteWorkbookPart(ZipArchive archive, string sheetName)
    {
        using Stream workbook = archive.CreateEntry("xl/workbook.xml").Open();
        using var writer = XmlWriter.Create(workbook);
        writer.WriteStartElement("workbook", SpreadsheetNamespace);
        writer.WriteStartElement("sheets", SpreadsheetNamespace);
        writer.WriteStartElement("sheet", SpreadsheetNamespace);
        writer.WriteAttributeString("name", sheetName);
        writer.WriteAttributeString("sheetId", "1");
        writer.WriteAttributeString("r", "id", RelationshipsNamespace, "rId1");
        writer.WriteEndElement();
        writer.WriteEndElement();
        writer.WriteEndElement();
    }

    private static void WriteCell(XmlWriter writer, string? value)
    {
        writer.WriteStartElement("c", SpreadsheetNamespace);
        writer.WriteAttributeString("t", "inlineStr");
        writer.WriteStartElement("is", SpreadsheetNamespace);
        writer.WriteStartElement("t", SpreadsheetNamespace);
        writer.WriteAttributeString("xml", "space", null, "preserve");
        writer.WriteString(value ?? string.Empty);
        writer.WriteEndElement();
        writer.WriteEndElement();
        writer.WriteEndElement();
    }
}
