using Il2Cpp;
using Il2CppFishNet.Connection;
using Il2CppFishNet.Managing;
using UnityEngine;

namespace DeadByTubbies;

internal sealed class DbtSettings
{
    internal int Generators = 5;
    internal float RepairSeconds = 80f;
    internal float CollapseSeconds = 120f;
    internal float HookSeconds = 60f;
    internal float BleedSeconds = 120f;
    internal int MinPlayers = 2;
    internal float SelfUnhookChance = 0.04f;
    internal int Pallets = 8;
    internal int Lockers = 10;
}

internal sealed class DbtSurvivor
{
    internal int Id;
    internal string Name = "";
    internal DbtStatus Status;
    internal int Hooks;
    internal float Timer;
    internal float Recovery;
    internal int Carrier = -1;
    internal int Hook = -1;
    internal bool Holding;
    internal DbtTask Task;
    internal float TaskProgress;
    internal float BoostUntil;
    internal float MissingSince = -1f;
    internal int Stage;
    internal int Attempts;
    internal float NextAttempt;
    internal int LastWiggle;
    internal float LastWiggleAt;
    internal float WiggleProgress;
    internal float NextBotAction;
    internal float NextBotCheck;
    internal float DiveStart = -1f;
    internal int Locker = -1;
    internal byte LockerPhase;
    internal float LockerStart;
    internal float LockerUntil;
}

internal sealed class DbtHost
{
    internal const float HitRange = 2.8f;
    internal const float UseRange = 2.4f;
    internal const float GateRange = 1.6f;
    internal const float EscapeRange = 3.5f;
    private const float CountdownSeconds = 12f;
    private const float EndSeconds = 14f;
    private const float WigglePerPress = 1f / 45f;
    private const float AttemptPenalty = 20f;
    private const int MaxAttempts = 3;
    private const float UnhookSeconds = 1.5f;
    private const float ReviveSeconds = 12f;
    private const float HealSeconds = 14f;
    private const float GateSeconds = 20f;
    private const int MaxRepairers = 4;
    private const float RepairPenalty = 0.15f;
    private const float PalletStunSeconds = 2f;
    internal const float PalletBreakSeconds = 2.6f;
    internal const float PalletFallSeconds = 0.5f;
    private const float PalletStunFrom = 0.25f;
    private const float BotWindup = 0.35f;
    internal const float KickSeconds = 1.8f;
    internal const float TravelSeconds = 3f;
    internal const float TravelCooldown = 45f;
    private const float BotTravelDistance = 30f;
    private const float KickPenalty = 0.05f;
    private const float RegressPerSecond = 0.25f / 90f;
    private const float RegressStop = 0.05f;
    private const int MaxRegressions = 8;
    internal const float HatchRange = 1.4f;
    internal const float DiveSeconds = 1.3f;
    internal const float LockerEnterSeconds = 1.2f;
    internal const float LockerRushSeconds = 0.5f;
    internal const float LockerExitSeconds = 1f;
    internal const float LockerOpenSeconds = 0.8f;
    internal const float LagSlack = 3.5f;
    internal const float LockerReach = 1.4f;
    internal const float LockerFront = 0.95f;
    internal const float LockerWide = 1.35f;
    internal const float LockerTall = 1.4f;

    private readonly DbtSettings _settings;
    private readonly System.Random _random = new(Environment.TickCount);
    private readonly Dictionary<int, DbtSurvivor> _survivors = new();
    private readonly Dictionary<int, string> _names = new();
    private readonly List<DbtObjectState> _generators = new();
    private readonly List<DbtObjectState> _hooks = new();
    private readonly List<DbtObjectState> _gates = new();
    private readonly List<DbtObjectState> _pallets = new();
    private readonly List<DbtObjectState> _lockers = new();
    private int _searching = -1;
    private float _searchUntil;
    private int _botLocker = -1;
    private float _botLockerUntil;
    private readonly List<(DbtObjectState Pallet, float Start, string Dropper)> _falling = new();
    private float _botSwingAt = -1f;
    private readonly HashSet<int> _repairing = new();
    private readonly Dictionary<DbtObjectState, int> _crews = new();
    private int _breaking = -1;
    private int _travelTarget = -1;
    private float _travelUntil;
    private float _nextTravel;
    private float _breakUntil;
    private readonly List<string> _feed = new();
    private readonly List<DbtEventState> _events = new();
    private int _eventId;
    private readonly Dictionary<int, PlayerNetworkController> _avatars = new();
    private DbtPhase _phase = DbtPhase.Waiting;
    private float _phaseEnds;
    private float _collapseLeft = -1f;
    private float _claimEnd = -1f;
    private readonly List<(int Id, float At)> _claimed = new();
    private const float ClaimKill = 2.2f;
    private const float ClaimSeconds = 3.4f;
    private const float LastHookSeconds = 2.5f;
    private float _collapseRate = 1f;
    private int _kicking = -1;
    private float _kickUntil;
    private readonly Dictionary<DbtObjectState, float> _regressRepaired = new();
    private readonly Dictionary<DbtObjectState, int> _regressions = new();
    private readonly List<Vector3> _hatchSpots = new();
    private DbtObjectState _hatch;
    private int _killer = -1;
    private int _lastKiller = -1;
    private int _carrying = -1;
    private float _killerSlowUntil;
    private float _killerStunUntil;
    private float _nextAttack;
    private bool _powered;
    private byte _winner;
    private int _botHook = -1;
    private float _botChaseBlocked;
    private readonly Dictionary<int, float> _botHookBanned = new();
    private int _round;
    private int _sequence;
    private float _nextBroadcast;
    private NetworkManager _manager;
    private readonly Dictionary<int, DbtBot> _bots = new();
    private int _nextBot = 9001;

    internal DbtHost(DbtSettings settings)
    {
        _settings = settings;
        Live = this;
    }

    internal static DbtHost Live { get; private set; }

    internal float BotKillerSpeed { get; set; } = 10.5f;

    internal float BotSurvivorSpeed { get; set; } = 6.5f;

    internal void Stop()
    {
        RemoveBots();
        if (Live == this)
        {
            Live = null;
        }
    }

    internal bool TryBot(int id, out Vector3 position, out float yaw)
    {
        if (_bots.TryGetValue(id, out DbtBot bot))
        {
            position = bot.Position;
            yaw = bot.Yaw;
            return true;
        }

        position = default;
        yaw = 0f;
        return false;
    }

    internal string AddBot(bool killer)
    {
        PlayerNetworkController me = GameAccess.LocalAvatar();
        Vector3 start = me ? DbtMap.Near(me.transform.position + me.transform.forward * 3f, 2f, _random) : Vector3.zero;
        int id = _nextBot++;
        var bot = new DbtBot(id, killer ? "Bot Killer" : "Bot Survivor " + (id - 9000), killer, start);
        _bots[id] = bot;
        _nextBroadcast = 0f;
        return bot.Name + " added (id " + id + ")";
    }

    internal string RemoveBots()
    {
        int count = _bots.Count;
        foreach (int id in _bots.Keys)
        {
            _survivors.Remove(id);
            if (_killer == id)
            {
                _killer = -1;
            }
        }

        foreach (DbtBot bot in _bots.Values)
        {
            bot.Destroy();
        }

        _bots.Clear();
        _nextBroadcast = 0f;
        return count + " bots removed";
    }

    internal string Skip()
    {
        if (_phase == DbtPhase.Countdown)
        {
            _phaseEnds = Time.time;
            return "countdown skipped";
        }

        if (_phase == DbtPhase.Playing)
        {
            End(1);
            return "round ended";
        }

        return "phase " + _phase;
    }

    internal void Receive(int id, DbtMessage message)
    {
        if (message.Kind != "intent" || _phase != DbtPhase.Playing)
        {
            return;
        }

        switch (message.Action)
        {
            case "attack" when id == _killer:
                Attack(new Vector3(message.X, message.Y, message.Z), message);
                break;
            case "travel" when id == _killer:
                Travel((int)message.X);
                break;
            case "interact" when id == _killer:
                Interact();
                break;
            case "locker" when _survivors.TryGetValue(id, out DbtSurvivor hider):
                UseLocker(hider, message.Live);
                break;
            case "pallet" when _survivors.TryGetValue(id, out DbtSurvivor dropper):
                DropPallet(dropper);
                break;
            case "work" when _survivors.TryGetValue(id, out DbtSurvivor survivor):
                survivor.Holding = message.Live;
                break;
            case "check" when _survivors.TryGetValue(id, out DbtSurvivor checker):
                Check(checker, message.Result);
                break;
            case "wiggle" when _survivors.TryGetValue(id, out DbtSurvivor wiggler):
                Wiggle(wiggler, message.X > 0f ? 1 : -1);
                break;
            case "attempt" when _survivors.TryGetValue(id, out DbtSurvivor hanging):
                Attempt(hanging);
                break;
        }
    }

