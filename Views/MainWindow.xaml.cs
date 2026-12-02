using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ZasWpfTemplate.Mediator;
using ZasWpfTemplate.Root;
using ZasWpfTemplate.ViewModels;

namespace ZasWpfTemplate.Views;

/// <summary>
/// 本体の窓。Root の子（IUiHost）として登録され、入力はすべて Intent にして根へ上げる。
/// ここに残るのはメニューバーのキー操作と、
/// WPF の API でしか行えない描画（ステータスを光らせる）だけ。
/// </summary>
public partial class MainWindow : HostWindow
{
    public MainWindow(MainViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        PreviewKeyDown += OnPreviewKeyDown;
        PreviewKeyUp += OnPreviewKeyUp;
        PreviewMouseDown += (_, _) => _altAlone = false;
        KeyDown += OnShortcutKeyDown;
        StateChanged += (_, _) =>
        {
            ApplyWindowState();
            RaiseBounds();
        };
        // メニューバーの［終了］は × と違って窓の大きさを渡さないので、大きさは変わるたびに控えさせておく。
        SizeChanged += (_, _) => RaiseBounds();
        // 独立ウィンドウは本体を Owner に持つので、本体に HWND ができてから開かせる。
        Loaded += (_, _) =>
        {
            this.RaiseIntent(IntentKind.WindowActivated);
            // 起動時の復元は Show より前に最大化するので、StateChanged が来ない。
            ApplyWindowState();
        };
    }

    public override HostRole Role => HostRole.Shell;

    protected override Button MaximizeButton => MaximizeRestoreButton;

    // ---- 根から受ける描画の指示 ------------------------------------------------------

    /// <summary>窓の大きさ。幅・高さが NaN なら大きさは変えない（最大化中に上書きすると
    /// 元に戻したときの大きさが狂うため、裁定側が NaN で渡してくる）。</summary>
    public void ApplyShellSize(double width, double height, bool maximize)
    {
        if (!double.IsNaN(width)) Width = width;
        if (!double.IsNaN(height)) Height = height;
        if (maximize) WindowState = WindowState.Maximized;
    }

    // 裁定側は警告・失敗のときだけ指示する。連続で来ても Storyboard.Begin は前回分を上書きするだけで済む。
    // OS の視覚効果（アニメーション）を切っている場合は、強調の色を一定時間だけ出してアニメーション無しで戻す
    // （ZasDesignSystem implementation/common.md「ステータスバー」）。
    public void FlashStatus(StatusSemantic semantic)
    {
        // 高コントラストでは強調しない。失敗の反転は MainWindow.xaml のトリガーが表示している間ずっと掛ける。
        if (ContrastState.Instance.IsHigh) return;
        StatusFlashBrush.Color = (Color)FindResource(semantic switch
        {
            StatusSemantic.Error => "StatusErrorColor",
            StatusSemantic.Warning => "StatusWarningColor",
            StatusSemantic.Success => "StatusSuccessColor",
            _ => "StatusInfoColor",
        });
        var key = SystemParameters.ClientAreaAnimation ? "StatusFlashStoryboard" : "StatusFailureHoldStoryboard";
        ((Storyboard)Resources[key]).Begin(StatusFlashBorder);
    }

    // ---- 入力 → Intent -----------------------------------------------------------

    private void RaiseBounds()
    {
        if (!IsLoaded) return;
        this.RaiseIntent(IntentKind.WindowBoundsChanged, CurrentBounds);
    }

    /// <summary>最大化・最小化中は、その値ではなく通常時の矩形（RestoreBounds）
    /// （最小化したまま閉じた場合も、その前の通常時の矩形が残っている）。</summary>
    private WindowBounds CurrentBounds => WindowState == WindowState.Normal
        ? new WindowBounds(Width, Height, false)
        : new WindowBounds(RestoreBounds.Width, RestoreBounds.Height, WindowState == WindowState.Maximized);

    // ---- メニューバー ---------------------------------------------------------------

