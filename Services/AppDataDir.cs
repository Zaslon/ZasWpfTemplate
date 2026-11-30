using System.IO;

namespace ZasWpfTemplate.Services;

/// <summary>設定と障害ログを置く %APPDATA%\ZasWpfTemplate。</summary>
public static class AppDataDir
{
    // テストは利用者の実ファイル（settings.json・error.log）に触れないよう、
    // 何かを読み書きする前に一時フォルダへ差し替える。アプリ側からは書き換えない。
    public static string Root { get; internal set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ZasWpfTemplate");

    public static string Combine(params string[] parts) => Path.Combine(new[] { Root }.Concat(parts).ToArray());
}
