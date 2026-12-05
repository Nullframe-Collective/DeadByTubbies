using Il2Cpp;
using UnityEngine;

namespace DeadByTubbies;

internal sealed class DbtHud
{
    private readonly DbtView _view;
    private Font _font;
    private Texture2D _panel;
    private float _travelEnd;
    private float _veilUntil;
    private Texture2D _fill;
    private Texture2D _empty;
    private GUIStyle _title;
    private GUIStyle _text;
    private GUIStyle _small;
    private GUIStyle _smallRight;
    private GUIStyle _prompt;
    private GUIStyle _marker;
    private float _scale = 1f;
    private Texture2D _ring;
    private Texture2D _zone;
    private Texture2D _burst;
    private string _zoneKey;

    internal DbtHud(DbtView view)
    {
        _view = view;
    }

    internal void Draw()
    {
        Styles();
        DbtSnapshot state = _view.State;
        switch (_view.Phase)
        {
            case DbtPhase.Waiting:
                Banner("DEAD BY TUBBIES", "WAITING FOR PLAYERS " + state.Players.Count + "/" + Math.Max(2, state.MinPlayers));
                break;
            case DbtPhase.Countdown:
                Banner("DEAD BY TUBBIES", "THE TRIAL BEGINS IN " + Mathf.CeilToInt(_view.Clock));
                break;
            case DbtPhase.Playing:
                Playing(state);
                break;
            case DbtPhase.Ended:
                Ended(state);
                break;
        }

        Feed(state);
    }

    private void Playing(DbtSnapshot state)
    {
        if (state.Collapse)
        {
            float left = Mathf.Clamp01(_view.Clock / Mathf.Max(1f, state.CollapseSeconds));
            Label(new Rect(0f, S(12), Screen.width, S(30)), "ENDGAME COLLAPSE", _small, new Color(1f, 0.3f, 0.25f), TextAnchor.MiddleCenter);
            Bar(S(44), left, state.TimerRate < 1f ? new Color(0.55f, 0.18f, 0.16f) : new Color(0.85f, 0.1f, 0.08f));
        }

        if (_view.IsKiller)
        {
            TravelVeil(state);
        }

        Markers(state);
        Roster(state);
        int done = state.Generators.Count(generator => generator.Progress >= 1f);
        string objective = state.Gates.Any(gate => gate.Progress >= 1f) ? "AN EXIT GATE IS OPEN"
            : state.Powered ? "EXIT GATES POWERED"
            : "GENERATORS " + done + "/" + state.Needed;
        if (_view.IsKiller)
        {
            Label(new Rect(S(24), S(20), S(600), S(36)), "YOU ARE THE KILLER", _text, new Color(1f, 0.25f, 0.2f), TextAnchor.MiddleLeft);
            Label(new Rect(S(24), S(56), S(600), S(28)), objective, _small, Color.white);
            KillerPrompt(state);
            return;
        }

        Label(new Rect(S(24), S(20), S(600), S(36)), _view.Spectating ? "SPECTATING" : "SURVIVE", _text, new Color(0.85f, 0.9f, 1f), TextAnchor.MiddleLeft);
        Label(new Rect(S(24), S(56), S(600), S(28)), objective, _small, Color.white);
        if (_view.Spectating)
        {
            string watching = _view.WatchingName;
            Label(new Rect(0f, Screen.height - S(110), Screen.width, S(40)),
                (_view.MyStatus == DbtStatus.Escaped ? "YOU ESCAPED" : "YOU DIED") + (watching != null ? "  -  WATCHING " + watching.ToUpperInvariant() : ""), _prompt, Color.white);
            Label(new Rect(0f, Screen.height - S(70), Screen.width, S(30)), "[LMB] NEXT PLAYER", _small, new Color(0.8f, 0.8f, 0.8f), TextAnchor.MiddleCenter);
            return;
        }

        if (_view.Diving)
        {
            return;
        }

        SurvivorPrompt(state);
        SkillCheck();
    }

