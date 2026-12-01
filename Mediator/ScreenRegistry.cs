namespace ZasWpfTemplate.Mediator;

/// <summary>
/// 画面（タブ）1 種類ぶんの決まり。どこへ出すか・閉じられるかを 1 つの表にまとめる。
/// FloatSize は描画パラメータなので各 ViewModel に残す。
/// </summary>
public sealed record ScreenRule(
    string Kind,
    bool PrefersFloating,       // 行き先を覚えていないときは独立ウィンドウ
    bool IsPinned);             // 閉じられない（ホーム）

public static class ScreenRegistry
{
    // 確認ダイアログ・設定のように規則が既定どおりの画面も載せておく。
    // 載っていない画面は For が黙って既定を返すため、登録漏れはテストで全画面と突き合わせて見つける。
    private static readonly ScreenRule[] Rules =
    {
        new("HomeViewModel", false, true),
#if (Memo)
        new("MemoViewModel", false, false),
#endif
        new("SettingsViewModel", false, false),
        new("ChoiceViewModel", false, false),
    };

    private static readonly Dictionary<string, ScreenRule> ByKind = Rules.ToDictionary(r => r.Kind);

    /// <summary>未知の種類でも例外にせず既定（タブとして並べるだけ）を返す。画面を足したときに落ちないように。</summary>
    public static ScreenRule For(string? kind)
        => kind is not null && ByKind.TryGetValue(kind, out var rule)
            ? rule
            : new ScreenRule(kind ?? "", false, false);

    public static IReadOnlyList<ScreenRule> All => Rules;
}
