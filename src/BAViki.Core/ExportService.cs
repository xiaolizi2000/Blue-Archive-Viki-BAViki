using System.Text;

namespace BAViki.Core;

/// <summary>导出为 CSV / Markdown，便于贴进表格或文档。</summary>
public static class ExportService
{
    private static readonly string[] Header =
    {
        "大块", "小块", "中文", "其他中文译名", "English", "日本語", "한국어",
        "全名·中", "全名·日", "全名·韩", "全名·英", "备注", "资料", "来源", "编号"
    };

    public static string ExportCsv(TermDatabase db, string path)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", Header.Select(Csv)));
        foreach (var block in db.Blocks)
        {
            foreach (var e in block.Entries)
            {
                sb.AppendLine(string.Join(",", new[]
                {
                    block.Zh, e.SubZh, e.Zh, e.ZhAlt ?? "", e.En, e.Ja, e.Ko,
                    e.FullZh ?? "", e.FullJa ?? "", e.FullKo ?? "", e.FullEn ?? "",
                    e.Note ?? "", e.Meta ?? "", e.Source, e.Id
                }.Select(Csv)));
            }
        }
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
        return path;
    }

    /// <summary>导出成单个 JSON 数组，字段与数据文件一致，便于二次开发直接吃。</summary>
    public static string ExportJson(TermDatabase db, string path)
    {
        var rows = db.Blocks.SelectMany(b => b.Entries.Select(e => new Dictionary<string, object?>
        {
            ["block"] = b.Id,
            ["blockZh"] = b.Zh,
            ["sub"] = e.Sub,
            ["subZh"] = e.SubZh,
            ["id"] = e.Id,
            ["zh"] = e.Zh,
            ["zhAlt"] = e.ZhAlt,
            ["en"] = e.En,
            ["ja"] = e.Ja,
            ["ko"] = e.Ko,
            ["fullZh"] = e.FullZh,
            ["fullJa"] = e.FullJa,
            ["fullKo"] = e.FullKo,
            ["fullEn"] = e.FullEn,
            ["note"] = e.Note,
            ["meta"] = e.Meta,
            ["source"] = e.Source
        })).ToList();

        var json = System.Text.Json.JsonSerializer.Serialize(rows, new System.Text.Json.JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        });
        File.WriteAllText(path, json, new UTF8Encoding(false));
        return path;
    }

    public static string ExportMarkdown(TermDatabase db, string path)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# 蔚蓝档案 四语术语对照表（Blue Archive Viki · BAViki）");
        sb.AppendLine();
        sb.AppendLine($"> 生成时间：{DateTime.Now:yyyy-MM-dd HH:mm}　·　共 {db.Blocks.Count} 大块 / " +
                      $"{db.Blocks.Sum(b => b.Subs.Count)} 小块 / {db.Count} 条词条");
        sb.AppendLine("> 中文列优先采用简中服（国服）官方译名，其他译名（国际服繁中、民间、黑话）放在“其他中文译名”列。");
        sb.AppendLine();

        sb.AppendLine("## 分类索引");
        sb.AppendLine();
        foreach (var b in db.Blocks)
        {
            sb.AppendLine($"- **{b.Order:D2}. {b.Zh}**（{b.Entries.Count} 条）");
            foreach (var s in b.Subs)
                sb.AppendLine($"  - {s.Zh}（{db.CountOf(b, s)} 条）");
        }
        sb.AppendLine();

        foreach (var b in db.Blocks)
        {
            sb.AppendLine($"## {b.Order:D2}. {b.Zh}");
            if (!string.IsNullOrWhiteSpace(b.Desc))
            {
                sb.AppendLine();
                sb.AppendLine($"> {b.Desc}");
            }
            sb.AppendLine();

            foreach (var s in b.Subs)
            {
                var rows = b.Entries.Where(e => string.Equals(e.Sub, s.Id, StringComparison.OrdinalIgnoreCase)).ToList();
                sb.AppendLine($"### {s.Zh}（{rows.Count}）");
                sb.AppendLine();
                if (rows.Count == 0)
                {
                    sb.AppendLine("_（暂无词条）_");
                    sb.AppendLine();
                    continue;
                }

                sb.AppendLine("| 中文 | 其他中文译名 | English | 日本語 | 한국어 | 备注 | 来源 |");
                sb.AppendLine("| --- | --- | --- | --- | --- | --- | --- |");
                foreach (var e in rows)
                {
                    sb.AppendLine($"| {Md(e.Zh)} | {Md(e.ZhAlt)} | {Md(e.En)} | {Md(e.Ja)} | {Md(e.Ko)} | {Md(e.Note)} | {Md(e.Source)} |");
                }
                sb.AppendLine();
            }
        }

        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        return path;
    }

    public static string ToTsv(TermEntry e) =>
        string.Join("\t", new[] { e.Zh, e.En, e.Ja, e.Ko });

    private static string Csv(string? s)
    {
        s ??= "";
        if (s.Contains('"') || s.Contains(',') || s.Contains('\n') || s.Contains('\r'))
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        return s;
    }

    private static string Md(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";
        return s.Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");
    }
}