    internal void Update(NetworkManager manager)
    {
        _manager = manager;
        RefreshRoster(manager);
        if (_phase is DbtPhase.Waiting or DbtPhase.Countdown)
        {
            DbtMap.Prepare();
        }

        switch (_phase)
        {
            case DbtPhase.Waiting:
                if (_names.Count >= Math.Max(2, _settings.MinPlayers) && DbtMap.Ready)
                {
                    _phase = DbtPhase.Countdown;
                    _phaseEnds = Time.time + CountdownSeconds;
                    _nextBroadcast = 0f;
                }

                break;
            case DbtPhase.Countdown:
                if (_names.Count < Math.Max(2, _settings.MinPlayers))
                {
                    _phase = DbtPhase.Waiting;
                    _nextBroadcast = 0f;
                }
                else if (Time.time >= _phaseEnds)
                {
                    StartRound();
                }

                break;
            case DbtPhase.Playing:
                Play();
                break;
            case DbtPhase.Ended:
                if (Time.time >= _phaseEnds)
                {
                    _phase = DbtPhase.Waiting;
                    _survivors.Clear();
                    _generators.Clear();
                    _hooks.Clear();
                    _gates.Clear();
                    _pallets.Clear();
                    _lockers.Clear();
                    _falling.Clear();
                    _botSwingAt = -1f;
                    ResetEndgame();
                    _crews.Clear();
                    _breaking = -1;
                    _killer = -1;
                    _carrying = -1;
                    _nextBroadcast = 0f;
                }

                break;
        }

        if (Time.time >= _nextBroadcast)
        {
            Broadcast();
        }
    }

    private void RefreshRoster(NetworkManager manager)
    {
        _names.Clear();
        _avatars.Clear();
        List<PlayerNetworkController> players = GameAccess.Players().ToList();
        foreach (NetworkConnection connection in manager.ServerManager.Clients.Values)
        {
            if (connection == null || !connection.IsAuthenticated)
            {
                continue;
            }

            int id = connection.ClientId;
            PlayerNetworkController any = players.FirstOrDefault(player => player.OwnerId == id);
            PlayerNetworkController alive = players.FirstOrDefault(player => player.OwnerId == id && GameAccess.Alive(player));
            if (!any && !_survivors.ContainsKey(id) && id != _killer)
            {
                continue;
            }

            string name = any ? GameAccess.Name(any) : "";
            _names[id] = string.IsNullOrWhiteSpace(name) ? (_survivors.TryGetValue(id, out DbtSurvivor known) ? known.Name : "Player " + id) : name;
            if (alive)
            {
                _avatars[id] = alive;
            }
        }

        foreach (DbtBot bot in _bots.Values)
        {
            _names[bot.Id] = bot.Name;
        }
    }

    private void StartRound()
    {
        List<int> ids = _names.Keys.ToList();
        List<int> pool = ids.Count > 1 ? ids.Where(id => id != _lastKiller).ToList() : ids;
        if (_bots.Values.FirstOrDefault(bot => bot.WantsKiller) is { } botKiller)
        {
            pool = new List<int> { botKiller.Id };
        }
        else if (_bots.Count > 0 && ids.Any(id => !_bots.ContainsKey(id)))
        {
            pool = ids.Where(id => !_bots.ContainsKey(id)).ToList();
        }

        _killer = pool[_random.Next(pool.Count)];
        _lastKiller = _killer;
        _survivors.Clear();
        foreach (int id in ids.Where(id => id != _killer))
        {
            _survivors[id] = new DbtSurvivor { Id = id, Name = _names[id] };
        }

        DbtLayout layout = DbtMap.Build(_settings.Generators, Math.Max(4, _survivors.Count + 2), _settings.Pallets, _settings.Lockers, _random);
        _generators.Clear();
        _hooks.Clear();
        _gates.Clear();
        _generators.AddRange(layout.Generators.Select(Object));
        _hooks.AddRange(layout.Hooks.Select(Object));
        _gates.AddRange(layout.Gates.Select(gate => new DbtObjectState { X = gate.Position.x, Y = gate.Position.y, Z = gate.Position.z, Yaw = gate.Yaw }));
        _pallets.Clear();
        _falling.Clear();
        _botSwingAt = -1f;
        _pallets.AddRange(layout.Pallets.Select(pallet => new DbtObjectState
        {
            X = pallet.Position.x, Y = pallet.Position.y, Z = pallet.Position.z, Yaw = pallet.Yaw, Size = pallet.Length
        }));
        _lockers.Clear();
        _lockers.AddRange(layout.Lockers.Select(locker => new DbtObjectState { X = locker.Position.x, Y = locker.Position.y, Z = locker.Position.z, Yaw = locker.Yaw }));
        _repairing.Clear();
        _crews.Clear();
        ResetEndgame();
        _hatchSpots.AddRange(layout.Hatches);
        _breaking = -1;
        _breakUntil = 0f;
        _powered = false;
        _winner = 0;
        _carrying = -1;
        _killerSlowUntil = 0f;
        _killerStunUntil = Time.time + 5f;
        _nextAttack = Time.time + 5f;
        _feed.Clear();
        _events.Clear();
        _round++;
        _phase = DbtPhase.Playing;
        Feed(_names[_killer] + " is the killer");

        Send(_killer, layout.KillerStart, Yaw(layout.SurvivorStart - layout.KillerStart));
        foreach (DbtSurvivor survivor in _survivors.Values)
        {
            Vector3 spot = DbtMap.Near(layout.SurvivorStart, 3f, _random);
            Send(survivor.Id, spot, Yaw(layout.KillerStart - spot));
        }
    }

    private void Send(int id, Vector3 point, float yaw)
    {
        if (_bots.TryGetValue(id, out DbtBot bot))
        {
            bot.Place(point, yaw);
            return;
        }

        DbtChannel.ToClient(_manager, DbtMessage.Teleport(point + Vector3.up * 0.1f, yaw), id);
    }

    private DbtObjectState Object(Vector3 point) => new() { X = point.x, Y = point.y, Z = point.z, Yaw = (float)_random.NextDouble() * 360f };

    private static float Yaw(Vector3 direction) => Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;

    private void Play()
    {
        float now = Time.time;
        float dt = Time.deltaTime;
        if (!_names.ContainsKey(_killer))
        {
            Feed("The killer left");
            End(2);
            return;
        }

        bool killer = Position(_killer) != null;
        foreach (DbtSurvivor survivor in _survivors.Values)
        {
            survivor.Task = DbtTask.None;
            survivor.TaskProgress = 0f;
        }

        foreach (DbtSurvivor survivor in _survivors.Values.ToList())
        {
            if (!InPlay(survivor))
            {
                continue;
            }

            if (!_names.ContainsKey(survivor.Id))
            {
                Feed(survivor.Name + " disconnected");
                Die(survivor, false);
                continue;
            }

            if (Position(survivor.Id) == null)
            {
                if (survivor.MissingSince < 0f)
                {
                    survivor.MissingSince = now;
                }
                else if (now - survivor.MissingSince > 4f)
                {
                    Feed(survivor.Name + " died");
                    Die(survivor, false);
                }

                continue;
            }

            survivor.MissingSince = -1f;
            switch (survivor.Status)
            {
                case DbtStatus.Downed:
                    survivor.Timer += dt;
                    if (survivor.Timer >= _settings.BleedSeconds)
                    {
                        Feed(survivor.Name + " bled out");
                        Event("bleedout", Position(survivor.Id) ?? Vector3.zero);
                        Die(survivor, true);
                    }

                    break;
                case DbtStatus.Hooked:
                    if ((survivor.Stage < 2 || survivor.Timer < _settings.HookSeconds - LastHookSeconds) && !_survivors.Values.Any(other => other != survivor && InPlay(other)))
                    {
                        if (survivor.Stage < 2)
                        {
                            Feed(survivor.Name + " was the last one left");
                            Event("struggle", HookPoint(survivor));
                        }

                        survivor.Stage = 2;
                        survivor.Timer = Mathf.Max(survivor.Timer, _settings.HookSeconds - LastHookSeconds);
                    }

                    survivor.Timer += dt;
                    if (survivor.Timer >= _settings.HookSeconds)
                    {
                        if (survivor.Stage >= 2)
                        {
                            Feed(survivor.Name + " was sacrificed");
                            Event("sacrifice", HookPoint(survivor));
                            Die(survivor, true);
                        }
                        else
                        {
                            survivor.Stage = 2;
                            survivor.Timer = 0f;
                            Feed(survivor.Name + " is struggling");
                            Event("struggle", HookPoint(survivor));
                        }
                    }

                    break;
                case DbtStatus.Carried:
                    if (!killer)
                    {
                        Release(survivor, DbtStatus.Downed);
                    }
                    else if (survivor.WiggleProgress >= 1f)
                    {
                        survivor.WiggleProgress = 0f;
                        Feed(survivor.Name + " wiggled free");
                        Event("stun", Position(_killer) ?? Vector3.zero);
                        Release(survivor, DbtStatus.Injured);
                        _killerStunUntil = now + 3f;
                        _nextAttack = Mathf.Max(_nextAttack, now + 3f);
                        survivor.BoostUntil = now + 2f;
                    }

                    break;
            }
        }

        if (_breaking >= 0 && now >= _breakUntil)
        {
            if (_breaking < _pallets.Count)
            {
                _pallets[_breaking].Progress = 2f;
                Event("pallet_break", DbtGeometry.Center(_pallets[_breaking]));
            }

            _breaking = -1;
        }

        UpdateFalling(now);
        UpdateLockers(now);
        UpdateKick(now, dt);
        UpdateTravel(now);
        UpdateHatch();
        UpdateDives(now);
        UpdateBots(dt);
        HatchEscape(now);
        var repairs = new List<(DbtSurvivor Worker, DbtObjectState Generator)>();
        var operating = new HashSet<int>();
        foreach (DbtSurvivor survivor in _survivors.Values)
        {
            if (survivor.Holding && Standing(survivor) && Work(survivor, dt, operating) is { } generator)
            {
                repairs.Add((survivor, generator));
            }
        }

        foreach (DbtObjectState gate in _gates)
        {
            if (gate.Occupant >= 0 && !operating.Contains(gate.Occupant))
            {
                gate.Occupant = -1;
            }
        }

        Repair(repairs, dt);
        BotChecks(now);

        foreach (DbtSurvivor survivor in _survivors.Values)
        {
            if (!Standing(survivor) || !_gates.Any(gate => gate.Progress >= 1f))
            {
                continue;
            }

            Vector3 position = Position(survivor.Id).Value;
            if (_gates.Any(gate => gate.Progress >= 1f && DbtGeometry.InGate(gate, position)))
            {
                survivor.Status = DbtStatus.Escaped;
                survivor.Holding = false;
                Feed(survivor.Name + " escaped");
                Event("escape", position);
                GameAccess.Kill(Avatar(survivor.Id));
            }
        }

        if (_claimEnd >= 0f)
        {
            foreach (var claim in _claimed.Where(claim => now >= claim.At).ToList())
            {
                GameAccess.Kill(Avatar(claim.Id));
                _claimed.Remove(claim);
            }

            if (now >= _claimEnd)
            {
                _claimEnd = -1f;
                End(Escaped * 2 >= Math.Max(1, _survivors.Count) ? (byte)2 : (byte)1);
            }

            return;
        }

        int left = _survivors.Values.Count(InPlay);
        if (left == 0)
        {
            End(Escaped * 2 >= Math.Max(1, _survivors.Count) ? (byte)2 : (byte)1);
        }
        else if (_collapseLeft >= 0f)
        {
            _collapseRate = _survivors.Values.Any(survivor => survivor.Status is DbtStatus.Downed or DbtStatus.Carried or DbtStatus.Hooked) ? 0.5f : 1f;
            _collapseLeft -= dt * _collapseRate;
            if (_collapseLeft <= 0f)
            {
                _collapseLeft = 0f;
                Feed("The Entity claimed the rest");
                foreach (DbtSurvivor survivor in _survivors.Values.Where(InPlay).ToList())
                {
                    if (Position(survivor.Id) is { } at)
                    {
                        Event("entity_claim", at);
                    }

                    Die(survivor, false);
                    _claimed.Add((survivor.Id, now + ClaimKill));
                }

                _claimEnd = now + ClaimSeconds;
                _nextBroadcast = 0f;
            }
        }
    }