    private void KillerPrompt(DbtSnapshot state)
    {
        PlayerNetworkController me = GameAccess.LocalAvatar();
        if (!me)
        {
            return;
        }

        Vector3 position = me.transform.position;
        string prompt;
        if (state.KillerStun > 0f)
        {
            prompt = "STUNNED";
        }
        else if (state.KillerBreak > 0f)
        {
            prompt = "BREAKING THE PALLET";
        }
        else if (state.KillerKick > 0f)
        {
            prompt = "DAMAGING THE GENERATOR";
        }
        else if (state.KillerTravel > 0f)
        {
            prompt = "TELEPORTING";
        }
        else if (_view.TravelAiming)
        {
            prompt = _view.TravelAim >= 0 ? "RELEASE [RMB] TO TELEPORT" : "AIM AT A GENERATOR";
        }
        else if (state.Players.Any(player => !player.Killer && player.Carrier == _view.LocalId && (DbtStatus)player.Status == DbtStatus.Carried))
        {
            bool hook = state.Hooks.Any(item => item.Occupant < 0 && item.Progress < 0.5f && Vector3.Distance(item.Position, position) <= DbtHost.UseRange + 0.6f);
            prompt = hook ? "[E] HOOK" : "[E] DROP";
        }
        else if (Near(state, position, DbtStatus.Downed) != null)
        {
            prompt = "[E] PICK UP";
        }
        else if (state.Hatch is { Progress: < 0.5f } hatch && Vector3.Distance(hatch.Position, position) <= DbtHost.UseRange)
        {
            prompt = "[E] CLOSE THE HATCH";
        }
        else if (state.Pallets.Any(item => DbtGeometry.Down(item) && DbtGeometry.Across(item, position, DbtGeometry.PalletBreakReach)))
        {
            prompt = "[E] BREAK THE PALLET";
        }
        else if (_view.LockerNear(position, DbtHost.UseRange) >= 0)
        {
            prompt = "[E] SEARCH THE LOCKER";
        }
        else if (state.Generators.Any(item => item.Progress > 0f && item.Progress < 1f && !item.Regress && Vector3.Distance(item.Position, position) <= DbtHost.UseRange) &&
                 !state.Players.Any(player => !player.Killer && (DbtTask)player.Task == DbtTask.Generator && _view.Body(player.Id) is { } body &&
                     state.Generators.Any(item => Vector3.Distance(item.Position, body.position) <= DbtHost.UseRange && Vector3.Distance(item.Position, position) <= DbtHost.UseRange)))
        {
            prompt = "[E] DAMAGE THE GENERATOR";
        }
        else
        {
            prompt = state.KillerCooldown > 0f ? "" : "[LMB] ATTACK";
        }

        Label(new Rect(0f, Screen.height - S(120), Screen.width, S(40)), prompt, _prompt, Color.white);
        bool carrying = state.Players.Any(player => !player.Killer && player.Carrier == _view.LocalId);
        string power = state.KillerTravel > 0f ? "" : state.KillerPower > 0f ? "TELEPORT  " + Mathf.CeilToInt(state.KillerPower) + "s" : carrying ? "" : "[RMB] TELEPORT TO A GENERATOR";
        Label(new Rect(Screen.width - S(520), Screen.height - S(56), S(500), S(30)), power, _small, state.KillerPower > 0f ? new Color(0.6f, 0.6f, 0.6f) : new Color(0.75f, 0.45f, 1f), TextAnchor.MiddleRight);
        if (state.KillerTravel > 0f)
        {
            Bar(Screen.height - S(76), 1f - Mathf.Clamp01(state.KillerTravel / DbtHost.TravelSeconds), new Color(0.6f, 0.3f, 1f));
        }
        else if (state.KillerKick > 0f)
        {
            Bar(Screen.height - S(76), 1f - Mathf.Clamp01(state.KillerKick / 1.8f), new Color(1f, 0.6f, 0.2f));
        }
        else if (state.KillerCooldown > 0f)
        {
            Bar(Screen.height - S(76), 1f - Mathf.Clamp01(state.KillerCooldown / 2.7f), new Color(0.8f, 0.15f, 0.1f));
        }
    }

