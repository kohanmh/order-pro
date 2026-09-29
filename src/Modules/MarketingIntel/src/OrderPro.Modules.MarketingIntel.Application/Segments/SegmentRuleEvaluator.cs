using System.Text.Json;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Segments;

internal static class SegmentRuleEvaluator
{
    public static SegmentPreview Evaluate(
        string ruleJson,
        IReadOnlyList<CustomerEvent> events,
        IReadOnlyList<CustomerScore> scores,
        DateTime now)
    {
        var notes = new List<string>();
        JsonElement root;
        try
        {
            root = JsonDocument.Parse(string.IsNullOrWhiteSpace(ruleJson) ? "{}" : ruleJson).RootElement;
        }
        catch (JsonException)
        {
            return new SegmentPreview(0, [], ["invalid-json"], []);
        }

        string logic = root.TryGetProperty("logic", out JsonElement logicElement)
            && logicElement.ValueKind == JsonValueKind.String
            ? logicElement.GetString() ?? "and"
            : "and";
        JsonElement rules = root.TryGetProperty("rules", out JsonElement rulesElement)
            && rulesElement.ValueKind == JsonValueKind.Array
            ? rulesElement
            : default;

        var candidates = new HashSet<Guid>();
        foreach (CustomerEvent item in events)
        {
            if (item.UserId is Guid user)
            {
                candidates.Add(user);
            }
        }

        foreach (CustomerScore item in scores)
        {
            candidates.Add(item.UserId);
        }

        CollectExplicitIds(rules, candidates);

        var matched = new List<Guid>();
        foreach (Guid userId in candidates)
        {
            if (Matches(userId, logic, rules, events, scores, now, notes))
            {
                matched.Add(userId);
            }
        }

        return new SegmentPreview(matched.Count, matched.Take(20).ToArray(), notes, matched);
    }

    private static void CollectExplicitIds(JsonElement rules, HashSet<Guid> candidates)
    {
        if (rules.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (JsonElement rule in rules.EnumerateArray())
        {
            if (!rule.TryGetProperty("field", out JsonElement field) || field.GetString() != "customer.id")
            {
                continue;
            }

            if (rule.TryGetProperty("value", out JsonElement value))
            {
                AddIds(value, candidates);
            }
        }
    }

    private static void AddIds(JsonElement value, HashSet<Guid> candidates)
    {
        if (value.ValueKind == JsonValueKind.String && Guid.TryParse(value.GetString(), out Guid id) && id != Guid.Empty)
        {
            candidates.Add(id);
        }
        else if (value.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in value.EnumerateArray())
            {
                AddIds(item, candidates);
            }
        }
    }

    private static bool Matches(
        Guid userId,
        string logic,
        JsonElement rules,
        IReadOnlyList<CustomerEvent> events,
        IReadOnlyList<CustomerScore> scores,
        DateTime now,
        List<string> notes)
    {
        if (rules.ValueKind != JsonValueKind.Array || rules.GetArrayLength() == 0)
        {
            return true;
        }

        var results = new List<bool>();
        foreach (JsonElement rule in rules.EnumerateArray())
        {
            string field = rule.TryGetProperty("field", out JsonElement fieldElement)
                ? fieldElement.GetString() ?? string.Empty
                : string.Empty;
            if (field.StartsWith("rfm.", StringComparison.Ordinal) || field == "orders.count_days")
            {
                notes.Add($"{field}-skipped");
                results.Add(true);
                continue;
            }

            results.Add(EvaluateRule(userId, rule, events, scores, now));
        }

        return string.Equals(logic, "or", StringComparison.OrdinalIgnoreCase)
            ? results.Exists(item => item)
            : results.TrueForAll(item => item);
    }

    private static bool EvaluateRule(
        Guid userId,
        JsonElement rule,
        IReadOnlyList<CustomerEvent> events,
        IReadOnlyList<CustomerScore> scores,
        DateTime now)
    {
        string field = rule.TryGetProperty("field", out JsonElement fieldElement)
            ? fieldElement.GetString() ?? string.Empty
            : string.Empty;
        string op = rule.TryGetProperty("op", out JsonElement opElement)
            ? opElement.GetString() ?? "eq"
            : "eq";
        JsonElement value = rule.TryGetProperty("value", out JsonElement valueElement) ? valueElement : default;
        int days = 30;
        if (rule.TryGetProperty("params", out JsonElement parameters)
            && parameters.TryGetProperty("days", out JsonElement daysElement)
            && daysElement.TryGetInt32(out int parsedDays)
            && parsedDays > 0)
        {
            days = parsedDays;
        }

        if (field == "customer.id")
        {
            return CompareGuid(userId, op, value);
        }

        if (field == "events.has_type")
        {
            string eventName = value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : string.Empty;
            DateTime since = now.AddDays(-days);
            bool has = events.Any(item =>
                item.UserId == userId
                && string.Equals(item.Name, eventName, StringComparison.OrdinalIgnoreCase)
                && item.OccurredAtUtc >= since);
            return op == "neq" ? !has : has;
        }

        if (field.StartsWith("scores.", StringComparison.Ordinal))
        {
            string name = field["scores.".Length..] switch
            {
                "churn" => "churn_score",
                "propensity" => "propensity_score",
                "clv" => "clv_proxy",
                _ => field["scores.".Length..]
            };
            CustomerScore? score = scores.FirstOrDefault(item => item.UserId == userId && item.ScoreName == name);
            decimal left = score?.Value ?? 0;
            decimal right = value.ValueKind == JsonValueKind.Number ? value.GetDecimal() : 0;
            return CompareDecimal(left, op, right);
        }

        return false;
    }

    private static bool CompareGuid(Guid left, string op, JsonElement value)
    {
        if (op == "in")
        {
            if (value.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            foreach (JsonElement item in value.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String
                    && Guid.TryParse(item.GetString(), out Guid id)
                    && id == left)
                {
                    return true;
                }
            }

            return false;
        }

        if (value.ValueKind != JsonValueKind.String || !Guid.TryParse(value.GetString(), out Guid single))
        {
            return false;
        }

        return op == "neq" ? left != single : left == single;
    }

    private static bool CompareDecimal(decimal left, string op, decimal right) =>
        op switch
        {
            "neq" => left != right,
            "gt" => left > right,
            "gte" => left >= right,
            "lt" => left < right,
            "lte" => left <= right,
            _ => left == right
        };
}
