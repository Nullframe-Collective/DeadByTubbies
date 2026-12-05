using Il2Cpp;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DeadByTubbies;

internal sealed class DbtAuras
{
    private enum Mode
    {
        Hidden,
        Always,
        Normal
    }

    private sealed class Burst
    {
        internal Renderer[] Renderers;
        internal Material Material;
        internal Color Color;
        internal float Born;
        internal float Life;
        internal Mode Mode;
    }

    private sealed class Lens
    {
        internal Material Material;
        internal Material Aura;
        internal List<Renderer> Renderers = new();
        internal Color Color;
        internal Vector3? Point;
        internal float Born;
        internal float Open;
        internal bool Seen;
    }

    private const float LensOpen = 0.4f;
    private const float LensClose = 0.3f;
    private const float LensMin = 0.045f;
    private const float LensSize = 1.1f;
    private const float LensScreen = 0.45f;
    private const float LensNear = 3.5f;
    private const float LensFade = 3f;
    private const float RevealSeconds = 4f;
    private const float NoiseLens = 1.9f;
    private const float DoneSeconds = 5f;
    private const float SwitchSeconds = 10f;
    private static readonly Color Done = new(1f, 0.85f, 0.45f, 1f);
    private const float HeartFade = 1.6f;
    private const float HeartHeight = 1.15f;
    internal static readonly Color Red = new(1f, 0.1f, 0.07f, 1f);
    internal static readonly Color Yellow = new(1f, 0.82f, 0.12f, 1f);
    internal static readonly Color Orange = new(1f, 0.45f, 0.08f, 1f);
    internal static readonly Color White = new(0.95f, 0.95f, 1f, 1f);
    private static readonly Color Fire = new(1f, 0.62f, 0.12f, 1f);

    private readonly Dictionary<(Color, Mode), Material> _materials = new();
    private readonly Dictionary<IntPtr, int> _submeshes = new();
    private readonly HashSet<SkinnedMeshRenderer> _offscreen = new();
    private readonly List<(Renderer Renderer, Material Material, bool Masked)> _draws = new();
    private readonly List<Burst> _bursts = new();
    private readonly Dictionary<int, (float Level, float Phase)> _hearts = new();
    private readonly List<Material> _heartMaterials = new();
    private readonly List<Material> _blobs = new();
    private readonly Dictionary<string, Lens> _lenses = new();
    private readonly List<(string Key, List<Renderer> Renderers, Color Color, Vector3? Point)> _groups = new();
    private readonly List<(string Key, Renderer[] Renderers, Color Color, float Until)> _timed = new();
    private readonly Dictionary<int, float> _hookedAt = new();
    private readonly Dictionary<IntPtr, bool> _painted = new();
    private float _paintedAt;
    private static readonly int GrabId = Shader.PropertyToID("_DbtGrab");
    internal static bool LensFlip;
    private CommandBuffer _buffer;
    private CommandBuffer _overlay;
    private CameraEvent _overlayAt = CameraEvent.AfterEverything;
    private Material _lensBase;
    private bool _lensChecked;
    private Camera _camera;
    private Material _base;
    private Texture2D _heart;
    private Mesh _sphere;
    private Mesh _quad;
    private bool _checked;

    internal bool Ready
    {
        get
        {
            if (!_checked)
            {
                _checked = true;
                _base = DbtModels.Material("aura");
            }

            return _base;
        }
    }

    private bool LensReady
    {
        get
        {
            if (!_lensChecked)
            {
                _lensChecked = true;
                _lensBase = DbtModels.Material("aura_lens");
            }

            return _lensBase;
        }
    }