    private int Escaped => _survivors.Values.Count(survivor => survivor.Status == DbtStatus.Escaped);

    private void UpdateBots(float dt)
    {
        foreach (DbtBot bot in _bots.Values)
        {
            bot.Moved = false;
            if (bot.Id == _killer)
            {
                KillerBrain(bot, dt);
            }
            else if (_survivors.TryGetValue(bot.Id, out DbtSurvivor survivor))
            {
                SurvivorBrain(bot, survivor, dt);
            }

            if (!bot.Moved)
            {
                bot.Halt();
            }
        }
    }

    private void KillerBrain(DbtBot bot, float dt)
    {
        float now = Time.time;
        if (now < _killerStunUntil || _breaking >= 0 || _carrying >= 0)
        {
            _botSwingAt = -1f;
        }

        if (now < _killerStunUntil || _breaking >= 0 || _kicking >= 0 || _travelTarget >= 0 || _searching >= 0)
        {
            return;
        }

        if (_carrying < 0 && _botLocker >= 0 && _botLocker < _lockers.Count && now < _botLockerUntil &&
            (Closest(bot.Position, Standing, out float near) == null || near > 7f))
        {
            DbtObjectState locker = _lockers[_botLocker];
            if (bot.Move(LockerSpot(locker), BotKillerSpeed, 0.6f, dt))
            {
                bot.Face(locker.Position);
                _botLocker = -1;
                Search(bot.Position);
            }

            return;
        }

        if (_hatch is { Progress: < 0.5f } && _carrying < 0 && Vector3.Distance(_hatch.Position, bot.Position) < 14f)
        {
            if (bot.Move(_hatch.Position, BotKillerSpeed, UseRange - 0.6f, dt))
            {
                CloseHatch(bot.Position);
            }

            return;
        }

        float speed = BotKillerSpeed * (now < _killerSlowUntil ? 0.45f : 1f) * (_carrying >= 0 ? 0.9f : 1f);
        if (_carrying >= 0)
        {
            if (bot.Stuck && _botHook >= 0)
            {
                _botHookBanned[_botHook] = now + 25f;
            }

            DbtObjectState hook = _hooks.Where((item, index) => Usable(item) && (!_botHookBanned.TryGetValue(index, out float until) || now >= until))
                .OrderBy(item => Vector3.Distance(item.Position, bot.Position) + Mathf.Abs(item.Position.y - bot.Position.y) * 3f).FirstOrDefault()
                ?? _hooks.Where(Usable).OrderBy(item => Vector3.Distance(item.Position, bot.Position)).FirstOrDefault();
            _botHook = hook == null ? -1 : _hooks.IndexOf(hook);
            if (hook == null || bot.Move(hook.Position, speed, UseRange - 0.4f, dt))
            {
                Interact();
            }

            return;
        }

        DbtSurvivor downed = Closest(bot.Position, survivor => survivor.Status == DbtStatus.Downed, out float downedDistance);
        DbtSurvivor standing = Closest(bot.Position, Standing, out float standingDistance);
        if (downed != null && (standing == null || downedDistance < standingDistance + 8f))
        {
            _botSwingAt = -1f;
            if (bot.Move(Position(downed.Id).Value, speed, UseRange - 0.5f, dt))
            {
                Interact();
            }

            return;
        }

        if (standing != null && standingDistance < 45f && now >= _botChaseBlocked)
        {
            Vector3 target = Position(standing.Id).Value;
            if (_pallets.Any(item => DbtGeometry.Down(item) && DbtGeometry.Across(item, bot.Position, DbtGeometry.PalletBreakReach - 0.3f) &&
                    DbtGeometry.Side(item, bot.Position) != DbtGeometry.Side(item, target) && Vector3.Distance(DbtGeometry.Center(item), target) < 8f) &&
                BreakPallet(bot.Position))
            {
                return;
            }

            bot.Move(target, _botSwingAt >= 0f ? speed * 1.55f : speed, 1.1f, dt);
            if (bot.Stuck)
            {
                _botChaseBlocked = now + 6f;
                bot.Patrol = null;
            }

            if (_botSwingAt < 0f && Vector3.Distance(bot.Position, target) <= HitRange * 0.85f && now >= _nextAttack)
            {
                _botSwingAt = now + BotWindup;
            }

            if (_botSwingAt >= 0f && now >= _botSwingAt)
            {
                _botSwingAt = -1f;
                bot.Face(target);
                Attack(target - bot.Position);
            }

            return;
        }

        _botSwingAt = -1f;
        if (now >= _nextTravel && BotTravelTarget(bot.Position) is int far && Travel(far))
        {
            return;
        }

        if (Kickable(bot.Position) != null && now >= _nextAttack)
        {
            Kick(bot.Position);
            return;
        }

        if (bot.Patrol == null || bot.Stuck || Vector3.Distance(bot.Patrol.Value, bot.Position) < 2f)
        {
            List<DbtObjectState> spots = _generators.Concat(_gates).ToList();
            bot.Patrol = spots.Count > 0 ? spots[_random.Next(spots.Count)].Position : bot.Position;
        }

        bot.Move(bot.Patrol.Value, speed * 0.7f, 1.5f, dt);
    }

    private bool Loop(DbtBot bot, DbtSurvivor survivor, Vector3 threat, float speed, float dt)
    {
        float now = Time.time;
        float mine = Vector3.Distance(threat, bot.Position);
        DbtObjectState cover = _pallets.Where(item => item.Progress < 1.5f && Vector3.Distance(DbtGeometry.Center(item), bot.Position) < 16f &&
                Vector3.Distance(DbtGeometry.Center(item), threat) > Vector3.Distance(DbtGeometry.Center(item), bot.Position) * 0.8f)
            .OrderBy(item => Vector3.Distance(DbtGeometry.Center(item), bot.Position)).FirstOrDefault();
        if (cover == null)
        {
            return false;
        }

        float away = -DbtGeometry.Side(cover, threat);
        bool upright = DbtGeometry.Upright(cover);
        if (upright && DbtGeometry.Across(cover, bot.Position, DbtGeometry.PalletDropReach) && mine < 3.6f && now >= survivor.NextBotAction)
        {
            survivor.NextBotAction = now + 0.25f;
            if (_random.NextDouble() < 0.85)
            {
                DropPallet(survivor);
            }
        }

        bot.Move(DbtGeometry.Beside(cover, bot.Position, away, upright ? 0.6f : 2.6f), speed, 0.3f, dt);
        return true;
    }

