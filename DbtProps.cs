using UnityEngine;
using Object = UnityEngine.Object;

namespace DeadByTubbies;

internal sealed class DbtProps
{
    private sealed record GeneratorVisual(Renderer[] Indicators, Light Light);
    private sealed record GateVisual(Transform Leaf, Vector3 LeafRest, Vector3 Slide, bool Slides,
        Transform Lever, Quaternion LeverRest, Vector3 LeverAxis, Renderer[] Lamps, Light Light, BoxCollider Blocker);

    private sealed record PalletVisual(Transform Holder, Transform Pivot, BoxCollider Block);

    private sealed class HookVisual
    {
        internal Transform Holder;
        internal Transform Barb;
        internal Renderer[] Renderers;
        internal float FallStart = -1f;
        internal Vector3 From;
        internal Quaternion FromRotation;
        internal bool Down;
    }

    private sealed record LockerVisual(Transform Holder, Transform Door, Quaternion Rest, Vector3 Axis, Renderer[] Renderers);

    internal const float DoorAngle = 105f;

    private const float PalletLean = 56f;
    private static Shader _shader;
    private MaterialPropertyBlock _indicator;
    private GameObject _root;
    private int _round = -1;
    private readonly List<GeneratorVisual> _generators = new();
    private readonly List<GameObject> _spikes = new();
    private readonly List<HookVisual> _hooks = new();
    private readonly List<LockerVisual> _lockers = new();
    private readonly List<Renderer[]> _generatorRenderers = new();
    private readonly List<Renderer[]> _switchRenderers = new();
    private readonly List<GateVisual> _gates = new();
    private readonly List<PalletVisual> _pallets = new();
    private readonly DbtHatch _hatch = new();

    internal void Sync(DbtSnapshot state, Camera camera)
    {
        bool visible = state != null && (DbtPhase)state.Phase is DbtPhase.Playing or DbtPhase.Ended && state.Generators.Count > 0;
        if (!visible)
        {
            Clear();
            return;
        }

        if (_round != state.Round || !_root)
        {
            Build(state);
        }

        SyncPallets(state);
        SyncHooks(state);
        SyncLockers(state);
        _hatch.Sync(state.Hatch, _root.transform, camera);

        for (int index = 0; index < _generators.Count && index < state.Generators.Count; index++)
        {
            GeneratorVisual visual = _generators[index];
            float progress = state.Generators[index].Progress;
            Color color = progress >= 1f ? new Color(0.3f, 1f, 0.35f) : Color.Lerp(new Color(0.35f, 0.3f, 0.2f), new Color(1f, 0.8f, 0.2f), progress);
            foreach (Renderer indicator in visual.Indicators)
            {
                Tint(indicator, color, progress > 0f ? 1.5f : 0.2f);
            }
            visual.Light.color = color;
            visual.Light.intensity = progress >= 1f ? 2.2f : progress > 0f ? 0.6f + progress : 0f;
        }

        for (int index = 0; index < _spikes.Count && index < state.Hooks.Count; index++)
        {
            GameObject spikes = _spikes[index];
            int occupant = state.Hooks[index].Occupant;
            if (spikes)
            {
                bool struggling = occupant >= 0 && state.Players.Exists(player =>
                    player.Id == occupant && (DbtStatus)player.Status == DbtStatus.Hooked && player.Stage >= 2);
                if (spikes.activeSelf != struggling)
                {
                    spikes.SetActive(struggling);
                }
            }
        }

        for (int index = 0; index < _gates.Count && index < state.Gates.Count; index++)
        {
            GateVisual gate = _gates[index];
            float progress = Mathf.Clamp01(state.Gates[index].Progress);
            Color color = progress >= 1f ? new Color(0.3f, 1f, 0.35f) : state.Powered ? new Color(1f, 0.2f, 0.15f) : new Color(0.15f, 0.15f, 0.15f);
            gate.Light.color = color;
            gate.Light.intensity = state.Powered ? 2.5f : 0f;
            if (gate.Leaf)
            {
                if (gate.Slides)
                {
                    gate.Leaf.localPosition = Vector3.MoveTowards(gate.Leaf.localPosition,
                        gate.LeafRest + gate.Slide * progress, Time.deltaTime * 3.4f);
                }
                else
                {
                    gate.Leaf.gameObject.SetActive(progress < 1f);
                }
            }
            if (gate.Blocker)
            {
                gate.Blocker.enabled = progress < 1f;
            }

            if (gate.Lever)
            {
                gate.Lever.localRotation = gate.LeverRest * Quaternion.AngleAxis(64f * progress, gate.LeverAxis);
            }
            for (int lamp = 0; lamp < gate.Lamps.Length; lamp++)
            {
                bool lit = state.Powered && (lamp == 0 || progress >= lamp / 3f || progress >= 1f);
                Tint(gate.Lamps[lamp], color, lit ? 1.75f : 0.10f);
            }
        }
    }