    internal void Update(DbtView view, DbtProps props)
    {
        if (!Ready || view.Phase != DbtPhase.Playing)
        {
            Detach();
            _bursts.ForEach(Drop);
            _bursts.Clear();
            _hearts.Clear();
            return;
        }

        Camera camera = view.Camera;
        if (!camera)
        {
            Detach();
            return;
        }

        CameraEvent overlayAt = camera.targetTexture ? CameraEvent.AfterEverything : CameraEvent.AfterImageEffects;
        if (camera != _camera || overlayAt != _overlayAt)
        {
            Detach();
            _buffer ??= new CommandBuffer { name = "DeadByTubbiesAuras" };
            _overlay ??= new CommandBuffer { name = "DeadByTubbiesAuraLenses" };
            camera.AddCommandBuffer(CameraEvent.AfterForwardAlpha, _buffer);
            camera.AddCommandBuffer(overlayAt, _overlay);
            _camera = camera;
            _overlayAt = overlayAt;
        }

        _draws.Clear();
        _groups.Clear();
        Collect(view, props);
        Timed();
        Noises(view);
        _buffer.Clear();
        foreach (var draw in _draws.Where(draw => draw.Masked))
        {
            Emit(draw.Renderer, _base, 0);
        }

        foreach (var draw in _draws)
        {
            Emit(draw.Renderer, draw.Material, 1);
        }

        Bursts();
        if (!LensReady)
        {
            Blobs(view);
        }

        Hearts(view, camera);
        Lenses(camera);
    }

    internal void GeneratorDone(DbtProps props, int index, bool killer)
    {
        if (LensReady)
        {
            _timed.Add(("done" + index, props.GeneratorRenderers(index), Done, Time.time + DoneSeconds));
            return;
        }

        Add(props.GeneratorRenderers(index), Fire, 4.5f, Mode.Always);
    }

    internal void Powered(DbtProps props, int gates, bool killer)
    {
        for (int index = 0; index < gates; index++)
        {
            if (LensReady && !killer)
            {
                _timed.Add(("switch" + index, props.SwitchRenderers(index), White, Time.time + SwitchSeconds));
                continue;
            }

            Add(props.SwitchRenderers(index), White, 10f, Mode.Hidden);
        }
    }

    private void Timed()
    {
        _timed.RemoveAll(item => Time.time >= item.Until);
        foreach (var item in _timed)
        {
            Group(item.Key, item.Renderers, item.Color);
        }
    }

    private void Noises(DbtView view)
    {
        if (!view.IsKiller || !LensReady)
        {
            return;
        }

        foreach (var noise in view.Noises.Where(noise => noise.Kind != "gen_done"))
        {
            _groups.Add(("noise" + noise.Until.ToString("F3"), new List<Renderer>(), Red, noise.Position + Vector3.up * 1.1f));
        }
    }

    private void Add(Renderer[] renderers, Color color, float life, Mode mode)
    {
        if (!Ready || renderers == null || renderers.Length == 0)
        {
            return;
        }

        _bursts.Add(new Burst { Renderers = renderers, Material = Make(color, mode), Color = color, Born = Time.time, Life = life, Mode = mode });
    }

