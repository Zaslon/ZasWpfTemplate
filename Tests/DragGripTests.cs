using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ZasWpfTemplate.Root;
using ZasWpfTemplate.ViewModels;
using ZasWpfTemplate.Views;

namespace ZasWpfTemplate.Tests;

/// <summary>掴みの取っ手（枠の四隅・タブの見出し）に届いたマウスの入力が、どの Intent になるか。</summary>
public class DragGripTests
{
    public static TheoryData<bool> Grips => new() { true, false };

    private static void Run(bool area, Action<FrameworkElement, List<IntentKind>> body) => Sta.Run(() =>
    {
        var grip = new Border { Width = 50, Height = 50, Background = Brushes.Gray, DataContext = new HomeViewModel() };
        SetGrip(area, grip, true);
        var window = new Window
        {
            Content = grip, Width = 200, Height = 200, Left = -10000, Top = -10000,
            WindowStartupLocation = WindowStartupLocation.Manual, ShowActivated = false, ShowInTaskbar = false,
        };
        var intents = new List<IntentKind>();
        window.AddIntentHandler((_, e) => intents.Add(e.Kind));
        window.Show();
        try { body(grip, intents); }
        finally { window.Close(); }
    });

    private static void SetGrip(bool area, FrameworkElement element, bool value)
    {
        if (area) AreaDrag.SetIsGrip(element, value);
        else OverlayDrag.SetIsGrip(element, value);
    }

    private static void Press(UIElement element, RoutedEvent routed)
        => element.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = routed });

    private static IntentKind Pressed(bool area) => area ? IntentKind.AreaGripPressed : IntentKind.TabGripPressed;

    [Theory, MemberData(nameof(Grips))]
    public void Release_IsNotReportedAsCancel(bool area) => Run(area, (grip, intents) =>
    {
        Press(grip, UIElement.MouseLeftButtonDownEvent);
        Assert.True(grip.IsMouseCaptured);
        Press(grip, UIElement.MouseLeftButtonUpEvent);

        Assert.False(grip.IsMouseCaptured);
        Assert.Equal(new[] { Pressed(area), IntentKind.PointerReleased }, intents);
    });

    [Theory, MemberData(nameof(Grips))]
    public void LosingCapture_IsReportedAsCancel(bool area) => Run(area, (grip, intents) =>
    {
        Press(grip, UIElement.MouseLeftButtonDownEvent);
        grip.ReleaseMouseCapture();

        Assert.Equal(new[] { Pressed(area), IntentKind.PointerCaptureLost }, intents);
    });

    [Theory, MemberData(nameof(Grips))]
    public void TurnedOff_RaisesNothing(bool area) => Run(area, (grip, intents) =>
    {
        SetGrip(area, grip, false);
        Press(grip, UIElement.MouseLeftButtonDownEvent);
        Press(grip, UIElement.MouseLeftButtonUpEvent);

        Assert.Empty(intents);
    });
}