    internal Renderer[] GeneratorRenderers(int index) => index >= 0 && index < _generatorRenderers.Count ? _generatorRenderers[index] : Array.Empty<Renderer>();

    internal Renderer[] HookRenderers(int index) => index >= 0 && index < _hooks.Count ? _hooks[index].Renderers : Array.Empty<Renderer>();

    internal Renderer[] SwitchRenderers(int index) => index >= 0 && index < _switchRenderers.Count ? _switchRenderers[index] : Array.Empty<Renderer>();

    private void SyncHooks(DbtSnapshot state)
    {
        for (int index = 0; index < _hooks.Count && index < state.Hooks.Count; index++)
        {
            HookVisual hook = _hooks[index];
            if (!hook.Barb || hook.Down || state.Hooks[index].Progress < 0.5f)
            {
                continue;
            }

            if (hook.FallStart < 0f)
            {
                hook.FallStart = Time.time;
                hook.Barb.SetParent(hook.Holder, true);
                hook.From = hook.Barb.position;
                hook.FromRotation = hook.Barb.rotation;
            }

            Fall(hook, Time.time - hook.FallStart);
        }
    }

    private static void Fall(HookVisual hook, float age)
    {
        float ground = hook.Holder.position.y + 0.05f;
        if (Physics.Raycast(hook.From + hook.Holder.forward * 0.25f, Vector3.down, out RaycastHit hit, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
            !hit.collider.transform.root.name.StartsWith("DeadByTubbies", StringComparison.Ordinal))
        {
            ground = hit.point.y + 0.05f;
        }

        float drop = Mathf.Max(0.01f, hook.From.y - ground);
        float duration = Mathf.Sqrt(2f * drop / 9.81f);
        float t = Mathf.Clamp01(age / duration);
        float fallen = Mathf.Min(drop, 4.905f * age * age);
        hook.Barb.position = hook.From + hook.Holder.forward * (0.25f * t) + Vector3.down * fallen;
        Quaternion lying = Quaternion.AngleAxis(-90f, hook.Holder.right) * Quaternion.AngleAxis(35f, Vector3.up) * hook.FromRotation;
        hook.Barb.rotation = Quaternion.Slerp(hook.FromRotation, lying, t * t);
        if (age >= duration)
        {
            hook.Down = true;
        }
    }

    private void SyncLockers(DbtSnapshot state)
    {
        for (int index = 0; index < _lockers.Count && index < state.Lockers.Count; index++)
        {
            LockerVisual locker = _lockers[index];
            if (!locker.Door)
            {
                continue;
            }

            DbtObjectState item = state.Lockers[index];
            Quaternion target = locker.Rest * Quaternion.AngleAxis(item.Progress >= 0.5f ? DoorAngle : 0f, locker.Axis);
            locker.Door.localRotation = Quaternion.RotateTowards(locker.Door.localRotation, target, Time.deltaTime * (item.Regress ? 900f : 420f));
        }
    }

    internal Transform LockerHolder(int index) => index >= 0 && index < _lockers.Count ? _lockers[index].Holder : null;

    internal Renderer[] LockerRenderers(int index) => index >= 0 && index < _lockers.Count ? _lockers[index].Renderers : Array.Empty<Renderer>();

    private void SyncPallets(DbtSnapshot state)
    {
        for (int index = 0; index < _pallets.Count && index < state.Pallets.Count; index++)
        {
            PalletVisual pallet = _pallets[index];
            float progress = state.Pallets[index].Progress;
            if (!pallet.Holder)
            {
                continue;
            }

            if (progress >= 1.5f)
            {
                if (pallet.Holder.gameObject.activeSelf)
                {
                    pallet.Holder.gameObject.SetActive(false);
                }

                continue;
            }

            bool down = progress >= 0.5f;
            pallet.Block.enabled = down;
            Quaternion target = Quaternion.Euler(down ? PalletLean : 0f, 0f, 0f);
            pallet.Pivot.localRotation = Quaternion.RotateTowards(pallet.Pivot.localRotation, target, Time.deltaTime * (down ? PalletLean / DbtHost.PalletFallSeconds : 420f));
        }
    }

    internal void Clear()
    {
        if (_root)
        {
            Object.Destroy(_root);
        }

        _root = null;
        _round = -1;
        _hatch.Clear();
        _generators.Clear();
        _spikes.Clear();
        _hooks.Clear();
        _lockers.Clear();
        _generatorRenderers.Clear();
        _switchRenderers.Clear();
        _gates.Clear();
        _pallets.Clear();
    }

    private void Build(DbtSnapshot state)
    {
        Clear();
        _round = state.Round;
        _root = new GameObject("DeadByTubbiesProps");
        foreach (DbtObjectState generator in state.Generators)
        {
            Transform holder = Holder("Generator", generator);
            GameObject model = DbtModels.Spawn("generator", holder);
            var indicators = new List<Renderer>();
            if (model)
            {
                Collider(holder, new Vector3(0f, 0.52f, 0f), new Vector3(1.27f, 1.04f, 0.77f));
                AddIndicator(indicators, model, "StatusLamps");
            }
            else
            {
                Part(PrimitiveType.Cube, holder, new Vector3(0f, 0.5f, 0f), new Vector3(1.3f, 1f, 0.8f), new Color(0.22f, 0.24f, 0.22f), true);
                Part(PrimitiveType.Cube, holder, new Vector3(0f, 1.05f, 0f), new Vector3(1.1f, 0.1f, 0.6f), new Color(0.12f, 0.12f, 0.12f), false);
                Part(PrimitiveType.Cylinder, holder, new Vector3(0.45f, 1.2f, 0f), new Vector3(0.12f, 0.15f, 0.12f), new Color(0.1f, 0.1f, 0.1f), false);
                Renderer lamp = Part(PrimitiveType.Sphere, holder, new Vector3(-0.4f, 1.18f, 0f), Vector3.one * 0.18f, Color.gray, false).GetComponent<Renderer>();
                lamp.material.EnableKeyword("_EMISSION");
                indicators.Add(lamp);
            }

            GameObject pole = DbtModels.Spawn("generator_light", holder, new Vector3(0.83f, 0f, -0.49f));
            AddIndicator(indicators, pole, "FloodLens");
            Transform source = DbtModels.Node(pole, "LightOrigin");
            Light light = source ? Lamp(source, Vector3.zero, 7f) : Lamp(holder, new Vector3(0f, 1.6f, 0f), 7f);
            if (source)
            {
                light.type = LightType.Spot;
                light.spotAngle = 100f;
                light.transform.rotation = Quaternion.LookRotation(Vector3.down, holder.forward);
            }
            _generators.Add(new GeneratorVisual(indicators.ToArray(), light));
            _generatorRenderers.Add(holder.GetComponentsInChildren<Renderer>(true).ToArray());
        }

        foreach (DbtObjectState hook in state.Hooks)
        {
            Transform holder = Holder("Hook", hook);
            GameObject hookModel = DbtModels.Spawn("hook", holder);
            if (hookModel)
            {
                Collider(holder, new Vector3(0f, 1.45f, 0f), new Vector3(0.25f, 2.90f, 0.24f));
            }
            else
            {
                Color rust = new(0.35f, 0.08f, 0.06f);
                Part(PrimitiveType.Cylinder, holder, new Vector3(0f, 1.4f, 0f), new Vector3(0.14f, 1.4f, 0.14f), rust, true);
                Part(PrimitiveType.Cube, holder, new Vector3(0f, 2.75f, 0.35f), new Vector3(0.1f, 0.1f, 0.8f), rust, false);
                Part(PrimitiveType.Cube, holder, new Vector3(0f, 2.45f, 0.72f), new Vector3(0.06f, 0.55f, 0.06f), new Color(0.6f, 0.6f, 0.6f), false);
                Part(PrimitiveType.Cube, holder, new Vector3(0f, 2.2f, 0.62f), new Vector3(0.06f, 0.06f, 0.24f), new Color(0.6f, 0.6f, 0.6f), false);
            }
            var hookVisual = new HookVisual
            {
                Holder = holder,
                Barb = DbtModels.Node(hookModel, "HookBarb"),
                Renderers = holder.GetComponentsInChildren<Renderer>(true).ToArray()
            };
            if (hookVisual.Barb && hook.Progress >= 0.5f)
            {
                hookVisual.Barb.SetParent(holder, true);
                hookVisual.From = hookVisual.Barb.position;
                hookVisual.FromRotation = hookVisual.Barb.rotation;
                hookVisual.FallStart = 0f;
                Fall(hookVisual, 10f);
            }

            _hooks.Add(hookVisual);
            GameObject spikes = DbtModels.Spawn("hook_entity", holder);
            if (spikes)
            {
                spikes.SetActive(false);
            }
            _spikes.Add(spikes);
        }

        foreach (DbtObjectState locker in state.Lockers)
        {
            Transform holder = Holder("Locker", locker);
            Transform body = new GameObject("LockerBody").transform;
            body.SetParent(holder, false);
            body.localScale = new Vector3(DbtHost.LockerWide, DbtHost.LockerTall, DbtHost.LockerWide);
            GameObject model = DbtModels.Spawn("locker", body);
            Transform door = DbtModels.Node(model, "LockerDoor");
            if (!model)
            {
                Color olive = new(0.25f, 0.28f, 0.18f);
                Part(PrimitiveType.Cube, body, new Vector3(0f, 1f, -0.38f), new Vector3(0.8f, 2f, 0.04f), olive, false);
                Part(PrimitiveType.Cube, body, new Vector3(-0.38f, 1f, 0f), new Vector3(0.04f, 2f, 0.8f), olive, false);
                Part(PrimitiveType.Cube, body, new Vector3(0.38f, 1f, 0f), new Vector3(0.04f, 2f, 0.8f), olive, false);
                Part(PrimitiveType.Cube, body, new Vector3(0f, 1.98f, 0f), new Vector3(0.8f, 0.04f, 0.8f), olive, false);
                var hinge = new GameObject("LockerDoor").transform;
                hinge.SetParent(body, false);
                hinge.localPosition = new Vector3(0.38f, 0f, 0.38f);
                Part(PrimitiveType.Cube, hinge, new Vector3(-0.38f, 1f, 0f), new Vector3(0.76f, 1.96f, 0.04f), olive, false);
                door = hinge;
            }

            Collider(body, new Vector3(0f, 1.0f, -0.36f), new Vector3(0.81f, 2f, 0.08f));
            Collider(body, new Vector3(-0.37f, 1.0f, 0f), new Vector3(0.08f, 2f, 0.8f));
            Collider(body, new Vector3(0.37f, 1.0f, 0f), new Vector3(0.08f, 2f, 0.8f));
            Collider(body, new Vector3(0f, 1.98f, 0f), new Vector3(0.81f, 0.06f, 0.8f));
            if (door)
            {
                door.gameObject.AddComponent<BoxCollider>();
            }

            _lockers.Add(new LockerVisual(holder, door, door ? door.localRotation : Quaternion.identity, door ? door.InverseTransformDirection(holder.up) : Vector3.up,
                holder.GetComponentsInChildren<Renderer>(true).ToArray()));
        }

        foreach (DbtObjectState gate in state.Gates)
        {
            _gates.Add(BuildGate(Holder("ExitGate", gate)));
        }

        foreach (DbtObjectState pallet in state.Pallets)
        {
            _pallets.Add(BuildPallet(Holder("Pallet", pallet), pallet));
        }
    }

    private static PalletVisual BuildPallet(Transform holder, DbtObjectState state)
    {
        float length = Mathf.Max(1f, state.Size);
        var pivot = new GameObject("Pivot").transform;
        pivot.SetParent(holder, false);
        pivot.localRotation = Quaternion.Euler(state.Progress >= 0.5f ? PalletLean : 0f, 0f, 0f);
        GameObject model = DbtModels.Spawn("pallet", pivot);
        if (model)
        {
            model.transform.localScale = new Vector3(1f, length / 1.48f, 1f);
        }
        else
        {
            Part(PrimitiveType.Cube, pivot, new Vector3(0f, length * 0.5f, 0f), new Vector3(DbtGeometry.PalletWidth, length, 0.14f), new Color(0.42f, 0.3f, 0.18f), false);
        }

        BoxCollider block = holder.gameObject.AddComponent<BoxCollider>();
        block.center = new Vector3(0f, 1.2f, length * 0.5f);
        block.size = new Vector3(DbtGeometry.PalletWidth, 2.4f, length);
        block.enabled = state.Progress >= 0.5f;
        if (state.Progress >= 1.5f)
        {
            holder.gameObject.SetActive(false);
        }

        return new PalletVisual(holder, pivot, block);
    }

    private GateVisual BuildGate(Transform holder)
    {
        int first = holder.childCount;
        GameObject model = DbtModels.Spawn("exit_gate", holder);
        Transform leaf = DbtModels.Node(model, "GateLeaf");
        bool slides = leaf;
        Part(PrimitiveType.Cube, holder, new Vector3(0f, 1.65f, -0.3f), new Vector3(3.3f, 3.3f, 0.04f), new Color(0.01f, 0.01f, 0.012f), false);
        BoxCollider blocker = holder.gameObject.AddComponent<BoxCollider>();
        blocker.center = new Vector3(0f, 1.7f, 0f);
        blocker.size = new Vector3(3.3f, 3.4f, 0.3f);
        if (model)
        {
            Collider(holder, new Vector3(-1.94f, 1.72f, 0f), new Vector3(.62f, 3.44f, .65f));
            Collider(holder, new Vector3(1.94f, 1.72f, 0f), new Vector3(.62f, 3.44f, .65f));
        }
        else
        {
            Color metal = new(0.3f, 0.3f, 0.32f);
            Part(PrimitiveType.Cube, holder, new Vector3(-2f, 1.75f, 0f), new Vector3(0.4f, 3.5f, 0.4f), metal, true);
            Part(PrimitiveType.Cube, holder, new Vector3(2f, 1.75f, 0f), new Vector3(0.4f, 3.5f, 0.4f), metal, true);
            Part(PrimitiveType.Cube, holder, new Vector3(0f, 3.6f, 0f), new Vector3(4.4f, 0.3f, 0.4f), metal, false);
            leaf = Part(PrimitiveType.Cube, holder, new Vector3(0f, 1.6f, 0f), new Vector3(3.6f, 3.1f, 0.1f), new Color(0.18f, 0.18f, 0.18f), false);
        }
        GameObject control = DbtModels.Spawn("exit_switch", holder, new Vector3(-2.66f, 0f, 0.27f));
        Transform lever = DbtModels.Node(control, "Lever");
        var indicators = new List<Renderer>();
        if (control)
        {
            GameObject lamps = DbtModels.Spawn("exit_lights", holder, new Vector3(-2.66f, 1.62f, 0.27f));
            for (int index = 1; index <= 3; index++)
            {
                AddIndicator(indicators, lamps, "Lamp_" + index);
            }
        }
        else
        {
            Part(PrimitiveType.Cube, holder, new Vector3(-2.3f, 1.3f, 0.25f), new Vector3(0.25f, 0.35f, 0.12f), new Color(0.5f, 0.1f, 0.1f), false);
        }
        _switchRenderers.Add(Enumerable.Range(first, holder.childCount - first).Select(holder.GetChild)
            .Where(child => child.name.Contains("exit_switch") || child.name.Contains("exit_lights"))
            .SelectMany(child => child.GetComponentsInChildren<Renderer>(true)).ToArray());
        AddIndicator(indicators, model, "WarningLens");
        Transform marker = DbtModels.Node(model, "GateLightOrigin");
        Light light = marker ? Lamp(marker, Vector3.zero, 9f) : Lamp(holder, new Vector3(0f, 3.2f, 0.6f), 9f);
        return new GateVisual(leaf, leaf ? leaf.localPosition : Vector3.zero,
            slides ? leaf.parent.InverseTransformVector(holder.right * 3.36f) : Vector3.zero, slides,
            lever, lever ? lever.localRotation : Quaternion.identity,
            lever ? lever.InverseTransformDirection(holder.right) : Vector3.right, indicators.ToArray(), light, blocker);
    }

    private Transform Holder(string name, DbtObjectState state)
    {
        var holder = new GameObject(name);
        holder.transform.SetParent(_root.transform, false);
        holder.transform.position = state.Position;
        holder.transform.rotation = Quaternion.Euler(0f, state.Yaw, 0f);
        return holder.transform;
    }

    private static void AddIndicator(List<Renderer> indicators, GameObject model, string name)
    {
        Transform node = DbtModels.Node(model, name);
        if (node && node.GetComponent<Renderer>() is { } renderer && renderer)
        {
            indicators.Add(renderer);
        }
    }

    private void Tint(Renderer renderer, Color color, float strength)
    {
        _indicator ??= new MaterialPropertyBlock();
        _indicator.SetColor("_Color", color * Mathf.Clamp(strength, .32f, 1f));
        _indicator.SetColor("_EmissionColor", color * strength);
        renderer.SetPropertyBlock(_indicator);
    }

    private static void Collider(Transform holder, Vector3 center, Vector3 size)
    {
        BoxCollider box = holder.gameObject.AddComponent<BoxCollider>();
        box.center = center;
        box.size = size;
    }

    private static Transform Part(PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Color color, bool solid)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        if (!solid)
        {
            Object.Destroy(part.GetComponent<Collider>());
        }

        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        _shader ??= Shader.Find("Standard");
        part.GetComponent<Renderer>().material = new Material(_shader) { color = color };
        return part.transform;
    }

    private static Light Lamp(Transform parent, Vector3 position, float range)
    {
        var holder = new GameObject("Lamp");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = position;
        Light light = holder.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = range;
        light.intensity = 0f;
        light.shadows = LightShadows.None;
        return light;
    }
}
