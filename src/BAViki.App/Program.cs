using System.Runtime.InteropServices;
using BAViki.Core;

namespace BAViki.App;

internal static class Program
{
    [DllImport("kernel32.dll")]
    private static extern bool AttachConsole(int dwProcessId);

    [DllImport("kernel32.dll")]
    private static extern bool AllocConsole();

    [STAThread]
    private static int Main(string[] args)
    {
        // 自带截图开关：--shot <png路径> [词条id]，用于生成文档配图，不受窗口遮挡影响
        if (args.Length >= 2 && args[0].Equals("--shot", StringComparison.OrdinalIgnoreCase))
            return Shot(args[1], args.Length > 2 ? args[2] : null);

        // 资料库截图：--shot-viki <png> [分类id] [记录id]
        if (args.Length >= 2 && (args[0].Equals("--shot-wiki", StringComparison.OrdinalIgnoreCase) || args[0].Equals("--shot-viki", StringComparison.OrdinalIgnoreCase)))
            return ShotWiki(args[1],
                args.Length > 2 ? args[2] : "students",
                args.Length > 3 ? args[3] : null);

        if (args.Length > 0)
        {
            // 输出被重定向（管道/文件）时直接写标准输出；否则挂到父控制台
            if (!Console.IsOutputRedirected && !AttachConsole(-1)) AllocConsole();
            if (Console.IsOutputRedirected) Console.OutputEncoding = System.Text.Encoding.UTF8;
            try
            {
                return Cli.Run(args);
            }
            catch (Exception ex)
            {
                Console.WriteLine("错误：" + ex.Message);
                return 1;
            }
            finally
            {
                Console.WriteLine();
                Console.Out.Flush();
            }
        }

        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        try
        {
            var dir = DataLocator.Resolve();
            var db = TermDatabase.Load(dir);
            Application.Run(new MainForm(db));
            return 0;
        }
        catch (Exception ex)
        {
            try
            {
                File.WriteAllText(Path.Combine(Path.GetTempPath(), "baviki-error.log"),
                    DateTime.Now + Environment.NewLine + ex);
            }
            catch
            {
                // 日志写不进去也不影响提示
            }

            MessageBox.Show("启动失败：\n\n" + ex.Message, "BAViki",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

    private static int Shot(string path, string? termId)    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        var db = TermDatabase.Load(DataLocator.Resolve());
        var form = new MainForm(db);
        form.Shown += (_, _) =>
        {
            var timer = new System.Windows.Forms.Timer { Interval = 1200 };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                try
                {
                    if (!string.IsNullOrWhiteSpace(termId)) form.SelectTerm(termId!);
                    form.Refresh();
                    form.SaveShot(path);
                }
                catch (Exception ex)
                {
                    try
                    {
                        File.WriteAllText(Path.Combine(Path.GetTempPath(), "baviki-shot-error.log"),
                            DateTime.Now + Environment.NewLine + ex);
                    }
                    catch
                    {
                        // 忽略日志写入失败
                    }
                }

                form.Close();
            };
            timer.Start();
        };
        Application.Run(form);
        return 0;
    }

    private static int ShotWiki(string path, string collectionId, string? recordId)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        var lib = WikiLibrary.Load(WikiLocator.Resolve());
        var form = new WikiForm(lib);
        form.Shown += (_, _) =>
        {
            var timer = new System.Windows.Forms.Timer { Interval = 2200 };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                try
                {
                    form.SelectCollection(collectionId);
                    if (!string.IsNullOrWhiteSpace(recordId)) form.SelectRecord(recordId!);
                    form.Refresh();
                    form.SaveShot(path);
                }
                catch (Exception ex)
                {
                    try
                    {
                        File.WriteAllText(Path.Combine(Path.GetTempPath(), "baviki-shot-error.log"),
                            DateTime.Now + Environment.NewLine + ex);
                    }
                    catch
                    {
                        // 忽略
                    }
                }

                form.Close();
            };
            timer.Start();
        };
        Application.Run(form);
        return 0;
    }
}

/// <summary>命令行：--check 体检、--stats 统计、--export 导出 CSV/Markdown。</summary>
internal static class Cli
{
    public static int Run(string[] args)
    {
        var cmd = args[0].TrimStart('-').ToLowerInvariant();
        switch (cmd)
        {
            case "check":
            case "stats":
                return Check();
            case "export":
                return Export(args.Length > 1 ? args[1] : Path.Combine(Environment.CurrentDirectory, "export"));
            case "import-students":
                return ImportStudents(args);
            case "build-wiki":
            case "build-viki":
                return BuildWiki(args);
            case "help":
            case "h":
            case "?":
                PrintHelp();
                return 0;
            default:
                PrintHelp();
                return 2;
        }
    }