    private void SurvivorBrain(DbtBot bot, DbtSurvivor survivor, float dt)
    {
        float now = Time.time;
        Vector3? killer = Position(_killer);
        switch (survivor.Status)
        {
            case DbtStatus.Carried when killer != null:
                bot.Place(killer.Value + Vector3.up * DbtKillerLook.CarryHeight - Forward(_killer) * 0.45f, bot.Yaw);
                if (now >= survivor.NextBotAction)
                {
                    survivor.NextBotAction = now + 0.3f + (float)_random.NextDouble() * 0.15f;
                    Wiggle(survivor, -survivor.LastWiggle == 0 ? 1 : -survivor.LastWiggle);
                }

                return;
            case DbtStatus.Hooked when survivor.Hook >= 0:
                DbtObjectState hook = _hooks[survivor.Hook];
                bot.Place(hook.Position + Quaternion.Euler(0f, hook.Yaw, 0f) * new Vector3(0f, 0.55f, 0.75f), hook.Yaw);
                if (now >= survivor.NextBotAction)
                {
                    survivor.NextBotAction = now + 3f + (float)_random.NextDouble() * 4f;
                    if (survivor.Stage == 1 && survivor.Attempts < MaxAttempts && survivor.Timer > 8f)
                    {
                        Attempt(survivor);
                    }
                    else if (survivor.Stage == 2)
                    {
                        Check(survivor, (byte)(_random.NextDouble() < 0.85 ? 1 : 0));
                    }
                }

                return;
            case DbtStatus.Downed:
                survivor.Holding = false;
                if (killer != null)
                {
                    if (Time.time >= bot.FleeUntil || bot.Flee == null)
                    {
                        bot.Flee = bot.FleeFrom(killer.Value, _random);
                        bot.FleeUntil = Time.time + 3f;
                    }

                    bot.Move(bot.Flee.Value, 1.1f, 0.3f, dt);
                }

                return;
            case DbtStatus.Healthy:
            case DbtStatus.Injured:
                break;
            default:
                survivor.Holding = false;
                return;
        }

        float speed = BotSurvivorSpeed * (now < survivor.BoostUntil ? 1.5f : 1f);
        if (killer != null && Vector3.Distance(killer.Value, bot.Position) < 10f)
        {
            survivor.Holding = false;
            if (Loop(bot, survivor, killer.Value, speed, dt))
            {
                return;
            }

            if (now >= bot.FleeUntil || bot.Flee == null)
            {
                bot.Flee = bot.FleeFrom(killer.Value, _random);
                bot.FleeUntil = now + 1.2f;
            }

            bot.Move(bot.Flee.Value, speed, 0.5f, dt);
            return;
        }

        Vector3? goal = null;
        float stop = UseRange - 0.6f;
        bool work = true;
        DbtSurvivor ally = _survivors.Values.FirstOrDefault(other => other != survivor && other.Status == DbtStatus.Hooked && other.Hook >= 0);
        if (_hatch is { Progress: < 0.5f } && _survivors.Values.Count(InPlay) == 1)
        {
            goal = _hatch.Position;
            stop = HatchRange - 0.5f;
        }
        else if (ally != null)
        {
            goal = _hooks[ally.Hook].Position;
        }
        else if (Closest(bot.Position, other => other != survivor && other.Status == DbtStatus.Downed, out _) is { } hurt)
        {
            goal = Position(hurt.Id);
        }
        else if (_gates.Where(gate => gate.Progress >= 1f).OrderBy(gate => Vector3.Distance(gate.Position, bot.Position)).FirstOrDefault() is { } open)
        {
            goal = DbtGeometry.Threshold(open);
            stop = 0.3f;
            work = false;
        }
        else if (_powered)
        {
            DbtObjectState gate = _gates.Where(item => item.Occupant < 0 || item.Occupant == survivor.Id)
                .OrderBy(item => Vector3.Distance(DbtGeometry.Switch(item), bot.Position)).FirstOrDefault()
                ?? _gates.OrderBy(item => Vector3.Distance(DbtGeometry.Switch(item), bot.Position)).FirstOrDefault();
            goal = gate == null ? null : DbtGeometry.Switch(gate);
            stop = GateRange - 0.6f;
        }
        else
        {
            goal = _generators.Where(item => item.Progress < 1f && (!_crews.TryGetValue(item, out int crew) || crew < MaxRepairers ||
                    _repairing.Contains(survivor.Id) && Vector3.Distance(item.Position, bot.Position) <= UseRange))
                .OrderBy(item => Vector3.Distance(item.Position, bot.Position)).FirstOrDefault()?.Position;
        }

        if (goal == null)
        {
            survivor.Holding = false;
            return;
        }

        bool arrived = bot.Move(goal.Value, speed, stop, dt);
        survivor.Holding = arrived && work;
    }

    private void BotChecks(float now)
    {
        foreach (DbtSurvivor survivor in _survivors.Values.Where(survivor => _bots.ContainsKey(survivor.Id)))
        {
            if (survivor.Task is not (DbtTask.Generator or DbtTask.Heal) || now < survivor.NextBotCheck)
            {
                continue;
            }

            survivor.NextBotCheck = now + 1f;
            if (_random.NextDouble() < 0.08)
            {
                double roll = _random.NextDouble();
                Check(survivor, (byte)(roll < 0.12 ? 0 : roll < 0.8 ? 1 : 2));
            }
        }
    }

    private void Check(DbtSurvivor survivor, byte result)
    {
        Vector3? position = Position(survivor.Id);
        if (position == null)
        {
            return;
        }

        if (survivor.Status == DbtStatus.Hooked)
        {
            if (survivor.Stage == 2 && result == 0)
            {
                survivor.Timer += _settings.HookSeconds * 0.15f;
            }

            return;
        }

        if (!Standing(survivor))
        {
            return;
        }

        if (survivor.Task == DbtTask.Generator)
        {
            DbtObjectState generator = _generators.Where(item => item.Progress < 1f && Vector3.Distance(item.Position, position.Value) <= UseRange + 0.5f)
                .OrderBy(item => Vector3.Distance(item.Position, position.Value)).FirstOrDefault();
            if (generator == null)
            {
                return;
            }

            if (result == 2)
            {
                generator.Progress = Mathf.Min(0.999f, generator.Progress + 0.01f);
            }
            else if (result == 0)
            {
                generator.Progress = Mathf.Max(0f, generator.Progress - 0.1f);
                survivor.Holding = false;
                Event("explode", generator.Position);
            }
        }
        else if (survivor.Task == DbtTask.Heal)
        {
            DbtSurvivor patient = Nearest(position.Value, UseRange + 0.5f, other => other != survivor && other.Status == DbtStatus.Injured);
            if (patient == null)
            {
                return;
            }

            if (result == 2)
            {
                patient.Recovery = Mathf.Min(0.999f, patient.Recovery + 0.01f);
            }
            else if (result == 0)
            {
                patient.Recovery = Mathf.Max(0f, patient.Recovery - 0.05f);
                survivor.Holding = false;
                Event("noise", position.Value);
            }
        }
    }

    private void Wiggle(DbtSurvivor survivor, int side)
    {
        float now = Time.time;
        if (survivor.Status != DbtStatus.Carried || side == survivor.LastWiggle || now - survivor.LastWiggleAt < 0.08f)
        {
            return;
        }

        survivor.LastWiggle = side;
        survivor.LastWiggleAt = now;
        survivor.WiggleProgress = Mathf.Min(1f, survivor.WiggleProgress + WigglePerPress);
        if (_bots.TryGetValue(_killer, out DbtBot bot))
        {
            bot.Nudge(Quaternion.Euler(0f, bot.Yaw, 0f) * Vector3.right * side * 0.22f);
        }
        else
        {
            DbtChannel.ToClient(_manager, DbtMessage.Nudge(side), _killer);
        }
    }

    private void Attempt(DbtSurvivor survivor)
    {
        float now = Time.time;
        if (survivor.Status != DbtStatus.Hooked || survivor.Stage != 1 || survivor.Attempts >= MaxAttempts || now < survivor.NextAttempt)
        {
            return;
        }

        survivor.Attempts++;
        survivor.NextAttempt = now + 1.5f;
        if (_random.NextDouble() < _settings.SelfUnhookChance)
        {
            Unhook(survivor);
            Feed(survivor.Name + " escaped the hook");
            return;
        }

        survivor.Timer += AttemptPenalty;
        Event("attempt", HookPoint(survivor));
        _nextBroadcast = 0f;
    }

    private static bool Usable(DbtObjectState hook) => hook.Occupant < 0 && hook.Progress < 0.5f;

    private static Vector3 LockerSpot(DbtObjectState locker) => locker.Position + Quaternion.Euler(0f, locker.Yaw, 0f) * Vector3.forward * LockerFront;

    private int NearLocker(Vector3 position, float range)
    {
        int best = -1;
        float closest = range;
        for (int index = 0; index < _lockers.Count; index++)
        {
            float distance = Vector3.Distance(LockerSpot(_lockers[index]), position);
            if (distance <= closest)
            {
                closest = distance;
                best = index;
            }
        }

        return best;
    }

