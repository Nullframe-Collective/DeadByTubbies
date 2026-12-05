using Il2Cpp;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DeadByTubbies;

internal sealed class DbtSoundscape
{
    private sealed class Channel
    {
        internal Transform Holder;
        internal AudioSource Source;
        internal float Target;
        internal float Fade;
        internal string Clip;
    }

    private sealed class Walker
    {
        internal Vector3 Last;
        internal float Speed;
        internal float NextStep;
        internal float NextVoice;
    }

    private const float ChaseRange = 18f;
    private const float ChaseCone = 0.64f;
    private const float ChaseHold = 4f;
    private readonly Dictionary<string, Channel> _channels = new(StringComparer.Ordinal);
    private readonly Dictionary<int, Walker> _walkers = new();
    private readonly System.Random _random = new();
    private GameObject _root;
    private DbtPhase _phase = DbtPhase.Waiting;
    private float _chaseUntil;
    private float _nextStinger;
    private readonly List<AudioSource> _muted = new();
    private float _nextRoomCheck;

    internal void Update(DbtView view)
    {
        DbtSnapshot state = view.State;
        MuteRoom();
        Stingers(view, state);
        foreach (Channel channel in _channels.Values)
        {
            channel.Target = 0f;
        }

        if (view.Phase == DbtPhase.Playing)
        {
            Ambience(view);
            Terror(view, state);
            Objects(view, state);
            People(view, state);
        }

        Mix();
    }

    private void MuteRoom()
    {
        if (Time.time < _nextRoomCheck)
        {
            return;
        }

        _nextRoomCheck = Time.time + 1f;
        GameObject room = GameObject.Find("__Room");
        if (!room)
        {
            return;
        }

        foreach (AudioSource source in room.GetComponents<AudioSource>())
        {
            if (source && !source.mute)
            {
                source.mute = true;
                _muted.Add(source);
            }
        }
    }

    internal void Clear()
    {
        foreach (AudioSource source in _muted.Where(source => source))
        {
            source.mute = false;
        }

        _muted.Clear();
        _nextRoomCheck = 0f;
        foreach (Channel channel in _channels.Values.Where(channel => channel.Holder))
        {
            Object.Destroy(channel.Holder.gameObject);
        }

        if (_root)
        {
            Object.Destroy(_root);
        }

        _root = null;
        _channels.Clear();
        _walkers.Clear();
        _phase = DbtPhase.Waiting;
        _chaseUntil = 0f;
    }

    private void Stingers(DbtView view, DbtSnapshot state)
    {
        DbtPhase phase = view.Phase;
        if (phase == _phase)
        {
            return;
        }

        if (phase == DbtPhase.Playing && _phase == DbtPhase.Countdown)
        {
            DbtAudio.Play2D("round_start", 0.9f);
            _nextStinger = Time.time + Range(25f, 45f);
        }
        else if (phase == DbtPhase.Ended && _phase == DbtPhase.Playing)
        {
            DbtAudio.Play2D(state.Winner == 2 ? "round_end_survivors" : "round_end_killer", 0.9f);
        }

        _phase = phase;
    }

    private void Ambience(DbtView view)
    {
        Want("ambience", "ambience_map", null, 0f, 0.32f, 0.6f);
        Want("collapse", "endgame_collapse_loop", null, 0f, view.State.Collapse && view.Phase == DbtPhase.Playing ? 0.55f : 0f, 1f);
        if (Time.time < _nextStinger)
        {
            return;
        }

        _nextStinger = Time.time + Range(30f, 60f);
        Transform me = Self(view);
        if (!me)
        {
            return;
        }

        float angle = Range(0f, Mathf.PI * 2f);
        Vector3 at = me.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * Range(14f, 26f) + Vector3.up * Range(1f, 5f);
        DbtAudio.Play3D(_random.NextDouble() < 0.3 ? "ambience_crows" : "ambience_random_stingers", at, 0.55f, 45f);
    }

    private void Terror(DbtView view, DbtSnapshot state)
    {
        Transform me = Self(view);
        if (!me || view.Spectating)
        {
            return;
        }

        bool chased = false;
        if (view.IsKiller)
        {
            Vector3 forward = Forward(view, state.Killer);
            foreach (DbtPlayerState player in state.Players.Where(player => !player.Killer && (DbtStatus)player.Status is DbtStatus.Healthy or DbtStatus.Injured))
            {
                Transform body = view.Body(player.Id);
                chased |= body && Facing(me.position, forward, body.position);
            }
        }
        else
        {
            Transform body = view.Body(state.Killer);
            if (body)
            {
                float distance = Vector3.Distance(me.position, body.position);
                float closeness = Mathf.Clamp01(1f - distance / DbtView.TerrorRadius);
                bool standing = view.MyStatus is DbtStatus.Healthy or DbtStatus.Injured;
                chased = standing && Facing(body.position, Forward(view, state.Killer), me.position);
                Want("terror_far", "terror_layer_far", null, 0f, distance < DbtView.TerrorRadius ? 0.25f + closeness * 0.25f : 0f, 0.4f);
                Want("terror_close", "terror_layer_close", null, 0f, distance < 14f ? Mathf.Clamp01((14f - distance) / 8f) * 0.55f : 0f, 0.5f);
                Want("killer_breath", "killer_breath", body, 14f, 0.7f, 1f);
            }
        }

        if (chased)
        {
            _chaseUntil = Time.time + ChaseHold;
        }

        if (Time.time < _chaseUntil)
        {
            Want("chase", "chase_music", null, 0f, 0.6f, 0.8f);
            Duck("terror_far", 0.25f);
            Duck("terror_close", 0.25f);
        }
    }

