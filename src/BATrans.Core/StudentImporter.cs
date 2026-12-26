using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace BATrans.Core;

/// <summary>
/// 用 kivo.wiki（基沃托斯古书馆）导出的 students.json / schools.json 重建角色块。
/// 数据来源：https://agent-0808.github.io/BA-characters-internal-id/data/（CC BY-SA 4.0）
/// 已有词条按日文名匹配后保留手写的中文译名差异与备注，只补齐全名、星级、Spine ID。
/// </summary>
public static class StudentImporter
{
    private sealed class RawSchool
    {
        [JsonPropertyName("id")] public int Id { get; set; }
        [JsonPropertyName("name")] public string Name { get; set; } = "";
        [JsonPropertyName("name_cn")] public string NameCn { get; set; } = "";
        [JsonPropertyName("name_en")] public string NameEn { get; set; } = "";
    }

    private sealed class RawPage
    {
        [JsonPropertyName("skin")] public string Skin { get; set; } = "";
        [JsonPropertyName("rare")] public string? Rare { get; set; }
        [JsonPropertyName("rarity")] public int Rarity { get; set; }
        [JsonPropertyName("limited")] public bool Limited { get; set; }
        [JsonPropertyName("game_id")] public int GameId { get; set; }
        [JsonPropertyName("dev_name")] public string DevName { get; set; } = "";
        [JsonPropertyName("is_install")] public bool IsInstall { get; set; }
    }

    private sealed class RawStudent
    {
        [JsonPropertyName("family_name")] public string FamilyCn { get; set; } = "";
        [JsonPropertyName("given_name")] public string GivenCn { get; set; } = "";
        [JsonPropertyName("family_name_jp")] public string FamilyJp { get; set; } = "";
        [JsonPropertyName("given_name_jp")] public string GivenJp { get; set; } = "";
        [JsonPropertyName("family_name_kr")] public string FamilyKr { get; set; } = "";
        [JsonPropertyName("given_name_kr")] public string GivenKr { get; set; } = "";
        [JsonPropertyName("family_name_en")] public string FamilyEn { get; set; } = "";
        [JsonPropertyName("given_name_en")] public string GivenEn { get; set; } = "";
        [JsonPropertyName("family_name_tw")] public string FamilyTw { get; set; } = "";
        [JsonPropertyName("given_name_tw")] public string GivenTw { get; set; } = "";
        [JsonPropertyName("school_id")] public int SchoolId { get; set; }
        [JsonPropertyName("is_npc")] public bool IsNpc { get; set; }
        [JsonPropertyName("pages")] public List<RawPage> Pages { get; set; } = new();
    }

    private static readonly JsonSerializerOptions ReadOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private static readonly JsonSerializerOptions WriteOpts = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>学校 → 小块 id 的映射；新增学园时在这里加一行。</summary>
    private static readonly Dictionary<int, string> SchoolSub = new()
    {
        [1] = "char-abydos",
        [2] = "char-trinity",
        [3] = "char-gehenna",
        [4] = "char-millennium",
        [5] = "char-redwinter",
        [7] = "char-shanhai",
        [8] = "char-valkyrie",
        [9] = "char-hyakki",
        [10] = "char-arius",
        [11] = "char-valkyrie",
        [14] = "char-wildhunt",
        [15] = "char-odyssey",
        [24] = "char-highlander",
        [26] = "char-collab"
    };

    private static readonly (string Id, string Zh, string En)[] NewSubs =
    {
        ("char-wildhunt", "狂猎", "Wild Hunt"),
        ("char-odyssey", "奥德赛", "Odyssey"),
        ("char-highlander", "海兰德铁道", "Highlander"),
        ("char-collab", "联动作品", "Collab")
    };

