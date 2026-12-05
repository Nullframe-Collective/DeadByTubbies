using UnityEngine;
using Object = UnityEngine.Object;

namespace DeadByTubbies;

internal sealed class DbtEffects
{
    private readonly List<(Vector3 Position, float Until, string Kind)> _noises = new();
    private readonly List<(Light Light, float Born)> _flashes = new();
    private readonly List<(string Clip, Vector3 Position, float At)> _delayed = new();
    private readonly List<(Transform Holder, float Ground, float Born)> _claims = new();
    private const float ClaimRise = 0.45f;
    private const float ClaimHold = 2.2f;
    private const float ClaimSink = 0.9f;
    private const float ClaimDepth = 2.8f;
    private int _lastEvent = int.MaxValue;
    private int _round = -1;

    internal IReadOnlyList<(Vector3 Position, float Until, string Kind)> Noises => _noises;

    internal void Update(DbtView view)
    {
        DbtSnapshot state = view.State;
        if (state.Round != _round)
        {
            _round = state.Round;
            _lastEvent = state.Events.Count > 0 ? state.Events.Max(item => item.Id) : 0;
        }

        if (_lastEvent == int.MaxValue)
        {
            _lastEvent = state.Events.Count > 0 ? state.Events.Max(item => item.Id) : 0;
        }

        foreach (DbtEventState item in state.Events.Where(item => item.Id > _lastEvent).OrderBy(item => item.Id))
        {
            _lastEvent = item.Id;
            Play(view, item);
        }

        for (int index = _delayed.Count - 1; index >= 0; index--)
        {
            if (Time.time >= _delayed[index].At)
            {
                DbtAudio.Play3D(_delayed[index].Clip, _delayed[index].Position, 0.8f, 18f);
                _delayed.RemoveAt(index);
            }
        }

        _noises.RemoveAll(noise => Time.time >= noise.Until);
        Claims();
        for (int index = _flashes.Count - 1; index >= 0; index--)
        {
            var flash = _flashes[index];
            float age = Time.time - flash.Born;
            if (!flash.Light || age > 0.9f)
            {
                if (flash.Light)
                {
                    Object.Destroy(flash.Light.gameObject);
                }

                _flashes.RemoveAt(index);
                continue;
            }

            flash.Light.intensity = 9f * (1f - age / 0.9f);
        }
    }

