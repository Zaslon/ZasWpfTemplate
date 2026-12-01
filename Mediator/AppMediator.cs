using System.Runtime.CompilerServices;
using System.Windows;
using ZasWpfTemplate.Resources;
using ZasWpfTemplate.Root;
using ZasWpfTemplate.Services;
using ZasWpfTemplate.ViewModels;

[assembly: InternalsVisibleTo("ZasWpfTemplate.Tests")]

namespace ZasWpfTemplate.Mediator;

/// <summary>
/// 唯一の裁定者。すべての Intent はここを通り、3 つの直交するステートマシン
/// （ShellPhase / DragPhase / DocPhase）の遷移として処理される。
/// 外界（IO・OS ダイアログ）へは IAppServices 経由でしか触らない。
/// </summary>
public sealed class AppMediator
{
    /// <summary>タブを運んでいるとき、枠の端からこの範囲内なら合流ではなく分割の下見を出す。</summary>
    private const double EdgeZone = 48;

    private readonly IAppServices _services;
    private readonly MainViewModel _state;
    private readonly DockLayout _layout;

    /// <summary>Esc で閉じる相手。触った順に前へ来る（開いた・タブを選んだ順）。据え置きのタブは入れない。</summary>
    private readonly List<OverlayViewModel> _recent = new();

    /// <summary>窓を出している浮き枠。割り付けが正で、裁定の最後にこれと突き合わせて窓を開け閉めする。</summary>
    private readonly HashSet<DockFloat> _shownFloats = new();

    /// <summary>裁定中に溜める窓の操作。窓を閉じると中のタブが動いてまた裁定が走るので、
    /// その場で実行せず裁定の最後にまとめて出す（開け閉めの再入を構造で防ぐ）。</summary>
    private readonly List<HostCommand> _queuedHosts = new();

    private DragContext _drag = DragContext.Idle;

    /// <summary>確認ダイアログの i 番が選ばれたら次に行う裁定。ShellPhase.Modal の間だけ有効で、畳んだら捨てる。</summary>
    private Action?[]? _pendingChoices;
    private bool _modal;
    private bool _closing;
    private bool _starting;
    private bool _persistRequested;
    private int _batchDepth;

    // ---- 窓の状態（Mediator が覚えておく事実）-----------------------------------
    private bool _shellReady;
    private Guid? _shellHostId;
    private WindowState _shellWindowState = WindowState.Normal;
    private WindowBounds? _shellBounds;
    private int _popupLayers;
    private SettingsViewModel? _settingsState;
    private Guid? _settingsHostId;

    public AppMediator(IAppServices services, MainViewModel state, DockLayout layout)
    {
        _services = services;
        _state = state;
        _layout = layout;
        // どこかの枠で表に出るタブが変わった（開いた・選び直した・隣へ移った）＝触ったうち。Esc はここで一番新しいものを閉じる。
        _layout.SelectedChanged = Touch;
    }

    public ShellPhase Shell => _closing ? ShellPhase.Closing
        : _modal ? ShellPhase.Modal
        : ShellPhase.Normal;

    public DragPhase Drag => _drag.Phase;

    /// <summary>書きかけを持つ画面の状態。画面が開いていなければ NoDocument。</summary>
#if (Memo)
    public DocPhase Doc => OpenOf<MemoViewModel>() switch
    {
        null => DocPhase.NoDocument,
        { HasChanges: true } => DocPhase.Dirty,
        _ => DocPhase.Clean,
    };
#else
    public DocPhase Doc => DocPhase.NoDocument;
#endif

    /// <summary>裁定で決まった描画パラメータの更新要求。DockPresenter が受ける。</summary>
    public event Action<DragEffect>? DragEffectIssued;
    /// <summary>窓を開く・閉じる・前に出す。AppRoot.HostFactory が実行する。</summary>
    public event Action<HostCommand>? HostCommandIssued;
    /// <summary>確認ダイアログを出す／畳む（null で畳む）。ShellPresenter が受ける。</summary>
    public event Action<ConfirmSpec?>? ConfirmRequested;
    /// <summary>状態が変わった。1 つの Intent の裁定につき 1 回だけ出す。</summary>
    public event Action<StateChange>? Changed;

    /// <summary>画面上の位置（デバイスピクセル）がどの窓のどの枠に乗っているか。AppRoot が差し込む。</summary>
    public Func<Point, HitLeaf?>? HitTester { get; set; }

    /// <summary>Intent を上げた窓の引き当て。AppRoot が差し込む。</summary>
    public Func<Guid, IUiHost?>? HostLookup { get; set; }

    /// <summary>ドラッグの動き出しの閾値（DIP）。View 層の既定値（SystemParameters）を差し込む。</summary>
    public Size DragThreshold { get; set; } = new(4, 4);

