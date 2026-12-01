using System.Windows;
using ZasWpfTemplate.Mediator;
using ZasWpfTemplate.Resources;
using ZasWpfTemplate.Root;
using ZasWpfTemplate.Services;
using ZasWpfTemplate.ViewModels;

namespace ZasWpfTemplate.Tests;

/// <summary>画面の中身に依らない殻の裁定（確認ダイアログ・Esc・ドラッグ・窓・設定・メニュー）。</summary>
public class AppMediatorTests
{
    /// <summary>ホームと同じ枠に閉じられるタブを 1 枚足す（ホームが 0 番、足したタブが 1 番）。</summary>
    private static (ProbeA Probe, DockLeaf Leaf) AddProbe(MediatorHarness h)
    {
        var probe = new ProbeA();
        h.State.Layout.Add(probe);
        return (probe, h.State.Layout.LeafOf(probe)!);
    }

    private static SettingsViewModel OpenSettings(MediatorHarness h)
    {
        h.Send(IntentKind.SettingsRequested);
        return Assert.IsType<HostCommand.OpenSettings>(h.HostCommands.Last()).State;
    }

    private static IEnumerable<DockNodeSettings> SavedLeaves(DockNodeSettings node)
        => node.First is { } first && node.Second is { } second
            ? SavedLeaves(first).Concat(SavedLeaves(second))
            : new[] { node };

    // ---- 確認ダイアログ -------------------------------------------------------------

    [Fact]
    public void Modal_BlocksOpeningScreens()
    {
        var h = new MediatorHarness();
        h.Send(IntentKind.UnhandledExceptionRaised, new InvalidOperationException("x"));
        Assert.Equal(ShellPhase.Modal, h.M.Shell);

        h.Send(IntentKind.OpenScreenRequested, AppCommand.ShowSettings);
        Assert.Empty(h.HostCommands.OfType<HostCommand.OpenSettings>());

        h.Send(IntentKind.ModalDismissRequested);
        Assert.Equal(ShellPhase.Normal, h.M.Shell);
    }

    [Fact]
    public void Esc_DismissesModalWithoutRunningChoice()
    {
        var h = new MediatorHarness();
        h.Send(IntentKind.UnhandledExceptionRaised, new InvalidOperationException("x"));

        h.Send(IntentKind.CancelRequested);

        Assert.Equal(ShellPhase.Normal, h.M.Shell);
        Assert.NotNull(h.Open<HomeViewModel>());
    }

    [Fact]
    public void UnhandledException_IsShownInTheOverlay()
    {
        var h = new MediatorHarness();
        h.Send(IntentKind.UnhandledExceptionRaised, new InvalidOperationException("oops"));

        Assert.Equal(ShellPhase.Modal, h.M.Shell);
        Assert.Equal(Strings.Error_Title, h.Confirm!.Title);
        Assert.Contains("oops", h.Confirm.Message);
        // 例外の型名は利用者の役に立たないので出さない（記録には残る）。
        Assert.DoesNotContain("InvalidOperationException", h.Confirm.Message);
    }

    // ---- 終了 ----------------------------------------------------------------------

    [Fact]
    public void Closing_IgnoresLaterIntents()
    {
        var h = new MediatorHarness();
        h.Send(IntentKind.WindowCloseRequested, new WindowBounds(1000, 700, false));
        Assert.Equal(ShellPhase.Closing, h.M.Shell);
        Assert.Equal(1000, h.Services.Settings.WindowWidth);
        Assert.Contains(new HostCommand.CloseHost(h.Shell.HostId), h.HostCommands);

        h.HostCommands.Clear();
        h.Send(IntentKind.SettingsRequested);
        h.Send(IntentKind.OpenScreenRequested, AppCommand.ShowAbout);
        Assert.Empty(h.HostCommands);
        Assert.Null(h.Confirm);
    }