    private void Play(DbtView view, DbtEventState item)
    {
        Vector3 at = item.Position;
        switch (item.Kind)
        {
            case "explode":
                DbtAudio.Play3D("gen_explode", at + Vector3.up, 1f, 45f);
                DbtAudio.Play3D("gen_sparks", at + Vector3.up, 0.8f, 25f);
                Flash(at + Vector3.up * 1.3f, new Color(1f, 0.65f, 0.2f));
                Notify(view, at, item.Kind);
                break;
            case "noise":
                Notify(view, at, item.Kind);
                break;
            case "travel":
                if (view.IsKiller)
                {
                    DbtAudio.Play2D("killer_ability_teleport", 0.55f);
                }
                else
                {
                    DbtAudio.Play3D("killer_ability_teleport", at + Vector3.up, 1f, 40f);
                }

                break;
            case "travel_out":
                if (!view.IsKiller)
                {
                    DbtAudio.Play3D("killer_ability_teleport", at + Vector3.up, 0.7f, 20f);
                }

                break;
            case "travel_in":
                DbtAudio.Play3D("killer_ability_teleport", at + Vector3.up, 0.9f, 30f);
                Flash(at + Vector3.up * 1.2f, new Color(0.55f, 0.1f, 0.9f));
                break;
            case "hit":
                DbtAudio.Play3D("killer_swing", at, 0.8f, 20f);
                DbtAudio.Play3D("killer_hit", at, 1f, 30f);
                _delayed.Add(("killer_wipe", at, Time.time + 0.7f));
                DbtAudio.Play3D("survivor_hit", at, 1f, 40f);
                break;
            case "down":
                DbtAudio.Play3D("killer_swing", at, 0.8f, 20f);
                DbtAudio.Play3D("killer_hit", at, 1f, 30f);
                _delayed.Add(("killer_wipe", at, Time.time + 0.7f));
                DbtAudio.Play3D("survivor_downed", at, 1f, 40f);
                break;
            case "miss":
                DbtAudio.Play3D("killer_swing", at, 0.8f, 20f);
                DbtAudio.Play3D("killer_miss", at, 0.9f, 20f);
                break;
            case "pickup":
                DbtAudio.Play3D("killer_pickup", at, 1f, 25f);
                break;
            case "drop":
                DbtAudio.Play3D("killer_drop", at, 1f, 25f);
                break;
            case "hook":
                DbtAudio.Play3D("killer_hook_impale", at, 1f, 35f);
                DbtAudio.Play2D("survivor_hook_scream", 0.7f);
                DbtAudio.Play2D("aura_reveal", 0.85f);
                break;
            case "struggle":
                DbtAudio.Play3D("entity_spikes", at + Vector3.up * 2f, 1f, 40f);
                DbtAudio.Play2D("survivor_hook_scream", 0.6f);
                break;
            case "attempt":
                DbtAudio.Play3D("survivor_unhook_attempt", at, 1f, 30f);
                break;
            case "unhook":
                DbtAudio.Play3D("survivor_unhooked", at, 1f, 30f);
                Notify(view, at, item.Kind);
                break;
            case "hook_break":
                DbtAudio.Play3D("hook_break", at + Vector3.up * 2.3f, 1f, 40f);
                break;
            case "locker_enter":
                DbtAudio.Play3D("locker_enter", at + Vector3.up, 0.7f, 12f);
                break;
            case "locker_exit":
                DbtAudio.Play3D("locker_exit", at + Vector3.up, 0.7f, 12f);
                break;
            case "locker_rush":
                DbtAudio.Play3D("locker_rush", at + Vector3.up, 1f, 40f);
                Notify(view, at, item.Kind);
                break;
            case "locker_search":
                DbtAudio.Play3D("locker_search", at + Vector3.up, 1f, 25f);
                break;
            case "locker_grab":
                DbtAudio.Play3D("locker_grab", at + Vector3.up, 1f, 30f);
                break;
            case "sacrifice":
                DbtAudio.Play3D("entity_sacrifice", at, 1f, 60f);
                DbtAudio.Play2D("survivor_sacrifice", 0.8f);
                break;
            case "entity_claim":
                Claim(at);
                DbtAudio.Play3D("entity_spikes", at + Vector3.up, 1f, 60f);
                DbtAudio.Play3D("survivor_sacrifice", at + Vector3.up, 1f, 40f);
                _delayed.Add(("entity_sacrifice", at + Vector3.up, Time.time + 0.4f));
                Flash(at + Vector3.up, new Color(1f, 0.15f, 0.08f));
                break;
            case "bleedout":
                DbtAudio.Play3D("survivor_bleedout", at, 1f, 40f);
                break;
            case "stun":
                DbtAudio.Play3D("killer_stun", at, 1f, 30f);
                break;
            case "pallet_drop":
                DbtAudio.Play3D("pallet_drop", at, 1f, 45f);
                break;
            case "pallet_kick":
                DbtAudio.Play3D("pallet_kick", at, 1f, 35f);
                break;
            case "pallet_break":
                DbtAudio.Play3D("pallet_break", at, 1f, 45f);
                break;
            case "gen_kick":
                DbtAudio.Play3D("gen_kick", at + Vector3.up * 0.5f, 1f, 35f);
                DbtAudio.Play3D("gen_sparks", at + Vector3.up, 0.6f, 20f);
                break;
            case "hatch_open":
                DbtAudio.Play3D("hatch_open", at + Vector3.up * 0.3f, 1f, 40f);
                break;
            case "hatch_close":
                DbtAudio.Play3D(DbtAudio.Clip("hatch_close") ? "hatch_close" : "pallet_kick", at, 1f, 40f);
                break;
            case "hatch_escape":
                DbtAudio.Play3D("hatch_jump", at, 1f, 25f);
                DbtAudio.Play3D("survivor_escape", at, 1f, 30f);
                break;
            case "collapse":
                DbtAudio.Play2D("gate_power_on", 0.7f);
                break;
            case "gen_done":
                DbtAudio.Play3D("gen_complete", at, 1f, 80f);
                DbtAudio.Play2D("gen_done_alert", 0.9f);
                Notify(view, at, item.Kind);
                view.Auras.GeneratorDone(view.Props, Closest(view.State.Generators, at), view.IsKiller);
                break;
            case "powered":
                DbtAudio.Play2D("all_gens_done", 1f);
                DbtAudio.Play2D("gate_power_on", 0.8f);
                view.Auras.Powered(view.Props, view.State.Gates.Count, view.IsKiller);
                break;
            case "gate_open":
                DbtAudio.Play2D("gate_opened", 0.9f);
                break;
            case "escape":
                DbtAudio.Play2D("survivor_escape", 0.7f);
                break;
        }
    }

