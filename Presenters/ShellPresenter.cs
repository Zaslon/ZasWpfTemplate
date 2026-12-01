using ZasWpfTemplate.Mediator;
using ZasWpfTemplate.ViewModels;

namespace ZasWpfTemplate.Presenters;

/// <summary>
/// 本体の窓の描画パラメータ（ボタンの有効・無効、ヘッダの階層メニュー、確認ダイアログの層）を Mediator の裁定から写す。
/// </summary>
public sealed class ShellPresenter
{
    private readonly AppMediator _mediator;
    private readonly MainViewModel _state;

    public ShellPresenter(AppMediator mediator, MainViewModel state)
    {
        _mediator = mediator;
        _state = state;
        mediator.Changed += _ => Refresh();
        mediator.ConfirmRequested += spec => _state.ModalOverlay = spec is null ? null : new ChoiceViewModel(spec);
        Refresh();
    }

    /// <summary>
    /// ボタンの有効・無効とメニューの中身を出し直す。IsEnabled のバインドは WPF が自動で再評価しないので、
    /// 状態が変わるたび（Changed）にここで出し直す必要がある。
    /// </summary>
    private void Refresh()
    {
        var m = _mediator;
#if (Memo)
        _state.CanShowMemo = m.CanExecute(AppCommand.ShowMemo);
#endif

        // 中身が同じなら差し替えない。MenuButton は Items が変わると開いている一覧を畳むので、
        // 一覧を開いたこと自体で起きる裁定のたびに差し替えると、開いた瞬間に閉じてしまう。
        if (!_state.FileMenuItems.SequenceEqual(m.BuildFileMenu())) _state.FileMenuItems = m.BuildFileMenu();
        if (!_state.ViewMenuItems.SequenceEqual(m.BuildViewMenu())) _state.ViewMenuItems = m.BuildViewMenu();
        if (!_state.WindowMenuItems.SequenceEqual(m.BuildWindowMenu())) _state.WindowMenuItems = m.BuildWindowMenu();
        if (!_state.SettingsMenuItems.SequenceEqual(m.BuildSettingsMenu())) _state.SettingsMenuItems = m.BuildSettingsMenu();
        if (!_state.HelpMenuItems.SequenceEqual(m.BuildHelpMenu())) _state.HelpMenuItems = m.BuildHelpMenu();
    }
}