    /// <summary>重建角色块，返回 (词条数, 新增数, 补全数)。</summary>
    public static (int Total, int Added, int Enriched) Rebuild(string dataDir, string outputPath)
    {
        var studentsPath = Path.Combine(dataDir, "students.json");
        var schoolsPath = Path.Combine(dataDir, "schools.json");
        if (!File.Exists(studentsPath)) throw new FileNotFoundException("缺少 students.json", studentsPath);

        var students = JsonSerializer.Deserialize<List<RawStudent>>(File.ReadAllText(studentsPath), ReadOpts)
                       ?? new List<RawStudent>();
        var schools = File.Exists(schoolsPath)
            ? JsonSerializer.Deserialize<List<RawSchool>>(File.ReadAllText(schoolsPath), ReadOpts) ?? new()
            : new List<RawSchool>();
        var schoolName = schools.ToDictionary(s => s.Id, s => s.NameCn);

        var block = File.Exists(outputPath)
            ? JsonSerializer.Deserialize<CategoryBlock>(File.ReadAllText(outputPath), ReadOpts) ?? new CategoryBlock()
            : new CategoryBlock { Order = 4, Id = "character", Zh = "角色", En = "Characters" };

        foreach (var s in NewSubs)
            if (block.Subs.All(x => x.Id != s.Id))
                block.Subs.Add(new SubCategory { Id = s.Id, Zh = s.Zh, En = s.En });

        // 现有词条按日文名建索引（先全名，再给名）
        var byFullJa = new Dictionary<string, TermEntry>(StringComparer.Ordinal);
        var byGivenJa = new Dictionary<string, List<TermEntry>>(StringComparer.Ordinal);
        foreach (var e in block.Entries)
        {
            var ja = Norm(e.Ja);
            if (ja.Length == 0) continue;
            if (!byFullJa.ContainsKey(ja)) byFullJa[ja] = e;
            if (!byGivenJa.TryGetValue(ja, out var list)) byGivenJa[ja] = list = new List<TermEntry>();
            list.Add(e);
        }

        var used = new HashSet<TermEntry>();
        var result = new List<TermEntry>();
        var rank = new Dictionary<TermEntry, int>();
        for (int i = 0; i < block.Entries.Count; i++) rank[block.Entries[i]] = i;
        var subRank = block.Subs.Select((s, i) => (s.Id, i)).ToDictionary(x => x.Id, x => x.i);
        var playable = students
            .Where(s => s.Pages.Any(p => p.GameId > 0))
            .OrderBy(s => s.SchoolId)
            .ThenBy(s => s.Pages.Where(p => p.GameId > 0).Min(p => p.GameId))
            .ToList();

        int added = 0, enriched = 0, seq = 0;
        foreach (var s in playable)
        {
            if (!SchoolSub.TryGetValue(s.SchoolId, out var subId)) continue;

            var fullJa = Norm(s.FamilyJp + s.GivenJp);
            var givenJa = Norm(s.GivenJp);
            var fullZh = (s.FamilyCn + s.GivenCn).Trim();
            var fullTw = (s.FamilyTw + s.GivenTw).Trim();
            var fullEn = $"{s.FamilyEn} {s.GivenEn}".Trim();
            var fullKr = (s.FamilyKr + s.GivenKr).Trim();

            var pages = s.Pages.Where(p => p.GameId > 0).OrderBy(p => p.GameId).ToList();
            var basePage = pages[0];
            var skins = pages.Count - 1;
            var meta = new List<string>();
            if (basePage.Rarity > 0) meta.Add($"★{basePage.Rarity}");
            if (basePage.Limited) meta.Add("限定");
            var devName = pages.Select(p => p.DevName).FirstOrDefault(d => IsSpineCode(d))
                          ?? pages.Select(p => p.DevName).FirstOrDefault(d => !string.IsNullOrWhiteSpace(d));
            if (!string.IsNullOrWhiteSpace(devName)) meta.Add("Spine " + devName);
            if (skins > 0) meta.Add($"皮肤 {skins}");
            var metaText = string.Join(" · ", meta);
            var schoolZh = schoolName.TryGetValue(s.SchoolId, out var sn) ? sn : "";

            TermEntry? hit = null;
            if (byFullJa.TryGetValue(fullJa, out var exact) && !used.Contains(exact)) hit = exact;
            else if (byGivenJa.TryGetValue(givenJa, out var cands))
                hit = cands.FirstOrDefault(c => !used.Contains(c));

            if (hit is not null)
            {
                used.Add(hit);
                hit.Sub = subId;
                hit.FullZh = fullZh;
                hit.FullJa = s.FamilyJp + s.GivenJp;
                hit.FullKo = fullKr;
                hit.FullEn = fullEn;
                hit.Meta = metaText;
                // 中文列统一用官方全名，原来的通称/国际服差异收进第二列
                var merged = MergeChinese(hit.Zh, hit.ZhAlt, fullZh, fullTw);
                hit.Zh = merged.Zh;
                hit.ZhAlt = merged.Alt;
                enriched++;
                result.Add(hit);
                continue;
            }

            var zh = fullZh;
            var altParts = new List<string>();
            if (!string.IsNullOrWhiteSpace(s.GivenCn) && s.GivenCn.Trim() != zh) altParts.Add($"{s.GivenCn.Trim()}（简称）");
            AddTwAlias(altParts, fullTw, fullZh);
            var zhAlt = string.Join("、", altParts);

            var entry = new TermEntry
            {
                Id = $"h-s{s.SchoolId}-{++seq:D3}",
                Sub = subId,
                Zh = zh,
                ZhAlt = zhAlt,
                En = string.IsNullOrWhiteSpace(s.GivenEn) ? fullEn : s.GivenEn,
                Ja = string.IsNullOrWhiteSpace(s.GivenJp) ? s.FamilyJp : s.GivenJp,
                Ko = string.IsNullOrWhiteSpace(s.GivenKr) ? fullKr : s.GivenKr,
                Note = "",
                Source = "官方·简中",
                FullZh = fullZh,
                FullJa = s.FamilyJp + s.GivenJp,
                FullKo = fullKr,
                FullEn = fullEn,
                Meta = metaText
            };
            added++;
            rank[entry] = 100000 + basePage.GameId;   // 新词条排在该块手写词条之后，按游戏内 ID
            result.Add(entry);
        }

        // 没对上官方名册的手写词条（联邦学生会、NPC、已故角色等）保留在原来的小块里
        foreach (var e in block.Entries.Where(e => !used.Contains(e)))
            result.Add(e);

        // 按小块顺序、再按原有手写顺序 / 游戏内 ID 排序
        block.Entries = result
            .OrderBy(e => subRank.TryGetValue(e.Sub, out var sr) ? sr : 999)
            .ThenBy(e => rank.TryGetValue(e, out var r) ? r : 999999)
            .ToList();
        block.Desc = "按学园分块的角色名对照。中文列用 kivo.wiki 的官方简中全名（姓+名），第二列给出通称与国际服译名；" +
                     "全名、星级、Spine ID 由 kivo.wiki 学生名册（CC BY-SA 4.0）补全。";

        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
        File.WriteAllText(outputPath, JsonSerializer.Serialize(block, WriteOpts));
        return (block.Entries.Count, added, enriched);
    }

