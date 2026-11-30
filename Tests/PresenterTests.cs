using System.Windows;
using ZasWpfTemplate.Mediator;
using ZasWpfTemplate.Presenters;
using ZasWpfTemplate.Root;
using ZasWpfTemplate.Services;
using ZasWpfTemplate.ViewModels;

namespace ZasWpfTemplate.Tests;

public class PresenterTests
{
    // ---- ShellPresenter ------------------------------------------------------------

    [Fact]
    public void Shell_MenusFollowEveryIntent()
    {
        var h = new MediatorHarness();
        _ = new ShellPresenter(h.M, h.State);
        Assert.All(h.State.ViewMenuItems, i => Assert.True(i.IsEnabled));

        h.Send(IntentKind.UnhandledExceptionRaised, new InvalidOperationException("x"));
        Assert.False(h.State.ViewMenuItems[0].IsEnabled);

        h.Send(IntentKind.ModalDismissRequested);
        Assert.True(h.State.ViewMenuItems[0].IsEnabled);
    }

    [Fact]
    public void Shell_ConfirmIsShownAndCleared()
    {
        var h = new MediatorHarness();
        _ = new ShellPresenter(h.M, h.State);

        h.Send(IntentKind.UnhandledExceptionRaised, new InvalidOperationException("x"));
        Assert.IsType<ChoiceViewModel>(h.State.ModalOverlay);

        h.Send(IntentKind.ModalDismissRequested);
        Assert.Null(h.State.ModalOverlay);
    }

    [Fact]
    public void Shell_UnchangedMenusAreNotReplaced()
    {
        // 差し替えると開いている一覧が畳まれる。
        var h = new MediatorHarness();
        var probe = new ProbeA();
        h.State.Layout.Add(probe);
        _ = new ShellPresenter(h.M, h.State);
        var file = h.State.FileMenuItems;
        var window = h.State.WindowMenuItems;

        h.Send(IntentKind.TabCloseRequested, probe);

        Assert.Same(file, h.State.FileMenuItems);
        Assert.NotSame(window, h.State.WindowMenuItems);
    }

    // ---- DockPresenter ---------------------------------------------------------------

    private static (MediatorHarness H, DockLeaf Left, DockLeaf Right) TwoLeaves()
    {
        var h = new MediatorHarness(s => s.Settings.Layout = new DockNodeSettings
        {
            Axis = "Columns",
            First = new DockNodeSettings { Id = 1, Tabs = { nameof(HomeViewModel) } },
            Second = new DockNodeSettings { Id = 2, Tabs = { nameof(ProbeA) } },
        });
        _ = new DockPresenter(h.M, h.State.Layout);
        return (h, h.State.Layout.LeafById(1)!, h.State.Layout.LeafById(2)!);
    }

    [Fact]
    public void Dock_DropTargetIsShownAndCleared()
    {
        var (h, _, right) = TwoLeaves();
        var host = h.Shell;
        h.M.HitTester = _ => new HitLeaf(host, right.Id, new Size(600, 400), new Point(300, 200));

        h.Send(IntentKind.TabGripPressed, fill: c => { c.TabKind = nameof(HomeViewModel); c.LeafId = 1; c.LeafLocalPoint = new Point(0, 0); });
        h.Send(IntentKind.PointerMoved, fill: c => c.LeafLocalPoint = new Point(30, 0), screen: new Point(1, 1));
        Assert.True(right.IsDropTarget);

        h.Send(IntentKind.CancelRequested);
        Assert.False(right.IsDropTarget);
    }

    [Fact]
    public void Dock_SplitPreviewIsShownAndCleared()
    {
        var h = new MediatorHarness();
        _ = new DockPresenter(h.M, h.State.Layout);
        var probe = new ProbeA();
        h.State.Layout.Add(probe);
        var leaf = h.State.Layout.LeafOf(probe)!;
        Assert.Equal(2, leaf.Items.Count);
        var host = h.Shell;
        h.M.HitTester = _ => new HitLeaf(host, leaf.Id, new Size(600, 400), new Point(10, 200));

        h.Send(IntentKind.TabGripPressed, fill: c => { c.TabKind = probe.Kind; c.LeafId = leaf.Id; c.LeafLocalPoint = new Point(0, 0); });
        h.Send(IntentKind.PointerMoved, fill: c => c.LeafLocalPoint = new Point(30, 0), screen: new Point(1, 1));
        Assert.NotNull(leaf.Preview);

        h.Send(IntentKind.CancelRequested);
        Assert.Null(leaf.Preview);
    }

    [Fact]
    public void Dock_JoinTargetsAreShownAndCleared()
    {
        var (h, left, right) = TwoLeaves();
        var host = h.Shell;
        h.M.HitTester = _ => new HitLeaf(host, right.Id, new Size(600, 400), new Point(10, 10));

        h.Send(IntentKind.AreaGripPressed, fill: c => { c.LeafId = left.Id; c.Corner = AreaCorner.TopRight; c.LeafLocalPoint = new Point(600, 0); });
        h.Send(IntentKind.PointerMoved, fill: c => { c.LeafLocalPoint = new Point(700, 50); c.LeafSize = new Size(600, 400); }, screen: new Point(1, 1));
        Assert.True(right.IsJoinTarget);

        h.Send(IntentKind.CancelRequested);
        Assert.False(right.IsJoinTarget);
        Assert.False(left.IsJoinTarget);
    }
}