    private void UseLocker(DbtSurvivor survivor, bool rush)
    {
        float now = Time.time;
        if (survivor.Locker >= 0)
        {
            if (survivor.LockerPhase != 2 || survivor.Locker == _searching)
            {
                return;
            }

            survivor.LockerPhase = 3;
            survivor.LockerStart = now;
            survivor.LockerUntil = now + (rush ? LockerRushSeconds : LockerExitSeconds);
            DbtObjectState from = _lockers[survivor.Locker];
            from.Progress = 1f;
            from.Regress = rush;
            Event(rush ? "locker_rush" : "locker_exit", from.Position);
            _nextBroadcast = 0f;
            return;
        }

        Vector3? position = Position(survivor.Id);
        if (position == null || !Standing(survivor))
        {
            return;
        }

        int index = NearLocker(position.Value, LockerReach);
        if (index < 0 || _lockers[index].Occupant >= 0 || index == _searching)
        {
            return;
        }

        DbtObjectState locker = _lockers[index];
        locker.Occupant = survivor.Id;
        locker.Progress = 1f;
        locker.Regress = rush;
        survivor.Holding = false;
        survivor.Locker = index;
        survivor.LockerPhase = 1;
        survivor.LockerStart = now;
        survivor.LockerUntil = now + (rush ? LockerRushSeconds : LockerEnterSeconds);
        Event(rush ? "locker_rush" : "locker_enter", locker.Position);
        if (_bots.TryGetValue(_killer, out DbtBot killer) && Vector3.Distance(killer.Position, locker.Position) < 16f)
        {
            _botLocker = index;
            _botLockerUntil = now + 20f;
        }

        _nextBroadcast = 0f;
    }

    private void UpdateLockers(float now)
    {
        foreach (DbtSurvivor survivor in _survivors.Values.Where(survivor => survivor.Locker >= 0).ToList())
        {
            if (survivor.Locker >= _lockers.Count || survivor.Status is not (DbtStatus.Healthy or DbtStatus.Injured))
            {
                LeaveLocker(survivor);
                continue;
            }

            DbtObjectState locker = _lockers[survivor.Locker];
            float span = Mathf.Max(0.01f, survivor.LockerUntil - survivor.LockerStart);
            if (survivor.LockerPhase is 1 or 3 && now >= survivor.LockerStart + span * 0.6f && survivor.Locker != _searching && locker.Progress > 0f)
            {
                locker.Progress = 0f;
                _nextBroadcast = 0f;
            }

            if (now < survivor.LockerUntil)
            {
                continue;
            }

            if (survivor.LockerPhase == 1)
            {
                survivor.LockerPhase = 2;
                _nextBroadcast = 0f;
            }
            else if (survivor.LockerPhase == 3)
            {
                LeaveLocker(survivor);
            }
        }

        if (_searching < 0 || now < _searchUntil)
        {
            return;
        }

        int index = _searching;
        _searching = -1;
        if (index >= _lockers.Count)
        {
            return;
        }

        DbtObjectState searched = _lockers[index];
        if (searched.Occupant < 0)
        {
            searched.Progress = 0f;
        }

        _nextBroadcast = 0f;
    }

    private void LeaveLocker(DbtSurvivor survivor)
    {
        if (survivor.Locker >= 0 && survivor.Locker < _lockers.Count && _lockers[survivor.Locker].Occupant == survivor.Id)
        {
            _lockers[survivor.Locker].Occupant = -1;
            if (survivor.Locker != _searching)
            {
                _lockers[survivor.Locker].Progress = 0f;
            }
        }

        survivor.Locker = -1;
        survivor.LockerPhase = 0;
        _nextBroadcast = 0f;
    }

    private bool Search(Vector3 position)
    {
        int index = NearLocker(position, UseRange);
        if (index < 0 || _searching >= 0 || _carrying >= 0)
        {
            return false;
        }

        float now = Time.time;
        DbtObjectState locker = _lockers[index];
        _searching = index;
        _searchUntil = now + LockerOpenSeconds;
        _nextAttack = Mathf.Max(_nextAttack, now + 0.5f);
        _botSwingAt = -1f;
        locker.Progress = 1f;
        locker.Regress = false;
        if (_survivors.TryGetValue(locker.Occupant, out DbtSurvivor found) && found.Locker == index)
        {
            LeaveLocker(found);
            found.Holding = false;
            found.Status = DbtStatus.Carried;
            found.Carrier = _killer;
            found.Timer = 0f;
            found.Recovery = 0f;
            found.LastWiggle = 0;
            found.WiggleProgress = 0f;
            _carrying = found.Id;
            Feed(found.Name + " was found in a locker");
            Event("locker_grab", locker.Position);
            Event("pickup", locker.Position);
        }
        else
        {
            Event("locker_search", locker.Position);
        }

        _nextBroadcast = 0f;
        return true;
    }

    private void BreakHook(int index)
    {
        if (index < 0 || index >= _hooks.Count || _hooks[index].Progress >= 0.5f)
        {
            return;
        }

        _hooks[index].Progress = 1f;
        Event("hook_break", _hooks[index].Position);
    }

    private void Unhook(DbtSurvivor hooked)
    {
        Event("unhook", HookPoint(hooked));
        if (hooked.Hook >= 0 && hooked.Hook < _hooks.Count)
        {
            _hooks[hooked.Hook].Occupant = -1;
        }

        hooked.Hook = -1;
        hooked.Status = DbtStatus.Injured;
        hooked.Recovery = 0f;
        hooked.Timer = 0f;
        hooked.BoostUntil = Time.time + 3f;
        _nextBroadcast = 0f;
    }

    private Vector3 HookPoint(DbtSurvivor survivor) =>
        survivor.Hook >= 0 && survivor.Hook < _hooks.Count ? _hooks[survivor.Hook].Position : Position(survivor.Id) ?? Vector3.zero;

    private void Event(string kind, Vector3 position)
    {
        _events.Add(new DbtEventState { Id = ++_eventId, Kind = kind, X = position.x, Y = position.y, Z = position.z });
        if (_events.Count > 16)
        {
            _events.RemoveAt(0);
        }

        _nextBroadcast = 0f;
    }

    private DbtSurvivor Closest(Vector3 from, Func<DbtSurvivor, bool> filter, out float distance)
    {
        DbtSurvivor best = null;
        distance = float.MaxValue;
        foreach (DbtSurvivor survivor in _survivors.Values.Where(filter))
        {
            Vector3? point = Position(survivor.Id);
            if (point != null && Vector3.Distance(point.Value, from) < distance)
            {
                distance = Vector3.Distance(point.Value, from);
                best = survivor;
            }
        }

        return best;
    }

    private void End(byte winner)
    {
        _winner = winner;
        _phase = DbtPhase.Ended;
        _phaseEnds = Time.time + EndSeconds;
        _carrying = -1;
        Feed(winner == 2 ? "The survivors win" : "The killer wins");
        _nextBroadcast = 0f;
    }

    private DbtObjectState Work(DbtSurvivor worker, float dt, HashSet<int> operating)
    {
        Vector3 position = Position(worker.Id).Value;
        DbtSurvivor hooked = Nearest(position, UseRange, other => other != worker && other.Status == DbtStatus.Hooked);
        if (hooked != null)
        {
            hooked.Recovery += dt / UnhookSeconds;
            worker.Task = DbtTask.Unhook;
            worker.TaskProgress = hooked.Recovery;
            if (hooked.Recovery >= 1f)
            {
                Unhook(hooked);
                Feed(worker.Name + " unhooked " + hooked.Name);
            }

            return null;
        }

        DbtSurvivor downed = Nearest(position, UseRange, other => other != worker && other.Status == DbtStatus.Downed);
        if (downed != null)
        {
            downed.Recovery += dt / ReviveSeconds;
            worker.Task = DbtTask.Revive;
            worker.TaskProgress = downed.Recovery;
            if (downed.Recovery >= 1f)
            {
                downed.Status = DbtStatus.Injured;
                downed.Recovery = 0f;
                downed.Timer = 0f;
                downed.WiggleProgress = 0f;
                Feed(worker.Name + " picked up " + downed.Name);
            }

            return null;
        }

        DbtSurvivor injured = Nearest(position, UseRange, other => other != worker && other.Status == DbtStatus.Injured);
        if (injured != null)
        {
            injured.Recovery += dt / HealSeconds;
            worker.Task = DbtTask.Heal;
            worker.TaskProgress = injured.Recovery;
            if (injured.Recovery >= 1f)
            {
                injured.Status = DbtStatus.Healthy;
                injured.Recovery = 0f;
            }

            return null;
        }

        if (_powered)
        {
            DbtObjectState gate = _gates.Where(item => item.Progress < 1f && Vector3.Distance(DbtGeometry.Switch(item), position) <= GateRange &&
                    (item.Occupant < 0 || item.Occupant == worker.Id))
                .OrderBy(item => Vector3.Distance(DbtGeometry.Switch(item), position)).FirstOrDefault();
            if (gate != null)
            {
                gate.Occupant = worker.Id;
                operating.Add(worker.Id);
                gate.Progress = Mathf.Min(1f, gate.Progress + dt / GateSeconds);
                worker.Task = DbtTask.Gate;
                worker.TaskProgress = gate.Progress;
                if (gate.Progress >= 1f)
                {
                    gate.Occupant = -1;
                    Feed("An exit gate is open");
                    Event("gate_open", gate.Position);
                    StartCollapse();
                }

                return null;
            }

            return null;
        }

        return _generators.Where(item => item.Progress < 1f && Vector3.Distance(item.Position, position) <= UseRange)
            .OrderBy(item => Vector3.Distance(item.Position, position)).FirstOrDefault();
    }

