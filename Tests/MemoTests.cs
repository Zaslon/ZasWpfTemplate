using ZasWpfTemplate.Mediator;
using ZasWpfTemplate.Presenters;
using ZasWpfTemplate.Resources;
using ZasWpfTemplate.Root;
using ZasWpfTemplate.ViewModels;

namespace ZasWpfTemplate.Tests;

/// <summary>見本のメモ。書いたら未保存になり、閉じる・終了するときに捨ててよいかを確かめる。</summary>
public class MemoTests
{
    private static MemoViewModel Write(MediatorHarness h, string text)
    {
        var memo = h.Open<MemoViewModel>()!;
        memo.Text = text;   // 入力欄の TwoWay が書き込むのと同じ
        h.Send(IntentKind.MemoEdited);
        return memo;
    }

    [Fact]
    public void Start_OpensHomeLeftAndMemoRight()
    {
        var h = new MediatorHarness();
        var leaves = h.State.Layout.AllLeaves.ToList();
        Assert.Equal(2, leaves.Count);
        Assert.IsType<HomeViewModel>(Assert.Single(leaves[0].Items));
        Assert.IsType<MemoViewModel>(Assert.Single(leaves[1].Items));
        Assert.Equal(DocPhase.Clean, h.M.Doc);
    }

    [Fact]
    public void Writing_MarksDirty_AndClearingMarksClean()
    {
        var h = new MediatorHarness();

        Write(h, "a");
        Assert.Equal(DocPhase.Dirty, h.M.Doc);
        Assert.True(h.State.IsDirty);
        Assert.EndsWith(" *", h.State.WindowTitle);

        Write(h, "");
        Assert.Equal(DocPhase.Clean, h.M.Doc);
        Assert.False(h.State.IsDirty);
    }

    [Fact]
    public void ClosingDirtyMemo_AsksFirst_ThenDiscards()
    {
        var h = new MediatorHarness();
        var memo = Write(h, "a");

        h.Send(IntentKind.TabCloseRequested, memo);
        Assert.Equal(ShellPhase.Modal, h.M.Shell);
        Assert.Equal(string.Format(Strings.App_UnsavedTabMessage, memo.Title), h.Confirm!.Message);

        h.Send(IntentKind.ConfirmChoiceSelected, 1);   // 編集を続ける
        Assert.Same(memo, h.Open<MemoViewModel>());

        h.Send(IntentKind.TabCloseRequested, memo);
        h.Send(IntentKind.ConfirmChoiceSelected, 0);   // 保存せず閉じる
        Assert.Null(h.Open<MemoViewModel>());
        Assert.Equal(DocPhase.NoDocument, h.M.Doc);
        Assert.False(h.State.IsDirty);
    }

    [Fact]
    public void ClosingCleanMemo_ClosesAtOnce()
    {
        var h = new MediatorHarness();
        h.Send(IntentKind.TabCloseRequested, h.Open<MemoViewModel>());
        Assert.Null(h.Confirm);
        Assert.Null(h.Open<MemoViewModel>());
    }

    [Fact]
    public void ClosingWindowWhileDirty_AsksBeforeExiting()
    {
        var h = new MediatorHarness();
        Write(h, "a");

        h.Send(IntentKind.WindowCloseRequested, new WindowBounds(1000, 700, false));
        Assert.Equal(ShellPhase.Modal, h.M.Shell);
        Assert.Equal(new[] { Strings.App_ExitWithoutSaving, Strings.Common_KeepEditing }, h.Confirm!.Choices.Select(c => c.Label));
        Assert.DoesNotContain(new HostCommand.CloseHost(h.Shell.HostId), h.HostCommands);

        h.Send(IntentKind.ConfirmChoiceSelected, 1);   // 編集を続ける
        Assert.Equal(ShellPhase.Normal, h.M.Shell);

        h.Send(IntentKind.WindowCloseRequested, new WindowBounds(1000, 700, false));
        h.Send(IntentKind.ConfirmChoiceSelected, 0);   // 保存せず終了
        Assert.Equal(ShellPhase.Closing, h.M.Shell);
        Assert.Contains(new HostCommand.CloseHost(h.Shell.HostId), h.HostCommands);
    }

    [Fact]
    public void ToolbarButton_FollowsTheModal_AndReopensClosedMemo()
    {
        var h = new MediatorHarness();
        _ = new ShellPresenter(h.M, h.State);
        Assert.True(h.State.CanShowMemo);

        h.Send(IntentKind.UnhandledExceptionRaised, new InvalidOperationException("x"));
        Assert.False(h.State.CanShowMemo);
        h.Send(IntentKind.ModalDismissRequested);

        h.Send(IntentKind.TabCloseRequested, h.Open<MemoViewModel>());
        // 最後の 1 枚が抜けた右の枠は左へ吸収される。開き直すと、残ったホームの枠に並ぶ。
        Assert.Single(h.State.Layout.AllLeaves);
        h.Send(IntentKind.OpenScreenRequested, AppCommand.ShowMemo);
        Assert.Same(h.State.Layout.Main, h.State.Layout.LeafOf(h.Open<MemoViewModel>()!));
    }
}
