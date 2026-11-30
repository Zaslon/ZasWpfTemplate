using ZasWpfTemplate.ViewModels;

namespace ZasWpfTemplate.Tests;

// 閉じられるタブの代役。ScreenRegistry に載っていないので既定の規則（本体のタブ・閉じられる）で扱われる。
// 同じ種類は 1 枚までなので、並べたいときは別の型を使う。

internal sealed class ProbeA : OverlayViewModel
{
    public ProbeA() => Title = "A";
}

internal sealed class ProbeB : OverlayViewModel
{
    public ProbeB() => Title = "B";
}

internal sealed class ProbeC : OverlayViewModel
{
    public ProbeC() => Title = "C";
}