    [Fact]
    public void Closing_ClosesEveryWindowAndRemembersShellBounds()
    {
        var h = new MediatorHarness();
        var floating = h.State.Layout.Float(new ProbeA(), null)!;
        h.Send(IntentKind.WindowActivated);
        OpenSettings(h);
        var settings = h.AddHost(HostRole.Settings);
        h.Send(IntentKind.SettingsThemeSelected, nameof(AppTheme.Dark), from: settings);
        h.Send(IntentKind.WindowBoundsChanged, new WindowBounds(1200, 700, true));
        h.HostCommands.Clear();

        h.Send(IntentKind.WindowCloseRequested);

        Assert.Equal(new HostCommand[]
        {
            new HostCommand.CloseHost(floating.Id), new HostCommand.CloseHost(settings.HostId), new HostCommand.CloseHost(h.Shell.HostId),
        }, h.HostCommands.OfType<HostCommand.CloseHost>());
        Assert.Equal((1200.0, 700.0, true), (h.Services.Settings.WindowWidth, h.Services.Settings.WindowHeight, h.Services.Settings.WindowMaximized));
    }

    // ---- 裁定の単位 ------------------------------------------------------------------

    [Fact]
    public void ChangedFiresOncePerIntent()
    {
        try
        {
            var h = new MediatorHarness();
            foreach (var (kind, payload) in new (IntentKind, object?)[]
                     {
                         (IntentKind.ZoomFontRequested, 1), (IntentKind.OpenScreenRequested, AppCommand.ShowHome),
                         (IntentKind.SettingsRequested, null), (IntentKind.CancelRequested, null),
                     })
            {
                var before = h.ChangedCount;
                h.Send(kind, payload);
                Assert.Equal(before + 1, h.ChangedCount);
            }
        }
        finally { FontScaleState.Instance.Scale = 1.0; }
    }

    // 成功・情報は強調しない（ZasDesignSystem implementation/common.md「ステータスバー」：Interruption 0・1 は強調しない）。
    [Fact]
    public void SuccessStatus_IsShownWithoutFlashing()
    {
        var h = new MediatorHarness();
        OpenSettings(h);
        h.HostCommands.Clear();

        h.Send(IntentKind.SettingsApplyRequested, from: h.AddHost(HostRole.Settings));

        Assert.Equal((Strings.Settings_AppliedStatus, StatusSemantic.Success), (h.State.Status, h.State.StatusSemantic));
        Assert.DoesNotContain(h.HostCommands, c => c is HostCommand.FlashStatus);
    }

    // ---- 文字サイズ ------------------------------------------------------------------

    [Fact]
    public void ZoomFont_StepsByBodySizeAndClamps()
    {
        try
        {
            var h = new MediatorHarness(s => s.Settings.FontScale = 1.0);
            h.Send(IntentKind.ZoomFontRequested, 1);
            // 標準の密度では本文 16px → 18px。
            Assert.Equal(18 / 16.0, h.Services.Settings.FontScale, 3);
            Assert.Equal(18 / 16.0, FontScaleState.Instance.Scale, 3);

            h.Send(IntentKind.ZoomFontRequested, -1);
            var saves = h.Services.SettingsSaves;
            h.Send(IntentKind.ZoomFontRequested, -1);
            Assert.Equal(1.0, h.Services.Settings.FontScale);
            Assert.Equal(saves, h.Services.SettingsSaves);
        }
        finally { FontScaleState.Instance.Scale = 1.0; }
    }

    [Fact]
    public void ZoomFont_PullsOutOfRangeScaleIntoRange()
    {
        try
        {
            // 手で書き換えた settings.json の倍率でも、上へ動かすと font-scale の上限 2.0 に収まる。
            var h = new MediatorHarness(s => s.Settings.FontScale = 2.95);
            h.Send(IntentKind.ZoomFontRequested, 1);
            Assert.Equal(2.0, h.Services.Settings.FontScale);
        }
        finally { FontScaleState.Instance.Scale = 1.0; }
    }

    // ---- 一覧（DropDown / MenuButton）と Esc -------------------------------------------

    [Fact]
    public void Popup_EscClosesPopupFirst_ThenNextLayer()
    {
        var h = new MediatorHarness();
        h.Send(IntentKind.PopupLayerOpened);

        h.HostCommands.Clear();
        h.Send(IntentKind.CancelRequested);
        Assert.Equal(new HostCommand[] { new HostCommand.ClosePopupLayer() }, h.HostCommands);

        h.Send(IntentKind.PopupLayerClosed);
        h.HostCommands.Clear();
        h.Send(IntentKind.CancelRequested);
        Assert.DoesNotContain(new HostCommand.ClosePopupLayer(), h.HostCommands);
    }

    [Fact]
    public void Popup_OpeningSecond_ClosesFirst()
    {
        var h = new MediatorHarness();
        h.Send(IntentKind.PopupLayerOpened);
        h.HostCommands.Clear();
        h.Send(IntentKind.PopupLayerOpened);
        Assert.Equal(new HostCommand[] { new HostCommand.ClosePopupLayer() }, h.HostCommands);
    }

