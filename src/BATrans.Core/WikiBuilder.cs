using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BATrans.Core;

/// <summary>
/// 把多种来源（StuArchive/Kivo 镜像、Kivo API、skyia REST API、内部 id 的 CSV、输入法词库…）
/// 整理成一本可分块浏览的 Wiki 数据文件。
/// </summary>
public static class WikiBuilder
{
    private static readonly Dictionary<string, string> WeaponZh = new()
    {
        ["AR"] = "突击步枪", ["SMG"] = "冲锋枪", ["SG"] = "霰弹枪", ["HG"] = "手枪",
        ["MG"] = "机枪", ["SR"] = "狙击步枪", ["GL"] = "榴弹发射器", ["RL"] = "火箭筒",
        ["MT"] = "迫击炮", ["RG"] = "轨道枪", ["FT"] = "火焰喷射器"
    };

    private static readonly Dictionary<string, string> RoleZh = new()
    {
        ["Dealer"] = "输出", ["Healer"] = "治疗", ["Support"] = "辅助", ["Tank"] = "坦克"
    };

    private static readonly Dictionary<string, string> AttackZh = new()
    {
        ["Explosion"] = "爆炸", ["Piercing"] = "贯通", ["Mystic"] = "神秘", ["Sonic"] = "振动"
    };

    private static readonly Dictionary<string, string> DefenseZh = new()
    {
        ["Light"] = "轻装甲", ["Heavy"] = "重装甲", ["Special"] = "特殊装甲", ["Elastic"] = "弹性装甲"
    };

    private static readonly Dictionary<string, string> PosZh = new()
    {
        ["FRONT"] = "前排", ["MIDDLE"] = "中排", ["BACK"] = "后排"
    };

    public static (int Collections, int Records) Build(string sourcesDir, string outFile)
    {
        var cols = new List<WikiCollection>
        {
            BuildStudents(sourcesDir),
            BuildSchools(sourcesDir),
            BuildEquipments(sourcesDir),
            BuildItems(sourcesDir),
            BuildMusics(sourcesDir),
            BuildSources(sourcesDir)
        };

        var lib = new WikiLibrary
        {
            BuiltAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
            Collections = cols.Where(c => c.Records.Count > 0).ToList()
        };

        Directory.CreateDirectory(Path.GetDirectoryName(outFile)!);
        File.WriteAllText(outFile, JsonSerializer.Serialize(lib, WikiLibrary.WriteOpts));
        return (lib.Collections.Count, lib.TotalRecords);
    }

    // ---------------------------------------------------------------- 角色

