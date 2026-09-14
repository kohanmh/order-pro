using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Domain;

internal static class EngagementText
{
    public static Result<string> Required(string? value, int max, Error error)
    {
        string text = (value ?? string.Empty).Trim();
        if (text.Length is 0 || text.Length > max)
        {
            return Result.Failure<string>(error);
        }

        return text;
    }
}
