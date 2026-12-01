using System.IO;
using ZasWpfTemplate.Resources;
using ZasWpfTemplate.Services;

namespace ZasWpfTemplate.Tests;

/// <summary>%APPDATA%\ZasWpfTemplate に置くファイル。テストごとに空の置き場を用意し、終われば元の置き場（一時フォルダ）へ戻す。</summary>
public sealed class AppDataTests : IDisposable
{
    private readonly string _saved = AppDataDir.Root;
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ZasWpfTemplateTests_" + Guid.NewGuid().ToString("N"));

    public AppDataTests() => AppDataDir.Root = _root;

    public void Dispose()
    {
        AppDataDir.Root = _saved;
        try { Directory.Delete(_root, recursive: true); }
        catch (DirectoryNotFoundException) { }
        catch (IOException) { }
    }

    private string PathOf(string name) => Path.Combine(_root, name);

    private void Put(string name, string text)
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(PathOf(name), text);
    }

    // ---- settings.json -----------------------------------------------------------

    [Fact]
    public void Settings_Missing_LoadsDefaults()
    {
        var s = AppSettings.Load();
        Assert.Equal((Languages.Default, AppTheme.System, false, 1.0), (s.Language, s.Theme, s.HighContrast, s.FontScale));
    }

    [Fact]
    public void Settings_RoundTrip_WritesEnumsByName()
    {
        new AppSettings { Theme = AppTheme.Dark, HighContrast = true, FontScale = 1.5, Language = "en" }.Save();

        Assert.Contains("\"Dark\"", File.ReadAllText(PathOf("settings.json")));
        var loaded = AppSettings.Load();
        Assert.Equal((AppTheme.Dark, true, 1.5, "en"), (loaded.Theme, loaded.HighContrast, loaded.FontScale, loaded.Language));
    }

    [Fact]
    public void Settings_Broken_LoadsDefaultsAndLogs()
    {
        Put("settings.json", "not json");

        Assert.Equal(1.0, AppSettings.Load().FontScale);
        Assert.Contains("設定の読み込み", File.ReadAllText(PathOf("error.log")));
    }

    // ---- error.log ---------------------------------------------------------------

    [Fact]
    public void ErrorLog_AppendsContextAndException()
    {
        ErrorLog.Write("one", new InvalidOperationException("first"));
        ErrorLog.Write("two", new InvalidOperationException("second"));

        var log = File.ReadAllText(ErrorLog.FilePath);
        Assert.Equal(PathOf("error.log"), ErrorLog.FilePath);
        Assert.True(log.IndexOf("one") < log.IndexOf("second"));
        Assert.Contains("InvalidOperationException: first", log);
    }

    [Fact]
    public void ErrorLog_UnwritablePlace_DoesNotThrow()
    {
        // 置き場と同じ名前のファイルがあるとフォルダを作れない。記録が書けなくても処理は続ける。
        Put("blocker", "");
        AppDataDir.Root = PathOf("blocker");

        ErrorLog.Write("ctx", new InvalidOperationException("x"));

        Assert.True(File.Exists(PathOf("blocker")));
    }
}