    private static WikiCollection BuildStudents(string sourcesDir)
    {
        var col = new WikiCollection
        {
            Id = "students", Zh = "角色档案", En = "Students",
            Note = "kivo.wiki 页面级档案（经 StuArchive 静态镜像）：年龄、生日、身高、兴趣、声优、插画、实装日期、战斗数值与皮肤。"
        };

        var spineByFileId = LoadSpineMap(sourcesDir);
        var dir = Path.Combine(sourcesDir, "profiles");
        if (!Directory.Exists(dir)) return col;

        // kivo 的每个皮肤都是独立页面，这里按「中文名+日文名」合并成一个角色
        var temp = new List<(WikiRecord Rec, string Key, string Skin)>();
        foreach (var file in Directory.GetFiles(dir, "*.json"))
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(file));
                var item = StudentRecord(doc.RootElement, spineByFileId);
                if (item.Rec is not null) temp.Add((item.Rec, item.Key, item.Skin));
            }
            catch
            {
                // 单个档案坏了不影响整体
            }
        }

        foreach (var g in temp.GroupBy(x => x.Key, StringComparer.Ordinal))
        {
            var baseRec = g.FirstOrDefault(x => x.Skin.Length == 0).Rec ?? g.First().Rec!;
            var skins = g.Select(x => x.Skin).Where(s => s.Length > 0).Distinct().ToList();
            if (skins.Count > 0)
            {
                var f = baseRec.Fields.FirstOrDefault(x => x.Label == "皮肤");
                if (f is not null && !f.Value.Contains("套："))
                    f.Value = $"{skins.Count} 套：{string.Join("、", skins.Take(6))}";
            }
            col.Records.Add(baseRec);
        }

        col.Records = col.Records
            .OrderBy(r => SchoolOrder(r.Tags.FirstOrDefault() ?? ""))
            .ThenBy(r => r.Title, StringComparer.CurrentCulture)
            .ToList();
        return col;
    }

    private static int SchoolOrder(string school) => school switch
    {
        "阿拜多斯高等学院" => 1,
        "歌赫娜学院" => 2,
        "崔尼蒂综合学院" => 3,
        "千禧年科技学院" => 4,
        "山海经高等学院" => 5,
        "红冬联邦学院" => 6,
        "百鬼夜行联合学院" => 7,
        "瓦尔基丽警员学院" => 8,
        "阿里乌斯分院" => 9,
        "SRT特殊学院" => 10,
        "联邦学生会" => 11,
        "克罗诺斯学院" => 12,
        "狂猎艺术学院" => 13,
        "奥德赛海洋学院" => 14,
        "海兰德铁道学院" => 15,
        _ => 90
    };

    private static (WikiRecord? Rec, string Key, string Skin) StudentRecord(JsonElement root, Dictionary<string, string> spineMap)
    {
        if (!root.TryGetProperty("id", out var idEl)) return (null, "", "");
        var id = idEl.ValueKind == JsonValueKind.Number ? idEl.GetInt32().ToString() : idEl.GetString() ?? "";
        if (id.Length == 0) return (null, "", "");

        string N(string obj, string prop)
        {
            if (!root.TryGetProperty(obj, out var o) || o.ValueKind != JsonValueKind.Object) return "";
            return Str(o, prop);
        }

        var cn = N("names", "cn");
        var jp = N("names", "jp");
        var en = N("names", "en");
        var kr = N("names", "kr");
        var tw = N("names", "zh_tw");
        if (cn.Length == 0) cn = root.TryGetProperty("display_name", out var dn) ? dn.GetString() ?? "" : "";

        var rec = new WikiRecord
        {
            Id = "s" + id,
            Title = cn.Replace(" ", "").Replace("\u3000", ""),
            Source = "kivo.wiki / StuArchive（CC BY-NC-SA 4.0）"
        };

        // 学校 / 社团
        var schoolCn = "";
        var schoolJp = "";
        var club = "";
        if (root.TryGetProperty("affiliation", out var aff))
        {
            if (aff.TryGetProperty("school", out var sc))
            {
                schoolCn = Str(sc, "name_cn");
                schoolJp = Str(sc, "name");
            }
            if (aff.TryGetProperty("main_relation", out var rel)) club = Str(rel, "name_cn");
        }

        var grade = N("profile", "grade");
        var age = NumStr(N("profile", "age"));
        var height = NumStr(N("profile", "height"));
        var birthday = N("profile", "birthday");
        var hobby = N("profile", "hobby");
        var cv = N("profile", "character_voice");
        var cvCn = N("profile", "character_voice_cn");
        var designer = N("profile", "designer");
        var illustrator = N("profile", "illustrator");
        var nick = N("profile", "nick_name");

        // 战斗
        var rarity = "";
        var limited = false;
        var weapon = "";
        var role = "";
        var pos = "";
        var team = "";
        var atk = "";
        var def = "";
        var adapt = "";
        var devName = "";
        if (root.TryGetProperty("combat", out var cb) && cb.ValueKind == JsonValueKind.Object)
        {
            rarity = NumStr(Str(cb, "rarity"));
            limited = cb.TryGetProperty("limited", out var lim) && lim.ValueKind == JsonValueKind.True;
            weapon = Str(cb, "weapon_type");
            role = Str(cb, "role");
            pos = Str(cb, "battlefield_position");
            team = Str(cb, "team_position");
            atk = Str(cb, "attack_attribute");
            def = Str(cb, "defensive_attributes");
            devName = Str(cb, "dev_name");
            if (cb.TryGetProperty("adaptability", out var ad) && ad.ValueKind == JsonValueKind.Object)
                adapt = string.Join(" / ", new[]
                {
                    ("市街", Str(ad, "street")), ("野外", Str(ad, "outdoor")), ("室内", Str(ad, "indoor"))
                }.Where(x => x.Item2.Length > 0).Select(x => $"{x.Item1} {x.Item2}"));
        }

        // 实装
        var jpDate = ""; var glDate = ""; var cnDate = ""; var npc = false;
        if (root.TryGetProperty("implementation", out var impl) && impl.ValueKind == JsonValueKind.Object)
        {
            jpDate = Str2(impl, "jp", "release_date");
            glDate = Str2(impl, "global", "release_date");
            cnDate = Str2(impl, "cn", "release_date");
            npc = impl.TryGetProperty("is_npc", out var npcEl) && npcEl.ValueKind == JsonValueKind.True;
        }

        // 皮肤 / 头像
        var skins = new List<string>();
        var avatar = "";
        if (root.TryGetProperty("skin", out var skin) && skin.ValueKind == JsonValueKind.Object &&
            skin.TryGetProperty("skins", out var skinArr) && skinArr.ValueKind == JsonValueKind.Array)
        {
            foreach (var s in skinArr.EnumerateArray())
            {
                var name = Str(s, "skin_cn");
                if (name.Length == 0) name = Str(s, "skin");
                if (name.Length > 0) skins.Add(name);
                if (avatar.Length == 0) avatar = Str(s, "avatar");
            }
        }
        if (root.TryGetProperty("assets", out var assets))
        {
            var a = Str(assets, "avatar");
            if (a.Length > 0) avatar = a;
        }

        // 礼物偏好
        var gifts = new List<string>();
        if (root.TryGetProperty("preferences", out var pref) && pref.ValueKind == JsonValueKind.Object &&
            pref.TryGetProperty("gifts", out var giftArr) && giftArr.ValueKind == JsonValueKind.Array)
        {
            foreach (var g in giftArr.EnumerateArray().Take(4))
            {
                if (g.TryGetProperty("item", out var it))
                {
                    var n = Str(it, "name");
                    if (n.Length > 0) gifts.Add(n);
                }
            }
        }

        var birthdayText = "";
        if (birthday.Length >= 5 && birthday.Contains('-'))
        {
            var parts = birthday.Split('-');
            if (parts.Length == 2 && int.TryParse(parts[0], out var mo) && int.TryParse(parts[1], out var dd))
                birthdayText = $"{mo} 月 {dd} 日";
        }

        void Add(string label, string value)
        {
            if (!string.IsNullOrWhiteSpace(value)) rec.Fields.Add(new WikiField { Label = label, Value = value.Trim() });
        }

        Add("日文名", jp);
        Add("英文名", en);
        Add("韩文名", kr);
        Add("繁中名", tw == cn ? "" : tw);
        Add("学校", schoolCn.Length > 0 ? schoolCn : schoolJp);
        Add("社团", club);
        Add("年级", grade);
        Add("年龄", age.Length > 0 ? age + " 岁" : "");
        Add("身高", height.Length > 0 ? height + " cm" : "");
        Add("生日", birthdayText.Length > 0 ? birthdayText : birthday);
        Add("兴趣", hobby);
        Add("声优（日）", cv);
        Add("声优（国服）", cvCn);
        Add("设计 / 插画", string.Join(" / ", new[] { designer, illustrator }.Where(x => x.Length > 0).Distinct()));
        Add("星级", rarity.Length > 0 ? "★" + rarity + (limited ? "（限定）" : "") : "");
        Add("武器", Code(weapon, WeaponZh));
        Add("定位", Code(role, RoleZh));
        Add("编成", (Code(pos, null) + (team.Length > 0 && PosZh.TryGetValue(team, out var tz) ? " · " + tz : "")).Trim(' ', '·'));
        Add("攻击属性", Code(atk, AttackZh));
        Add("防御属性", Code(def, DefenseZh));
        Add("地形适性", adapt);
        Add("实装", JoinDates(jpDate, glDate, cnDate, npc));
        Add("皮肤", skins.Count == 0 ? "" : $"{skins.Count} 套：{string.Join("、", skins.Take(6))}");
        Add("礼物偏好", string.Join("、", gifts));
        Add("别名", nick.Replace(",", "、"));
        Add("Spine 文件", spineMap.TryGetValue(devName, out var spine) ? $"{devName}（{spine}）" : devName);
        Add("kivo ID", id);

        if (root.TryGetProperty("intro", out var intro) && intro.ValueKind == JsonValueKind.Object)
        {
            var text = Str(intro, "cn");
            if (text.Length == 0) text = Str(intro, "default");
            rec.Body = Clean(text);
        }

        rec.Image = avatar;
        rec.Subtitle = string.Join(" · ", new[] { schoolCn, club }.Where(x => x.Length > 0));
        if (schoolCn.Length > 0) rec.Tags.Add(schoolCn);
        if (club.Length > 0) rec.Tags.Add(club);
        if (weapon.Length > 0) rec.Tags.Add(weapon);
        rec.Search = string.Join(" ", new[] { jp, en, kr, tw, nick.Replace(",", " ") });
        rec.BuildSearchIndex();

        var skinSelf = N("skin", "default");
        if (skinSelf.Length == 0) skinSelf = N("skin", "cn");
        var key = (cn + "|" + jp).Replace(" ", "").Replace("\u3000", "");
        return (rec, key, skinSelf);
    }

    private static Dictionary<string, string> LoadSpineMap(string sourcesDir)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var path = Path.Combine(sourcesDir, "students_data.csv");
        if (!File.Exists(path)) return map;

        var lines = File.ReadAllLines(path, Encoding.UTF8);
        if (lines.Length < 2) return map;
        var head = lines[0].Split(',');
        int idxFile = Array.IndexOf(head, "file_id");
        int idxSpine = Array.IndexOf(head, "spine_remark");
        int idxSchool = Array.IndexOf(head, "school_name");
        if (idxFile < 0) return map;

        foreach (var line in lines.Skip(1))
        {
            var cells = line.Split(',');
            if (cells.Length <= idxFile) continue;
            var key = cells[idxFile].Trim();
            if (key.Length == 0) continue;
            var remark = idxSpine >= 0 && cells.Length > idxSpine ? cells[idxSpine].Trim() : "";
            if (remark.Length == 0 && idxSchool >= 0 && cells.Length > idxSchool) remark = cells[idxSchool].Trim();
            map[key] = remark;
        }
        return map;
    }

    // ---------------------------------------------------------------- 学园

    private static WikiCollection BuildSchools(string sourcesDir)
    {
        var col = new WikiCollection
        {
            Id = "schools", Zh = "学园与组织", En = "Schools",
            Note = "含学校、自治区与机构，附日文原名、简中官方名与简介。"
        };
        var path = Path.Combine(sourcesDir, "schools_index.json");
        if (!File.Exists(path)) return col;

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        if (!doc.RootElement.TryGetProperty("items", out var items)) return col;
        foreach (var it in items.EnumerateArray())
        {
            var name = Str(it, "name_cn");
            if (name.Length == 0) name = Str(it, "name");
            var rec = new WikiRecord
            {
                Id = "sc" + Str(it, "id"),
                Title = name,
                Subtitle = Str(it, "name"),
                Source = "kivo.wiki / StuArchive（CC BY-NC-SA 4.0）"
            };
            if (Str(it, "name_cn").Length > 0 && Str(it, "name").Length > 0)
                rec.Fields.Add(new WikiField { Label = "日文原名", Value = Str(it, "name") });
            rec.Fields.Add(new WikiField { Label = "kivo ID", Value = Str(it, "id") });
            rec.Body = Clean(Str(it, "description"));
            rec.Search = Str(it, "name") + " " + Str(it, "name_en");
            rec.Tags.Add("学园");
            rec.BuildSearchIndex();
            col.Records.Add(rec);
        }
        return col;
    }

    // ---------------------------------------------------------------- 装备

    private static WikiCollection BuildEquipments(string sourcesDir)
    {
        var col = new WikiCollection
        {
            Id = "equipments", Zh = "装备", En = "Equipments",
            Note = "学生可佩戴的装备（护身符、手表、发夹…），简中名与图标。"
        };
        var path = Path.Combine(sourcesDir, "equipments_index.json");
        if (!File.Exists(path)) return col;

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        if (!doc.RootElement.TryGetProperty("items", out var items)) return col;
        foreach (var it in items.EnumerateArray())
        {
            var cn = Str(it, "name_cn");
            var rec = new WikiRecord
            {
                Id = "eq" + Str(it, "id"),
                Title = cn.Length > 0 ? cn : Str(it, "name"),
                Subtitle = cn.Length > 0 ? Str(it, "name") : "",
                Source = "kivo.wiki / StuArchive（CC BY-NC-SA 4.0）"
            };
            rec.Image = Str(it, "icon");
            rec.Fields.Add(new WikiField { Label = "日文名", Value = Str(it, "name") });
            rec.Fields.Add(new WikiField { Label = "简中名", Value = Str(it, "name_cn") });
            rec.Tags.Add("装备");
            rec.BuildSearchIndex();
            col.Records.Add(rec);
        }
        return col;
    }

    // ---------------------------------------------------------------- 道具

    private static WikiCollection BuildItems(string sourcesDir)
    {
        var col = new WikiCollection
        {
            Id = "items", Zh = "道具与家具", En = "Items",
            Note = "礼物、素材、家具等全部道具条目，含稀有度与说明。"
        };
        var path = Path.Combine(sourcesDir, "items_index.json");
        if (!File.Exists(path)) return col;

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        if (!doc.RootElement.TryGetProperty("items", out var items)) return col;
        foreach (var it in items.EnumerateArray())
        {
            var name = Str(it, "name").Trim();
            if (name.Length == 0) continue;
            var type = Str(it, "type");
            var rec = new WikiRecord
            {
                Id = "it" + Str(it, "id"),
                Title = name,
                Subtitle = string.Join(" · ", new[] { TypeZh(type), RarityZh(Str(it, "rarity")) }.Where(x => x.Length > 0)),
                Source = "kivo.wiki / StuArchive（CC BY-NC-SA 4.0）"
            };
            rec.Image = Str(it, "icon");
            rec.Fields.Add(new WikiField { Label = "类型", Value = TypeZh(type) });
            rec.Fields.Add(new WikiField { Label = "稀有度", Value = RarityZh(Str(it, "rarity")) });
            rec.Body = Str(it, "description");
            rec.Tags.Add(TypeZh(type));
            rec.BuildSearchIndex();
            col.Records.Add(rec);
        }
        return col;
    }

    private static string TypeZh(string type) => type switch
    {
        "gift" => "礼物",
        "default" => "普通道具",
        "furniture" => "家具",
        "material" => "素材",
        "equipment" => "装备",
        "" => "",
        _ => type
    };

    private static string RarityZh(string rarity) =>
        int.TryParse(rarity, out var r) && r > 0 ? new string('★', Math.Min(r, 5)) + $"（{r} 星）" : "";

    // ---------------------------------------------------------------- 音乐

    private static WikiCollection BuildMusics(string sourcesDir)
    {
        var col = new WikiCollection
        {
            Id = "musics", Zh = "音乐", En = "Music",
            Note = "游戏内曲目：曲名、作曲、专辑、用途与原始文件名。"
        };
        var path = Path.Combine(sourcesDir, "musics_index.json");
        if (!File.Exists(path)) return col;

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        if (!doc.RootElement.TryGetProperty("items", out var items)) return col;
        foreach (var it in items.EnumerateArray())
        {
            var title = Str(it, "title");
            if (title.Length == 0) continue;
            var rec = new WikiRecord
            {
                Id = "mu" + Str(it, "id"),
                Title = title,
                Subtitle = string.Join(" · ", new[] { Str(it, "author"), Str(it, "use") }.Where(x => x.Length > 0)),
                Source = "kivo.wiki / StuArchive（CC BY-NC-SA 4.0）"
            };
            rec.Image = Str(it, "cover");
            rec.Fields.Add(new WikiField { Label = "作曲", Value = Str(it, "author") });
            rec.Fields.Add(new WikiField { Label = "专辑", Value = Str(it, "album") });
            rec.Fields.Add(new WikiField { Label = "用途", Value = Str(it, "use") });
            rec.Fields.Add(new WikiField { Label = "原始文件名", Value = Str(it, "original_file_name") });
            rec.Tags.Add(Str(it, "use"));
            rec.BuildSearchIndex();
            col.Records.Add(rec);
        }
        return col;
    }

    // ---------------------------------------------------------------- 数据源

    private static WikiCollection BuildSources(string sourcesDir)
    {
        var col = new WikiCollection
        {
            Id = "sources", Zh = "数据源清单", En = "Data Sources",
            Note = "按格式分类：JSON / CSV / 词库·纯文本 / REST API / 客户端原始数据 / 语音资源。本地已缓存的会标出条数。"
        };

        var stats = new Dictionary<string, (int Count, long Bytes)>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in new[]
                 {
                     "students.json", "students_data.csv", "stuarchive-index.json", "skyia-students.json",
                     "students_index.json", "schools_index.json", "equipments_index.json",
                     "items_index.json", "musics_index.json", "kivo-students.json"
                 })
        {
            var p = Path.Combine(sourcesDir, f);
            stats[f] = File.Exists(p) ? (0, new FileInfo(p).Length) : (0, -1);
        }
        if (Directory.Exists(Path.Combine(sourcesDir, "profiles")))
            stats["profiles"] = (Directory.GetFiles(Path.Combine(sourcesDir, "profiles"), "*.json").Length,
                Directory.GetFiles(Path.Combine(sourcesDir, "profiles"), "*.json").Sum(x => new FileInfo(x).Length));

        void AddSource(string id, string title, string format, string url, string license, string usage,
            string localFile, string note, string countText = "")
        {
            var rec = new WikiRecord
            {
                Id = id, Title = title, Subtitle = format, Source = "用户提供的数据源清单"
            };
            rec.Fields.Add(new WikiField { Label = "格式", Value = format });
            rec.Fields.Add(new WikiField { Label = "地址", Value = url });
            rec.Fields.Add(new WikiField { Label = "许可", Value = license });
            rec.Fields.Add(new WikiField { Label = "本地缓存", Value = localFile });
            if (countText.Length > 0) rec.Fields.Add(new WikiField { Label = "条数", Value = countText });
            rec.Fields.Add(new WikiField { Label = "用途", Value = usage });
            rec.Tags.Add(format);
            rec.Body = note;
            rec.Search = title + " " + format + " " + usage;
            rec.BuildSearchIndex();
            col.Records.Add(rec);
        }

        string Local(string file, string count)
        {
            var (n, b) = stats.TryGetValue(file, out var s) ? s : (0, -1);
            if (b < 0) return "未下载";
            var size = b > 1024 * 1024 ? $"{b / 1024.0 / 1024.0:F1} MB" : $"{b / 1024} KB";
            return $"{file}（{size}{count}）";
        }

        AddSource("src-json-1", "BA-characters-internal-id · students.json", "JSON",
            "https://agent-0808.github.io/BA-characters-internal-id/data/students.json",
            "CC BY-SA 4.0（社区整理）", "角色全名、学校、星级、Spine、皮肤",
            Local("students.json", "，354 人"), "结构化学生名册，字段化存姓与名并关联 Spine 文件 ID，是角色块的中文名与全名来源。");

        AddSource("src-json-2", "StuArchive · Kivo Wiki 静态镜像", "JSON",
            "https://raw.githubusercontent.com/QuetzalSidera/StuArchive/main/data/index.json",
            "CC BY-NC-SA 4.0 + Kivo/Nexon/Yostar 原始声明", "角色档案、学园、装备、道具、音乐",
            Local("students_index.json", "") + " / profiles " + (stats.TryGetValue("profiles", out var pf) ? pf.Count + " 个" : "0 个"),
            "按 Kivo Wiki 公开数据生成的静态 JSON 镜像，含 529 份页面级学生档案（年龄、生日、身高、兴趣、声优、插画、实装日期、战斗数值）。本软件的「资料库」页即构建于此。");

        AddSource("src-json-3", "Kivo Wiki API · /data/students", "JSON",
            "https://api.kivo.wiki/api/v1/data/students", "CC BY-NC-SA 4.0（kivo.wiki）",
            "在线刷新学生名册与头像", Local("kivo-students.json", "，单页 20 条 / 共 53 页"),
            "kivo.wiki 官方接口，分页返回学生列表；带 skin 与头像 URL，可用于补充皮肤与立绘。");

        AddSource("src-api-1", "blue-archive-api（skyia）· /api/students", "REST API（JSON）",
            "https://bluearchive-api.skyia.jp/api/students", "社区 API，未声明统一许可",
            "武器、定位、攻击/防御属性、地形适性", Local("skyia-students.json", "，单页 100 条"),
            "REST 接口，返回 weapon / role / combat / terrainAdaptation 字段；首次请求较慢，适合按需抓取。接口文档见 bluearchive-api.skyia.jp/api-docs。");

        AddSource("src-csv-1", "BA-characters-internal-id · students_data.csv", "CSV",
            "https://agent-0808.github.io/BA-characters-internal-id/data/students_data.csv",
            "CC BY-SA 4.0（社区整理）", "Spine 文件编号、学校官方名、四语姓名扁平表",
            Local("students_data.csv", "，788 行"), "扁平化角色表，姓与名分列并给出拼接全名，适合 Excel 直接筛选；本软件用它补齐 Spine 编号。");

        AddSource("src-text-1", "BlueArchive_NameMatrix · BA_NameMatrix.dat", "词库 / 纯文本",
            "https://github.com/Dsinggg/BlueArchive_NameMatrix/blob/main/BA_NameMatrix.dat",
            "开源仓库（见仓库协议）", "输入法快捷输入学生中/日/英文名",
            "未内置（需手动下载）", "微软拼音输入法词库文件，配合自造词实现 akn→茜→Akane 这类简写输入；属于输入法资源，不参与检索。");

        AddSource("src-raw-1", "arisu-archive/bluearchive-data", "客户端原始数据",
            "https://github.com/arisu-archive/bluearchive-data", "游戏数据，仅限研究用途",
            "战斗数值、关卡、装备属性等原始表", "未内置（体积大）",
            "客户端解包数据仓库（Excel/JSON 表），可持续扩展出数值与关卡维度的资料。");

        AddSource("src-voice-1", "BlueArchiveVoice / blue-archive-voice-downloader", "语音资源索引",
            "https://github.com/SOXhahaha/BlueArchiveVoice", "开源仓库（见仓库协议）",
            "按角色与皮肤定位中日韩语音文件", "未内置（按需下载）",
            "社区整理的全角色语音目录结构与桌面下载工具，可与本软件的角色档案对照定位语音文件。");

        return col;
    }

    // ---------------------------------------------------------------- 工具

    /// <summary>去掉空格与零宽之类的不可见字符（kivo 的名字里偶尔混进这些）。</summary>
    private static string Compact(string s) => new string(s.Where(ch =>
        !char.IsWhiteSpace(ch) && !char.IsControl(ch) &&
        System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) != System.Globalization.UnicodeCategory.Format).ToArray());

    private static string Str(JsonElement obj, string prop)
    {
        if (obj.ValueKind != JsonValueKind.Object) return "";
        if (!obj.TryGetProperty(prop, out var v)) return "";
        return v.ValueKind switch
        {
            JsonValueKind.String => v.GetString() ?? "",
            JsonValueKind.Number => v.ToString(),
            JsonValueKind.True => "true",
            _ => ""
        };
    }

    private static string Str2(JsonElement obj, string parent, string prop)
    {
        if (obj.ValueKind != JsonValueKind.Object) return "";
        if (!obj.TryGetProperty(parent, out var p) || p.ValueKind != JsonValueKind.Object) return "";
        return Str(p, prop);
    }

    private static string NumStr(string s) => s;

    private static string Code(string code, Dictionary<string, string>? map)
    {
        if (code.Length == 0) return "";
        return map is not null && map.TryGetValue(code, out var zh) ? $"{zh}（{code}）" : code;
    }

    private static string JoinDates(string jp, string global, string cn, bool npc)
    {
        var parts = new List<string>();
        if (jp.Length > 0) parts.Add("日服 " + jp);
        if (global.Length > 0) parts.Add("国际服 " + global);
        if (cn.Length > 0) parts.Add("国服 " + cn);
        if (parts.Count == 0) return npc ? "NPC（未实装）" : "";
        return string.Join(" · ", parts) + (npc ? "（NPC）" : "");
    }

    /// <summary>把 kivo 的 wiki 标记清成可读纯文本。</summary>
    private static string Clean(string md)
    {
        if (string.IsNullOrWhiteSpace(md)) return "";
        var s = md;
        s = Regex.Replace(s, @"!\[[^\]]*\]\([^)]*\)", "");
        s = Regex.Replace(s, @"\[([^\]]*)\]\([^)]*\)", "$1");
        s = Regex.Replace(s, @":::+\s*\w*", "");
        s = Regex.Replace(s, @"<[^>]+>", "");
        s = s.Replace("&emsp;", "  ").Replace("&nbsp;", " ");
        s = Regex.Replace(s, @"^\s*#+\s*", "", RegexOptions.Multiline);
        s = Regex.Replace(s, @"\*\*|\*|`", "");
        s = Regex.Replace(s, @"^\s*>\s?", "", RegexOptions.Multiline);
        s = Regex.Replace(s, @"\n{3,}", "\n\n");
        return s.Trim();
    }
}