    [Fact]
    public void Esc_InShell_ClosesLastTouchedTab_NotPinned()
    {
        var h = new MediatorHarness();
        AddProbe(h);

        h.Send(IntentKind.CancelRequested);
        Assert.Null(h.Open<ProbeA>());

        h.Send(IntentKind.CancelRequested);
        Assert.NotNull(h.Open<HomeViewModel>());
    }

    // ---- タブ ------------------------------------------------------------------------

    [Fact]
    public void TabClose_IgnoresPinnedTabs()
    {
        var h = new MediatorHarness();
        var (probe, _) = AddProbe(h);

        h.Send(IntentKind.TabCloseRequested, h.Open<HomeViewModel>());
        h.Send(IntentKind.TabCloseRequested, probe);

        Assert.NotNull(h.Open<HomeViewModel>());
        Assert.Null(h.Open<ProbeA>());
    }

    [Fact]
    public void TabSelect_AndFocusScreen()
    {
        var h = new MediatorHarness();
        h.Send(IntentKind.WindowActivated);
        var (probe, leaf) = AddProbe(h);
        var home = h.Open<HomeViewModel>()!;
        Assert.Same(probe, leaf.Selected);

        h.Send(IntentKind.TabSelectRequested, home);
        Assert.Same(home, leaf.Selected);

        h.Send(IntentKind.FocusScreenRequested, probe);
        Assert.Same(probe, leaf.Selected);
        Assert.Contains(new HostCommand.FocusHost(h.Shell.HostId), h.HostCommands);
    }

    [Fact]
    public void AreaClose_DissolvesTheLeafAndPersists()
    {
        var h = new MediatorHarness(s => s.Settings.Layout = new DockNodeSettings
        {
            Axis = "Columns",
            First = new DockNodeSettings { Id = 1, Tabs = { nameof(ProbeA) } },
            Second = new DockNodeSettings { Id = 2, Tabs = { nameof(HomeViewModel) } },
        });
        var before = h.Persists;

        h.Send(IntentKind.AreaCloseRequested, fill: c => c.LeafId = 2);

        Assert.Single(h.State.Layout.AllLeaves);
        Assert.NotNull(h.Open<HomeViewModel>());   // 据え置きのタブは残る枠へ引き取る
        Assert.Equal(before + 1, h.Persists);
    }

    // ---- ドラッグ ----------------------------------------------------------------------

    [Fact]
    public void TabDroppedOnSourceEdge_SplitsMovesAndPersistsOnce()
    {
        var h = new MediatorHarness();
        var (probe, source) = AddProbe(h);
        Assert.Equal(2, source.Items.Count);
        var leavesBefore = h.State.Layout.AllLeaves.Count();
        var host = h.Shell;
        h.M.HitTester = _ => new HitLeaf(host, source.Id, new Size(600, 400), new Point(10, 200));

        h.Send(IntentKind.TabGripPressed, fill: c => { c.TabKind = probe.Kind; c.LeafId = source.Id; c.LeafLocalPoint = new Point(0, 0); });
        h.Send(IntentKind.PointerMoved, fill: c => { c.LeafId = source.Id; c.LeafLocalPoint = new Point(30, 0); }, screen: new Point(10, 200));
        Assert.Equal(DragPhase.TabOverSourceEdge, h.M.Drag);
        Assert.Contains(h.Effects, e => e is DragEffect.ShowSplitPreview);

        var before = h.Persists;
        h.Send(IntentKind.PointerReleased, screen: new Point(10, 200));

        Assert.Equal(before + 1, h.Persists);
        Assert.Equal(DragPhase.Idle, h.M.Drag);
        Assert.Equal(leavesBefore + 1, h.State.Layout.AllLeaves.Count());
        Assert.NotSame(source, h.State.Layout.LeafOf(probe));
    }

