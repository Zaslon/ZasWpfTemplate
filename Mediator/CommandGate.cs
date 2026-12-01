namespace ZasWpfTemplate.Mediator;

/// <summary>
/// ボタンの有効・無効。確認ダイアログ中はどれも押させない、という規則を 1 つの表にしたもの。
/// </summary>
public static class CommandGate
{
    public static bool CanExecute(AppCommand command, GateContext ctx)
    {
        // 確認ダイアログを開いている間は、先にそれへ答えてもらう（ショートカットはオーバーレイの上からでも届くため）。
        if (ctx.Shell is ShellPhase.Modal or ShellPhase.Closing) return false;

        return command switch
        {
            // 画面と設定は開いていても押せる（押し直すとその窓が前に出る）。
            AppCommand.ShowHome => true,
#if (Memo)
            AppCommand.ShowMemo => true,
#endif
            AppCommand.ShowSettings or AppCommand.ShowDisplaySettings or AppCommand.ShowAbout => true,
            _ => false,
        };
    }

    /// <summary>その種類のタブがすでに開いているか（同じ種類は 1 枚まで）。</summary>
    public static bool IsOpen(string kind, GateContext ctx) => ctx.OpenKinds.Contains(kind);
}