    private void Collect(DbtView view, DbtProps props)
    {
        DbtSnapshot state = view.State;
        if (view.Spectating)
        {
            return;
        }

        if (view.IsKiller)
        {
            _hookedAt.Clear();
            bool carrying = state.Players.Any(player => !player.Killer && player.Carrier == view.LocalId && (DbtStatus)player.Status == DbtStatus.Carried);
            for (int index = 0; index < state.Generators.Count; index++)
            {
                if (state.Generators[index].Progress < 1f)
                {
                    Add(props.GeneratorRenderers(index), Red);
                }
            }

            for (int index = 0; index < state.Hooks.Count; index++)
            {
                DbtObjectState hook = state.Hooks[index];
                if (hook.Progress >= 0.5f)
                {
                    continue;
                }

                if (hook.Occupant >= 0)
                {
                    Add(props.HookRenderers(index).Concat(Bodies(view, hook.Occupant)), Yellow);
                }
                else if (carrying)
                {
                    Add(props.HookRenderers(index), Orange);
                }
            }

            return;
        }

        DbtPlayerState me = view.Me;
        bool hooked = me != null && (DbtStatus)me.Status == DbtStatus.Hooked;
        var hanging = new HashSet<int>();
        foreach (DbtPlayerState player in state.Players.Where(player => !player.Killer && player.Id != view.LocalId))
        {
            var status = (DbtStatus)player.Status;
            if (status == DbtStatus.Hooked)
            {
                hanging.Add(player.Id);
                if (!_hookedAt.TryGetValue(player.Id, out float since))
                {
                    since = Time.time;
                    _hookedAt[player.Id] = since;
                }

                IEnumerable<Renderer> renderers = Bodies(view, player.Id).Concat(player.Hook >= 0 ? props.HookRenderers(player.Hook) : Array.Empty<Renderer>());
                if (Time.time - since < RevealSeconds)
                {
                    Group("p" + player.Id, renderers, Red);
                }
                else
                {
                    Add(renderers, Red);
                }
            }
            else if (status == DbtStatus.Downed)
            {
                Add(Bodies(view, player.Id), Red);
            }
            else if (hooked && status is DbtStatus.Healthy or DbtStatus.Injured && player.LockerPhase != 2)
            {
                Add(Bodies(view, player.Id), Yellow);
            }
        }

        foreach (int id in _hookedAt.Keys.Where(id => !hanging.Contains(id)).ToList())
        {
            _hookedAt.Remove(id);
        }
    }

    private void Add(IEnumerable<Renderer> renderers, Color color)
    {
        Material material = Make(color, Mode.Hidden);
        foreach (Renderer renderer in renderers)
        {
            if (Visible(renderer))
            {
                _draws.Add((renderer, material, true));
            }
        }
    }

    private void Group(string key, IEnumerable<Renderer> renderers, Color color)
    {
        if (renderers == null)
        {
            return;
        }

        List<Renderer> shown = renderers.Where(Visible).ToList();
        if (!LensReady || shown.Count == 0 || _camera && Vector3.Distance(_camera.transform.position, Center(shown)) < LensNear)
        {
            Add(shown, color);
            return;
        }

        _groups.Add((key, shown, color, null));
    }

    private static Vector3 Center(List<Renderer> renderers)
    {
        Bounds bounds = renderers[0].bounds;
        foreach (Renderer renderer in renderers.Skip(1))
        {
            bounds.Encapsulate(renderer.bounds);
        }

        return bounds.center;
    }

