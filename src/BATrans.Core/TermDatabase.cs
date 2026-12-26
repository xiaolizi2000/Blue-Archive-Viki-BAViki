using System.Text.Json;

namespace BATrans.Core;

/// <summary>词库：按 “大块 → 小块 → 词条” 组织，全部来自 data/*.json。</summary>
public sealed class TermDatabase
{
    private readonly List<CategoryBlock> _blocks;
    private readonly List<TermEntry> _entries;
    private readonly Dictionary<string, CategoryBlock> _blockMap = new(StringComparer.OrdinalIgnoreCase);

    public string SourceDirectory { get; }
    public IReadOnlyList<CategoryBlock> Blocks => _blocks;
    public IReadOnlyList<TermEntry> Entries => _entries;
    public int Count => _entries.Count;

    private TermDatabase(string dir, List<CategoryBlock> blocks, List<TermEntry> entries)
    {
        SourceDirectory = dir;
        _blocks = blocks;
        _entries = entries;
        foreach (var b in blocks) _blockMap[b.Id] = b;
    }

    public CategoryBlock? BlockOf(TermEntry e) =>
        _blockMap.TryGetValue(e.BlockId, out var b) ? b : null;

    public int CountOf(CategoryBlock block) => block.Entries.Count;
    public int CountOf(CategoryBlock block, SubCategory sub) =>
        block.Entries.Count(x => string.Equals(x.Sub, sub.Id, StringComparison.OrdinalIgnoreCase));

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static TermDatabase Load(string directory)
    {
        if (!Directory.Exists(directory))
            throw new DirectoryNotFoundException($"找不到数据目录：{directory}");

        var files = Directory.GetFiles(directory, "*.json", SearchOption.TopDirectoryOnly)
                             .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                             .ToList();
        if (files.Count == 0)
            throw new FileNotFoundException($"数据目录里没有 JSON：{directory}");

        var blocks = new List<CategoryBlock>();
        foreach (var file in files)
        {
            string json;
            try
            {
                json = File.ReadAllText(file);
            }
            catch (Exception ex)
            {
                throw new InvalidDataException($"读取 {Path.GetFileName(file)} 失败：{ex.Message}", ex);
            }

            CategoryBlock? block;
            try
            {
                block = JsonSerializer.Deserialize<CategoryBlock>(json, JsonOpts);
            }
            catch (JsonException ex)
            {
                throw new InvalidDataException($"{Path.GetFileName(file)} 不是合法 JSON：{ex.Message}", ex);
            }

            if (block is null) continue;
            if (string.IsNullOrWhiteSpace(block.Id))
                throw new InvalidDataException($"{Path.GetFileName(file)} 缺少 id 字段。");

            foreach (var sub in block.Subs)
                if (string.IsNullOrWhiteSpace(sub.Id))
                    throw new InvalidDataException($"{Path.GetFileName(file)} 中有一个小块缺少 id。");

            blocks.Add(block);
        }

        blocks = blocks.OrderBy(b => b.Order).ThenBy(b => b.Id, StringComparer.OrdinalIgnoreCase).ToList();

        var entries = new List<TermEntry>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var block in blocks)
        {
            var subs = block.Subs.ToDictionary(s => s.Id, s => s, StringComparer.OrdinalIgnoreCase);
            foreach (var e in block.Entries)
            {
                if (string.IsNullOrWhiteSpace(e.Id))
                    throw new InvalidDataException($"「{block.Zh}」中有词条缺少 id。");
                if (!seen.Add(e.Id))
                    throw new InvalidDataException($"词条 id 重复：{e.Id}");
                if (!subs.TryGetValue(e.Sub, out var sub))
                    throw new InvalidDataException($"词条 {e.Id} 引用了不存在的小块：{e.Sub}");

                e.BlockId = block.Id;
                e.BlockZh = block.Zh;
                e.SubZh = sub.Zh;
                entries.Add(e);
            }
        }

        return new TermDatabase(directory, blocks, entries);
    }

    /// <summary>数据体检：返回问题清单（空表示通过）。</summary>
    public List<string> Validate()
    {
        var issues = new List<string>();
        foreach (var b in _blocks)
        {
            if (b.Subs.Count == 0) issues.Add($"「{b.Zh}」没有小块。");
            if (b.Entries.Count == 0) issues.Add($"「{b.Zh}」没有词条。");
            foreach (var s in b.Subs)
                if (!b.Entries.Any(e => string.Equals(e.Sub, s.Id, StringComparison.OrdinalIgnoreCase)))
                    issues.Add($"「{b.Zh} / {s.Zh}」是空块。");
        }

        foreach (var e in _entries)
        {
            if (string.IsNullOrWhiteSpace(e.Zh)) issues.Add($"{e.Id}：中文为空。");
            if (string.IsNullOrWhiteSpace(e.En)) issues.Add($"{e.Id}：英文为空。");
            if (string.IsNullOrWhiteSpace(e.Ja)) issues.Add($"{e.Id}：日文为空。");
            if (string.IsNullOrWhiteSpace(e.Ko)) issues.Add($"{e.Id}：韩文为空。");
        }
        return issues;
    }

    public Dictionary<string, int> Statistics()
    {
        var d = new Dictionary<string, int> { ["大块"] = _blocks.Count, ["小块"] = _blocks.Sum(b => b.Subs.Count), ["词条"] = _entries.Count };
        foreach (var b in _blocks) d[b.Zh] = b.Entries.Count;
        return d;
    }
}