    private void Repair(List<(DbtSurvivor Worker, DbtObjectState Generator)> repairs, float dt)
    {
        var repairing = new HashSet<int>();
        _crews.Clear();
        foreach (var group in repairs.GroupBy(item => item.Generator))
        {
            DbtObjectState generator = group.Key;
            List<DbtSurvivor> crew = group.Select(item => item.Worker).OrderByDescending(worker => _repairing.Contains(worker.Id))
                .ThenBy(worker => worker.Id).Take(MaxRepairers).ToList();
            float rate = dt / Mathf.Max(5f, _settings.RepairSeconds) * (1f - RepairPenalty * (crew.Count - 1));
            bool unfinished = generator.Progress < 1f;
            generator.Progress = Mathf.Min(1f, generator.Progress + rate * crew.Count);
            if (generator.Regress)
            {
                _regressRepaired[generator] = (_regressRepaired.TryGetValue(generator, out float fixedSoFar) ? fixedSoFar : 0f) + rate * crew.Count;
                if (_regressRepaired[generator] >= RegressStop)
                {
                    generator.Regress = false;
                }
            }
            _crews[generator] = crew.Count;
            foreach (DbtSurvivor worker in crew)
            {
                worker.Task = DbtTask.Generator;
                worker.TaskProgress = generator.Progress;
                repairing.Add(worker.Id);
            }

            if (unfinished && generator.Progress >= 1f)
            {
                int done = _generators.Count(item => item.Progress >= 1f);
                Feed("Generator repaired (" + done + "/" + _settings.Generators + ")");
                Event("gen_done", generator.Position);
                if (done >= _settings.Generators)
                {
                    _powered = true;
                    Feed("The exit gates are powered");
                    Event("powered", generator.Position);
                }
            }
        }

        _repairing.Clear();
        _repairing.UnionWith(repairing);
    }

    private void DropPallet(DbtSurvivor survivor)
    {
        Vector3? position = Position(survivor.Id);
        if (position == null || !Standing(survivor))
        {
            return;
        }

        DbtObjectState pallet = _pallets.Where(item => DbtGeometry.Upright(item) && DbtGeometry.Across(item, position.Value, DbtGeometry.PalletDropReach))
            .OrderBy(item => Vector3.Distance(DbtGeometry.Center(item), position.Value)).FirstOrDefault();
        if (pallet == null)
        {
            return;
        }

        float now = Time.time;
        pallet.Progress = 1f;
        survivor.Holding = false;
        Event("pallet_drop", DbtGeometry.Center(pallet));
        _falling.Add((pallet, now, survivor.Name));
        _nextBroadcast = 0f;
    }

    private void UpdateFalling(float now)
    {
        for (int index = _falling.Count - 1; index >= 0; index--)
        {
            (DbtObjectState pallet, float start, string dropper) = _falling[index];
            float age = now - start;
            Vector3? killer = Position(_killer);
            if (age >= PalletStunFrom && killer != null && DbtGeometry.Down(pallet) && DbtGeometry.Across(pallet, killer.Value, DbtGeometry.PalletStunReach))
            {
                _falling.RemoveAt(index);
                Stun(pallet, killer.Value, dropper, now);
            }
            else if (age >= PalletFallSeconds || !DbtGeometry.Down(pallet))
            {
                _falling.RemoveAt(index);
            }
        }
    }

    private void Stun(DbtObjectState pallet, Vector3 killer, string dropper, float now)
    {
        _killerStunUntil = Mathf.Max(_killerStunUntil, now + PalletStunSeconds);
        _nextAttack = Mathf.Max(_nextAttack, now + PalletStunSeconds);
        _botSwingAt = -1f;
        Feed(dropper + " stunned the killer");
        Event("stun", killer);
        if (_carrying >= 0 && _survivors.TryGetValue(_carrying, out DbtSurvivor carried) && carried.Status == DbtStatus.Carried)
        {
            Release(carried, DbtStatus.Injured);
            carried.BoostUntil = now + 2f;
            Feed(carried.Name + " was rescued");
        }

        if (_bots.TryGetValue(_killer, out DbtBot bot))
        {
            bot.Place(DbtGeometry.Beside(pallet, killer, DbtGeometry.Side(pallet, killer), 1.4f), bot.Yaw);
        }

        _nextBroadcast = 0f;
    }

    private bool BreakPallet(Vector3 position)
    {
        if (_breaking >= 0)
        {
            return true;
        }

        DbtObjectState pallet = _pallets.Where(item => DbtGeometry.Down(item) && !_falling.Any(fall => fall.Pallet == item) && DbtGeometry.Across(item, position, DbtGeometry.PalletBreakReach))
            .OrderBy(item => Vector3.Distance(DbtGeometry.Center(item), position)).FirstOrDefault();
        if (pallet == null)
        {
            return false;
        }

        _breaking = _pallets.IndexOf(pallet);
        _breakUntil = Time.time + PalletBreakSeconds;
        _nextAttack = Mathf.Max(_nextAttack, _breakUntil);
        Event("pallet_kick", DbtGeometry.Center(pallet));
        return true;
    }

    private DbtSurvivor Nearest(Vector3 position, float range, Func<DbtSurvivor, bool> filter)
    {
        DbtSurvivor best = null;
        float bestDistance = range;
        foreach (DbtSurvivor survivor in _survivors.Values.Where(filter))
        {
            Vector3? point = survivor.Status == DbtStatus.Hooked && survivor.Hook >= 0 ? _hooks[survivor.Hook].Position : Position(survivor.Id);
            if (point == null)
            {
                continue;
            }

            float distance = Vector3.Distance(point.Value, position);
            if (distance <= bestDistance)
            {
                bestDistance = distance;
                best = survivor;
            }
        }

        return best;
    }

    private void Attack(Vector3 look, DbtMessage claim = null)
    {
        float now = Time.time;
        Vector3? killer = Position(_killer);
        if (killer == null || now < _nextAttack || now < _killerStunUntil || _breaking >= 0 || _kicking >= 0 || _carrying >= 0 || _travelTarget >= 0 || _searching >= 0)
        {
            return;
        }

        Vector3 origin = killer.Value;
        Vector3 facing = new Vector3(look.x, 0f, look.z);
        facing = facing.sqrMagnitude > 0.01f ? facing.normalized : Forward(_killer);
        DbtSurvivor target = Claimed(origin, claim);
        float best = target != null ? -1f : HitRange;
        foreach (DbtSurvivor survivor in _survivors.Values.Where(Standing))
        {
            Vector3 offset = Position(survivor.Id).Value - origin;
            Vector3 flat = new(offset.x, 0f, offset.z);
            float distance = flat.magnitude;
            if (distance <= best && Mathf.Abs(offset.y) < 2f && (distance < 0.6f || Vector3.Dot(flat / distance, facing) > 0.45f) && !Blocked(origin, origin + offset))
            {
                best = distance;
                target = survivor;
            }
        }

        if (target == null)
        {
            _nextAttack = now + 1f;
            _killerSlowUntil = now + 0.6f;
            Event("miss", origin);
            return;
        }

        _nextAttack = now + 2.7f;
        _killerSlowUntil = now + 1.8f;
        target.Holding = false;
        target.Recovery = 0f;
        if (target.Status == DbtStatus.Healthy)
        {
            target.Status = DbtStatus.Injured;
            target.BoostUntil = now + 2f;
            Feed(target.Name + " was hit");
            Event("hit", Position(target.Id).Value);
        }
        else
        {
            target.Status = DbtStatus.Downed;
            target.Timer = 0f;
            target.WiggleProgress = 0f;
            Feed(target.Name + " is down");
            Event("down", Position(target.Id).Value);
        }

        _nextBroadcast = 0f;
    }

    private DbtSurvivor Claimed(Vector3 origin, DbtMessage claim)
    {
        if (claim == null || claim.Target < 0 || claim.Seen == null || claim.Seen.Length < 6 ||
            !_survivors.TryGetValue(claim.Target, out DbtSurvivor survivor) || !Standing(survivor))
        {
            return null;
        }

        var killer = new Vector3(claim.Seen[0], claim.Seen[1], claim.Seen[2]);
        var target = new Vector3(claim.Seen[3], claim.Seen[4], claim.Seen[5]);
        Vector3 offset = target - killer;
        bool close = new Vector3(offset.x, 0f, offset.z).magnitude <= HitRange + 0.3f && Mathf.Abs(offset.y) < 2f;
        bool honest = Vector3.Distance(killer, origin) <= LagSlack && Vector3.Distance(target, Position(survivor.Id).Value) <= LagSlack;
        return close && honest && !Blocked(killer, target) ? survivor : null;
    }

    private DbtObjectState Kickable(Vector3 position) =>
        _generators.Where(item => item.Progress > 0f && item.Progress < 1f && !item.Regress && !_crews.ContainsKey(item) &&
                (!_regressions.TryGetValue(item, out int count) || count < MaxRegressions) && Vector3.Distance(item.Position, position) <= UseRange)
            .OrderBy(item => Vector3.Distance(item.Position, position)).FirstOrDefault();