    private void Lenses(Camera camera)
    {
        _overlay.Clear();
        foreach (Lens lens in _lenses.Values)
        {
            lens.Seen = false;
        }

        foreach (var group in _groups)
        {
            if (!_lenses.TryGetValue(group.Key, out Lens lens))
            {
                lens = new Lens { Material = new Material(_lensBase) { hideFlags = HideFlags.HideAndDontSave }, Aura = Make(group.Color, Mode.Always, true), Born = Time.time };
                if (group.Point != null)
                {
                    lens.Aura.SetFloat("_Rim", 2.4f);
                    lens.Aura.SetFloat("_Fill", 1.1f);
                    lens.Aura.SetFloat("_Flow", 2.2f);
                    lens.Aura.SetFloat("_Scale", 3.2f);
                }
                else
                {
                    lens.Aura.SetFloat("_Base", 0.75f);
                    lens.Aura.SetFloat("_Fill", 0.5f);
                    lens.Aura.SetFloat("_Rim", 1.2f);
                }

                _lenses[group.Key] = lens;
            }

            lens.Seen = true;
            lens.Renderers = group.Renderers;
            lens.Color = group.Color;
            lens.Point = group.Point;
        }

        float reach = Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * LensScreen;
        var shown = new List<(Lens Lens, List<Renderer> Renderers, Vector3 Center, float Radius, float Distance)>();
        foreach (var pair in _lenses.ToList())
        {
            Lens lens = pair.Value;
            lens.Open = Mathf.MoveTowards(lens.Open, lens.Seen ? 1f : 0f, Time.deltaTime / (lens.Seen ? LensOpen : LensClose));
            List<Renderer> renderers = lens.Renderers.Where(Visible).ToList();
            bool empty = renderers.Count == 0 && lens.Point == null;
            if (!lens.Seen && (lens.Open <= 0f || empty))
            {
                Object.Destroy(lens.Material);
                Object.Destroy(lens.Aura);
                _lenses.Remove(pair.Key);
                continue;
            }

            if (empty || lens.Open <= 0f)
            {
                continue;
            }

            Vector3 center;
            float size;
            if (lens.Point is { } point)
            {
                center = point;
                size = NoiseLens;
            }
            else
            {
                Bounds bounds = renderers[0].bounds;
                foreach (Renderer renderer in renderers.Skip(1))
                {
                    bounds.Encapsulate(renderer.bounds);
                }

                center = bounds.center;
                size = bounds.extents.magnitude * LensSize;
            }

            float distance = Vector3.Distance(camera.transform.position, center);
            float depth = Vector3.Dot(center - camera.transform.position, camera.transform.forward);
            if (depth <= camera.nearClipPlane)
            {
                continue;
            }

            float radius = Mathf.Min(Mathf.Max(size, distance * LensMin), depth * reach) * Back(lens.Open);
            shown.Add((lens, renderers, center, radius, distance));
        }

        if (shown.Count == 0)
        {
            return;
        }

        _quad ??= Primitive(PrimitiveType.Quad);
        _overlay.GetTemporaryRT(GrabId, -1, -1, 0, FilterMode.Bilinear);
        _overlay.Blit(BuiltinRenderTextureType.CurrentActive, GrabId);
        _overlay.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
        _overlay.ClearRenderTarget(RTClearFlags.Stencil, Color.clear, 1f, 0);
        Quaternion facing = Quaternion.LookRotation(camera.transform.forward, camera.transform.up);
        foreach (var item in shown.OrderByDescending(item => item.Distance))
        {
            float alpha = Mathf.Clamp01(item.Lens.Open * 1.6f);
            Color color = item.Lens.Color;
            item.Lens.Material.SetFloat("_Open", alpha * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((item.Distance - LensNear) / LensFade)));
            item.Lens.Material.SetFloat("_FlipY", LensFlip ? 1f : 0f);
            item.Lens.Material.SetColor("_Color", color);
            _overlay.DrawMesh(_quad, Matrix4x4.TRS(item.Center, facing, Vector3.one * item.Radius * 2f), item.Lens.Material, 0, 0);
            item.Lens.Aura.SetColor("_Color", new Color(color.r, color.g, color.b, alpha));
            if (item.Lens.Point != null)
            {
                _sphere ??= Primitive(PrimitiveType.Sphere);
                float age = Time.time - item.Lens.Born;
                float blob = item.Radius / NoiseLens * (Mathf.Lerp(0.55f, 0.95f, Mathf.Clamp01(age / 0.5f)) + Mathf.Sin(Time.time * 7f) * 0.05f);
                _overlay.DrawMesh(_sphere, Matrix4x4.TRS(item.Center, Quaternion.Euler(0f, Time.time * 40f, 0f), Vector3.one * blob), item.Lens.Aura, 0, 1);
                _overlay.DrawMesh(_sphere, Matrix4x4.TRS(item.Center, Quaternion.Euler(0f, -Time.time * 25f, 0f), Vector3.one * blob * 0.62f), item.Lens.Aura, 0, 1);
                continue;
            }

            foreach (Renderer renderer in item.Renderers)
            {
                Emit(renderer, item.Lens.Aura, 1, _overlay);
            }
        }

