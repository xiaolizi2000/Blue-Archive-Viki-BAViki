using System.Text.Json.Serialization;

namespace BATrans.Core;

/// <summary>一个大分类（大块），内部包含若干小分类（小块）与词条。</summary>
public sealed class CategoryBlock
{
    [JsonPropertyName("order")] public int Order { get; set; }
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("zh")] public string Zh { get; set; } = "";
    [JsonPropertyName("en")] public string En { get; set; } = "";
    [JsonPropertyName("desc")] public string? Desc { get; set; }
    [JsonPropertyName("subs")] public List<SubCategory> Subs { get; set; } = new();
    [JsonPropertyName("entries")] public List<TermEntry> Entries { get; set; } = new();

    [JsonIgnore] public string Title => string.IsNullOrWhiteSpace(En) ? Zh : $"{Zh}";

    public override string ToString() => Zh;
}

/// <summary>一个小分类（小块）。</summary>
public sealed class SubCategory
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("zh")] public string Zh { get; set; } = "";
    [JsonPropertyName("en")] public string En { get; set; } = "";

    public override string ToString() => Zh;
}

/// <summary>一条四语术语：中文（简中） / English / 日本語 / 한국어。</summary>
public sealed class TermEntry
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("sub")] public string Sub { get; set; } = "";
    [JsonPropertyName("zh")] public string Zh { get; set; } = "";
    /// <summary>中文的其他译法：国际服（繁中）、民间、黑话，用 “ / ” 分隔。</summary>
    [JsonPropertyName("zhAlt")] public string? ZhAlt { get; set; }
    [JsonPropertyName("en")] public string En { get; set; } = "";
    [JsonPropertyName("ja")] public string Ja { get; set; } = "";
    [JsonPropertyName("ko")] public string Ko { get; set; } = "";
    [JsonPropertyName("note")] public string? Note { get; set; }
    /// <summary>官方 / 官方·简中 / 官方·国际服 / 官方+社区 / 社区。</summary>
    [JsonPropertyName("source")] public string Source { get; set; } = "官方";
    [JsonPropertyName("tags")] public List<string>? Tags { get; set; }

    // 角色类词条专用：全名（姓+名）与结构化资料，其余类型留空
    [JsonPropertyName("fullZh")] public string? FullZh { get; set; }
    [JsonPropertyName("fullJa")] public string? FullJa { get; set; }
    [JsonPropertyName("fullKo")] public string? FullKo { get; set; }
    [JsonPropertyName("fullEn")] public string? FullEn { get; set; }
    /// <summary>资料串，如 “★3 · 限定 · Spine CH0069 · 皮肤 2”。</summary>
    [JsonPropertyName("meta")] public string? Meta { get; set; }

    // 加载时回填，不写入 JSON
    [JsonIgnore] public string BlockId { get; set; } = "";
    [JsonIgnore] public string BlockZh { get; set; } = "";
    [JsonIgnore] public string SubZh { get; set; } = "";

    [JsonIgnore] public string Location => $"{BlockZh} / {SubZh}";
    [JsonIgnore] public bool IsOfficial => Source.StartsWith("官方", StringComparison.Ordinal);
    [JsonIgnore] public string ZhDisplay => string.IsNullOrWhiteSpace(ZhAlt) ? Zh : $"{Zh}（{ZhAlt}）";
    [JsonIgnore] public bool HasFull => !string.IsNullOrWhiteSpace(FullZh) || !string.IsNullOrWhiteSpace(FullJa);
    /// <summary>全名一行显示：中｜日｜韩｜英。</summary>
    [JsonIgnore] public string FullDisplay =>
        string.Join("｜", new[] { FullZh, FullJa, FullKo, FullEn }
            .Where(s => !string.IsNullOrWhiteSpace(s)));

    public IEnumerable<string> SearchableFields()
    {
        yield return Zh;
        if (!string.IsNullOrEmpty(ZhAlt)) yield return ZhAlt;
        yield return En;
        yield return Ja;
        yield return Ko;
        if (!string.IsNullOrEmpty(Note)) yield return Note;
        if (!string.IsNullOrEmpty(FullZh)) yield return FullZh;
        if (!string.IsNullOrEmpty(FullJa)) yield return FullJa;
        if (!string.IsNullOrEmpty(FullKo)) yield return FullKo;
        if (!string.IsNullOrEmpty(FullEn)) yield return FullEn;
        if (Tags is not null)
            foreach (var t in Tags) yield return t;
    }
}
