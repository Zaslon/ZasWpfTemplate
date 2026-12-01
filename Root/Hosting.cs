using System.Windows;
using ZasWpfTemplate.ViewModels;

namespace ZasWpfTemplate.Root;

public enum HostRole { Shell, Floating, Settings }

/// <summary>
/// Root 配下に置かれるウィンドウ。WPF は Window ごとに Visual Tree が分かれるため、
/// 論理的な単一 Root はこの契約で束ねる（別 HWND であること自体が OBS 前提の仕様）。
/// </summary>
public interface IUiHost
{
    Guid HostId { get; }
    HostRole Role { get; }
    /// <summary>この窓が描く割り付けの根。Shell と Floating 以外は null。</summary>
    DockNode? DockRoot { get; }
    /// <summary>Root の裁定で閉じる（利用者が閉じたのではない閉じ方）。</summary>
    void CloseFromRoot();
    void FocusFromRoot();
    /// <summary>画面上の位置（デバイスピクセル）がこの窓の枠に乗っているか。
    /// 窓には乗っているが枠の外（ヘッダ・フッタ）なら false を返し、leafId は -1。
    /// tabStripHeight は枠の上端に並ぶタブ列の高さ（無ければ 0）、tabSlot はタブ列の上にいるときの
    /// 差し込み位置（何番目のタブの手前か。末尾なら並びの数。タブ列の外なら -1）。</summary>
    bool TryHitLeaf(Point screen, out int leafId, out Size leafSize, out Point leafLocal, out double tabStripHeight, out int tabSlot);
    /// <summary>画面上の位置がこの窓の中か（枠に乗っていなくても真）。
    /// まだ描かれていない（HWND を持たない）窓は常に false。</summary>
    bool ContainsScreenPoint(Point screen);
    /// <summary>窓の位置と大きさ（DIP）。</summary>
    Rect BoundsDip { get; }
    bool IsActiveHost { get; }
}

public readonly record struct HitLeaf(
    IUiHost Host, int LeafId, Size LeafSize, Point LeafLocal, double TabStripHeight = 0, int TabSlot = -1)
{
    public bool HasLeaf => LeafId >= 0;
}

/// <summary>Mediator の裁定を受けて View 層が実行する副作用。</summary>
public abstract record HostCommand
{
    public sealed record OpenFloating(DockFloat Host) : HostCommand;
    public sealed record CloseHost(Guid HostId) : HostCommand;
    public sealed record FocusHost(Guid HostId) : HostCommand;
    public sealed record OpenSettings(SettingsViewModel State) : HostCommand;
    /// <summary>Width / Height が NaN なら大きさは変えない。Maximize は起動時の復元で最大化するときだけ真。</summary>
    public sealed record ApplyShellSize(double Width, double Height, bool Maximize = false) : HostCommand;
    public sealed record ShowDragGhost(string Title, Point AtDip) : HostCommand;
    public sealed record HideDragGhost : HostCommand;
    /// <summary>開いている一覧（DropDown / MenuButton）を畳む。</summary>
    public sealed record ClosePopupLayer : HostCommand;
    /// <summary>ステータス文言が変わったことを一瞬光らせて知らせる（Storyboard の再生）。失敗なら光らせる色を変える。</summary>
    public sealed record FlashStatus(StatusSemantic Semantic) : HostCommand;
    /// <summary>配色の辞書を入れ替える。アプリのリソースなので、起動中の窓すべてに掛かる。</summary>
    public sealed record ApplyTheme(Services.AppTheme Theme, bool HighContrast) : HostCommand;
}

public interface IHostFactory
{
    IUiHost OpenFloating(DockFloat host);
    IUiHost OpenSettings(SettingsViewModel state);
    void Close(IUiHost host);
}