    private bool Kick(Vector3 position)
    {
        DbtObjectState generator = Kickable(position);
        if (generator == null)
        {
            return false;
        }

        _kicking = _generators.IndexOf(generator);
        _kickUntil = Time.time + KickSeconds;
        _nextAttack = Mathf.Max(_nextAttack, _kickUntil);
        _nextBroadcast = 0f;
        return true;
    }

    private void UpdateKick(float now, float dt)
    {
        if (_kicking >= 0 && now >= _kickUntil)
        {
            if (_kicking < _generators.Count && _generators[_kicking] is { Progress: < 1f } generator)
            {
                generator.Progress = Mathf.Max(0f, generator.Progress - KickPenalty);
                generator.Regress = generator.Progress > 0f;
                _regressRepaired[generator] = 0f;
                _regressions[generator] = (_regressions.TryGetValue(generator, out int count) ? count : 0) + 1;
                Event("gen_kick", generator.Position);
            }

            _kicking = -1;
        }

        foreach (DbtObjectState generator in _generators.Where(item => item.Regress))
        {
            generator.Progress = Mathf.Max(0f, generator.Progress - dt * RegressPerSecond);
            if (generator.Progress <= 0f || generator.Progress >= 1f)
            {
                generator.Regress = false;
            }
        }
    }

    private void UpdateHatch()
    {
        if (_hatch != null || _survivors.Values.Count(InPlay) != 1)
        {
            return;
        }

        Vector3 spot = _hatchSpots.Count > 0 ? _hatchSpots[_random.Next(_hatchSpots.Count)]
            : DbtMap.Near(_generators.Count > 0 ? _generators[_random.Next(_generators.Count)].Position : Vector3.zero, 12f, _random);
        _hatch = Object(spot);
        Event("hatch_open", spot);
    }

    private void HatchEscape(float now)
    {
        if (_hatch is not { Progress: < 0.5f })
        {
            return;
        }

        foreach (DbtSurvivor survivor in _survivors.Values.Where(survivor => survivor.Holding && Standing(survivor)))
        {
            if (Vector3.Distance(Position(survivor.Id).Value, _hatch.Position) > HatchRange)
            {
                continue;
            }

            survivor.DiveStart = now;
            survivor.Holding = false;
            Event("hatch_escape", _hatch.Position);
            _nextBroadcast = 0f;
        }
    }

    private void UpdateDives(float now)
    {
        foreach (DbtSurvivor survivor in _survivors.Values.Where(survivor => survivor.DiveStart >= 0f))
        {
            float progress = (now - survivor.DiveStart) / DiveSeconds;
            if (_hatch != null && _bots.TryGetValue(survivor.Id, out DbtBot bot))
            {
                bot.Place(_hatch.Position + Vector3.down * Mathf.Clamp01(progress) * 2.4f, bot.Yaw);
            }

            if (progress < 1f || survivor.Status is not (DbtStatus.Healthy or DbtStatus.Injured))
            {
                continue;
            }

            survivor.DiveStart = -1f;
            survivor.Status = DbtStatus.Escaped;
            Feed(survivor.Name + " escaped through the hatch");
            GameAccess.Kill(Avatar(survivor.Id));
            _nextBroadcast = 0f;
        }
    }

    private bool CloseHatch(Vector3 position)
    {
        if (_hatch is not { Progress: < 0.5f } || Vector3.Distance(position, _hatch.Position) > UseRange ||
            _survivors.Values.Any(survivor => survivor.DiveStart >= 0f))
        {
            return false;
        }

        _hatch.Progress = 1f;
        Feed("The hatch was closed");
        Event("hatch_close", _hatch.Position);
        if (!_powered)
        {
            _powered = true;
            Event("powered", _hatch.Position);
        }

        StartCollapse();
        _nextBroadcast = 0f;
        return true;
    }

    private void StartCollapse()
    {
        if (_collapseLeft >= 0f)
        {
            return;
        }

        _collapseLeft = Mathf.Max(10f, _settings.CollapseSeconds);
        _collapseRate = 1f;
        Feed("The Endgame Collapse has begun");
        Event("collapse", Vector3.zero);
    }

    private void ResetEndgame()
    {
        _collapseLeft = -1f;
        _claimEnd = -1f;
        _claimed.Clear();
        _collapseRate = 1f;
        _kicking = -1;
        _regressRepaired.Clear();
        _regressions.Clear();
        _hatchSpots.Clear();
        _hatch = null;
        _travelTarget = -1;
        _nextTravel = 0f;
        _searching = -1;
        _botLocker = -1;
    }

    private bool Travel(int index)
    {
        float now = Time.time;
        Vector3? killer = Position(_killer);
        if (killer == null || index < 0 || index >= _generators.Count || _generators[index].Progress >= 1f || now < _nextTravel || _travelTarget >= 0 ||
            now < _killerStunUntil || _breaking >= 0 || _kicking >= 0 || _carrying >= 0 || _searching >= 0)
        {
            return false;
        }

        _travelTarget = index;
        _travelUntil = now + TravelSeconds;
        _nextAttack = Mathf.Max(_nextAttack, _travelUntil);
        _botSwingAt = -1f;
        Event("travel_out", killer.Value);
        Event("travel", _generators[index].Position);
        _nextBroadcast = 0f;
        return true;
    }

    private void UpdateTravel(float now)
    {
        if (_travelTarget < 0 || now < _travelUntil)
        {
            return;
        }

        int index = _travelTarget;
        _travelTarget = -1;
        _nextTravel = now + TravelCooldown;
        if (index >= _generators.Count)
        {
            return;
        }

        Vector3 generator = _generators[index].Position;
        if (TravelSpot(generator) is not { } spot)
        {
            _nextTravel = now;
            _nextBroadcast = 0f;
            return;
        }

        Send(_killer, spot, Yaw(generator - spot));
        Event("travel_in", spot);
        _nextBroadcast = 0f;
    }

