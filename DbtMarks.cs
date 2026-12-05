using Il2Cpp;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DeadByTubbies;

internal sealed class DbtMarks
{
    private const float ScratchLife = 9f;
    private const float BloodLife = 12f;
    private const int Limit = 260;
    private readonly System.Random _random = new();
    private readonly Dictionary<int, (Vector3 Last, Vector3 Dropped, float Speed, float NextBlood)> _tracks = new();
    private readonly List<(GameObject Mark, Material Material, float Born, float Life, Color Color)> _marks = new();
    private static Material _template;
    private GameObject _root;

    internal void Update(DbtView view, bool killer)
    {
        if (!killer)
        {
            Clear();
            return;
        }

        if (!_root)
        {
            _root = new GameObject("DeadByTubbiesMarks");
        }

        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        var seen = new HashSet<int>();
        foreach (DbtPlayerState player in view.State.Players.Where(player => !player.Killer))
        {
            var status = (DbtStatus)player.Status;
            Transform body = view.Body(player.Id);
            if (!body || status is not (DbtStatus.Healthy or DbtStatus.Injured or DbtStatus.Downed))
            {
                continue;
            }

            seen.Add(player.Id);
            Vector3 position = body.position;
            if (!_tracks.TryGetValue(player.Id, out var track))
            {
                _tracks[player.Id] = (position, position, 0f, Time.time + 1f);
                continue;
            }

            Vector3 step = position - track.Last;
            step.y = 0f;
            float speed = Mathf.Lerp(track.Speed, step.magnitude / dt, 1f - Mathf.Exp(-dt * 8f));
            Vector3 dropped = track.Dropped;
            if (step.magnitude > 8f)
            {
                dropped = position;
            }
            else if (status != DbtStatus.Downed && speed > 6.2f && Vector3.Distance(Flat(position), Flat(dropped)) > 0.9f)
            {
                Scratch(position, step);
                dropped = position;
            }

            float nextBlood = track.NextBlood;
            if (status is DbtStatus.Injured or DbtStatus.Downed && Time.time >= nextBlood)
            {
                Blood(position);
                nextBlood = Time.time + 0.9f + (float)_random.NextDouble() * 1.2f;
            }

            _tracks[player.Id] = (position, dropped, speed, nextBlood);
        }

        foreach (int id in _tracks.Keys.Where(id => !seen.Contains(id)).ToList())
        {
            _tracks.Remove(id);
        }

        Fade();
    }

    private void Scratch(Vector3 position, Vector3 direction)
    {
        Vector3 side = Vector3.Cross(Vector3.up, direction.normalized);
        for (int index = 0; index < 2; index++)
        {
            Vector3 offset = side * (((float)_random.NextDouble() - 0.5f) * 1.3f) + direction.normalized * (((float)_random.NextDouble() - 0.5f) * 0.6f);
            float yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg + ((float)_random.NextDouble() - 0.5f) * 90f;
            Spawn(position + offset, yaw, new Vector3(0.07f, 0.65f + (float)_random.NextDouble() * 0.5f, 1f), new Color(1f, 0.05f, 0.03f, 0.95f), ScratchLife, 0.5f);
        }
    }

    private void Blood(Vector3 position)
    {
        Vector3 offset = new(((float)_random.NextDouble() - 0.5f) * 0.6f, 0f, ((float)_random.NextDouble() - 0.5f) * 0.6f);
        float size = 0.12f + (float)_random.NextDouble() * 0.18f;
        Spawn(position + offset, (float)_random.NextDouble() * 360f, new Vector3(size, size, 1f), new Color(0.45f, 0f, 0f, 0.95f), BloodLife, 0.2f);
    }

    private void Spawn(Vector3 position, float yaw, Vector3 scale, Color color, float life, float height)
    {
        Material template = Template();
        if (!template || !Ground(position, out RaycastHit hit))
        {
            return;
        }

        if (_marks.Count >= Limit)
        {
            Object.Destroy(_marks[0].Mark);
            _marks.RemoveAt(0);
        }

        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Object.Destroy(quad.GetComponent<Collider>());
        quad.transform.SetParent(_root.transform, false);
        quad.transform.position = hit.point + hit.normal * (0.02f + height * 0.01f);
        quad.transform.rotation = Quaternion.LookRotation(-hit.normal) * Quaternion.Euler(0f, 0f, yaw);
        quad.transform.localScale = scale;
        var material = new Material(template) { color = color };
        Renderer renderer = quad.GetComponent<Renderer>();
        renderer.material = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _marks.Add((quad, material, Time.time, life, color));
    }

    private static Material Template()
    {
        if (_template)
        {
            return _template;
        }

        Shader shader = Shader.Find("Sprites/Default");
        if (!shader)
        {
            shader = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
        }

        if (!shader)
        {
            shader = Shader.Find("Unlit/Color");
        }

        if (!shader)
        {
            return null;
        }

        _template = new Material(shader);
        _template.hideFlags |= HideFlags.DontUnloadUnusedAsset;
        return _template;
    }

    private static bool Ground(Vector3 position, out RaycastHit ground)
    {
        ground = default;
        RaycastHit[] hits = Physics.RaycastAll(position + Vector3.up * 1.2f, Vector3.down, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        bool found = false;
        foreach (RaycastHit hit in hits)
        {
            Collider collider = hit.collider;
            if (!collider || hit.distance >= best || collider.TryCast<CharacterController>() || collider.GetComponentInParent<PlayerNetworkController>() ||
                (collider.attachedRigidbody && !collider.attachedRigidbody.isKinematic) || collider.transform.root.name.StartsWith("DeadByTubbies", StringComparison.Ordinal))
            {
                continue;
            }

            best = hit.distance;
            ground = hit;
            found = true;
        }

        return found;
    }

    private void Fade()
    {
        for (int index = _marks.Count - 1; index >= 0; index--)
        {
            var mark = _marks[index];
            float age = (Time.time - mark.Born) / mark.Life;
            if (age >= 1f || !mark.Mark)
            {
                if (mark.Mark)
                {
                    Object.Destroy(mark.Mark);
                }

                _marks.RemoveAt(index);
                continue;
            }

            if (!mark.Material)
            {
                continue;
            }

            Color color = mark.Color;
            color.a *= age < 0.6f ? 1f : 1f - (age - 0.6f) / 0.4f;
            mark.Material.color = color;
        }
    }

    internal void Clear()
    {
        if (_root)
        {
            Object.Destroy(_root);
        }

        _root = null;
        _marks.Clear();
        _tracks.Clear();
    }

    private static Vector3 Flat(Vector3 value) => new(value.x, 0f, value.z);
}
