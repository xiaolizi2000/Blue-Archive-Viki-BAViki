namespace BATrans.App;

/// <summary>定位 data 目录：先看程序目录，再逐级向上找，兼容 dotnet run 与发布后的单目录部署。</summary>
internal static class DataLocator
{
    public static string Resolve()
    {
        var candidates = new List<string>();
        var baseDir = AppContext.BaseDirectory;
        candidates.Add(Path.Combine(baseDir, "data"));

        var dir = new DirectoryInfo(baseDir);
        for (int i = 0; i < 8 && dir is not null; i++)
        {
            candidates.Add(Path.Combine(dir.FullName, "data"));
            dir = dir.Parent;
        }

        foreach (var c in candidates)
        {
            if (Directory.Exists(c) && Directory.GetFiles(c, "*.json").Length > 0)
                return c;
        }

        return Path.Combine(baseDir, "data");
    }
}