    /// <summary>
    /// 把旧的手写中文写法与官方全名合并：中文列取官方全名，旧通称、国际服译名作为别名保留。
    /// </summary>
    private static (string Zh, string Alt) MergeChinese(string oldZh, string? oldAlt, string fullZh, string fullTw)
    {
        if (string.IsNullOrWhiteSpace(fullZh)) return (oldZh, oldAlt ?? "");

        var alts = new List<string>();
        var old = (oldZh ?? "").Trim();
        if (old.Length > 0 && old != fullZh) alts.Add($"{old}（简称）");

        if (!string.IsNullOrWhiteSpace(oldAlt))
        {
            foreach (var raw in oldAlt.Split('、', StringSplitOptions.RemoveEmptyEntries))
            {
                var seg = raw.Trim();
                if (seg.Length == 0) continue;

                // “某全名（国际服“X”）”→ 只留 X
                var mIntl = Regex.Match(seg, "^(.+?)（国际服“(.+?)”）$");
                if (mIntl.Success)
                {
                    var baseName = mIntl.Groups[1].Value;
                    var twName = mIntl.Groups[2].Value;
                    if (baseName != fullZh && ToSimplified(baseName) != fullZh && !IsSameAsNickname(baseName, old)) alts.Add(baseName);
                    if (twName != fullZh) alts.Add($"{twName}（国际服）");
                    continue;
                }

                // “全名（民间/旧译）”等括注
                var mParen = Regex.Match(seg, "^(.+?)（(.+?)）$");
                if (mParen.Success)
                {
                    var baseName = mParen.Groups[1].Value;
                    if (baseName == fullZh || ToSimplified(baseName) == fullZh) continue;
                    if (IsSameAsNickname(baseName, old)) continue;
                    alts.Add(seg);
                    continue;
                }

                if (seg == fullZh || ToSimplified(seg) == fullZh || IsSameAsNickname(seg, old)) continue;
                alts.Add(seg);
            }
        }

        AddTwAlias(alts, fullTw, fullZh);

        return (fullZh, string.Join("、", alts.Distinct()));
    }

    /// <summary>kivo 的 tw 字段只是繁体写法时不算译名差异，只有真正换译才补“国际服”。</summary>
    /// <summary>“陆八魔爱露”这类以通称结尾的旧全名，通称已经覆盖，不再单列。</summary>
    private static bool IsSameAsNickname(string name, string nickname) =>
        nickname.Length > 0 && (name == nickname || name.EndsWith(nickname, StringComparison.Ordinal));