    /// <summary>起動時の割り付けの復元。Presenter の購読を張ってから 1 回だけ呼ぶ。</summary>
    public void Start() => Batch(() =>
    {
        _starting = true;
        ShowOverlay(new HomeViewModel());
#if (Memo)
        ShowOverlay(new MemoViewModel());
#endif
        ApplyDisplayState();

        // 標準の枠が無いので OS は大きさを覚えてくれない。前回閉じたときの大きさをここで復元する。
        var s = Settings;
        Queue(new HostCommand.ApplyShellSize(s.WindowWidth, s.WindowHeight, s.WindowMaximized));
        _starting = false;
    });

    /// <summary>唯一の入口。</summary>
    public void Dispatch(Intent intent) => Batch(() => Route(intent));

    /// <summary>ボタンの有効・無効。ShellPresenter が Can* を出し直すときに引く。</summary>
    public bool CanExecute(AppCommand command) => CommandGate.CanExecute(command, Gate());

    private GateContext Gate() => new(Shell, Doc, _layout.Overlays.Select(o => o.Kind).ToHashSet());

    private AppSettings Settings => _services.Settings;

    // ---- 裁定の単位 ---------------------------------------------------------------

    /// <summary>
    /// 裁定 1 回ぶんの枠。中で起きた変更は最後にまとめて出す（Changed は 1 回だけ、窓の操作は最後に）。
    /// ボタンの有効・無効は IsEnabled のバインドで、WPF はこれを自動では再評価しない。
    /// Changed を受けた ShellPresenter が出し直すので、Changed を漏らすとボタンが固まったままになる。
    /// </summary>
    private void Batch(Action body)
    {
        _batchDepth++;
        try
        {
            body();
        }
        finally
        {
            if (--_batchDepth == 0) Flush();
        }
    }

    private void Flush()
    {
        if (_persistRequested)
        {
            _persistRequested = false;
            _layout.Persist();
        }
        if (!_closing) SyncFloats();

        // 未保存の印はどの裁定の後でも DocPhase から引き直す（印を立てる場所を 1 つにするため）。
        _state.IsDirty = Doc == DocPhase.Dirty;

        var hosts = _queuedHosts.ToArray();
        _queuedHosts.Clear();
        Changed?.Invoke(new StateChange(Shell, Drag, Doc));
        foreach (var command in hosts) HostCommandIssued?.Invoke(command);
    }

    private void Queue(HostCommand command) => _queuedHosts.Add(command);

    private void RequestPersist() => _persistRequested = true;

    /// <summary>浮き枠と窓を突き合わせる。中身の入った浮き枠には窓を開け、空になった・消えた浮き枠の窓は閉じる。
    /// 本体に HWND ができるまでは開けない（独立ウィンドウは本体を Owner に持つため）。</summary>
    private void SyncFloats()
    {
        if (!_shellReady) return;
        foreach (var host in _layout.Floats)
        {
            var shown = _shownFloats.Contains(host);
            if (host.HasItems && !shown)
            {
                _shownFloats.Add(host);
                Queue(new HostCommand.OpenFloating(host));
            }
            else if (!host.HasItems && shown)
            {
                _shownFloats.Remove(host);
                Queue(new HostCommand.CloseHost(host.Id));
            }
        }
        foreach (var gone in _shownFloats.Where(f => !_layout.Floats.Contains(f)).ToList())
        {
            _shownFloats.Remove(gone);
            Queue(new HostCommand.CloseHost(gone.Id));
        }
    }

    /// <summary>処理中・状態の知らせ（INF）。</summary>
    private void SetStatus(string status) => SetStatus(status, StatusSemantic.Info);

    /// <summary>操作の完了の知らせ（SUC）。</summary>
    private void SetSuccess(string status) => SetStatus(status, StatusSemantic.Success);

    private void SetStatus(string status, StatusSemantic semantic)
    {
        var attention = semantic is StatusSemantic.Warning or StatusSemantic.Error;
        // 同じ失敗を繰り返したときも光らせる（変化が無いと、押したのに何も起きなかったように見える）。
        if (_state.Status == status && _state.StatusSemantic == semantic && !attention) return;
        _state.Status = status;
        _state.StatusSemantic = semantic;
        // 光らせるのは注意を引く通知だけ。情報・成功は強調しない
        // （ZasDesignSystem implementation/common.md「ステータスバー」：Interruption 0・1 は強調しない）。
        if (attention && !_starting) Queue(new HostCommand.FlashStatus(semantic));
    }

    // ---- 振り分け -------------------------------------------------------------------

