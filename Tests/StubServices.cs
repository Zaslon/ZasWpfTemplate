using System.Windows;
using ZasWpfTemplate.Mediator;
using ZasWpfTemplate.Root;
using ZasWpfTemplate.Services;
using ZasWpfTemplate.ViewModels;

namespace ZasWpfTemplate.Tests;

/// <summary>ファイルを使わず、呼ばれた回数と渡された値だけを記録する外界。</summary>
internal sealed class StubServices : IAppServices
{
    public AppSettings Settings { get; } = new();
    public int SettingsSaves { get; private set; }
    public List<string> Logged { get; } = new();

    public void SaveSettings() => SettingsSaves++;
    public void LogError(string where, Exception ex) => Logged.Add(where);
}

/// <summary>Mediator を 1 つ組み、出てきた副作用をすべて記録する。</summary>
internal sealed class MediatorHarness
{
    public MediatorHarness(Action<StubServices>? setup = null)
    {
        setup?.Invoke(Services);
        State = new MainViewModel(Services.Settings, () => Persists++);
        M = new AppMediator(Services, State, State.Layout) { HostLookup = id => Hosts.FirstOrDefault(h => h.HostId == id) };
        M.HostCommandIssued += HostCommands.Add;
        M.Changed += _ => ChangedCount++;
        M.ConfirmRequested += spec => Confirm = spec;
        M.DragEffectIssued += Effects.Add;
        M.Start();
    }

    public StubServices Services { get; } = new();
    public MainViewModel State { get; }
    public AppMediator M { get; }
    public List<IUiHost> Hosts { get; } = new();
    public List<HostCommand> HostCommands { get; } = new();
    public List<DragEffect> Effects { get; } = new();
    public ConfirmSpec? Confirm { get; private set; }
    public int Persists { get; private set; }
    public int ChangedCount { get; private set; }

    public StubHost Shell => (StubHost)(Hosts.FirstOrDefault(h => h.Role == HostRole.Shell) ?? AddHost(HostRole.Shell));

    public StubHost AddHost(HostRole role, Guid? id = null)
    {
        var host = new StubHost(role, new Rect(0, 0, 1000, 800), id: id);
        Hosts.Add(host);
        return host;
    }

    public void Send(IntentKind kind, object? payload = null, Action<IntentContext>? fill = null, Point? screen = null, IUiHost? from = null)
    {
        var ctx = new IntentContext { HostId = (from ?? Shell).HostId };
        fill?.Invoke(ctx);
        M.Dispatch(new Intent(kind, payload, ctx, screen));
    }

    public T? Open<T>() where T : OverlayViewModel => State.Layout.Overlays.OfType<T>().FirstOrDefault();
}