        _overlay.ReleaseTemporaryRT(GrabId);
    }

    private static float Back(float time)
    {
        float t = time - 1f;
        return 1f + 2.70158f * t * t * t + 1.70158f * t * t;
    }

    private static bool Visible(Renderer renderer) => renderer && renderer.enabled && renderer.gameObject.activeInHierarchy && !renderer.forceRenderingOff;

    private IEnumerable<Renderer> Bodies(DbtView view, int id)
    {
        Transform body = view.Body(id);
        if (!body)
        {
            yield break;
        }

        if (Time.time >= _paintedAt)
        {
            _paintedAt = Time.time + 3f;
            _painted.Clear();
        }

        int mask = _camera ? _camera.cullingMask : ~0;
        foreach (Renderer renderer in body.GetComponentsInChildren<Renderer>())
        {
            SkinnedMeshRenderer skinned = renderer.TryCast<SkinnedMeshRenderer>();
            if (!skinned && renderer.TryCast<MeshRenderer>() == null || Gear(renderer.transform, body) || (mask & (1 << renderer.gameObject.layer)) == 0 ||
                renderer.shadowCastingMode == ShadowCastingMode.ShadowsOnly || !Painted(renderer))
            {
                continue;
            }

            if (skinned && _offscreen.Add(skinned))
            {
                skinned.updateWhenOffscreen = true;
            }

            yield return renderer;
        }
    }

    private bool Painted(Renderer renderer)
    {
        if (!_painted.TryGetValue(renderer.Pointer, out bool painted))
        {
            painted = renderer.sharedMaterials.Any(material => material);
            _painted[renderer.Pointer] = painted;
        }

        return painted;
    }

    private static bool Gear(Transform item, Transform root)
    {
        for (Transform node = item; node && node != root; node = node.parent)
        {
            if (node.name is "LookObject" or "WeaponManager" or "ThirdPersonWeapons" or "HUD" || node.name.StartsWith("DeadByTubbiesRed", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private void Emit(Renderer renderer, Material material, int pass, CommandBuffer target = null)
    {
        int count = Submeshes(renderer);
        for (int index = 0; index < count; index++)
        {
            (target ?? _buffer).DrawRenderer(renderer, material, index, pass);
        }
    }

    private int Submeshes(Renderer renderer)
    {
        if (_submeshes.TryGetValue(renderer.Pointer, out int count))
        {
            return count;
        }

        Mesh mesh = renderer.TryCast<SkinnedMeshRenderer>() is { } skinned ? skinned.sharedMesh : renderer.GetComponent<MeshFilter>() is { } filter && filter ? filter.sharedMesh : null;
        count = mesh ? Mathf.Max(1, mesh.subMeshCount) : 1;
        _submeshes[renderer.Pointer] = count;
        return count;
    }

    private void Bursts()
    {
        for (int index = _bursts.Count - 1; index >= 0; index--)
        {
            Burst burst = _bursts[index];
            float age = Time.time - burst.Born;
            if (age >= burst.Life)
            {
                Drop(burst);
                _bursts.RemoveAt(index);
                continue;
            }

            float fade = Mathf.Clamp01(age / 0.25f) * Mathf.Clamp01((burst.Life - age) / 1.2f);
            burst.Material.SetColor("_Color", new Color(burst.Color.r, burst.Color.g, burst.Color.b, fade));
            foreach (Renderer renderer in burst.Renderers.Where(Visible))
            {
                if (burst.Mode == Mode.Hidden)
                {
                    Emit(renderer, _base, 0);
                }

                Emit(renderer, burst.Material, 1);
            }
        }
    }

    private static void Drop(Burst burst)
    {
        if (burst.Material)
        {
            Object.Destroy(burst.Material);
        }
    }

    private void Blobs(DbtView view)
    {
        if (!view.IsKiller)
        {
            return;
        }

        _sphere ??= Primitive(PrimitiveType.Sphere);
        int used = 0;
        foreach (var noise in view.Noises.Where(noise => noise.Kind != "gen_done"))
        {
            if (used >= _blobs.Count)
            {
                Material material = Make(Red, Mode.Always, true);
                material.SetFloat("_Rim", 2.4f);
                material.SetFloat("_Fill", 1.1f);
                material.SetFloat("_Flow", 2.2f);
                material.SetFloat("_Scale", 3.2f);
                _blobs.Add(material);
            }

            Material blob = _blobs[used++];
            float left = noise.Until - Time.time;
            float age = 4.5f - left;
            float fade = Mathf.Clamp01(age / 0.15f) * Mathf.Clamp01(left / 1.5f);
            float size = Mathf.Lerp(1f, 2.1f, Mathf.Clamp01(age / 0.5f)) + Mathf.Sin(Time.time * 7f) * 0.1f;
            blob.SetColor("_Color", new Color(1f, 0.22f, 0.06f, fade));
            Vector3 center = noise.Position + Vector3.up * 1.1f;
            _buffer.DrawMesh(_sphere, Matrix4x4.TRS(center, Quaternion.Euler(0f, Time.time * 40f, 0f), Vector3.one * size), blob, 0, 1);
            _buffer.DrawMesh(_sphere, Matrix4x4.TRS(center, Quaternion.Euler(0f, -Time.time * 25f, 0f), Vector3.one * size * 0.62f), blob, 0, 1);
        }
    }

    private void Hearts(DbtView view, Camera camera)
    {
        DbtSnapshot state = view.State;
        if (view.IsKiller || view.Spectating)
        {
            _hearts.Clear();
            return;
        }

        Transform killer = view.Body(state.Killer);
        var seen = new HashSet<int>();
        int used = 0;
        foreach (DbtPlayerState player in state.Players.Where(player => !player.Killer && player.Id == view.LocalId))
        {
            Transform body = view.Body(player.Id);
            var status = (DbtStatus)player.Status;
            if (!body || player.Locker >= 0)
            {
                continue;
            }

            float distance = killer ? Vector3.Distance(body.position, killer.position) : float.MaxValue;
            float closeness = distance < DbtView.TerrorRadius && status is DbtStatus.Healthy or DbtStatus.Injured ? 1f - distance / DbtView.TerrorRadius : 0f;
            _hearts.TryGetValue(player.Id, out var heart);
            heart.Level = Mathf.MoveTowards(heart.Level, closeness, Time.deltaTime * HeartFade);
            heart.Phase = Mathf.Repeat(heart.Phase + Time.deltaTime / Mathf.Lerp(1.15f, 0.42f, Mathf.Max(closeness, heart.Level)), 1f);
            if (heart.Level <= 0.001f)
            {
                continue;
            }

            seen.Add(player.Id);
            _hearts[player.Id] = heart;
            Vector3 at = body.position + Vector3.up * HeartHeight;
            if (!Open(camera.transform.position, at))
            {
                continue;
            }

            float shown = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(heart.Level * 4f));
            float pulse = 1f + Mathf.Exp(-heart.Phase * 9f) * 0.22f + Mathf.Exp(-Mathf.Abs(heart.Phase - 0.22f) * 18f) * 0.12f;
            float size = Mathf.Lerp(0.2f, 0.46f, heart.Level) * shown * pulse;
            Material material = HeartMaterial(used++);
            material.SetColor("_Color", new Color(1f, 0.16f, 0.1f, Mathf.Lerp(0.45f, 1f, heart.Level) * shown));
            _quad ??= Primitive(PrimitiveType.Quad);
            _buffer.DrawMesh(_quad, Matrix4x4.TRS(at, Quaternion.LookRotation(camera.transform.forward), Vector3.one * size), material, 0, 1);
        }

        foreach (int id in _hearts.Keys.Where(id => !seen.Contains(id)).ToList())
        {
            _hearts.Remove(id);
        }
    }

    private static bool Open(Vector3 eye, Vector3 target)
    {
        Vector3 line = target - eye;
        foreach (RaycastHit hit in Physics.RaycastAll(eye, line, line.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            Collider collider = hit.collider;
            if (!collider || collider.TryCast<CharacterController>() != null || collider.GetComponentInParent<PlayerNetworkController>() ||
                collider.transform.root.name.StartsWith("DeadByTubbiesBot", StringComparison.Ordinal))
            {
                continue;
            }

            return false;
        }

        return true;
    }

    private Material HeartMaterial(int index)
    {
        while (_heartMaterials.Count <= index)
        {
            Material material = Make(Red, Mode.Always, true);
            material.SetFloat("_Rim", 0f);
            material.SetFloat("_Fill", 0.5f);
            material.SetFloat("_Base", 1.6f);
            material.SetFloat("_Scale", 6f);
            material.mainTexture = HeartTexture();
            _heartMaterials.Add(material);
        }

        return _heartMaterials[index];
    }

    private Texture2D HeartTexture()
    {
        if (_heart)
        {
            return _heart;
        }

        const int size = 160;
        const float pixel = 2f / size;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        texture.hideFlags = HideFlags.HideAndDontSave;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                float body = Organ(u, v, out float seam);
                float alpha = Mathf.Clamp01(0.5f - body / pixel);
                if (alpha <= 0f)
                {
                    texture.SetPixel(x, y, new Color(0f, 0f, 0f, 0f));
                    continue;
                }

                float depth = Mathf.Clamp01(-body * 6f);
                float gx = Organ(u + pixel, v, out _) - Organ(u - pixel, v, out _);
                float gy = Organ(u, v + pixel, out _) - Organ(u, v - pixel, out _);
                float facing = Mathf.Clamp((-0.6f * gx + 0.8f * gy) / (Mathf.Sqrt(gx * gx + gy * gy) + 1e-6f), -1f, 1f);
                float groove = Mathf.Min(Mathf.Min(Segment(u, v, -0.02f, 0.05f, 0.12f, -0.35f, 0f), Segment(u, v, 0.12f, -0.35f, 0.18f, -0.62f, 0f)),
                    Segment(u, v, -0.2f, -0.05f, -0.32f, -0.3f, 0f));
                float lines = body < -0.02f ? Mathf.Clamp01(1f - groove / 0.016f) : 0f;
                float shine = Mathf.Exp(-((u + 0.25f) * (u + 0.25f) + (v + 0.05f) * (v + 0.05f)) * 18f) * 0.35f +
                    Mathf.Exp(-((u - 0.05f) * (u - 0.05f) + (v - 0.72f) * (v - 0.72f)) * 60f) * 0.25f;
                float value = Mathf.Clamp((1.45f - 0.6f * depth) * (1f - 0.45f * seam) * (1f - 0.5f * lines) * (0.85f + 0.25f * facing * (1f - depth)) + shine, 0f, 2f);
                texture.SetPixel(x, y, new Color(value * 0.5f, value * 0.5f, value * 0.5f, alpha));
            }
        }

        texture.Apply();
        _heart = texture;
        return texture;
    }

    private static float Organ(float x, float y, out float seam)
    {
        float ventricles = Smooth(Circle(x, y, -0.04f, -0.08f, 0.47f), Taper(x, y, 0f, -0.2f, 0.24f, -0.78f, 0.3f, 0.05f), 0.28f);
        float atrium = Circle(x, y, -0.4f, 0.2f, 0.27f);
        float auricle = Circle(x, y, 0.38f, 0.22f, 0.16f);
        float aorta = Smooth(Smooth(Segment(x, y, 0f, 0.2f, 0f, 0.62f, 0.12f), Arc(x, y, 0.2f, 0.62f, 0.2f, 0.11f), 0.04f), Segment(x, y, 0.4f, 0.62f, 0.42f, 0.3f, 0.1f), 0.04f);
        float branches = Mathf.Min(Mathf.Min(Taper(x, y, 0.04f, 0.74f, -0.02f, 0.98f, 0.05f, 0.035f), Taper(x, y, 0.16f, 0.81f, 0.15f, 1f, 0.045f, 0.032f)),
            Taper(x, y, 0.3f, 0.79f, 0.36f, 0.97f, 0.045f, 0.032f));
        float pulmonary = Smooth(Taper(x, y, 0.12f, 0.12f, -0.18f, 0.52f, 0.13f, 0.1f), Segment(x, y, -0.18f, 0.52f, -0.42f, 0.62f, 0.07f), 0.03f);
        float vena = Segment(x, y, -0.45f, 0.3f, -0.45f, 0.86f, 0.085f);
        float body = ventricles;
        foreach (float part in new[] { atrium, auricle, aorta, branches, pulmonary, vena })
        {
            body = Smooth(body, part, 0.035f);
        }

        seam = 0f;
        if (body < -0.012f && y > 0.12f)
        {
            foreach (float part in new[] { aorta, pulmonary, auricle, vena })
            {
                seam = Mathf.Max(seam, Mathf.Clamp01(1f - Mathf.Abs(part) / 0.018f));
            }
        }

        return body;
    }

    private static float Circle(float x, float y, float cx, float cy, float radius) => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - radius;

    private static float Segment(float x, float y, float ax, float ay, float bx, float by, float radius) => Taper(x, y, ax, ay, bx, by, radius, radius);

    private static float Taper(float x, float y, float ax, float ay, float bx, float by, float from, float to)
    {
        float px = x - ax;
        float py = y - ay;
        float vx = bx - ax;
        float vy = by - ay;
        float h = Mathf.Clamp01((px * vx + py * vy) / (vx * vx + vy * vy));
        float dx = px - vx * h;
        float dy = py - vy * h;
        return Mathf.Sqrt(dx * dx + dy * dy) - Mathf.Lerp(from, to, h);
    }

    private static float Arc(float x, float y, float cx, float cy, float radius, float thickness)
    {
        float angle = Mathf.Clamp(Mathf.Atan2(y - cy, x - cx), 0f, Mathf.PI);
        float qx = cx + Mathf.Cos(angle) * radius;
        float qy = cy + Mathf.Sin(angle) * radius;
        return Mathf.Sqrt((x - qx) * (x - qx) + (y - qy) * (y - qy)) - thickness;
    }

    private static float Smooth(float a, float b, float k)
    {
        float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
        return b * (1f - h) + a * h - k * h * (1f - h);
    }

    private static Mesh Primitive(PrimitiveType type)
    {
        GameObject primitive = GameObject.CreatePrimitive(type);
        Mesh mesh = primitive.GetComponent<MeshFilter>().sharedMesh;
        Object.Destroy(primitive);
        return mesh;
    }

    private Material Make(Color color, Mode mode, bool unique = false)
    {
        if (!unique && _materials.TryGetValue((color, mode), out Material cached) && cached)
        {
            return cached;
        }

        var material = new Material(_base) { hideFlags = HideFlags.HideAndDontSave };
        material.SetColor("_Color", color);
        material.SetFloat("_ZTest", mode switch { Mode.Hidden => 5f, Mode.Always => 8f, _ => 4f });
        material.SetFloat("_StencilComp", mode == Mode.Hidden ? 6f : 8f);
        material.SetFloat("_StencilRead", mode == Mode.Hidden ? 192f : 64f);
        if (!unique)
        {
            _materials[(color, mode)] = material;
        }

        return material;
    }

    private void Detach()
    {
        if (_camera && _buffer != null)
        {
            _camera.RemoveCommandBuffer(CameraEvent.AfterForwardAlpha, _buffer);
        }

        if (_camera && _overlay != null)
        {
            _camera.RemoveCommandBuffer(_overlayAt, _overlay);
        }

        _camera = null;
    }

    internal void Clear()
    {
        Detach();
        _bursts.ForEach(Drop);
        _bursts.Clear();
        _hearts.Clear();
        _timed.Clear();
        _hookedAt.Clear();
        _painted.Clear();
        foreach (Lens lens in _lenses.Values)
        {
            Object.Destroy(lens.Material);
            Object.Destroy(lens.Aura);
        }

        _lenses.Clear();
        foreach (SkinnedMeshRenderer skinned in _offscreen.Where(skinned => skinned))
        {
            skinned.updateWhenOffscreen = false;
        }

        _offscreen.Clear();
        _submeshes.Clear();
    }
}
