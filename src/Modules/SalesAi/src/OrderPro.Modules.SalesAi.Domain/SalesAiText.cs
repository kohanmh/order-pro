namespace OrderPro.Modules.SalesAi.Domain;

internal static class SalesAiText
{
    public static Guid? EmptyToNull(Guid? value) => value is null || value == Guid.Empty ? null : value;

    public static string Trim(string? value, int max)
    {
        string text = (value ?? string.Empty).Trim();
        return text.Length <= max ? text : text[..max];
    }

    public static string Slug(string value, int max)
    {
        char[] chars = [.. value.Where(static ch => char.IsAsciiLetterOrDigit(ch) || ch is '-' or '_')];
        string slug = new string(chars).ToLowerInvariant();
        if (slug.Length == 0)
        {
            slug = "policy";
        }

        return slug.Length <= max ? slug : slug[..max];
    }
}