    private void SurvivorPrompt(DbtSnapshot state)
    {
        DbtPlayerState me = _view.Me;
        if (me == null)
        {
            return;
        }

        float y = Screen.height - S(120);
        if (me.Locker >= 0)
        {
            if (me.LockerPhase == 2)
            {
                Label(new Rect(0f, y, Screen.width, S(40)), "[E] LEAVE THE LOCKER", _prompt, Color.white);
                Label(new Rect(0f, y + S(40), Screen.width, S(30)), "HOLD [SHIFT] TO RUSH", _small, new Color(0.8f, 0.8f, 0.8f), TextAnchor.MiddleCenter);
            }

            return;
        }

        switch ((DbtStatus)me.Status)
        {
            case DbtStatus.Downed:
                Label(new Rect(0f, y, Screen.width, S(40)), "YOU ARE DOWN - WAIT FOR HELP", _prompt, new Color(1f, 0.4f, 0.3f));
                Bar(y + S(44), 1f - me.Timer, new Color(0.8f, 0.15f, 0.1f));
                return;
            case DbtStatus.Carried:
                Label(new Rect(0f, y, Screen.width, S(40)), "PRESS [A] / [D] TO WIGGLE FREE", _prompt, Color.white);
                Bar(y + S(44), me.Timer, new Color(1f, 0.8f, 0.2f));
                return;
            case DbtStatus.Hooked when me.Stage >= 2:
                Label(new Rect(0f, y, Screen.width, S(40)), "STRUGGLE!  HIT THE SKILL CHECKS WITH [SPACE]", _prompt, new Color(1f, 0.35f, 0.25f));
                Bar(y + S(44), 1f - me.Timer, new Color(0.8f, 0.15f, 0.1f));
                return;
            case DbtStatus.Hooked:
                Label(new Rect(0f, y, Screen.width, S(40)),
                    me.Attempts < 3 ? "[E] ATTEMPT TO ESCAPE  (" + (3 - me.Attempts) + " LEFT)" : "NO ATTEMPTS LEFT - WAIT FOR HELP", _prompt, new Color(1f, 0.4f, 0.3f));
                Bar(y + S(44), 1f - me.Timer, new Color(0.8f, 0.15f, 0.1f));
                return;
        }

        if ((DbtTask)me.Task != DbtTask.None)
        {
            Label(new Rect(0f, y, Screen.width, S(40)), TaskName((DbtTask)me.Task), _prompt, Color.white);
            Bar(y + S(44), me.TaskProgress, new Color(1f, 0.85f, 0.3f));
            return;
        }

        string hint = Hint(state);
        if (hint != null)
        {
            Label(new Rect(0f, y, Screen.width, S(40)), "HOLD [E] " + hint, _prompt, Color.white);
        }
        else if (PalletHint(state) is { } pallet)
        {
            Label(new Rect(0f, y, Screen.width, S(40)), pallet, _prompt, Color.white);
        }
        else if (GameAccess.LocalAvatar() is { } avatar && _view.LockerNear(avatar.transform.position) >= 0)
        {
            Label(new Rect(0f, y, Screen.width, S(40)), "[E] HIDE IN THE LOCKER", _prompt, Color.white);
        }
    }

    private static string PalletHint(DbtSnapshot state)
    {
        PlayerNetworkController me = GameAccess.LocalAvatar();
        if (!me)
        {
            return null;
        }

        Vector3 position = me.transform.position;
        if (state.Pallets.Any(item => DbtGeometry.Down(item) && DbtGeometry.Across(item, position, DbtGeometry.PalletVaultReach)))
        {
            return "[SPACE] VAULT";
        }

        return state.Pallets.Any(item => DbtGeometry.Upright(item) && DbtGeometry.Across(item, position, DbtGeometry.PalletDropReach))
            ? "[SPACE] DROP THE PALLET"
            : null;
    }

