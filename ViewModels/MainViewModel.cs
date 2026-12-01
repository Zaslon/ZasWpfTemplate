using ZasWpfTemplate.Mediator;
using ZasWpfTemplate.Resources;
using ZasWpfTemplate.Services;

namespace ZasWpfTemplate.ViewModels;

/// <summary>
/// 本体の窓の描画パラメータの入れ物。書き込むのは AppMediator と Presenter だけで、
/// View はここを読むか、入力欄の値を TwoWay で預けるだけ（判断を持たない）。
/// </summary>
public sealed class MainViewModel : ViewModelBase
{
    private bool _isDirty;
    private OverlayViewModel? _modal;
    private string _status = "";

    /// <param name="saveSettings">設定を書き出す手段。既定は settings.json への保存。</param>
    public MainViewModel(AppSettings settings, Action? saveSettings = null)
    {
        Settings = settings;
        Layout = new DockLayout(settings, saveSettings);
    }

    public AppSettings Settings { get; }

    /// <summary>画面の割り付け。オーバーレイはここのどれかの枠に入って初めて画面に出る。</summary>
    public DockLayout Layout { get; }

    /// <summary>ヘッダに出すアプリ名。</summary>
    public string AppName => Strings.App_Name;

    public bool IsDirty
    {
        get => _isDirty;
        internal set { if (Set(ref _isDirty, value)) Raise(nameof(WindowTitle)); }
    }

    public string WindowTitle => $"{AppName}{(IsDirty ? " *" : "")}";

    public string Status
    {
        get => _status;
        internal set => Set(ref _status, value);
    }

    private StatusSemantic _statusSemantic;

    /// <summary>Status の種類。ステータスバーはこれでノティフィケーションアイコンと強調の色を選ぶ。</summary>
    public StatusSemantic StatusSemantic
    {
        get => _statusSemantic;
        internal set => Set(ref _statusSemantic, value);
    }

    /// <summary>AssemblyVersion（csproj の ApplyVersionPatch が組み立てる）をそのまま表示する。</summary>
    public string VersionLabel => string.Format(Strings.Main_VersionLabel, System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "?");

    /// <summary>確認ダイアログ専用の層。窓全体を覆い、ドッキング中の画面を閉じずに上へ重ねる。</summary>
    public OverlayViewModel? ModalOverlay
    {
        get => _modal;
        internal set => Set(ref _modal, value);
    }

    // ---- ボタンの有効・無効（ShellPresenter が Mediator の裁定を写す）----------------

#if (Memo)
    private bool _canShowMemo;

    public bool CanShowMemo { get => _canShowMemo; internal set => Set(ref _canShowMemo, value); }
#endif

    // ---- ヘッダの階層メニュー（ShellPresenter が Mediator の組んだ項目を写す）----------

    private IReadOnlyList<MenuActionSpec> _fileMenuItems = Array.Empty<MenuActionSpec>();
    private IReadOnlyList<MenuActionSpec> _viewMenuItems = Array.Empty<MenuActionSpec>();
    private IReadOnlyList<MenuActionSpec> _windowMenuItems = Array.Empty<MenuActionSpec>();
    private IReadOnlyList<MenuActionSpec> _settingsMenuItems = Array.Empty<MenuActionSpec>();
    private IReadOnlyList<MenuActionSpec> _helpMenuItems = Array.Empty<MenuActionSpec>();

    public IReadOnlyList<MenuActionSpec> FileMenuItems { get => _fileMenuItems; internal set => Set(ref _fileMenuItems, value); }
    public IReadOnlyList<MenuActionSpec> ViewMenuItems { get => _viewMenuItems; internal set => Set(ref _viewMenuItems, value); }
    public IReadOnlyList<MenuActionSpec> WindowMenuItems { get => _windowMenuItems; internal set => Set(ref _windowMenuItems, value); }
    public IReadOnlyList<MenuActionSpec> SettingsMenuItems { get => _settingsMenuItems; internal set => Set(ref _settingsMenuItems, value); }
    public IReadOnlyList<MenuActionSpec> HelpMenuItems { get => _helpMenuItems; internal set => Set(ref _helpMenuItems, value); }
}
