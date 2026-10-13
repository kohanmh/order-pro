using System.Globalization;
using System.Text.Json;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Segments;

internal static class SegmentRuleEvaluator
{
    public static SegmentPreview Evaluate(
        string ruleJson,
        IReadOnlyList<CustomerEvent> events,
        IReadOnlyList<CustomerScore> scores,
        DateTime now,
        IReadOnlyList<CustomerRfm>? rfm = null,
        IReadOnlyDictionary<Guid, int>? orderCountsByCustomer = null,
        IReadOnlyDictionary<Guid, int>? orderCountsByUser = null)
    {
        IReadOnlyList<CustomerRfm> rfmRows = rfm ?? [];
        IReadOnlyDictionary<Guid, int> byCustomer = orderCountsByCustomer ?? new Dictionary<Guid, int>();
        IReadOnlyDictionary<Guid, int> byUser = orderCountsByUser ?? new Dictionary<Guid, int>();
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

            if (item.CustomerId is Guid customer)
            {
                candidates.Add(customer);
            }
        }

        foreach (CustomerScore item in scores)
        {
            candidates.Add(item.UserId);
        }

        foreach (CustomerRfm item in rfmRows)
        {
            candidates.Add(item.CustomerId);
            if (item.UserId is Guid user)
            {
                candidates.Add(user);
            }
        }

        CollectExplicitIds(rules, candidates);

        var matched = new List<Guid>();
        foreach (Guid userId in candidates)
        {
            if (Matches(userId, logic, rules, events, scores, now, rfmRows, byCustomer, byUser))
            {
                matched.Add(userId);
            }
        }

        return new SegmentPreview(matched.Count, matched.Take(20).ToArray(), notes, matched);
    }

    public static int ExtractOrderCountDays(string ruleJson)
    {
        try
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(ruleJson) ? "{}" : ruleJson);
            if (!document.RootElement.TryGetProperty("rules", out JsonElement rules)
                || rules.ValueKind != JsonValueKind.Array)
            {
                return 90;
            }

            foreach (JsonElement rule in rules.EnumerateArray())
            {
                string field = rule.TryGetProperty("field", out JsonElement fieldElement)
                    ? fieldElement.GetString() ?? string.Empty
                    : string.Empty;
                if (field != "orders.count_days")
                {
                    continue;
                }

                if (rule.TryGetProperty("params", out JsonElement parameters)
                    && parameters.TryGetProperty("days", out JsonElement daysElement)
                    && daysElement.TryGetInt32(out int parsed)
                    && parsed > 0)
                {
                    return parsed;
                }

                return 90;
            }
        }
        catch (JsonException)
        {
            return 90;
        }

        return 90;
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
        IReadOnlyList<CustomerRfm> rfm,
        IReadOnlyDictionary<Guid, int> orderCountsByCustomer,
        IReadOnlyDictionary<Guid, int> orderCountsByUser)
    {
        if (rules.ValueKind != JsonValueKind.Array || rules.GetArrayLength() == 0)
        {
            return true;
        }

        var results = new List<bool>();
        foreach (JsonElement rule in rules.EnumerateArray())
        {
            results.Add(EvaluateRule(userId, rule, events, scores, now, rfm, orderCountsByCustomer, orderCountsByUser));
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
        DateTime now,
        IReadOnlyList<CustomerRfm> rfmRows,
        IReadOnlyDictionary<Guid, int> orderCountsByCustomer,
        IReadOnlyDictionary<Guid, int> orderCountsByUser)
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
                (item.UserId == userId || item.CustomerId == userId)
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
            return CompareDecimal(left, op, right, value);
        }

        if (field.StartsWith("rfm.", StringComparison.Ordinal))
        {
            CustomerRfm? rfm = rfmRows.FirstOrDefault(item => item.CustomerId == userId || item.UserId == userId);
            return EvaluateRfm(rfm, field["rfm.".Length..], op, value);
        }

        if (field == "orders.count_days")
        {
            int count = LookupCount(userId, orderCountsByCustomer, orderCountsByUser);
            return CompareInt(count, op, value);
        }

        return false;
    }

    private static int LookupCount(
        Guid id,
        IReadOnlyDictionary<Guid, int> orderCountsByCustomer,
        IReadOnlyDictionary<Guid, int> orderCountsByUser)
    {
        if (orderCountsByCustomer.TryGetValue(id, out int byCustomer))
        {
            return byCustomer;
        }

        return orderCountsByUser.TryGetValue(id, out int byUser) ? byUser : 0;
    }

    private static bool EvaluateRfm(CustomerRfm? rfm, string field, string op, JsonElement value)
    {
        if (rfm is null)
        {
            return field == "segment_label"
                ? CompareString(string.Empty, op, value)
                : CompareDecimal(0, op, DecimalValue(value), value);
        }

        return field switch
        {
            "segment_label" => CompareString(rfm.SegmentLabel, op, value),
            "monetary" => CompareDecimal(rfm.Monetary, op, DecimalValue(value), value),
            "recency_days" => CompareInt(rfm.RecencyDays, op, value),
            "frequency" => CompareInt(rfm.Frequency, op, value),
            "r_score" => CompareInt(rfm.RScore, op, value),
            "f_score" => CompareInt(rfm.FScore, op, value),
            "m_score" => CompareInt(rfm.MScore, op, value),
            _ => false
        };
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

    private static bool CompareDecimal(decimal left, string op, decimal right, JsonElement value) =>
        op switch
        {
            "in" => ContainsDecimal(left, value),
            "neq" => left != right,
            "gt" => left > right,
            "gte" => left >= right,
            "lt" => left < right,
            "lte" => left <= right,
            _ => left == right
        };

    private static bool CompareInt(int left, string op, JsonElement value)
    {
        if (op == "in")
        {
            return ContainsInt(left, value);
        }

        int right = IntValue(value);
        return op switch
        {
            "neq" => left != right,
            "gt" => left > right,
            "gte" => left >= right,
            "lt" => left < right,
            "lte" => left <= right,
            _ => left == right
        };
    }

    private static bool CompareString(string left, string op, JsonElement value)
    {
        if (op == "in")
        {
            return ContainsString(left, value);
        }

        string right = value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : value.ToString();
        int cmp = string.Compare(left, right, StringComparison.OrdinalIgnoreCase);
        return op switch
        {
            "neq" => cmp != 0,
            "gt" => cmp > 0,
            "gte" => cmp >= 0,
            "lt" => cmp < 0,
            "lte" => cmp <= 0,
            _ => cmp == 0
        };
    }

    private static bool ContainsDecimal(decimal left, JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        foreach (JsonElement item in value.EnumerateArray())
        {
            if (left == DecimalValue(item))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsInt(int left, JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        foreach (JsonElement item in value.EnumerateArray())
        {
            if (left == IntValue(item))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsString(string left, JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        foreach (JsonElement item in value.EnumerateArray())
        {
            string right = item.ValueKind == JsonValueKind.String ? item.GetString() ?? string.Empty : item.ToString();
            if (string.Equals(left, right, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static decimal DecimalValue(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Number)
        {
            return value.GetDecimal();
        }

        if (value.ValueKind == JsonValueKind.String
            && decimal.TryParse(value.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out decimal parsed))
        {
            return parsed;
        }

        return 0;
    }

    private static int IntValue(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Number)
        {
            return value.TryGetInt32(out int number) ? number : (int)value.GetDecimal();
        }

        if (value.ValueKind == JsonValueKind.String
            && int.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
        {
            return parsed;
        }

        return 0;
    }
}