    private string Hint(DbtSnapshot state)
    {
        PlayerNetworkController me = GameAccess.LocalAvatar();
        if (!me)
        {
            return null;
        }

        Vector3 position = me.transform.position;
        if (state.Hatch is { Progress: < 0.5f } hatch && Vector3.Distance(hatch.Position, position) <= DbtHost.HatchRange)
        {
            return "JUMP INTO THE HATCH";
        }

        if (state.Players.Any(player => !player.Killer && player.Id != _view.LocalId && (DbtStatus)player.Status == DbtStatus.Hooked &&
            player.Hook >= 0 && player.Hook < state.Hooks.Count && Vector3.Distance(state.Hooks[player.Hook].Position, position) <= DbtHost.UseRange))
        {
            return "UNHOOK";
        }

        if (Near(state, position, DbtStatus.Downed) != null)
        {
            return "REVIVE";
        }

        if (Near(state, position, DbtStatus.Injured) != null)
        {
            return "HEAL";
        }

        if (state.Powered && state.Gates.Any(gate => gate.Progress < 1f && Vector3.Distance(DbtGeometry.Switch(gate), position) <= DbtHost.GateRange))
        {
            return "OPEN THE GATE";
        }

        if (!state.Powered && state.Generators.Any(generator => generator.Progress < 1f && Vector3.Distance(generator.Position, position) <= DbtHost.UseRange))
        {
            return "REPAIR";
        }

        return null;
    }

    private DbtPlayerState Near(DbtSnapshot state, Vector3 position, DbtStatus status) =>
        state.Players.FirstOrDefault(player => !player.Killer && player.Id != _view.LocalId && (DbtStatus)player.Status == status &&
            _view.Body(player.Id) is { } body && Vector3.Distance(body.position, position) <= DbtHost.UseRange);

    private static string TaskName(DbtTask task) => task switch
    {
        DbtTask.Generator => "REPAIRING",
        DbtTask.Gate => "OPENING THE GATE",
        DbtTask.Unhook => "UNHOOKING",
        DbtTask.Revive => "REVIVING",
        DbtTask.Heal => "HEALING",
        _ => ""
    };

    private void SkillCheck()
    {
        DbtSkillCheck check = _view.Skill;
        if (!check.Visible && !check.ShowingResult)
        {
            return;
        }

        float size = S(170);
        var rect = new Rect(Screen.width / 2f - size / 2f, Screen.height / 2f - size / 2f, size, size);
        _ring ??= Ring(256, 0.84f, 0.92f, new Color(1f, 1f, 1f, 0.55f));
        if (check.Visible)
        {
            string key = check.ZoneStart + "|" + check.ZoneWidth + "|" + check.GreatWidth;
            if (key != _zoneKey)
            {
                _zoneKey = key;
                _zone = Zone(256, check.ZoneStart, check.ZoneWidth, check.GreatWidth);
            }

            GUI.color = Color.white;
            GUI.DrawTexture(rect, _ring);
            GUI.DrawTexture(rect, _zone);
            Matrix4x4 matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(check.Needle, rect.center);
            GUI.color = new Color(1f, 0.15f, 0.1f);
            GUI.DrawTexture(new Rect(rect.center.x - S(2), rect.y - S(4), S(4), size / 2f + S(4)), _fill);
            GUI.matrix = matrix;
            GUI.color = Color.white;
            Label(new Rect(rect.x, rect.center.y - S(20), rect.width, S(40)), "SPACE", _text, Color.white);
            return;
        }

        string verdict = check.LastResult == 2 ? "GREAT" : check.LastResult == 1 ? "GOOD" : "MISSED";
        Color color = check.LastResult == 2 ? new Color(1f, 0.9f, 0.3f) : check.LastResult == 1 ? Color.white : new Color(1f, 0.25f, 0.2f);
        Label(new Rect(rect.x - S(100), rect.center.y - S(25), rect.width + S(200), S(50)), verdict, _title, color);
    }