    private void Objects(DbtView view, DbtSnapshot state)
    {
        List<Vector3> workers = state.Players.Where(player => !player.Killer && (DbtTask)player.Task == DbtTask.Generator)
            .Select(player => view.Body(player.Id)).Where(body => body).Select(body => body.position).ToList();
        for (int index = 0; index < state.Generators.Count; index++)
        {
            DbtObjectState generator = state.Generators[index];
            Vector3 at = generator.Position + Vector3.up * 0.7f;
            bool done = generator.Progress >= 1f;
            bool repaired = !done && workers.Any(position => Vector3.Distance(position, generator.Position) <= 2.8f);
            Want("gen_run_" + index, done ? "gen_running_loop" : "gen_idle", Spot("gen_" + index, at), done ? 26f : 10f, done ? 0.7f : 0.35f, 1f);
            Want("gen_fix_" + index, "gen_repair_loop", Spot("gen_" + index, at), 16f, repaired ? 0.8f : 0f, 2f);
            Want("gen_reg_" + index, "gen_regress_loop", Spot("gen_" + index, at), 16f, generator.Regress ? 0.7f : 0f, 1.5f);
        }

        for (int index = 0; index < state.Hooks.Count; index++)
        {
            DbtObjectState hook = state.Hooks[index];
            Want("hook_" + index, "hook_idle", Spot("hook_" + index, hook.Position + Vector3.up * 2.4f), 12f, hook.Occupant >= 0 ? 0.6f : 0f, 1f);
        }

        for (int index = 0; index < state.Gates.Count; index++)
        {
            DbtObjectState gate = state.Gates[index];
            bool opening = state.Powered && gate.Progress > 0f && gate.Progress < 1f;
            Want("gate_" + index, "gate_open_loop", Spot("gate_" + index, gate.Position + Vector3.up * 1.4f), 30f, opening ? 0.85f : 0f, 2f);
        }

        bool hatchOpen = state.Hatch is { Progress: < 0.5f };
        if (hatchOpen || _channels.ContainsKey("hatch"))
        {
            Transform spot = state.Hatch != null ? Spot("hatch", state.Hatch.Position + Vector3.up * 0.3f) : null;
            Want("hatch", "hatch_loop", spot, 24f, hatchOpen ? 0.9f : 0f, hatchOpen ? 1.5f : 3f);
        }
    }