    private Vector3? TravelSpot(Vector3 generator)
    {
        float start = (float)_random.NextDouble() * 360f;
        foreach (float reach in new[] { 1.8f, 2.6f, 3.4f })
        {
            for (int step = 0; step < 8; step++)
            {
                Vector3 direction = Quaternion.Euler(0f, start + step * 45f, 0f) * Vector3.forward;
                Vector3 spot = DbtMap.Near(generator + direction * reach, 0.5f, _random);
                if (Mathf.Abs(spot.y - generator.y) < 1.5f &&
                    !Physics.CheckCapsule(spot + Vector3.up * 0.5f, spot + Vector3.up * 1.6f, 0.35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                    Facing(spot, generator) && DbtMap.Reachable(spot))
                {
                    return spot;
                }
            }
        }

        return null;
    }

    private static bool Facing(Vector3 spot, Vector3 generator)
    {
        Vector3 from = spot + Vector3.up;
        Vector3 to = generator + Vector3.up;
        float distance = Vector3.Distance(from, to);
        return !Physics.Raycast(from, to - from, out RaycastHit hit, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.distance >= distance - 1.2f;
    }

    private int? BotTravelTarget(Vector3 bot)
    {
        int best = -1;
        float far = BotTravelDistance;
        for (int index = 0; index < _generators.Count; index++)
        {
            DbtObjectState generator = _generators[index];
            float distance = Vector3.Distance(generator.Position, bot);
            if (generator.Progress >= 1f || distance <= far ||
                !_survivors.Values.Any(survivor => survivor.Task == DbtTask.Generator && Position(survivor.Id) is { } at && Vector3.Distance(at, generator.Position) <= UseRange + 1f))
            {
                continue;
            }

            far = distance;
            best = index;
        }

        return best >= 0 ? best : null;
    }

    private bool Blocked(Vector3 killer, Vector3 target)
    {
        if (_pallets.Any(item => DbtGeometry.Down(item) && DbtGeometry.Side(item, killer) != DbtGeometry.Side(item, target) &&
                DbtGeometry.Across(item, killer, HitRange) && DbtGeometry.Across(item, target, HitRange)))
        {
            return true;
        }

        Vector3 from = killer + Vector3.up * 1.5f;
        Vector3 to = target + Vector3.up * 1.2f;
        Vector3 line = to - from;
        foreach (RaycastHit hit in Physics.RaycastAll(from, line, line.magnitude, ~0, QueryTriggerInteraction.Ignore))
        {
            Collider collider = hit.collider;
            if (!collider || collider.TryCast<CharacterController>() != null || collider.GetComponentInParent<PlayerNetworkController>() || Owned(collider.transform))
            {
                continue;
            }

            return true;
        }

        return false;
    }

    private static bool Owned(Transform part)
    {
        for (Transform node = part; node; node = node.parent)
        {
            if (node.name.StartsWith("DeadByTubbiesBot", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private void Interact()
    {
        Vector3? killer = Position(_killer);
        if (killer == null || Time.time < _killerStunUntil || _breaking >= 0 || _kicking >= 0 || _travelTarget >= 0 || _searching >= 0)
        {
            return;
        }

        Vector3 position = killer.Value;
        if (_carrying >= 0 && _survivors.TryGetValue(_carrying, out DbtSurvivor carried) && carried.Status == DbtStatus.Carried)
        {
            int hook = FreeHook(position);
            if (hook < 0)
            {
                Event("drop", position);
                Release(carried, DbtStatus.Downed);
                return;
            }

            _carrying = -1;
            carried.Carrier = -1;
            carried.Hooks++;
            carried.Stage++;
            carried.Timer = 0f;
            carried.WiggleProgress = 0f;
            carried.Recovery = 0f;
            carried.Attempts = 0;
            if (carried.Hooks >= 3 || carried.Stage >= 3)
            {
                Feed(carried.Name + " was sacrificed");
                Event("sacrifice", _hooks[hook].Position);
                Die(carried, true);
                BreakHook(hook);
            }
            else
            {
                carried.Status = DbtStatus.Hooked;
                carried.Hook = hook;
                _hooks[hook].Occupant = carried.Id;
                if (!_survivors.Values.Any(other => other != carried && InPlay(other)))
                {
                    carried.Stage = Math.Max(carried.Stage, 2);
                    carried.Timer = Mathf.Max(0f, _settings.HookSeconds - LastHookSeconds);
                    Feed(carried.Name + " was the last one left");
                    Event("hook", _hooks[hook].Position);
                    Event("struggle", _hooks[hook].Position);
                }
                else
                {
                    Feed(carried.Name + (carried.Stage >= 2 ? " was hooked and is struggling" : " was hooked"));
                    Event(carried.Stage >= 2 ? "struggle" : "hook", _hooks[hook].Position);
                }
            }

            _nextAttack = Time.time + 1.5f;
            _nextBroadcast = 0f;
            return;
        }

        DbtSurvivor downed = Nearest(position, UseRange, survivor => survivor.Status == DbtStatus.Downed);
        if (downed == null)
        {
            if (!CloseHatch(position) && !BreakPallet(position) && !Search(position))
            {
                Kick(position);
            }

            return;
        }

        Event("pickup", position);
        downed.LastWiggle = 0;
        downed.Status = DbtStatus.Carried;
        downed.Carrier = _killer;
        downed.Timer = 0f;
        downed.Recovery = 0f;
        _carrying = downed.Id;
        _nextBroadcast = 0f;
    }

    internal int FreeHook(Vector3 position)
    {
        int best = -1;
        float bestDistance = UseRange + 0.6f;
        for (int index = 0; index < _hooks.Count; index++)
        {
            float distance = Vector3.Distance(_hooks[index].Position, position);
            if (Usable(_hooks[index]) && distance <= bestDistance)
            {
                best = index;
                bestDistance = distance;
            }
        }

        return best;
    }

    private void Release(DbtSurvivor survivor, DbtStatus status)
    {
        survivor.Status = status;
        survivor.Carrier = -1;
        survivor.Timer = 0f;
        if (_carrying == survivor.Id)
        {
            _carrying = -1;
        }

        _nextBroadcast = 0f;
    }

    private void Die(DbtSurvivor survivor, bool kill)
    {
        if (survivor.Hook >= 0 && survivor.Hook < _hooks.Count)
        {
            _hooks[survivor.Hook].Occupant = -1;
            if (kill && survivor.Status == DbtStatus.Hooked)
            {
                BreakHook(survivor.Hook);
            }
        }

        LeaveLocker(survivor);

        if (_carrying == survivor.Id)
        {
            _carrying = -1;
        }

        survivor.Status = DbtStatus.Dead;
        survivor.Hook = -1;
        survivor.Carrier = -1;
        survivor.Holding = false;
        if (kill)
        {
            GameAccess.Kill(Avatar(survivor.Id));
        }

        _nextBroadcast = 0f;
    }

    private static bool InPlay(DbtSurvivor survivor) => survivor.Status is not (DbtStatus.Dead or DbtStatus.Escaped);

    private bool Standing(DbtSurvivor survivor) =>
        survivor.Status is DbtStatus.Healthy or DbtStatus.Injured && survivor.DiveStart < 0f && survivor.Locker < 0 && Position(survivor.Id) != null;

    private Vector3? Position(int id)
    {
        if (_bots.TryGetValue(id, out DbtBot bot))
        {
            return bot.Position;
        }

        PlayerNetworkController avatar = Avatar(id);
        return avatar ? avatar.transform.position : null;
    }

    private Vector3 Forward(int id)
    {
        if (_bots.TryGetValue(id, out DbtBot bot))
        {
            return bot.Forward;
        }

        PlayerNetworkController avatar = Avatar(id);
        return avatar ? avatar.transform.forward : Vector3.forward;
    }

    private PlayerNetworkController Avatar(int id) => _avatars.TryGetValue(id, out PlayerNetworkController avatar) && avatar ? avatar : null;

    private void Feed(string line)
    {
        _feed.Add(line);
        if (_feed.Count > 6)
        {
            _feed.RemoveAt(0);
        }

        _nextBroadcast = 0f;
    }

    private void Broadcast()
    {
        float now = Time.time;
        _nextBroadcast = now + 0.2f;
        var state = new DbtSnapshot
        {
            Sequence = ++_sequence,
            Round = _round,
            Phase = (byte)_phase,
            Timer = _phase switch
            {
                DbtPhase.Playing => Mathf.Max(0f, _collapseLeft),
                DbtPhase.Countdown or DbtPhase.Ended => Mathf.Max(0f, _phaseEnds - now),
                _ => 0f
            },
            Needed = _settings.Generators,
            MinPlayers = Math.Max(2, _settings.MinPlayers),
            Killer = _killer,
            KillerSlow = Mathf.Max(0f, _killerSlowUntil - now),
            KillerStun = Mathf.Max(0f, _killerStunUntil - now),
            KillerBreak = _breaking >= 0 ? Mathf.Max(0f, _breakUntil - now) : 0f,
            KillerKick = _kicking >= 0 ? Mathf.Max(0f, _kickUntil - now) : 0f,
            KillerTravel = _travelTarget >= 0 ? Mathf.Max(0.01f, _travelUntil - now) : 0f,
            KillerPower = Mathf.Max(0f, _nextTravel - now),
            TravelTarget = _travelTarget,
            TimerRate = _phase == DbtPhase.Playing ? (_collapseLeft >= 0f ? _collapseRate : 0f) : 1f,
            Collapse = _phase == DbtPhase.Playing && _collapseLeft >= 0f,
            CollapseSeconds = Mathf.Max(10f, _settings.CollapseSeconds),
            Hatch = _hatch,
            KillerCooldown = Mathf.Max(0f, _nextAttack - now),
            Powered = _powered,
            Winner = _winner,
            Generators = _generators,
            Hooks = _hooks,
            Gates = _gates,
            Pallets = _pallets,
            Lockers = _lockers,
            Feed = _feed.ToList(),
            Events = _events.ToList()
        };

        foreach ((int id, string name) in _names)
        {
            if (id == _killer)
            {
                state.Players.Add(Located(new DbtPlayerState { Id = id, Name = name, Killer = true, Carrier = _carrying }));
            }
            else if (!_survivors.ContainsKey(id))
            {
                state.Players.Add(Located(new DbtPlayerState { Id = id, Name = name, Status = (byte)(_phase == DbtPhase.Playing ? DbtStatus.Dead : DbtStatus.Healthy) }));
            }
        }

        foreach (DbtSurvivor survivor in _survivors.Values)
        {
            state.Players.Add(Located(new DbtPlayerState
            {
                Id = survivor.Id,
                Name = survivor.Name,
                Status = (byte)survivor.Status,
                Hooks = survivor.Hooks,
                Timer = survivor.Status switch
                {
                    DbtStatus.Downed => survivor.Timer / Mathf.Max(1f, _settings.BleedSeconds),
                    DbtStatus.Hooked => survivor.Timer / Mathf.Max(1f, _settings.HookSeconds),
                    DbtStatus.Carried => survivor.WiggleProgress,
                    _ => 0f
                },
                Recovery = survivor.Recovery,
                Carrier = survivor.Carrier,
                Hook = survivor.Hook,
                Task = (byte)survivor.Task,
                TaskProgress = survivor.TaskProgress,
                Boost = Mathf.Max(0f, survivor.BoostUntil - now),
                Stage = survivor.Stage,
                Attempts = survivor.Attempts,
                Dive = survivor.DiveStart >= 0f ? Mathf.Clamp(now - survivor.DiveStart, 0.001f, DiveSeconds) : 0f,
                Locker = survivor.Locker,
                LockerPhase = survivor.LockerPhase,
                LockerLeft = survivor.Locker >= 0 ? Mathf.Max(0f, survivor.LockerUntil - now) : 0f,
                LockerSpan = survivor.Locker >= 0 ? Mathf.Max(0.01f, survivor.LockerUntil - survivor.LockerStart) : 0f
            }));
        }

        DbtChannel.ToAll(_manager, DbtMessage.Snapshot(state));
    }

    private DbtPlayerState Located(DbtPlayerState state)
    {
        if (_bots.TryGetValue(state.Id, out DbtBot bot))
        {
            state.Bot = true;
            state.X = bot.Position.x;
            state.Y = bot.Position.y;
            state.Z = bot.Position.z;
            state.Yaw = bot.Yaw;
        }

        return state;
    }
}