    private void Route(Intent intent)
    {
        // 終了が決まった後は、窓が閉じていく途中で上がる Intent に反応しない
        // （独立ウィンドウの中身を本体へ移し替えると、割り付けが保存直前に崩れる）。
        if (_closing) return;
        // 設定ウィンドウの HostId は、そこから最初に Intent が上がった時点で覚える（前に出す・閉じるのに使う）。
        if (_settingsState is not null && RoleOf(intent) == HostRole.Settings) _settingsHostId = intent.Context.HostId;

        var payload = intent.Payload;
        switch (intent.Kind)
        {
            case IntentKind.AreaGripPressed or IntentKind.TabGripPressed or IntentKind.SplitGripPressed
                or IntentKind.PointerMoved or IntentKind.PointerReleased or IntentKind.PointerCaptureLost:
                StepDrag(intent);
                break;
            case IntentKind.CancelRequested:
                OnCancel(intent);
                break;
            case IntentKind.ZoomFontRequested:
                ZoomFont(payload as int? ?? 0);
                break;

            case IntentKind.TabSelectRequested:
                if (OverlayOf(intent) is { } selected && _layout.LeafOf(selected) is { } leaf) leaf.Selected = selected;
                break;
            case IntentKind.TabCloseRequested:
                if (OverlayOf(intent) is { IsPinned: false } closing) RequestCloseOverlay(closing, () => CloseOverlay(closing));
                break;
            case IntentKind.AreaCloseRequested:
                if (intent.Context.LeafId is { } areaId && _layout.LeafById(areaId) is { } area)
                {
                    _layout.Dissolve(area);
                    RequestPersist();
                }
                break;
            case IntentKind.OpenScreenRequested:
                if (payload is AppCommand screen) OpenScreen(screen);
                break;
            case IntentKind.FocusScreenRequested:
                if (payload is OverlayViewModel focus && _layout.LeafOf(focus) is not null) Reveal(focus);
                break;

#if (Memo)
            case IntentKind.MemoEdited:
                // 中身は入力欄が TwoWay で書き込み済み。裁定を 1 回通して未保存の印を引き直させるだけ。
                break;

#endif
            case IntentKind.ConfirmChoiceSelected:
                Choose(payload as int? ?? -1);
                break;
            case IntentKind.ModalDismissRequested:
                if (_modal) DismissModal();
                break;

            case IntentKind.SettingsRequested:
                if (CanExecute(AppCommand.ShowSettings)) ShowSettings();
                break;
            case IntentKind.SettingsApplyRequested:
                if (_settingsState is { } applied) ApplySettingsForm(applied, intent.Context.HostId);
                break;
            case IntentKind.SettingsThemeSelected:
                if (_settingsState is { } themeForm && payload is string th && Enum.TryParse<AppTheme>(th, out var theme))
                    themeForm.Theme = theme;
                break;
            case IntentKind.SettingsHighContrastSelected:
                if (_settingsState is { } contrastForm && payload is string hc && bool.TryParse(hc, out var highContrast))
                    contrastForm.HighContrast = highContrast;
                break;

            case IntentKind.WindowCloseRequested:
                OnWindowClose(intent);
                break;
            case IntentKind.WindowBoundsChanged:
                OnWindowBounds(intent);
                break;
            case IntentKind.WindowActivated:
                if (RoleOf(intent) is HostRole.Shell)
                {
                    _shellHostId = intent.Context.HostId;
                    _shellReady = true;
                }
                break;
            case IntentKind.WindowStateChanged:
                if (RoleOf(intent) is HostRole.Shell && payload is WindowState ws) _shellWindowState = ws;
                break;

            case IntentKind.PopupLayerOpened:
                // 値選択のプルダウンと階層メニューは見た目も役割も別だが、同時に開いていると紛らわしいので
                // どちらか一方だけにする（機能上の制約ではない）。
                if (_popupLayers > 0) Queue(new HostCommand.ClosePopupLayer());
                _popupLayers++;
                break;
            case IntentKind.PopupLayerClosed:
                if (_popupLayers > 0) _popupLayers--;
                break;

            case IntentKind.UnhandledExceptionRaised:
                if (payload is Exception ex) ShowException(ex);
                break;
        }
    }

    private HostRole? RoleOf(Intent intent)
        => intent.Context.HostId is { } id ? HostLookup?.Invoke(id)?.Role : null;

    /// <summary>Intent が指すタブ。Payload にタブそのもの、無ければ Context の種類名から引く（同じ種類は 1 枚まで）。</summary>
    private OverlayViewModel? OverlayOf(Intent intent)
        => intent.Payload as OverlayViewModel ?? OverlayByKind(intent.Context.TabKind);

    private OverlayViewModel? OverlayByKind(string? kind)
        => kind is null ? null : _layout.Overlays.FirstOrDefault(o => o.Kind == kind);

    private T? OpenOf<T>() where T : OverlayViewModel => _layout.Overlays.OfType<T>().FirstOrDefault();

    // ---- ドラッグ -----------------------------------------------------------------