    private void People(DbtView view, DbtSnapshot state)
    {
        var seen = new HashSet<int>();
        foreach (DbtPlayerState player in state.Players)
        {
            var status = (DbtStatus)player.Status;
            Transform body = view.Body(player.Id);
            if (!body || !player.Killer && status is DbtStatus.Dead or DbtStatus.Escaped)
            {
                continue;
            }

            seen.Add(player.Id);
            if (!_walkers.TryGetValue(player.Id, out Walker walker))
            {
                walker = new Walker { Last = body.position, NextVoice = Time.time + Range(2f, 5f) };
                _walkers[player.Id] = walker;
            }

            Vector3 delta = body.position - walker.Last;
            delta.y = 0f;
            walker.Last = body.position;
            walker.Speed = Mathf.Lerp(walker.Speed, delta.magnitude / Mathf.Max(Time.deltaTime, 0.001f), 0.2f);
            bool local = player.Id == view.LocalId;
            Vector3 feet = body.position;

            if (player.Killer)
            {
                if (!local && walker.Speed > 1f && Time.time >= walker.NextStep)
                {
                    walker.NextStep = Time.time + Mathf.Lerp(0.62f, 0.42f, Mathf.InverseLerp(2f, 6f, walker.Speed));
                    DbtAudio.Play3D("killer_footstep", feet, 0.8f, 26f);
                }

                continue;
            }

            Want("heal_" + player.Id, "survivor_heal_loop", body, 12f, (DbtTask)player.Task is DbtTask.Heal or DbtTask.Revive ? 0.6f : 0f, 2f);

            if (!local && status is DbtStatus.Healthy or DbtStatus.Injured && walker.Speed > 6.2f && Time.time >= walker.NextStep)
            {
                walker.NextStep = Time.time + 0.32f;
                DbtAudio.Play3D("survivor_footstep_run", feet, 0.6f, 20f);
            }

            if (status == DbtStatus.Downed && walker.Speed > 0.4f && Time.time >= walker.NextStep)
            {
                walker.NextStep = Time.time + 2.1f;
                DbtAudio.Play3D("survivor_crawl", feet, 0.55f, 12f);
            }

            if (Time.time < walker.NextVoice)
            {
                continue;
            }

            Vector3 mouth = feet + Vector3.up * (status == DbtStatus.Downed ? 0.4f : 1.5f);
            switch (status)
            {
                case DbtStatus.Injured:
                    walker.NextVoice = Time.time + Range(27f, 33f);
                    DbtAudio.Play3D("survivor_injured_groan", mouth, 0.7f, 18f);
                    break;
                case DbtStatus.Downed:
                    walker.NextVoice = Time.time + Range(3.5f, 6.5f);
                    DbtAudio.Play3D("survivor_dying_groan", mouth, 0.75f, 18f);
                    break;
                case DbtStatus.Carried:
                    walker.NextVoice = Time.time + Range(1.1f, 1.7f);
                    DbtAudio.Play3D("survivor_wiggle", mouth, 0.8f, 20f);
                    break;
                case DbtStatus.Hooked when player.Stage >= 2:
                    walker.NextVoice = Time.time + Range(3.2f, 4.5f);
                    DbtAudio.Play3D("survivor_hook_struggle", mouth, 0.85f, 30f);
                    break;
                default:
                    walker.NextVoice = Time.time + Range(2f, 4f);
                    break;
            }
        }

        foreach (int id in _walkers.Keys.Where(id => !seen.Contains(id)).ToList())
        {
            _walkers.Remove(id);
        }
    }

    private void Want(string key, string clip, Transform parent, float range, float volume, float fade)
    {
        if (!_channels.TryGetValue(key, out Channel channel) || !channel.Source || channel.Clip != clip)
        {
            if (volume <= 0f)
            {
                return;
            }

            if (channel?.Holder)
            {
                Object.Destroy(channel.Holder.gameObject);
            }

            Root();
            AudioSource source = DbtAudio.Loop(clip, parent ? parent : _root.transform, range);
            if (!source)
            {
                return;
            }

            source.time = Range(0f, Mathf.Max(0f, source.clip.length - 0.1f));
            channel = new Channel { Holder = source.transform, Source = source, Clip = clip };
            _channels[key] = channel;
        }

        channel.Target = volume;
        channel.Fade = fade;
    }

    private void Duck(string key, float factor)
    {
        if (_channels.TryGetValue(key, out Channel channel))
        {
            channel.Target *= factor;
        }
    }

    private void Mix()
    {
        foreach (string key in _channels.Keys.ToList())
        {
            Channel channel = _channels[key];
            if (!channel.Source)
            {
                _channels.Remove(key);
                continue;
            }

            channel.Source.volume = Mathf.MoveTowards(channel.Source.volume, channel.Target, Time.deltaTime * Mathf.Max(0.1f, channel.Fade));
            if (channel.Target <= 0f && channel.Source.volume <= 0.001f)
            {
                Object.Destroy(channel.Holder.gameObject);
                _channels.Remove(key);
            }
        }
    }

    private Transform Spot(string name, Vector3 position)
    {
        Root();
        Transform spot = _root.transform.Find(name);
        if (!spot)
        {
            spot = new GameObject(name).transform;
            spot.SetParent(_root.transform, false);
        }

        spot.position = position;
        return spot;
    }

    private void Root()
    {
        if (!_root)
        {
            _root = new GameObject("DeadByTubbiesSoundscape");
        }
    }

    private static Transform Self(DbtView view)
    {
        Camera camera = view.Camera;
        PlayerNetworkController avatar = GameAccess.LocalAvatar();
        return avatar ? avatar.transform : camera ? camera.transform : null;
    }

    private static Vector3 Forward(DbtView view, int id)
    {
        Transform body = view.Body(id);
        Vector3 forward = body ? body.forward : Vector3.forward;
        if (id == view.LocalId && view.Camera is { } camera && camera)
        {
            forward = camera.transform.forward;
        }

        forward.y = 0f;
        return forward.sqrMagnitude > 0.001f ? forward.normalized : Vector3.forward;
    }

    private static bool Facing(Vector3 from, Vector3 forward, Vector3 target)
    {
        Vector3 offset = target - from;
        offset.y = 0f;
        return offset.magnitude < ChaseRange && offset.magnitude > 0.1f && Vector3.Dot(forward, offset.normalized) > ChaseCone;
    }

    private float Range(float min, float max) => min + (float)_random.NextDouble() * (max - min);
}
