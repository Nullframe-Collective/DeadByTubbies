namespace DeadByTubbies;

internal enum DbtPhase : byte
{
    Waiting,
    Countdown,
    Playing,
    Ended
}

internal enum DbtStatus : byte
{
    Healthy,
    Injured,
    Downed,
    Carried,
    Hooked,
    Dead,
    Escaped
}

internal enum DbtTask : byte
{
    None,
    Generator,
    Gate,
    Unhook,
    Revive,
    Heal
}

internal sealed class DbtMessage
{
    public string Kind { get; set; } = "";
    public string Action { get; set; }
    public bool Live { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
    public float Yaw { get; set; }
    public byte Result { get; set; }
    public int Target { get; set; } = -1;
    public float[] Seen { get; set; }
    public DbtSnapshot State { get; set; }

    internal static DbtMessage Check(byte result) => new() { Kind = "intent", Action = "check", Result = result };

    internal static DbtMessage Wiggle(int side) => new() { Kind = "intent", Action = "wiggle", X = side };

    internal static DbtMessage Attempt() => new() { Kind = "intent", Action = "attempt" };

    internal static DbtMessage Nudge(int side) => new() { Kind = "nudge", X = side };

    internal static DbtMessage Attack(UnityEngine.Vector3 look) => new() { Kind = "intent", Action = "attack", X = look.x, Y = look.y, Z = look.z };

    internal static DbtMessage Travel(int generator) => new() { Kind = "intent", Action = "travel", X = generator };

    internal static DbtMessage Locker(bool rush) => new() { Kind = "intent", Action = "locker", Live = rush };

    internal static DbtMessage Interact() => new() { Kind = "intent", Action = "interact" };

    internal static DbtMessage Pallet() => new() { Kind = "intent", Action = "pallet" };

    internal static DbtMessage Work(bool holding) => new() { Kind = "intent", Action = "work", Live = holding };

    internal static DbtMessage Teleport(UnityEngine.Vector3 point, float yaw) => new() { Kind = "teleport", X = point.x, Y = point.y, Z = point.z, Yaw = yaw };

    internal static DbtMessage Snapshot(DbtSnapshot state) => new() { Kind = "state", State = state };
}

internal sealed class DbtSnapshot
{
    public int Sequence { get; set; }
    public int Round { get; set; }
    public byte Phase { get; set; }
    public float Timer { get; set; }
    public int Needed { get; set; }
    public int MinPlayers { get; set; }
    public int Killer { get; set; } = -1;
    public float KillerSlow { get; set; }
    public float KillerStun { get; set; }
    public float KillerCooldown { get; set; }
    public float KillerBreak { get; set; }
    public float KillerKick { get; set; }
    public float KillerTravel { get; set; }
    public float KillerPower { get; set; }
    public int TravelTarget { get; set; } = -1;
    public float TimerRate { get; set; } = 1f;
    public bool Collapse { get; set; }
    public float CollapseSeconds { get; set; }
    public DbtObjectState Hatch { get; set; }
    public bool Powered { get; set; }
    public byte Winner { get; set; }
    public List<DbtPlayerState> Players { get; set; } = new();
    public List<DbtObjectState> Generators { get; set; } = new();
    public List<DbtObjectState> Hooks { get; set; } = new();
    public List<DbtObjectState> Gates { get; set; } = new();
    public List<DbtObjectState> Pallets { get; set; } = new();
    public List<DbtObjectState> Lockers { get; set; } = new();
    public List<string> Feed { get; set; } = new();
    public List<DbtEventState> Events { get; set; } = new();
}

internal sealed class DbtEventState
{
    public int Id { get; set; }
    public string Kind { get; set; } = "";
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }

    internal UnityEngine.Vector3 Position => new(X, Y, Z);
}

internal sealed class DbtPlayerState
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public bool Killer { get; set; }
    public byte Status { get; set; }
    public int Hooks { get; set; }
    public float Timer { get; set; }
    public float Recovery { get; set; }
    public int Carrier { get; set; } = -1;
    public int Hook { get; set; } = -1;
    public byte Task { get; set; }
    public float TaskProgress { get; set; }
    public float Boost { get; set; }
    public bool Bot { get; set; }
    public int Stage { get; set; }
    public int Attempts { get; set; }
    public float Dive { get; set; }
    public int Locker { get; set; } = -1;
    public byte LockerPhase { get; set; }
    public float LockerLeft { get; set; }
    public float LockerSpan { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
    public float Yaw { get; set; }
}

internal sealed class DbtObjectState
{
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
    public float Yaw { get; set; }
    public float Progress { get; set; }
    public int Occupant { get; set; } = -1;
    public float Size { get; set; }
    public bool Regress { get; set; }

    internal UnityEngine.Vector3 Position => new(X, Y, Z);
}