    private void StepDrag(Intent intent)
    {
        var ctx = intent.Context;
        var gripId = _drag.Phase == DragPhase.Idle ? ctx.LeafId : _drag.GripLeafId;
        var grip = gripId is { } g ? _layout.LeafById(g) : null;
        var siblings = grip?.Parent?.Other(grip).Leaves.Select(l => l.Id).ToList() ?? new List<int>();
        var hit = intent.Kind == IntentKind.PointerMoved && intent.ScreenPoint is { } screen ? HitTester?.Invoke(screen) : null;
        var source = intent.Kind == IntentKind.TabGripPressed && ctx.LeafId is { } s ? _layout.LeafById(s) : null;
        var sourceItems = source?.Items.Count ?? 0;
        var sourceIndex = source?.Items.ToList().FindIndex(i => i.Kind == ctx.TabKind) ?? -1;

        var env = new DragEnvironment(hit, ctx.LeafSize ?? default, ctx.LeafLocalPoint ?? default, siblings,
            _layout.AllLeaves.Count(), LayoutRules.MaxLeaves, DockSplit.MinLeafSize, EdgeZone,
            DragThreshold.Width, DragThreshold.Height, sourceItems, sourceIndex);
        var step = DragTransitions.Step(_drag, intent, env);

        _drag = step.Next;
        // 下見・着色を先に消してから木を組み替える（掴んだまま組み替えると掴みが解けなくなる）。
        // 遷移表が Clear* → Commit* の順で副作用を並べているので、その順に 1 つずつ適用する。
        foreach (var effect in step.Effect.Flat()) Apply(effect);
    }

    private void Apply(DragEffect effect)
    {
        switch (effect)
        {
            case DragEffect.CommitSplit c when _layout.LeafById(c.LeafId) is { } leaf:
                _layout.Split(leaf, c.Preview.Axis, c.Preview.Ratio, c.Preview.NewIsSecond);
                break;
            case DragEffect.CommitJoin c when _layout.LeafById(c.SurvivorLeafId) is { } leaf:
                _layout.Join(leaf);
                break;
            case DragEffect.CommitMove c when OverlayByKind(c.TabKind) is { } vm && _layout.LeafById(c.TargetLeafId) is { } leaf:
                _layout.Move(vm, leaf);
                break;
            case DragEffect.CommitTabOrder c when OverlayByKind(c.TabKind) is { } vm:
                _layout.Reorder(vm, c.To);
                break;
            case DragEffect.CommitSplitThenMove c when OverlayByKind(c.TabKind) is { } vm && _layout.LeafById(c.LeafId) is { } leaf:
                // 上限で割れなければ、割らずにその枠へタブとして合流させる。
                var target = _layout.Split(leaf, c.Preview.Axis, c.Preview.Ratio, c.Preview.NewIsSecond) ?? leaf;
                _layout.Move(vm, target);
                break;
            case DragEffect.CommitFloat c when OverlayByKind(c.TabKind) is { } vm:
                _layout.Float(vm, c.AtDip);
                break;
            case DragEffect.CommitResize c when _layout.SplitById(c.SplitId) is { } split:
                _layout.Resize(split, c.Change, c.Total);
                break;
            case DragEffect.Persist:
                RequestPersist();
                break;
            case DragEffect.ShowGhost g:
                Queue(new HostCommand.ShowDragGhost(OverlayByKind(g.TabKind)?.Title ?? g.TabKind, g.AtDip));
                break;
            case DragEffect.HideGhost:
                Queue(new HostCommand.HideDragGhost());
                break;
            case DragEffect.CommitSplit or DragEffect.CommitJoin or DragEffect.CommitMove or DragEffect.CommitTabOrder
                or DragEffect.CommitSplitThenMove or DragEffect.CommitFloat or DragEffect.CommitResize:
                // 指している枠・タブがもう無い（閉じた・畳んだ）。木は組み替えない。
                break;
            default:
                DragEffectIssued?.Invoke(effect);
                break;
        }
    }

    // ---- Esc ------------------------------------------------------------------------

    private void OnCancel(Intent intent)
    {
        var role = RoleOf(intent) ?? HostRole.Shell;
        var floatTab = role == HostRole.Floating ? ActiveTabIn(intent.Context.HostId) : null;
        var closable = role switch
        {
            HostRole.Shell => ActiveOverlay is not null,
            HostRole.Floating => floatTab is not null,
            _ => false,
        };

        switch (EscRouter.Resolve(_popupLayers > 0, _drag.Phase, Shell, role, closable))
        {
            case EscRouter.EscTarget.ClosePopupLayer:
                Queue(new HostCommand.ClosePopupLayer());
                break;
            case EscRouter.EscTarget.CancelDrag:
                StepDrag(intent);
                break;
            case EscRouter.EscTarget.DismissModal:
                DismissModal();
                break;
            case EscRouter.EscTarget.CloseActiveTabInShell:
                if (ActiveOverlay is { } active) RequestCloseOverlay(active, () => CloseOverlay(active));
                break;
            case EscRouter.EscTarget.CloseActiveTabInHost:
                if (role == HostRole.Settings) RequestCloseSettings(intent.Context.HostId);
                else if (floatTab is not null) RequestCloseOverlay(floatTab, () => CloseOverlay(floatTab));
                break;
        }
    }

