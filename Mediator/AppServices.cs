using ZasWpfTemplate.Services;

namespace ZasWpfTemplate.Mediator;

/// <summary>
/// Mediator から見た外界。IO・OS ダイアログ・時計をここでまとめ、Mediator 自身は
/// 純粋な遷移だけになるようにする（テストではこれを差し替える）。
/// </summary>
public interface IAppServices
{
    AppSettings Settings { get; }

    /// <summary>settings.json への書き戻し。</summary>
    void SaveSettings();

    void LogError(string where, Exception ex);
}

/// <summary>既存の Services/ をそのまま呼ぶ実装。判断は持たず、例外を結果型へ直すところまでを受け持つ。</summary>
public sealed class AppServices : IAppServices
{
    private readonly Action<string, Exception> _log;

    public AppServices(AppSettings settings, Action<string, Exception>? log = null)
    {
        Settings = settings;
        _log = log ?? ErrorLog.Write;
    }

    public AppSettings Settings { get; }

    public void SaveSettings() => Settings.Save();

    public void LogError(string where, Exception ex) => _log(where, ex);
}