    private static int Closest(List<DbtObjectState> items, Vector3 at)
    {
        int best = -1;
        float closest = 3f;
        for (int index = 0; index < items.Count; index++)
        {
            float distance = Vector3.Distance(items[index].Position, at);
            if (distance < closest)
            {
                closest = distance;
                best = index;
            }
        }

        return best;
    }

    private void Notify(DbtView view, Vector3 at, string kind)
    {
        if (!view.IsKiller)
        {
            return;
        }

        _noises.Add((at, Time.time + 4.5f, kind));
        DbtAudio.Play2D("noise_notify", 0.9f);
    }

    private void Claim(Vector3 at)
    {
        var holder = new GameObject("DeadByTubbiesEntityClaim").transform;
        holder.position = at - Vector3.up * ClaimDepth;
        holder.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
        if (!DbtModels.Spawn("hook_entity", holder))
        {
            Object.Destroy(holder.gameObject);
            return;
        }

        _claims.Add((holder, at.y, Time.time));
    }

    private void Claims()
    {
        for (int index = _claims.Count - 1; index >= 0; index--)
        {
            var claim = _claims[index];
            float age = Time.time - claim.Born;
            if (!claim.Holder || age > ClaimRise + ClaimHold + ClaimSink)
            {
                if (claim.Holder)
                {
                    Object.Destroy(claim.Holder.gameObject);
                }

                _claims.RemoveAt(index);
                continue;
            }

            float rise = age < ClaimRise ? 1f - Mathf.Pow(1f - age / ClaimRise, 3f) : age < ClaimRise + ClaimHold ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (age - ClaimRise - ClaimHold) / ClaimSink);
            Vector3 position = claim.Holder.position;
            claim.Holder.position = new Vector3(position.x, claim.Ground - ClaimDepth * (1f - rise), position.z);
            claim.Holder.Rotate(0f, Time.deltaTime * (age < ClaimRise ? 90f : 12f), 0f);
        }
    }

    private void Flash(Vector3 at, Color color)
    {
        var holder = new GameObject("DeadByTubbiesFlash");
        holder.transform.position = at;
        Light light = holder.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.range = 9f;
        light.intensity = 9f;
        light.shadows = LightShadows.None;
        _flashes.Add((light, Time.time));
    }

    internal void Clear()
    {
        foreach (var flash in _flashes.Where(flash => flash.Light))
        {
            Object.Destroy(flash.Light.gameObject);
        }

        _flashes.Clear();
        _noises.Clear();
        _delayed.Clear();
        foreach (var claim in _claims.Where(claim => claim.Holder))
        {
            Object.Destroy(claim.Holder.gameObject);
        }

        _claims.Clear();
    }
}
