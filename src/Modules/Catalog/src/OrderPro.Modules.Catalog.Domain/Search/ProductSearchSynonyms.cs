namespace OrderPro.Modules.Catalog.Domain.Search;

/// <summary>
/// Manageable colloquial → catalog search rewrites (collapsed Persian tokens).
/// Keys and values use <see cref="PersianSearchNormalizer.NormalizeCollapsed"/> form (no spaces).
/// Extend this catalog (or replace with a DB-backed store later) without changing callers.
/// </summary>
public static class ProductSearchSynonyms
{
    // Longest keys first when applying.
    private static readonly (string Key, string Replacement)[] Aliases =
    [
        ("نوشابهمشکیبزرگ", "کولا خانواده"),
        ("نوشابهسیاهبزرگ", "کولا خانواده"),
        ("نوشابهمشکی", "کولا"),
        ("نوشابهسیاه", "کولا"),
        ("نوشابهخانواده", "کولا خانواده"),
        ("کوکاکولا", "کوکا"),
        ("پپسیکولا", "پپسی"),
        ("روغنجامد", "روغن جامد"),
        ("روغنمایع", "روغن مایع"),
        ("یککیلویی", "1کیلو"),
        ("۱کیلویی", "1کیلو"),
        ("1کیلویی", "1کیلو"),
        ("یککیلو", "1کیلو"),
        ("نیمکیلویی", "500گرم"),
        ("نیمکیلو", "500گرم"),
        ("شیریخی", "شیر"),
        ("شیرساده", "شیر")
    ];

    /// <summary>
    /// Rewrites a free-text search term so storefront / id search hit catalog names.
    /// Returns the original term when no alias matches.
    /// </summary>
    public static string Rewrite(string? searchTerm)
    {
        if (string.IsNullOrWhiteSpace(searchTerm))
        {
            return string.Empty;
        }

        string trimmed = searchTerm.Trim();
        string collapsed = PersianSearchNormalizer.NormalizeCollapsed(trimmed);
        if (collapsed.Length == 0)
        {
            return trimmed;
        }

        string rewritten = collapsed;
        foreach ((string key, string replacement) in Aliases.OrderByDescending(item => item.Key.Length))
        {
            if (rewritten.Contains(key, StringComparison.Ordinal))
            {
                rewritten = rewritten.Replace(key, PersianSearchNormalizer.NormalizeCollapsed(replacement), StringComparison.Ordinal);
            }
        }

        return rewritten == collapsed ? trimmed : rewritten;
    }
}
