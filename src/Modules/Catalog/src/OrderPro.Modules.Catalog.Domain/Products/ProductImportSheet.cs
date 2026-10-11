namespace OrderPro.Modules.Catalog.Domain.Products;

/// <summary>
/// File-level checks for a product import, aligned with the Python
/// <c>ProductResource</c> columns: the whole file is rejected when a required
/// column is missing, a SKU repeats, or a price is negative.
/// </summary>
public static class ProductImportSheet
{
    public static readonly string[] RequiredColumns =
    [
        "name",
        "slug",
        "sku",
        "barcode",
        "brand_name",
        "description",
        "unit",
        "min_order_quantity",
        "max_order_quantity",
        "pack_size",
        "pieces_per_carton",
        "price",
        "is_active",
        "is_featured",
        "sort_order"
    ];

    public static ProductImportRead Read(string? csv)
    {
        List<string> issues = [];
        if (string.IsNullOrWhiteSpace(csv))
        {
            issues.Add("missing_column|name");
            return new ProductImportRead(issues, []);
        }

        List<string[]> table = ParseTable(csv);
        if (table.Count == 0)
        {
            issues.Add("missing_column|name");
            return new ProductImportRead(issues, []);
        }

        string[] header = table[0].Select(cell => cell.Trim().TrimStart('\uFEFF').ToLowerInvariant()).ToArray();
        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < header.Length; i++)
        {
            if (header[i].Length > 0 && !index.ContainsKey(header[i]))
            {
                index[header[i]] = i;
            }
        }

        foreach (string column in RequiredColumns)
        {
            if (!index.ContainsKey(column))
            {
                issues.Add($"missing_column|{column}");
            }
        }

        var seenSku = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        List<ProductImportRow> rows = [];
        bool shapeOk = issues.Count == 0;

        for (int line = 1; line < table.Count; line++)
        {
            string[] cells = table[line];
            if (cells.All(cell => string.IsNullOrWhiteSpace(cell)))
            {
                continue;
            }

            int rowNumber = line + 1;
            string Cell(string column) =>
                index.TryGetValue(column, out int at) && at < cells.Length
                    ? cells[at].Trim()
                    : string.Empty;

            string sku = Cell("sku");
            if (index.ContainsKey("sku"))
            {
                if (sku.Length == 0)
                {
                    issues.Add($"invalid_sku|{rowNumber}|sku");
                }
                else if (!seenSku.Add(sku))
                {
                    issues.Add($"duplicate_sku|{rowNumber}|sku");
                }
            }

            if (index.ContainsKey("price") && Cell("price").Length > 0)
            {
                if (!decimal.TryParse(Cell("price"), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out decimal price))
                {
                    issues.Add($"invalid_number|{rowNumber}|price");
                }
                else if (price < 0)
                {
                    issues.Add($"negative_price|{rowNumber}|price");
                }
            }

            if (!shapeOk)
            {
                continue;
            }

            if (!TryUnit(Cell("unit"), out ProductUnit unit))
            {
                issues.Add($"invalid_unit|{rowNumber}|unit");
                continue;
            }

            if (!TryInt(Cell("min_order_quantity"), 1, out int minimum)
                || !TryInt(Cell("max_order_quantity"), 0, out int maximum)
                || !TryInt(Cell("pack_size"), 1, out int packSize)
                || !TryInt(Cell("pieces_per_carton"), 0, out int pieces)
                || !TryInt(Cell("sort_order"), 0, out int sortOrder))
            {
                issues.Add($"invalid_number|{rowNumber}|min_order_quantity");
                continue;
            }

            if (!TryDecimal(Cell("price"), 0m, out decimal basePrice))
            {
                issues.Add($"invalid_number|{rowNumber}|price");
                continue;
            }

            if (Cell("name").Length == 0 || Cell("slug").Length == 0)
            {
                issues.Add($"invalid_sku|{rowNumber}|name");
                continue;
            }

            rows.Add(new ProductImportRow(
                rowNumber,
                Cell("name"),
                Cell("slug"),
                sku,
                EmptyToNull(Cell("barcode")),
                EmptyToNull(Cell("brand_name")),
                EmptyToNull(Cell("description")),
                unit,
                minimum,
                maximum,
                packSize,
                pieces,
                basePrice,
                EmptyToNull(Cell("is_active")),
                TryBool(Cell("is_featured")),
                sortOrder));
        }