    /// <summary>Alt を単独で押して離したか。間に他のキーやクリックが入ったら、Alt＋文字などの組み合わせとみなす。</summary>
    private bool _altAlone;

    private bool MenuBarFocused => MenuBar.IsKeyboardFocusWithin;

    private IEnumerable<MenuButton> MenuBarItems => MenuBar.Children.OfType<MenuButton>().Where(m => m.IsVisible && m.IsEnabled);

    /// <summary>Alt か F10 でメニューバーへ移る。メニューバーにいるときは、移る前の要素へ戻る
    /// （ZasDesignSystem rules.md「パソコンのソフトにはメニューバーを設ける」）。</summary>
    private void ToggleMenuBar()
    {
        if (MenuBarFocused) MenuButton.LeaveMenuBar();
        else MenuBarItems.FirstOrDefault()?.Focus();
    }

    private void OnPreviewKeyUp(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.System && e.SystemKey is Key.LeftAlt or Key.RightAlt && _altAlone)
        {
            _altAlone = false;
            ToggleMenuBar();
            e.Handled = true;
        }
    }

    // Esc の行き先（一覧 → ドラッグ → 確認ダイアログ → 最後に触ったタブ）は根が決める。
    // ここは Preview（＝ウィンドウが最初に見る段）なので、Esc が子の画面に食われる前に拾える。
    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (e.Key == Key.System && key is Key.LeftAlt or Key.RightAlt)
        {
            _altAlone = !e.IsRepeat || _altAlone;
            return;
        }
        _altAlone = false;

        // F10 はシステムキーとして届く。Shift＋F10（右クリックの代わり）は別の操作なので拾わない。
        if (key == Key.F10 && Keyboard.Modifiers == ModifierKeys.None)
        {
            ToggleMenuBar();
            e.Handled = true;
            return;
        }

        // Alt＋アクセスキーで、そのメニューを開く。Alt＋F4 などの OS の組み合わせは文字キーではないので当たらない。
        if (e.Key == Key.System && Keyboard.Modifiers == ModifierKeys.Alt && key is >= Key.A and <= Key.Z)
        {
            var letter = ((char)('A' + (key - Key.A))).ToString();
            if (MenuBarItems.FirstOrDefault(m => string.Equals(m.AccessKey, letter, StringComparison.OrdinalIgnoreCase)) is { } menu)
            {
                menu.Focus();
                menu.OpenWithKeyboard();
                e.Handled = true;
            }
            return;
        }

        if (e.Key != Key.Escape) return;
        // メニューバーの見出しにいて一覧が開いていなければ、メニューバーを出るだけにする（タブを閉じない）。
        if (MenuBarFocused && !MenuBarItems.Any(m => m.IsOpen))
        {
            MenuButton.LeaveMenuBar();
            e.Handled = true;
            return;
        }
        this.RaiseIntent(IntentKind.CancelRequested);
        e.Handled = true;
    }

    // ショートカットは子の画面が使わなかったキーだけを拾う（Preview ではなく KeyDown）。
    // 入力欄が自分で処理するキー（文字入力や Enter）は先にそちらで処理される。
    private void OnShortcutKeyDown(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var zoom = Keyboard.Modifiers switch
        {
            ModifierKeys.Control => key switch
            {
                Key.OemPlus or Key.Add => 1,
                Key.OemMinus or Key.Subtract => -1,
                _ => 0,
            },
            // 日本語配列の「＋」は Shift＋「;」で打つので、Shift 付きでも拡大として受ける。
            ModifierKeys.Control | ModifierKeys.Shift when key == Key.OemPlus => 1,
            _ => 0,
        };
        if (zoom == 0) return;
        this.RaiseIntent(IntentKind.ZoomFontRequested, zoom);
        e.Handled = true;
    }

    private void ApplyWindowState()
    {
        UpdateMaximizeRestoreIcon();
        this.RaiseIntent(IntentKind.WindowStateChanged, WindowState);
    }

    protected override void RequestClose() => this.RaiseIntent(IntentKind.WindowCloseRequested, CurrentBounds);
}