    private static Texture2D Ring(int size, float inner, float outer, Color color)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float half = size / 2f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = new Vector2(x + 0.5f - half, y + 0.5f - half).magnitude / half;
                float alpha = Mathf.Clamp01(Mathf.Min(distance - inner, outer - distance) * size * 0.5f);
                texture.SetPixel(x, y, new Color(color.r, color.g, color.b, color.a * alpha));
            }
        }

        texture.Apply();
        texture.hideFlags = HideFlags.HideAndDontSave;
        return texture;
    }

    private Texture2D Zone(int size, float start, float width, float great)
    {
        if (_zone)
        {
            UnityEngine.Object.Destroy(_zone);
        }

        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float half = size / 2f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 offset = new(x + 0.5f - half, y + 0.5f - half);
                float distance = offset.magnitude / half;
                float angle = Mathf.Repeat(Mathf.Atan2(offset.x, offset.y) * Mathf.Rad2Deg, 360f);
                bool inZone = angle >= start && angle <= start + width;
                bool inGreat = angle >= start && angle <= start + great;
                float thickness = inGreat ? 0.76f : 0.8f;
                float alpha = inZone ? Mathf.Clamp01(Mathf.Min(distance - thickness, 0.96f - distance) * size * 0.5f) : 0f;
                texture.SetPixel(x, y, inGreat ? new Color(1f, 0.82f, 0.1f, alpha) : new Color(0.92f, 0.92f, 0.92f, alpha * 0.85f));
            }
        }

        texture.Apply();
        texture.hideFlags = HideFlags.HideAndDontSave;
        return texture;
    }

    private void Markers(DbtSnapshot state)
    {
        Camera camera = _view.Camera;
        if (!camera)
        {
            return;
        }

        bool auras = _view.Auras.Ready;
        if (_view.IsKiller)
        {
            if (!auras && state.Players.Any(player => !player.Killer && player.Carrier == _view.LocalId))
            {
                foreach (DbtObjectState hook in state.Hooks.Where(hook => hook.Occupant < 0))
                {
                    Marker(camera, hook.Position + Vector3.up * 2.9f, "HOOK", new Color(1f, 0.3f, 0.25f));
                }
            }

            if (_view.TravelAiming)
            {
                for (int index = 0; index < state.Generators.Count; index++)
                {
                    DbtObjectState generator = state.Generators[index];
                    if (generator.Progress < 1f)
                    {
                        bool chosen = index == _view.TravelAim;
                        Marker(camera, generator.Position + Vector3.up * 2.2f, chosen ? "> TELEPORT <" : "GENERATOR", chosen ? new Color(0.8f, 0.5f, 1f) : new Color(1f, 1f, 1f, 0.7f));
                    }
                }
            }

            foreach (var noise in _view.Noises.Where(_ => !auras))
            {
                if (noise.Kind == "gen_done")
                {
                    Noise(camera, noise.Position + Vector3.up * 1.2f, noise.Until, "REPAIRED", new Color(1f, 1f, 0.9f));
                }
                else
                {
                    Noise(camera, noise.Position + Vector3.up * 1.2f, noise.Until, noise.Kind == "explode" ? "GENERATOR!" : "NOISE!", new Color(1f, 0.75f, 0.1f));
                }
            }

            return;
        }

        foreach (DbtPlayerState player in state.Players.Where(player => !auras && !player.Killer && player.Id != _view.LocalId))
        {
            if ((DbtStatus)player.Status == DbtStatus.Hooked && player.Hook >= 0 && player.Hook < state.Hooks.Count)
            {
                Marker(camera, state.Hooks[player.Hook].Position + Vector3.up * 3.1f, player.Name.ToUpperInvariant(), new Color(1f, 0.3f, 0.25f));
            }
            else if ((DbtStatus)player.Status == DbtStatus.Downed && _view.Body(player.Id) is { } body)
            {
                Marker(camera, body.position + Vector3.up * 1.2f, player.Name.ToUpperInvariant(), new Color(1f, 0.55f, 0.2f));
            }
        }
    }

    private void Noise(Camera camera, Vector3 world, float until, string text, Color tint)
    {
        Vector3 screen = camera.WorldToScreenPoint(world);
        float left = Mathf.Clamp01((until - Time.time) / 4.5f);
        float pulse = 0.6f + Mathf.Abs(Mathf.Sin(Time.time * 9f)) * 0.4f;
        Color color = new(tint.r, tint.g, tint.b, Mathf.Min(1f, left * 3f) * pulse);
        float x = screen.x;
        float y = Screen.height - screen.y;
        bool behind = screen.z <= 0f;
        if (behind)
        {
            x = Screen.width - x;
            y = Screen.height - y;
        }

        bool offscreen = behind || x < S(40) || x > Screen.width - S(40) || y < S(40) || y > Screen.height - S(40);
        x = Mathf.Clamp(x, S(60), Screen.width - S(60));
        y = Mathf.Clamp(y, S(60), Screen.height - S(60));
        float size = S(offscreen ? 46 : 64) * (1f + (1f - left) * 0.3f);
        _burst ??= Ring(128, 0.55f, 1f, Color.white);
        GUI.color = color;
        GUI.DrawTexture(new Rect(x - size / 2f, y - size / 2f, size, size), _burst);
        GUI.color = Color.white;
        Label(new Rect(x - S(120), y + size / 2f, S(240), S(30)), text, _prompt, color);
    }

    private void Marker(Camera camera, Vector3 world, string text, Color color)
    {
        Vector3 screen = camera.WorldToScreenPoint(world);
        if (screen.z <= 0f)
        {
            return;
        }

        float x = screen.x;
        float y = Screen.height - screen.y;
        Label(new Rect(x - S(80), y - S(14), S(160), S(28)), text, _marker, color);
    }

    private void Roster(DbtSnapshot state)
    {
        float y = S(100);
        foreach (DbtPlayerState player in state.Players.Where(player => !player.Killer).OrderBy(player => player.Id))
        {
            var status = (DbtStatus)player.Status;
            Color color = status switch
            {
                DbtStatus.Healthy => Color.white,
                DbtStatus.Injured => new Color(1f, 0.75f, 0.3f),
                DbtStatus.Downed or DbtStatus.Carried => new Color(1f, 0.45f, 0.25f),
                DbtStatus.Hooked => new Color(1f, 0.25f, 0.2f),
                DbtStatus.Escaped => new Color(0.4f, 1f, 0.45f),
                _ => new Color(0.45f, 0.45f, 0.45f)
            };
            GUI.color = new Color(0f, 0f, 0f, 0.5f);
            GUI.DrawTexture(new Rect(S(20), y, S(300), S(30)), _panel);
            GUI.color = Color.white;
            string hooks = status == DbtStatus.Hooked ? new string('I', Math.Min(3, player.Stage)) : "";
            Label(new Rect(S(30), y, S(200), S(30)), player.Name.ToUpperInvariant(), _small, color);
            Label(new Rect(S(30), y, S(280), S(30)), status.ToString().ToUpperInvariant() + (hooks.Length > 0 ? "  " + hooks : ""), _smallRight, color);
            y += S(34);
        }
    }

    private void Ended(DbtSnapshot state)
    {
        bool survivors = state.Winner == 2;
        int escaped = state.Players.Count(player => !player.Killer && (DbtStatus)player.Status == DbtStatus.Escaped);
        int dead = state.Players.Count(player => !player.Killer && (DbtStatus)player.Status == DbtStatus.Dead);
        Banner(survivors ? "THE SURVIVORS WIN" : "THE KILLER WINS", escaped + " ESCAPED  -  " + dead + " SACRIFICED", survivors ? new Color(0.5f, 1f, 0.5f) : new Color(1f, 0.25f, 0.2f));
        Label(new Rect(0f, Screen.height / 2f + S(60), Screen.width, S(30)), "NEXT TRIAL IN " + Mathf.CeilToInt(_view.Clock), _small, Color.white, TextAnchor.MiddleCenter);
    }

    private void Feed(DbtSnapshot state)
    {
        float y = S(20);
        foreach (string line in state.Feed.TakeLast(5))
        {
            Label(new Rect(Screen.width - S(520), y, S(500), S(28)), line.ToUpperInvariant(), _smallRight, new Color(0.9f, 0.9f, 0.9f));
            y += S(28);
        }
    }

    private void Banner(string title, string subtitle, Color? color = null)
    {
        GUI.color = new Color(0f, 0f, 0f, 0.55f);
        GUI.DrawTexture(new Rect(0f, Screen.height / 2f - S(80), Screen.width, S(130)), _panel);
        GUI.color = Color.white;
        Label(new Rect(0f, Screen.height / 2f - S(70), Screen.width, S(60)), title, _title, color ?? new Color(1f, 0.25f, 0.2f));
        Label(new Rect(0f, Screen.height / 2f - S(10), Screen.width, S(40)), subtitle, _text, Color.white);
    }

    private void TravelVeil(DbtSnapshot state)
    {
        float alpha = 0f;
        if (state.KillerTravel > 0f)
        {
            if (_travelEnd <= Time.time)
            {
                _travelEnd = Time.time + state.KillerTravel;
            }

            alpha = 1f - Mathf.Clamp01((_travelEnd - Time.time) / DbtHost.TravelSeconds);
            _veilUntil = Time.time + 0.7f;
        }
        else
        {
            _travelEnd = 0f;
            if (Time.time < _veilUntil)
            {
                alpha = (_veilUntil - Time.time) / 0.7f;
            }
        }

        if (alpha <= 0.01f)
        {
            return;
        }

        GUI.color = new Color(0.04f, 0f, 0.06f, alpha * 0.94f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _panel);
        GUI.color = Color.white;
    }

    private void Bar(float y, float value, Color color)
    {
        var back = new Rect(Screen.width / 2f - S(200), y, S(400), S(14));
        GUI.color = Color.white;
        GUI.DrawTexture(back, _empty);
        GUI.color = color;
        GUI.DrawTexture(new Rect(back.x, back.y, back.width * Mathf.Clamp01(value), back.height), _fill);
        GUI.color = Color.white;
    }

    private static void Label(Rect rect, string text, GUIStyle style, Color color, TextAnchor? anchor = null)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        TextAnchor previous = style.alignment;
        if (anchor != null)
        {
            style.alignment = anchor.Value;
        }

        GUI.color = new Color(0f, 0f, 0f, 0.85f);
        GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, style);
        GUI.color = color;
        GUI.Label(rect, text, style);
        GUI.color = Color.white;
        style.alignment = previous;
    }

    private float S(float value) => value * _scale;

    private void Styles()
    {
        float scale = Screen.height / 1080f;
        if (_title != null && Mathf.Approximately(scale, _scale))
        {
            return;
        }

        _scale = scale;
        int Size(int value) => Mathf.Max(10, Mathf.RoundToInt(value * scale));
        _font ??= GameAccess.GameFont();
        _panel ??= Solid(Color.white);
        _fill ??= Solid(Color.white);
        _empty ??= Solid(new Color(1f, 1f, 1f, 0.15f));
        _title = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = Size(44), fontStyle = FontStyle.Bold };
        _text = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = Size(26) };
        _small = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontSize = Size(20) };
        _smallRight = new GUIStyle(_small) { alignment = TextAnchor.MiddleRight };
        _prompt = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = Size(28), fontStyle = FontStyle.Bold };
        _marker = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = Size(18), fontStyle = FontStyle.Bold };
        foreach (GUIStyle style in new[] { _title, _text, _small, _smallRight, _prompt, _marker })
        {
            style.font = _font;
            style.normal.textColor = Color.white;
            style.padding = new RectOffset(0, 0, 0, 0);
            style.margin = new RectOffset(0, 0, 0, 0);
            style.wordWrap = false;
            style.clipping = TextClipping.Overflow;
        }
    }

    private static Texture2D Solid(Color color)
    {
        var texture = new Texture2D(1, 1);
        texture.SetPixel(0, 0, color);
        texture.Apply();
        texture.hideFlags = HideFlags.HideAndDontSave;
        return texture;
    }
}