    /// <summary>本体の窓で Esc が閉じる相手。持ち出したタブはその窓の Esc が閉じるので飛ばす。</summary>
    private OverlayViewModel? ActiveOverlay
        => _recent.FirstOrDefault(vm => _layout.LeafOf(vm) is not null && _layout.FloatOf(vm) is null);

    /// <summary>独立ウィンドウで Esc が閉じる相手。その窓に出ているタブのうち据え置きでないもの。</summary>
    private OverlayViewModel? ActiveTabIn(Guid? hostId)
        => hostId is { } id && _layout.FloatById(id) is { } host
            ? host.Leaves.FirstOrDefault(l => l.Selected is { IsPinned: false })?.Selected
            : null;

    private void Touch(OverlayViewModel? vm)
    {
        // 据え置きのタブは閉じられないので、Esc の行き先（＝最後に触ったタブ）にも入れない。
        if (vm is null || vm.IsPinned) return;
        _recent.Remove(vm);
        _recent.Insert(0, vm);
    }

    // ---- 確認ダイアログ -------------------------------------------------------------

    /// <summary>確認ダイアログを出す。選択肢に動作を持たせず、選ばれた番号に対応する裁定をここで保留する。</summary>
    private void Confirm(string title, string message, params (string Label, bool IsDanger, Action? Then)[] choices)
    {
        _pendingChoices = choices.Select(c => c.Then).ToArray();
        _modal = true;
        ConfirmRequested?.Invoke(new ConfirmSpec(title, message,
            choices.Select(c => new ConfirmChoice(c.Label, c.IsDanger)).ToList()));
    }

    /// <summary>設定ウィンドウの中に確認を出す。設定ウィンドウはモーダルで本体を触れないため、本体の層には出せない。
    /// 選ばれた後の流れ（Choose・DismissModal）は本体の確認と共通。</summary>
    private void ConfirmInSettings(SettingsViewModel form, string title, string message, params (string Label, bool IsDanger, Action? Then)[] choices)
    {
        _pendingChoices = choices.Select(c => c.Then).ToArray();
        _modal = true;
        form.Confirm = new ChoiceViewModel(new ConfirmSpec(title, message,
            choices.Select(c => new ConfirmChoice(c.Label, c.IsDanger)).ToList()));
    }

    private void DismissModal()
    {
        _pendingChoices = null;
        _modal = false;
        if (_settingsState is not null) _settingsState.Confirm = null;
        ConfirmRequested?.Invoke(null);
    }

    private void Choose(int index)
    {
        if (!_modal) return;
        var then = _pendingChoices is { } p && index >= 0 && index < p.Length ? p[index] : null;
        DismissModal();
        then?.Invoke();
    }

    // UI スレッドで漏れた例外はアプリを落とさず、OBS に映るオーバーレイで知らせる。
    // MessageBox は別ウィンドウになるため使わない。
    private void ShowException(Exception ex)
    {
        try
        {
            // 例外の型名は利用者の次の行動に繋がらないので出さない（記録には残る）。
            Confirm(Strings.Error_Title,
                string.Format(Strings.Error_Message, ex.Message, ErrorLog.FilePath),
                (Strings.Common_Close, false, null));
        }
        catch (Exception overlayEx)
        {
            // オーバーレイを描くこと自体が失敗する状態ではこれ以上出さず、記録だけ残す。
            _services.LogError("ErrorOverlay", overlayEx);
        }
    }

    // ---- 画面（タブ）の開閉 -------------------------------------------------------------

    private void ShowOverlay(OverlayViewModel vm)
    {
        _layout.Add(vm);
        Touch(vm);
        RequestPersist();
    }

    private void CloseOverlay(OverlayViewModel vm)
    {
        _layout.Remove(vm);
        _recent.Remove(vm);
        RequestPersist();
    }

    /// <summary>
    /// 入力内容の破棄を伴う閉じ方（タブの ×・Esc・窓を閉じる）の入口。
    /// 書きかけの変更があれば確認し、破棄してよいと答えたときだけ close を行う。
    /// </summary>
    private void RequestCloseOverlay(OverlayViewModel vm, Action close)
    {
        if (UnsavedMessageOf(vm) is not { } message) { close(); return; }
        Confirm(Strings.App_UnsavedCloseTitle, message,
            (Strings.App_CloseWithoutSaving, true, close),
            (Strings.Common_KeepEditing, false, null));
    }

    /// <summary>閉じると失われる書きかけがあれば、その確認文。無ければ null。
    /// 書きかけを持つ画面を足したら、ここに 1 行足す。</summary>
    private static string? UnsavedMessageOf(OverlayViewModel vm) => vm switch
    {
#if (Memo)
        MemoViewModel { HasChanges: true } memo => string.Format(Strings.App_UnsavedTabMessage, memo.Title),
#endif
        _ => null,
    };