    [Fact]
    public void TabDraggedAlongOwnStrip_ReordersAndPersistsOnce()
    {
        var h = new MediatorHarness();
        var (probe, source) = AddProbe(h);
        Assert.Equal(1, source.Items.IndexOf(probe));
        var host = h.Shell;
        h.M.HitTester = _ => new HitLeaf(host, source.Id, new Size(600, 400), new Point(10, 10), 36, 0);

        h.Send(IntentKind.TabGripPressed, fill: c => { c.TabKind = probe.Kind; c.LeafId = source.Id; c.LeafLocalPoint = new Point(0, 0); });
        h.Send(IntentKind.PointerMoved, fill: c => { c.LeafId = source.Id; c.LeafLocalPoint = new Point(-30, 0); }, screen: new Point(10, 10));
        Assert.Equal(DragPhase.TabReordering, h.M.Drag);
        Assert.Equal(0, source.Items.IndexOf(probe));

        var before = h.Persists;
        h.Send(IntentKind.PointerReleased, screen: new Point(10, 10));
        Assert.Equal(before + 1, h.Persists);
        Assert.Same(source, h.State.Layout.LeafOf(probe));
        Assert.Equal(probe.Kind, SavedLeaves(h.Services.Settings.Layout!).Single(l => l.Id == source.Id).Tabs[0]);
    }

    [Fact]
    public void TabReorderCancelled_RestoresOrder()
    {
        var h = new MediatorHarness();
        var (probe, source) = AddProbe(h);
        var host = h.Shell;
        h.M.HitTester = _ => new HitLeaf(host, source.Id, new Size(600, 400), new Point(10, 10), 36, 0);

        h.Send(IntentKind.TabGripPressed, fill: c => { c.TabKind = probe.Kind; c.LeafId = source.Id; c.LeafLocalPoint = new Point(0, 0); });
        h.Send(IntentKind.PointerMoved, fill: c => { c.LeafId = source.Id; c.LeafLocalPoint = new Point(-30, 0); }, screen: new Point(10, 10));
        Assert.Equal(0, source.Items.IndexOf(probe));

        h.Send(IntentKind.CancelRequested);
        Assert.Equal(DragPhase.Idle, h.M.Drag);
        Assert.Equal(1, source.Items.IndexOf(probe));
    }

    [Fact]
    public void TabDroppedOutside_OpensFloatingWindowAfterShellIsReady()
    {
        var h = new MediatorHarness();
        h.Send(IntentKind.WindowActivated);
        var (probe, source) = AddProbe(h);
        h.M.HitTester = _ => null;

        h.Send(IntentKind.TabGripPressed, fill: c => { c.TabKind = probe.Kind; c.LeafId = source.Id; });
        h.Send(IntentKind.PointerMoved, new Point(50, 60), c => c.LeafLocalPoint = new Point(40, 40), new Point(99, 99));
        Assert.Contains(h.HostCommands, c => c is HostCommand.ShowDragGhost);
        h.Send(IntentKind.PointerReleased);

        var floating = Assert.Single(h.State.Layout.Floats);
        Assert.Contains(new HostCommand.OpenFloating(floating), h.HostCommands);
        Assert.Contains(h.HostCommands, c => c is HostCommand.HideDragGhost);
    }

    // ---- 独立ウィンドウ ------------------------------------------------------------------

    [Fact]
    public void FloatingWindowClosedByUser_ClosesItsTabsAndWindow()
    {
        var h = new MediatorHarness();
        var floating = h.State.Layout.Float(new ProbeA(), null)!;
        h.Send(IntentKind.WindowActivated);
        Assert.Contains(new HostCommand.OpenFloating(floating), h.HostCommands);

        h.Send(IntentKind.WindowCloseRequested, from: h.AddHost(HostRole.Floating, floating.Id));

        Assert.Null(h.Open<ProbeA>());
        Assert.Contains(new HostCommand.CloseHost(floating.Id), h.HostCommands);
    }

    [Fact]
    public void ScreenReopened_FocusesItsWindowInsteadOfRecreating()
    {
        var h = new MediatorHarness();
        var home = h.Open<HomeViewModel>()!;
        var floating = h.State.Layout.Float(home, null)!;
        h.Send(IntentKind.WindowActivated);

        h.HostCommands.Clear();
        h.Send(IntentKind.OpenScreenRequested, AppCommand.ShowHome);

        Assert.Same(home, h.Open<HomeViewModel>());
        Assert.Contains(new HostCommand.FocusHost(floating.Id), h.HostCommands);
        Assert.DoesNotContain(h.HostCommands, c => c is HostCommand.OpenFloating);
    }

