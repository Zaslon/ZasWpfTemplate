using ZasWpfTemplate.Mediator;
using ZasWpfTemplate.ViewModels;

namespace ZasWpfTemplate.Presenters;

/// <summary>
/// ドラッグの副作用のうち「描画パラメータの更新」だけを割り付けの枠へ写す。
/// 木の組み替え（Commit*）と書き戻し（Persist）は AppMediator が DockLayout へ直接適用するので、
/// ここには届かない（二重に適用しないための分担）。
/// </summary>
public sealed class DockPresenter
{
    private readonly DockLayout _layout;
    private readonly HashSet<DockLeaf> _joinTargets = new();

    public DockPresenter(AppMediator mediator, DockLayout layout)
    {
        _layout = layout;
        mediator.DragEffectIssued += Apply;
    }

    private void Apply(DragEffect effect)
    {
        switch (effect)
        {
            case DragEffect.ShowSplitPreview e when _layout.LeafById(e.LeafId) is { } leaf:
                leaf.Preview = e.Preview;
                break;
            case DragEffect.ClearSplitPreview e when _layout.LeafById(e.LeafId) is { } leaf:
                leaf.Preview = null;
                break;
            case DragEffect.ShowDropTarget e when _layout.LeafById(e.LeafId) is { } leaf:
                leaf.IsDropTarget = true;
                break;
            case DragEffect.ClearDropTarget e when _layout.LeafById(e.LeafId) is { } leaf:
                leaf.IsDropTarget = false;
                break;
            case DragEffect.ShowJoinTargets e:
                var targets = e.LeafIds.Select(_layout.LeafById).OfType<DockLeaf>().ToHashSet();
                foreach (var gone in _joinTargets.Where(l => !targets.Contains(l)).ToList())
                {
                    gone.IsJoinTarget = false;
                    _joinTargets.Remove(gone);
                }
                foreach (var leaf in targets)
                {
                    leaf.IsJoinTarget = true;
                    _joinTargets.Add(leaf);
                }
                break;
            case DragEffect.ClearJoinTargets:
                foreach (var leaf in _joinTargets) leaf.IsJoinTarget = false;
                _joinTargets.Clear();
                break;
        }
    }
}