    private void OpenScreen(AppCommand screen)
    {
        if (!CanExecute(screen)) return;
        switch (screen)
        {
            case AppCommand.ShowHome:
                ShowTool(() => new HomeViewModel());
                break;
#if (Memo)
            case AppCommand.ShowMemo:
                ShowTool(() => new MemoViewModel());
                break;
#endif
            case AppCommand.ShowSettings:
                ShowSettings();
                break;
            case AppCommand.ShowDisplaySettings:
                ShowDisplaySettings();
                break;
            case AppCommand.ShowAbout:
                Confirm(Strings.Menu_About, string.Format(Strings.About_Message, _state.VersionLabel),
                    (Strings.Common_Close, false, null));
                break;
        }
    }

    /// <summary>
    /// 画面を開く。すでに開いていれば作り直さず、そのタブを表に出す（見ている位置や
    /// 打ちかけの入力を捨てないため）。独立ウィンドウにいるならその窓を前に出す。
    /// </summary>
    private void ShowTool<T>(Func<T> create) where T : OverlayViewModel
    {
        if (OpenOf<T>() is { } open)
        {
            Reveal(open);
            return;
        }
        open = create();
        ShowOverlay(open);
        FocusOverlay(open);
    }

    /// <summary>開いているタブを表に出し、そのタブがいる窓を前に出す。</summary>
    private void Reveal(OverlayViewModel vm)
    {
        if (_layout.LeafOf(vm) is { } leaf) leaf.Selected = vm;
        FocusOverlay(vm);
    }

    /// <summary>そのタブがいる窓を前に出す。</summary>
    private void FocusOverlay(OverlayViewModel vm)
    {
        if (_layout.FloatOf(vm) is { } host) Queue(new HostCommand.FocusHost(host.Id));
        else if (_shellHostId is { } shell) Queue(new HostCommand.FocusHost(shell));
    }

    // ---- 文字サイズ -----------------------------------------------------------------

    /// <summary>Ctrl＋ホイール・Ctrl＋＋／－で、文字の大きさを選択肢 1 つぶん動かす。動かす値は表示の設定の
    /// 「文字の大きさ」そのもの。</summary>
    private void ZoomFont(int steps)
    {
        var scale = TextStyles.StepScale(Settings.FontScale, steps);
        if (Math.Abs(scale - Settings.FontScale) < 0.001) return;

        Settings.FontScale = scale;
        _services.SaveSettings();
        ApplyDisplayState();
        _settingsState?.Display.SyncFontScale(scale);
        SetStatus(string.Format(Strings.Main_FontScaleStatus, TextStyles.NearestBody(scale)));
    }

    // ---- 表示の設定 -------------------------------------------------------------------

    /// <summary>表示の設定は設定ウィンドウの「表示」タブにある。メニューの「表示 → 表示の設定…」は、
    /// ZasDesignSystem rules.md「表示の設定を備える」が求める「表示」メニューからの入口として残し、そのタブを開く。</summary>
    private void ShowDisplaySettings()
    {
        ShowSettings();
        if (_settingsState is { } form) form.IsDisplayTabSelected = true;
    }

    private void ApplyDisplaySettings(DisplaySettingsViewModel vm)
    {
        Settings.UiScale = Math.Clamp(vm.UiScale, TextStyles.MinScale, TextStyles.MaxScale);
        Settings.FontScale = Math.Clamp(vm.FontScale, TextStyles.MinScale, TextStyles.MaxScale);
        Settings.Density = vm.Density;
        Settings.UiFontFamily = vm.FontFamilyName;
        _services.SaveSettings();
        ApplyDisplayState();
    }

    /// <summary>表示の設定を共有の状態（FontScaleState）へ写す。手で書き換えた settings.json は範囲外の倍率を持ちうるので、ここで丸める。</summary>
    private void ApplyDisplayState()
    {
        var display = FontScaleState.Instance;
        display.Density = Settings.Density;
        display.Scale = Math.Clamp(Settings.FontScale, TextStyles.MinScale, TextStyles.MaxScale);
        display.UiScale = Math.Clamp(Settings.UiScale, TextStyles.MinScale, TextStyles.MaxScale);
        display.UiFont = UiFonts.Compose(Settings.UiFontFamily, Strings.Meta_UIFontFamily);
    }

    // ---- 窓 -----------------------------------------------------------------------