    [Fact]
    public void FloatingWindowMoved_IsRememberedOnItsFloat()
    {
        var h = new MediatorHarness();
        var floating = h.State.Layout.Float(new ProbeA(), null)!;

        h.Send(IntentKind.WindowBoundsChanged, new Rect(10, 20, 300, 200), from: h.AddHost(HostRole.Floating, floating.Id));

        Assert.Equal(new Rect(10, 20, 300, 200), floating.Bounds);
    }

    [Fact]
    public void UnknownFloatingWindowClosed_IsJustClosed()
    {
        var h = new MediatorHarness();
        var orphan = h.AddHost(HostRole.Floating);
        h.Send(IntentKind.WindowCloseRequested, from: orphan);
        Assert.Contains(new HostCommand.CloseHost(orphan.HostId), h.HostCommands);
    }

    // ---- メニュー ----------------------------------------------------------------------

    [Fact]
    public void Menus_MatchItemsOrderAndState()
    {
        var h = new MediatorHarness();
        Assert.Equal(new[] { IntentKind.WindowCloseRequested }, h.M.BuildFileMenu().Select(i => i.Intent));
        Assert.Equal(new[] { IntentKind.SettingsRequested }, h.M.BuildSettingsMenu().Select(i => i.Intent));
        Assert.Equal(new object?[] { AppCommand.ShowAbout }, h.M.BuildHelpMenu().Select(i => i.Payload));

        var (probe, _) = AddProbe(h);
        var window = h.M.BuildWindowMenu();
        Assert.Equal(h.State.Layout.Overlays, window.Select(i => i.Payload));
        Assert.Contains(probe, window.Select(i => i.Payload));
        Assert.Equal(Enumerable.Range(0, window.Count).Select(i => (char)('1' + i)), window.Select(i => i.AccessKey));
        Assert.All(window, i => Assert.True(i.IsEnabled));

        h.Send(IntentKind.UnhandledExceptionRaised, new InvalidOperationException("x"));
        Assert.All(h.M.BuildWindowMenu(), i => Assert.False(i.IsEnabled));
    }

    // ---- 設定 ------------------------------------------------------------------------

    [Fact]
    public void Settings_OpensOnlyOnce()
    {
        var h = new MediatorHarness();
        h.Send(IntentKind.SettingsRequested);
        h.Send(IntentKind.SettingsRequested);
        Assert.Single(h.HostCommands.OfType<HostCommand.OpenSettings>());
    }

    [Fact]
    public void SettingsApply_ClampsWindowSizeWritesAndCloses()
    {
        var h = new MediatorHarness();
        var form = OpenSettings(h);
        form.WindowWidth = 100;
        form.WindowHeight = 100;
        form.Language = "en";
        var settingsHost = h.AddHost(HostRole.Settings);

        h.Send(IntentKind.SettingsApplyRequested, from: settingsHost);

        var s = h.Services.Settings;
        Assert.Equal((900.0, 600.0, "en"), (s.WindowWidth, s.WindowHeight, s.Language));
        Assert.Contains(new HostCommand.CloseHost(settingsHost.HostId), h.HostCommands);
        Assert.Equal(new HostCommand.ApplyShellSize(900, 600), h.HostCommands.OfType<HostCommand.ApplyShellSize>().Last());
    }

    [Fact]
    public void Settings_ThemeIntentChangesOnlyTheFormUntilApplied()
    {
        var h = new MediatorHarness();
        var form = OpenSettings(h);

        h.Send(IntentKind.SettingsThemeSelected, nameof(AppTheme.Dark));
        Assert.Equal(AppTheme.Dark, form.Theme);
        Assert.Equal(AppTheme.System, h.Services.Settings.Theme);

        Assert.Empty(h.HostCommands.OfType<HostCommand.ApplyTheme>());

        h.Send(IntentKind.SettingsApplyRequested, from: h.AddHost(HostRole.Settings));
        Assert.Equal(AppTheme.Dark, h.Services.Settings.Theme);
        // 再起動を待たず、適用した時点で配色を入れ替える。
        Assert.Equal(new HostCommand.ApplyTheme(AppTheme.Dark, false), Assert.Single(h.HostCommands.OfType<HostCommand.ApplyTheme>()));
    }