    private static void AddTwAlias(List<string> alts, string fullTw, string fullZh)
    {
        if (fullTw.Length == 0 || fullZh.Length == 0 || alts.Any(a => a.Contains("国际服"))) return;
        if (fullTw.Any(char.IsAsciiLetter)) return;              // 如“砂狼白子＊TERROR”
        if (ToSimplified(fullTw) == fullZh) return;              // 仅简繁字形差异
        alts.Add($"{fullTw}（国际服）");
    }

    private static readonly Dictionary<char, char> TwSc = BuildTwSc(
        "亞亚聖圣園园宮宫綾绫鳥鸟遊游華华愛爱澤泽優优羅罗爾尔櫻樱葉叶鈴铃織织緒绪鶴鹤龍龙靜静遙遥蓮莲蘭兰實实覺觉" +
        "風风劍剑國国学学会会團团鐵铁鏡镜雲云電电靈灵麗丽詩诗綠绿線线練练組组絕绝緣缘續续總总聲声聽听腦脑臉脸臨临" +
        "舊旧興兴舉举藝艺蘇苏處处號号蟲虫衛卫裝装複复見见觀观規规視视親亲計计訂订訓训記记講讲許许論论設设訪访證证" +
        "評评識识譯译讀读變变讚赞豐丰貝贝財财責责貸贷購购賽赛贊赞趕赶跡迹踐践車车軍军軟软輕轻輛辆輪轮輸输轉转辦办" +
        "邊边鄉乡釋释採采彌弥詠咏麥麦繪绘錦锦銀银鋼钢鐘钟霧雾陽阳陰阴颯飒嵐岚濱滨樹树徹彻鐵铁鈍钝鎧铠鏡镜鑰钥閃闪" +
        "凜凛齋斋齊齐禮礼禪禅禦御簾帘綠绿續续網网綱纲維维緣缘緊紧緒绪線线繼继續续罰罚罷罢聲声聰聪肅肃腸肠膚肤腎肾" +
        "腦脑臉脸臨临舉举艙舱艦舰艱艰蘋苹蘭兰處处號号蟲虫衝冲衛卫補补襯衬覺觉觀观訂订訊讯記记討讨訓训託托訴诉診诊" +
        "註注評评詞词試试詩诗話话該该詳详誇夸誌志認认語语誠诚誤误說说課课誰谁調调談谈請请論论諸诸諾诺謀谋講讲謝谢" +
        "謠谣證证識识譜谱譯译護护讀读變变讓让讚赞貝贝負负財财貢贡貧贫貨货販贩責责貴贵買买費费貼贴資资賓宾賜赐賞赏" +
        "賢贤賣卖質质賴赖購购賽赛贊赞贈赠趕赶跡迹踐践蹤踪車车軌轨軍军軟软較较載载輔辅輕轻輛辆輝辉輪轮輸输轉转辦办" +
        "農农邊边鄉乡鄭郑醫医釋释鋼钢錄录錢钱鋼钢鎮镇鏡镜鐘钟鐵铁鑄铸鑑鉴閃闪陝陕隨随險险隱隐雖虽雙双雜杂雞鸡離离" +
        "難难電电需需靜静韻韵頂顶項项順顺須须預预頭头額额顏颜願愿類类顧顾顯显餐餐館馆首首馬马駐驻驗验髮发鬥斗魚鱼" +
        "鮮鲜鳥鸟麗丽麥麦黃黄點点齒齿龍龙龜龟獅狮舘馆楓枫島岛嶋岛瀨濑淵渊鳩鸠鷹鹰鷲鹫緒绪織织");

    private static Dictionary<char, char> BuildTwSc(string pairs)
    {
        var map = new Dictionary<char, char>();
        for (int i = 0; i + 1 < pairs.Length; i += 2)
            if (pairs[i] != pairs[i + 1]) map[pairs[i]] = pairs[i + 1];
        return map;
    }

    private static string ToSimplified(string s)
    {
        var buf = new char[s.Length];
        for (int i = 0; i < s.Length; i++) buf[i] = TwSc.TryGetValue(s[i], out var c) ? c : s[i];
        return new string(buf);
    }

    private static string Norm(string? s) =>
        string.IsNullOrWhiteSpace(s) ? "" : s.Replace(" ", "").Replace("　", "").Trim();

    private static bool IsSpineCode(string? s) =>
        !string.IsNullOrWhiteSpace(s) && s.Length > 2 &&
        s[0] == 'C' && s[1] == 'H' && s.Skip(2).All(char.IsDigit);
}