    private void OnWindowClose(Intent intent)
    {
        var hostId = intent.Context.HostId;
        switch (RoleOf(intent))
        {
            case HostRole.Shell:
                _shellHostId = hostId;
                if (intent.Payload is WindowBounds bounds) _shellBounds = bounds;
                if (Doc == DocPhase.Dirty && _layout.Overlays.FirstOrDefault(vm => UnsavedMessageOf(vm) is not null) is { } unsaved)
                {
                    Confirm(Strings.App_UnsavedCloseTitle, string.Format(Strings.App_UnsavedCloseMessage, unsaved.Title),
                        (Strings.App_ExitWithoutSaving, true, BeginClosing),
                        (Strings.Common_KeepEditing, false, null));
                }
                else BeginClosing();
                break;

            case HostRole.Floating:
                if (hostId is { } id && _layout.FloatById(id) is { } host)
                {
                    // 手で閉じた独立ウィンドウ。中のタブは閉じ、閉じられない据え置きのタブ（ホーム）は
                    // 本体へ引き取る。位置の記憶ごと浮き枠を落とす（窓は裁定の最後に閉じる）。
                    // 中に書きかけの画面があれば、窓ごと捨ててよいかを先に確かめる。
                    var dirty = host.Items.FirstOrDefault(vm => UnsavedMessageOf(vm) is not null);
                    void CloseFloat()
                    {
                        foreach (var vm in host.Items.Where(vm => !vm.IsPinned).ToList()) CloseOverlay(vm);
                        _layout.Discard(host);
                        RequestPersist();
                    }
                    if (dirty is null) CloseFloat();
                    else RequestCloseOverlay(dirty, CloseFloat);
                }
                else if (hostId is { } orphan) Queue(new HostCommand.CloseHost(orphan));
                break;

            case HostRole.Settings:
                RequestCloseSettings(hostId);
                break;
        }
    }

    private void OnWindowBounds(Intent intent)
    {
        switch (RoleOf(intent))
        {
            case HostRole.Floating when intent.Payload is Rect rect && intent.Context.HostId is { } id && _layout.FloatById(id) is { } host:
                // 独立ウィンドウの位置と大きさは動かすたび浮き枠に控えておくだけで、次の書き戻しで設定に残る。
                host.Bounds = rect;
                break;
            case HostRole.Shell when intent.Payload is WindowBounds bounds:
                _shellBounds = bounds;
                break;
        }
    }

    /// <summary>終了。割り付けと窓の大きさを保存してから、すべての窓を閉じる。
    /// 独立ウィンドウの中身は本体へ移し替えない（割り付けが保存直前に崩れるため）。</summary>
    private void BeginClosing()
    {
        if (_shellBounds is { } b)
        {
            Settings.WindowWidth = b.Width;
            Settings.WindowHeight = b.Height;
            Settings.WindowMaximized = b.Maximized;
        }
        // 独立ウィンドウの位置と大きさは浮き枠に控えてあるだけなので、ここで設定ごと書き出す。
        _persistRequested = false;
        _layout.Persist();

        _closing = true;
        foreach (var host in _shownFloats) Queue(new HostCommand.CloseHost(host.Id));
        _shownFloats.Clear();
        if (_settingsHostId is { } settings) Queue(new HostCommand.CloseHost(settings));
        if (_shellHostId is { } shell) Queue(new HostCommand.CloseHost(shell));
    }

    // ---- 設定 -----------------------------------------------------------------------

    /// <summary>設定は他の画面と違い独立ウィンドウで開く。二重には開かない（開いていれば前に出す）。</summary>
    private void ShowSettings()
    {
        if (_settingsState is not null)
        {
            if (_settingsHostId is { } open) Queue(new HostCommand.FocusHost(open));
            return;
        }
        var form = new SettingsViewModel(Settings);
        form.Display.Changed += () => ApplyDisplaySettings(form.Display);
        _settingsState = form;
        Queue(new HostCommand.OpenSettings(_settingsState));
    }

    /// <summary>［キャンセル］・×・Esc で閉じる入口。［適用］していない変更があれば、捨ててよいかを確かめる。</summary>
    private void RequestCloseSettings(Guid? hostId)
    {
        if (_settingsState is not { HasChanges: true } form) { CloseSettings(hostId); return; }
        ConfirmInSettings(form, Strings.Settings_UnappliedTitle, Strings.Settings_UnappliedMessage,
            (Strings.Settings_DiscardButton, true, () => CloseSettings(hostId)),
            (Strings.Common_KeepEditing, false, null));
    }

    private void CloseSettings(Guid? hostId)
    {
        _settingsState = null;
        var id = hostId ?? _settingsHostId;
        _settingsHostId = null;
        if (id is { } close) Queue(new HostCommand.CloseHost(close));
    }

    // MainWindow の MinWidth / MinHeight（XAML）と同じ下限。ここより小さい値は
    // ウィンドウ側で結局弾かれるだけなので、適用前にクランプして食い違いを見せない。
    private const double MinWindowWidth = 900;
    private const double MinWindowHeight = 600;

