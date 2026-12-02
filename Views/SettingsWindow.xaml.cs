using System.Windows.Controls;
using System.Windows.Input;
using ZasWpfTemplate.Root;
using ZasWpfTemplate.ViewModels;

namespace ZasWpfTemplate.Views;

/// <summary>
/// 設定ポップアップ。中身はタブ束に混ぜず中央モーダルとして 1 枚だけ出す方針は変わらないが、
/// 器は本体（MainWindow）とは別の独立ウィンドウにしてある。閉じ方（閉じる・×・Esc）は
/// すべて Intent にして根へ上げ、実際に閉じるのは根の裁定（CloseFromRoot）。
/// </summary>
public partial class SettingsWindow : HostWindow
{
    public SettingsWindow(SettingsViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        PreviewKeyDown += OnPreviewKeyDown;
    }

    public override HostRole Role => HostRole.Settings;

    // ---- 入力 → Intent -----------------------------------------------------------

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        // 入力欄は Enter でも確定して反映する。
        if (e.Key == Key.Enter && Keyboard.FocusedElement is TextBox)
        {
            CommitFocusedInput();
            e.Handled = true;
            return;
        }
        if (e.Key != Key.Escape) return;
        CommitFocusedInput();
        this.RaiseIntent(IntentKind.CancelRequested);
        e.Handled = true;
    }

    /// <summary>入力欄の値はフォーカスが外れたときに書き戻され、その時点で反映される。打った直後に Esc や × で閉じると
    /// 書き戻されないまま閉じて入力が捨てられるので、閉じる合図の前に書き戻しておく。</summary>
    private static void CommitFocusedInput()
        => (Keyboard.FocusedElement as TextBox)?.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();

    protected override void RequestClose()
    {
        CommitFocusedInput();
        base.RequestClose();
    }
}
