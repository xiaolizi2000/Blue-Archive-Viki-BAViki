namespace BATrans.Core;

/// <summary>四语模糊检索：空格分隔的多个关键词之间是“与”关系。</summary>
public static class TermSearch
{
    public static IReadOnlyList<TermEntry> Query(IEnumerable<TermEntry> source, string? text, bool officialOnly = false)
    {
        var tokens = Tokenize(text);
        IEnumerable<TermEntry> q = source;

        if (officialOnly) q = q.Where(e => e.IsOfficial);
        if (tokens.Count == 0) return q.ToList();

        return q.Where(e => tokens.All(t => Match(e, t))).ToList();
    }

    private static bool Match(TermEntry e, string token)
    {
        foreach (var field in e.SearchableFields())
            if (field.Contains(token, StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    public static List<string> Tokenize(string? text)
    {
        var list = new List<string>();
        if (string.IsNullOrWhiteSpace(text)) return list;
        var normalized = text.Replace('\u3000', ' ').Trim();
        foreach (var part in normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            list.Add(part);
        return list;
    }

    /// <summary>高亮命中片段，返回 (文本, 是否命中)。供界面着色使用。</summary>
    public static bool Hit(string? text, IReadOnlyList<string> tokens)
    {
        if (string.IsNullOrEmpty(text) || tokens.Count == 0) return false;
        return tokens.Any(t => text.Contains(t, StringComparison.OrdinalIgnoreCase));
    }
}
