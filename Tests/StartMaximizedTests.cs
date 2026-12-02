using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using ZasWpfTemplate.Mediator;
using ZasWpfTemplate.Resources;
using ZasWpfTemplate.Root;
using ZasWpfTemplate.ViewModels;
using ZasWpfTemplate.Views;

namespace ZasWpfTemplate.Tests;

/// <summary>前回最大化して閉じた本体を、App.OnStartup と同じ順（Show より前に最大化）で開く。一瞬画面に出る。</summary>
public class StartMaximizedTests
{
    [Fact]
    public void StartingMaximized_ShowsRestoreButton_AndSettingsKeepTheRestoreSize() => AppThread.Run(() =>
    {
        var services = new StubServices();
        services.Settings.WindowMaximized = true;
        var state = new MainViewModel(services.Settings, () => { });
        var mediator = new AppMediator(services, state, state.Layout);
        var commands = new List<HostCommand>();
        mediator.HostCommandIssued += commands.Add;
        var root = AppRoot.Initialize(mediator);

        var window = new MainWindow(state) { ShowInTaskbar = false };
        root.ViewCommandIssued += command =>
        {
            if (command is HostCommand.ApplyShellSize size) window.ApplyShellSize(size.Width, size.Height, size.Maximize);
        };
        mediator.Start();
        try
        {
            window.Show();
            window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);   // Loaded を待つ

            Assert.Equal(WindowState.Maximized, window.WindowState);
            var button = (Button)window.FindName("MaximizeRestoreButton");
            Assert.Multiple(
                () => Assert.Equal(Strings.Common_Restore, AutomationProperties.GetName(button)),
                () => Assert.Same(window.FindResource("Icon_filter_none"), button.Content),
                () =>
                {
                    window.RaiseIntent(IntentKind.SettingsRequested);
                    commands.OfType<HostCommand.OpenSettings>().Single().State.WindowWidth = 1600;
                    Assert.True(double.IsNaN(commands.OfType<HostCommand.ApplyShellSize>().Last().Width));
                });
        }
        finally
        {
            window.CloseFromRoot();
        }
    });
}