        if (issues.Count > 0)
        {
            return new ProductImportRead(issues, []);
        }

        return new ProductImportRead([], rows);
    }

    public static string Format(IReadOnlyList<string> issues) =>
        string.Join('\n', issues);

    private static bool TryUnit(string raw, out ProductUnit unit)
    {
        if (Enum.TryParse(raw, true, out unit) && Enum.IsDefined(unit))
        {
            return true;
        }

        unit = raw.Trim().ToLowerInvariant() switch
        {
            "kg" => ProductUnit.Kg,
            "g" => ProductUnit.G,
            "l" => ProductUnit.L,
            "ml" => ProductUnit.Ml,
            "box" => ProductUnit.Box,
            "pack" => ProductUnit.Pack,
            "carton" => ProductUnit.Carton,
            "piece" => ProductUnit.Piece,
            _ => (ProductUnit)(-1)
        };

        return Enum.IsDefined(unit);
    }

    private static bool TryInt(string raw, int fallback, out int value)
    {
        if (raw.Length == 0)
        {
            value = fallback;
            return true;
        }

        return int.TryParse(raw, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out value);
    }

    private static bool TryDecimal(string raw, decimal fallback, out decimal value)
    {
        if (raw.Length == 0)
        {
            value = fallback;
            return true;
        }

        return decimal.TryParse(raw, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out value);
    }

    private static bool TryBool(string raw)
    {
        string value = raw.Trim().ToLowerInvariant();
        return value is "1" or "true" or "t" or "yes" or "y";
    }

    private static string? EmptyToNull(string raw) =>
        raw.Length == 0 ? null : raw;

    private static List<string[]> ParseTable(string csv)
    {
        List<string[]> rows = [];
        List<string> cells = [];
        var current = new System.Text.StringBuilder();
        bool quoted = false;
        string text = csv.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');

        void EndCell()
        {
            cells.Add(current.ToString());
            current.Clear();
        }

        void EndRow()
        {
            EndCell();
            if (cells.Any(cell => cell.Trim().Length > 0))
            {
                rows.Add([.. cells]);
            }

            cells.Clear();
        }

        int i = 0;
        while (i < text.Length)
        {
            char ch = text[i];
            i++;
            if (quoted)
            {
                if (ch == '"')
                {
                    if (i < text.Length && text[i] == '"')
                    {
                        current.Append('"');
                        i++;
                    }
                    else
                    {
                        quoted = false;
                    }
                }
                else
                {
                    current.Append(ch);
                }

                continue;
            }

            switch (ch)
            {
                case '"':
                    quoted = true;
                    break;
                case ',':
                    EndCell();
                    break;
                case '\n':
                    EndRow();
                    break;
                default:
                    current.Append(ch);
                    break;
            }
        }

        if (current.Length > 0 || cells.Count > 0)
        {
            EndRow();
        }

        return rows;
    }
}

public sealed record ProductImportRead(
    IReadOnlyList<string> Issues,
    IReadOnlyList<ProductImportRow> Rows);

public sealed record ProductImportRow(
    int RowNumber,
    string Name,
    string Slug,
    string Sku,
    string? Barcode,
    string? BrandName,
    string? Description,
    ProductUnit Unit,
    int MinOrderQuantity,
    int MaxOrderQuantity,
    int PackSize,
    int PiecesPerCarton,
    decimal Price,
    string? IsActiveRaw,
    bool IsFeatured,
    int SortOrder);