    private void ApplySettingsForm(SettingsViewModel form, Guid? hostId)
    {
        var s = Settings;
        s.Language = form.Language;
        if (s.Theme != form.Theme || s.HighContrast != form.HighContrast)
        {
            s.Theme = form.Theme;
            s.HighContrast = form.HighContrast;
            Queue(new HostCommand.ApplyTheme(s.Theme, s.HighContrast));
        }
        s.WindowWidth = Math.Max(form.WindowWidth, MinWindowWidth);
        s.WindowHeight = Math.Max(form.WindowHeight, MinWindowHeight);
        _services.SaveSettings();

        // 本体の窓は、最大化中に Width/Height を上書きすると元に戻したときの大きさが狂うため、通常時だけ大きさを反映する。
        var normal = _shellWindowState == WindowState.Normal;
        Queue(new HostCommand.ApplyShellSize(
            normal ? s.WindowWidth : double.NaN, normal ? s.WindowHeight : double.NaN));
        SetSuccess(Strings.Settings_AppliedStatus);
        CloseSettings(hostId);
    }

    // ---- メニュー -------------------------------------------------------------------

    // メニューバーの並びと中身は ZasDesignSystem rules.md「パソコンのソフトにはメニューバーを設ける」に従う
    // （ファイル・編集・表示・ソフト固有［ツール・ウィンドウ］・設定・ヘルプ）。
    // 選ぶとさらに入力を求める項目（設定の窓）にだけ Ellipsis を付ける。

    public IReadOnlyList<MenuActionSpec> BuildFileMenu() => new[]
    {
        // 終了は本体の × と同じ入口（未保存の確認を通る）。窓の大きさは WindowBoundsChanged で控えてある。
        new MenuActionSpec(Strings.Menu_Exit, "", IntentKind.WindowCloseRequested, null, true, false, true,
            Shortcut: "Alt+F4", AccessKey: 'X'),
    };

    public IReadOnlyList<MenuActionSpec> BuildViewMenu() => new[]
    {
        Screen(Strings.Home_Title, AppCommand.ShowHome, 'H'),
#if (Memo)
        Screen(Strings.Memo_Title, AppCommand.ShowMemo, 'M'),
#endif
        new MenuActionSpec(Strings.Display_Title, "", IntentKind.OpenScreenRequested, AppCommand.ShowDisplaySettings,
            CanExecute(AppCommand.ShowDisplaySettings), false, true, AccessKey: 'D', Ellipsis: true, GroupStart: true),
        // Ctrl＋ホイールは画面上に手掛かりが無いので、同じ操作をここにも置く。
        new MenuActionSpec(Strings.Menu_ZoomIn, "", IntentKind.ZoomFontRequested, 1, true, false, true,
            Shortcut: "Ctrl++", AccessKey: 'I'),
        new MenuActionSpec(Strings.Menu_ZoomOut, "", IntentKind.ZoomFontRequested, -1, true, false, true,
            Shortcut: "Ctrl+-", AccessKey: 'O'),
    };

    private MenuActionSpec Screen(string header, AppCommand command, char accessKey)
        => new(header, "", IntentKind.OpenScreenRequested, command, CanExecute(command), false, true, AccessKey: accessKey);

    /// <summary>開いている画面の一覧。選ぶとそのタブを表に出し、いる窓を前に出す。
    /// アクセスキーは並び順の数字（Windows の「ウィンドウ」メニューの慣習）で、10 枚目からは付けない。</summary>
    public IReadOnlyList<MenuActionSpec> BuildWindowMenu()
        => _layout.Overlays.Select((vm, i) => new MenuActionSpec(vm.Title, "", IntentKind.FocusScreenRequested, vm,
            Shell == ShellPhase.Normal, false, true, AccessKey: i < 9 ? (char)('1' + i) : ' ')).ToList();

    public IReadOnlyList<MenuActionSpec> BuildSettingsMenu() => new[]
    {
        new MenuActionSpec(Strings.Settings_Title, "", IntentKind.SettingsRequested, null, CanExecute(AppCommand.ShowSettings), false, true,
            AccessKey: 'S', Ellipsis: true),
    };

    public IReadOnlyList<MenuActionSpec> BuildHelpMenu() => new[]
    {
        new MenuActionSpec(Strings.Menu_About, "", IntentKind.OpenScreenRequested, AppCommand.ShowAbout, CanExecute(AppCommand.ShowAbout), false, true,
            AccessKey: 'A'),
    };
}

/// <summary>
/// メニュー 1 項目の描画パラメータ。押されたら Intent が上がるだけで Command は持たない。
/// プロパティ名は Themes/Theme.xaml の MenuActionTemplate が参照する名前と揃えてある。
/// <see cref="Shortcut"/> は項目の右端に出す表示だけで、キーの割り当ては MainWindow が持つ。
/// </summary>
public sealed record MenuActionSpec(
    string Header, string ToolTip, IntentKind Intent, object? Payload,
    bool IsEnabled, bool IsPrimary, bool IsVisible,
    string Shortcut = "", char AccessKey = '\0', bool Ellipsis = false, bool GroupStart = false)
{
    /// <summary>「開く(O)…」のように、アクセスキーと「…」を付けた見出し。</summary>
    public string Label => Header + (AccessKey != '\0' ? $"({AccessKey})" : "") + (Ellipsis ? "…" : "");
}