    // 高コントラストも配色と同じく［適用］で反映する。
    [Fact]
    public void Settings_HighContrastIntentChangesOnlyTheFormUntilApplied()
    {
        var h = new MediatorHarness();
        var form = OpenSettings(h);

        h.Send(IntentKind.SettingsHighContrastSelected, "True");
        Assert.True(form.HighContrast);
        Assert.False(h.Services.Settings.HighContrast);
        Assert.Empty(h.HostCommands.OfType<HostCommand.ApplyTheme>());

        h.Send(IntentKind.SettingsApplyRequested, from: h.AddHost(HostRole.Settings));
        Assert.True(h.Services.Settings.HighContrast);
        Assert.Equal(new HostCommand.ApplyTheme(AppTheme.System, true), Assert.Single(h.HostCommands.OfType<HostCommand.ApplyTheme>()));
    }

    // 配色を変えずに適用しても、配色の辞書は入れ替えない（入れ替えのたびに全画面の色が引き直される）。
    [Fact]
    public void Settings_ApplyWithoutThemeChange_LeavesThePaletteAlone()
    {
        var h = new MediatorHarness();
        OpenSettings(h);
        h.Send(IntentKind.SettingsApplyRequested, from: h.AddHost(HostRole.Settings));
        Assert.Empty(h.HostCommands.OfType<HostCommand.ApplyTheme>());
    }

    [Theory]
    [InlineData(IntentKind.WindowCloseRequested)]   // ［キャンセル］と ×
    [InlineData(IntentKind.CancelRequested)]        // Esc
    public void Settings_ClosingWithUnappliedChanges_AsksInsideTheSettingsWindow(IntentKind close)
    {
        var h = new MediatorHarness();
        var form = OpenSettings(h);
        var window = h.AddHost(HostRole.Settings);
        form.WindowWidth = 1234;

        h.Send(close, from: window);

        // 設定ウィンドウはモーダルなので、確認は本体ではなく設定ウィンドウの中に出す。
        Assert.Equal(Strings.Settings_DiscardButton, form.Confirm!.Choices[0].Label);
        Assert.Null(h.Confirm);
        Assert.DoesNotContain(new HostCommand.CloseHost(window.HostId), h.HostCommands);

        h.Send(IntentKind.ConfirmChoiceSelected, 1, from: window);   // 編集を続ける
        Assert.Null(form.Confirm);
        Assert.DoesNotContain(new HostCommand.CloseHost(window.HostId), h.HostCommands);

        h.Send(close, from: window);
        h.Send(IntentKind.ConfirmChoiceSelected, 0, from: window);   // 適用せずに閉じる
        Assert.Contains(new HostCommand.CloseHost(window.HostId), h.HostCommands);
        Assert.NotEqual(1234, h.Services.Settings.WindowWidth);
    }

    [Fact]
    public void Settings_ClosingWithoutChanges_ClosesAtOnce()
    {
        var h = new MediatorHarness();
        var form = OpenSettings(h);
        var window = h.AddHost(HostRole.Settings);

        h.Send(IntentKind.WindowCloseRequested, from: window);

        Assert.Null(form.Confirm);
        Assert.Contains(new HostCommand.CloseHost(window.HostId), h.HostCommands);
    }

    [Fact]
    public void Settings_ApplyWhileMaximized_KeepsSize()
    {
        var h = new MediatorHarness();
        h.Send(IntentKind.WindowStateChanged, WindowState.Maximized);
        var form = OpenSettings(h);
        form.WindowWidth = 1600;
        form.WindowHeight = 900;

        h.Send(IntentKind.SettingsApplyRequested, from: h.AddHost(HostRole.Settings));

        var size = h.HostCommands.OfType<HostCommand.ApplyShellSize>().Last();   // 起動時の復元にも 1 つ出る
        Assert.True(double.IsNaN(size.Width) && double.IsNaN(size.Height));
    }

    [Fact]
    public void Settings_EscClosesTheWindow_AndReopenFocusesIt()
    {
        var h = new MediatorHarness();
        OpenSettings(h);
        var host = h.AddHost(HostRole.Settings);
        h.Send(IntentKind.SettingsThemeSelected, nameof(AppTheme.System), from: host);   // 窓の id を覚えさせる

        h.Send(IntentKind.SettingsRequested);
        Assert.Contains(new HostCommand.FocusHost(host.HostId), h.HostCommands);

        h.Send(IntentKind.CancelRequested, from: host);
        Assert.Contains(new HostCommand.CloseHost(host.HostId), h.HostCommands);
        OpenSettings(h);
        Assert.Equal(2, h.HostCommands.OfType<HostCommand.OpenSettings>().Count());
    }
}