    private static int Check()
    {
        var dir = DataLocator.Resolve();
        var db = TermDatabase.Load(dir);
        Console.WriteLine($"数据目录：{dir}");
        Console.WriteLine($"大块 {db.Blocks.Count} / 小块 {db.Blocks.Sum(b => b.Subs.Count)} / 词条 {db.Count}");
        Console.WriteLine();
        foreach (var b in db.Blocks)
        {
            Console.WriteLine($"[{b.Order:D2}] {b.Zh}（{b.En}）  {b.Entries.Count} 条");
            foreach (var s in b.Subs)
                Console.WriteLine($"       - {s.Zh}（{db.CountOf(b, s)}）");
        }

        var issues = db.Validate();
        Console.WriteLine();
        if (issues.Count == 0)
        {
            Console.WriteLine("体检通过：没有空块或缺失语种的词条。");
            return 0;
        }

        Console.WriteLine($"发现 {issues.Count} 个问题：");
        foreach (var i in issues) Console.WriteLine("  · " + i);
        return 1;
    }

    private static int Export(string outDir)
    {
        var db = TermDatabase.Load(DataLocator.Resolve());
        Directory.CreateDirectory(outDir);
        var csv = ExportService.ExportCsv(db, Path.Combine(outDir, "BAViki-四语术语表.csv"));
        var md = ExportService.ExportMarkdown(db, Path.Combine(outDir, "BAViki-四语术语表.md"));
        var json = ExportService.ExportJson(db, Path.Combine(outDir, "BAViki-四语术语表.json"));
        Console.WriteLine("已导出：");
        Console.WriteLine("  " + csv);
        Console.WriteLine("  " + md);
        Console.WriteLine("  " + json);
        Console.WriteLine($"词条 {db.Count} 条。");
        return 0;
    }

    private static int ImportStudents(string[] args)
    {
        var rawDir = args.Length > 1 ? args[1] : Path.Combine(Environment.CurrentDirectory, "data-raw");
        var outFile = args.Length > 2
            ? args[2]
            : Path.Combine(Environment.CurrentDirectory, "data", "04-character.json");
        Console.WriteLine($"数据源：{rawDir}");
        Console.WriteLine($"输出：{outFile}");
        var (total, added, enriched) = StudentImporter.Rebuild(rawDir, outFile);
        Console.WriteLine($"角色词条 {total} 条：新增 {added} 条，补齐全名/星级/Spine {enriched} 条。");
        return 0;
    }

    private static int BuildWiki(string[] args)
    {
        var sources = args.Length > 1 ? args[1] : Path.Combine(Environment.CurrentDirectory, "data-raw", "sources");
        var outFile = args.Length > 2
            ? args[2]
            : Path.Combine(Environment.CurrentDirectory, "data-wiki", "wiki.json");
        Console.WriteLine($"数据源目录：{sources}");
        Console.WriteLine($"输出：{outFile}");
        var (cols, records) = WikiBuilder.Build(sources, outFile);
        Console.WriteLine($"BAViki 资料库已生成：{cols} 个分类，{records} 条记录。");
        return 0;
    }

    private static void PrintHelp()
    {
        Console.WriteLine("Blue Archive Viki (BAViki) —— 蔚蓝档案四语术语对照 + BAViki 资料库");
        Console.WriteLine();
        Console.WriteLine("  BAViki.exe                 打开图形界面");
        Console.WriteLine("  BAViki.exe --check         校验数据并打印分类统计");
        Console.WriteLine("  BAViki.exe --export <dir>  导出 CSV + Markdown 到目录");
        Console.WriteLine("  BAViki.exe --import-students <原始数据目录> [输出json]");
        Console.WriteLine("                                  用 students.json / schools.json 重建角色块");
        Console.WriteLine("  BAViki.exe --build-viki [数据源目录] [输出json]");
        Console.WriteLine("                                  用多来源档案生成资料库（角色/学园/装备/道具/音乐/数据源）");
        Console.WriteLine("  BAViki.exe --shot <png>    把主界面渲染成图片");
        Console.WriteLine("  BAViki.exe --shot-viki <png> [分类id] [记录id]");
        Console.WriteLine("                                  把资料库窗口渲染成图片");
        Console.WriteLine("  BAViki.exe --help          显示本帮助");
    }
}
