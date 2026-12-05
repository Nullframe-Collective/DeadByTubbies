using CustomGameModesFramework;
using Il2Cpp;

namespace DeadByTubbies;

[GameModeInfo("DeadByTubbies", "DEAD BY TUBBIES", "6", "6", "6", "6", BaseMode = "SBX",
    SupportedMaps = new[] { "Custard Facility", "Reject Facility", "Military Base" })]
public sealed class DeadByTubbiesMode : CustomGameMode
{
    private DbtHost _host;
    private DbtView _view;
    private DbtHud _hud;

    internal static DeadByTubbiesMode Current { get; private set; }

    internal DbtView View => _view;

    internal bool CanRespawn => _view == null || _view.CanRespawn;

    public override bool UseNativeHUD => false;

    public override bool UseNativeRespawnGUI => _view == null || !_view.Spectating;

    public override void ConfigureSettings(GameModeSettings settings)
    {
        settings.Number("generators", "Generators to repair", 5f, 3f, 8f);
        settings.Number("repair", "Repair time (seconds)", 80f, 30f, 180f);
        settings.Number("collapse", "Endgame collapse (seconds)", 120f, 60f, 300f);
        settings.Number("hook", "Hook timer (seconds)", 60f, 20f, 120f);
        settings.Number("bleed", "Bleed out (seconds)", 120f, 30f, 240f);
        settings.Number("speed", "Killer speed (%)", 110f, 100f, 150f);
        settings.Number("players", "Minimum players", 2f, 2f, 6f);
        settings.Number("unhook", "Self-unhook chance (%)", 4f, 0f, 100f);
        settings.Number("pallets", "Pallets", 8f, 0f, 16f);
        settings.Toggle("killercam", "Killer test camera (F5)", false);
    }

    public override void OnStart(RoomMultiplayerMenu instance)
    {
        Stop();
        Current = this;
        _view = new DbtView(message => DbtChannel.ToHost(GameAccess.Network, message), Number("speed", 110) / 100f, Toggle("killercam"));
        _hud = new DbtHud(_view);
        DbtChannel.ReceivedByClient += OnClient;
        DbtChannel.ReceivedByHost += OnHost;
        DbtChannel.Active = true;
    }

    public override void OnGUI(RoomMultiplayerMenu instance)
    {
        _hud?.Draw();
    }

    public override void OnQuitRoom(RoomMultiplayerMenu instance)
    {
        Stop();
    }

    internal void Update()
    {
        if (_view == null)
        {
            return;
        }

        var manager = GameAccess.Network;
        if (Context?.IsHost == true && manager && manager.ServerManager.Started)
        {
            DbtChannel.Register(manager);
            _host ??= new DbtHost(new DbtSettings
            {
                Generators = Number("generators", 5),
                RepairSeconds = Number("repair", 80),
                CollapseSeconds = Number("collapse", 120),
                HookSeconds = Number("hook", 60),
                BleedSeconds = Number("bleed", 120),
                MinPlayers = Number("players", 2),
                SelfUnhookChance = Number("unhook", 4) / 100f,
                Pallets = Number("pallets", 8)
            });
            _host.Update(manager);
        }

        _view.Update();
    }

    internal void LateUpdate()
    {
        _view?.LateUpdate();
    }

    private int Number(string id, int fallback)
    {
        try
        {
            return (int)Math.Round(Settings?.GetNumber(id) ?? fallback);
        }
        catch (Exception)
        {
            return fallback;
        }
    }

    private bool Toggle(string id)
    {
        try
        {
            return Settings?.GetBool(id) ?? false;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private void OnClient(DbtMessage message) => _view?.Receive(message);

    private void OnHost(int clientId, DbtMessage message) => _host?.Receive(clientId, message);

    private void Stop()
    {
        DbtChannel.ReceivedByClient -= OnClient;
        DbtChannel.ReceivedByHost -= OnHost;
        DbtChannel.Active = false;
        DbtChannel.Unregister();
        _host?.Stop();
        _view?.Leave();
        _view = null;
        _hud = null;
        _host = null;
        if (Current == this)
        {
            Current = null;
        }
    }
}
