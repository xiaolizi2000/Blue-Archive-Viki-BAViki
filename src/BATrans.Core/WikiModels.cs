using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BATrans.Core;

/// <summary>一条档案字段（左标签右值）。</summary>
public sealed class WikiField
{
    public string Label { get; set; } = "";
    public string Value { get; set; } = "";
}

/// <summary>Wiki 里的一条记录：角色、学园、道具、乐曲或数据源。</summary>
public sealed class WikiRecord
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public List<string> Tags { get; set; } = new();
    public string Image { get; set; } = "";
    public List<WikiField> Fields { get; set; } = new();
    public string Body { get; set; } = "";
    public string Source { get; set; } = "";
    public string Search { get; set; } = "";

    public IEnumerable<string> AllText()
    {
        yield return Title;
        yield return Subtitle;
        foreach (var t in Tags) yield return t;
        foreach (var f in Fields) yield return f.Value;
    }

    public void BuildSearchIndex()
    {
        var sb = new StringBuilder(Title).Append(' ').Append(Subtitle).Append(' ').Append(Search);
        foreach (var t in Tags) sb.Append(' ').Append(t);
        foreach (var f in Fields) sb.Append(' ').Append(f.Value);
        Search = sb.ToString().ToLowerInvariant();
    }
}

/// <summary>一个分类（角色档案 / 学园 / 道具 …）。</summary>
public sealed class WikiCollection
{
    public string Id { get; set; } = "";
    public string Zh { get; set; } = "";
    public string En { get; set; } = "";
    public string Note { get; set; } = "";
    public List<WikiRecord> Records { get; set; } = new();
}

/// <summary>整本 Wiki 数据。</summary>
public sealed class WikiLibrary
{
    public string BuiltAt { get; set; } = "";
    public string Version { get; set; } = "1.0";
    public List<WikiCollection> Collections { get; set; } = new();

    private static readonly JsonSerializerOptions ReadOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static readonly JsonSerializerOptions WriteOpts = new()
    {
        WriteIndented = false,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static WikiLibrary Load(string path)
    {
        var lib = JsonSerializer.Deserialize<WikiLibrary>(File.ReadAllText(path), ReadOpts) ?? new WikiLibrary();
        foreach (var c in lib.Collections)
            foreach (var r in c.Records)
                r.BuildSearchIndex();
        return lib;
    }

    public WikiCollection? Get(string id) =>
        Collections.FirstOrDefault(c => c.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    public int TotalRecords => Collections.Sum(c => c.Records.Count);
}
