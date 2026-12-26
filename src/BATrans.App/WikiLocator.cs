namespace BATrans.App;

/// <summary>定位 data-wiki\wiki.json：优先程序目录，再逐级向上找源码目录。</summary>
internal static class WikiLocator
{
    public static string Resolve()
    {
        var baseDir = AppContext.BaseDirectory;
        var candidates = new List<string> { Path.Combine(baseDir, "data-wiki", "wiki.json") };

        var dir = new DirectoryInfo(baseDir);
        for (int i = 0; i < 8 && dir is not null; i++)
        {
            candidates.Add(Path.Combine(dir.FullName, "data-wiki", "wiki.json"));
            dir = dir.Parent;
        }

        foreach (var c in candidates)
            if (File.Exists(c)) return c;

        return candidates[0];
    }
}
