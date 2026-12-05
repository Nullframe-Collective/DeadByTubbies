using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DeadByTubbies;

internal sealed class DbtHatch
{
    private const int Puffs = 44;
    private const float PuffLife = 2.2f;
    private static Material _smoke;
    private static Material _void;
    private readonly List<(Transform Transform, Renderer Renderer, float Seed)> _puffs = new();
    private MaterialPropertyBlock _tint;
    private Transform _holder;
    private Transform _lid;
    private Quaternion _lidRest;
    private float _open;
    private float _haze;

    internal void Sync(DbtObjectState hatch, Transform root, Camera camera)
    {
        if (hatch == null || !root)
        {
            Clear();
            return;
        }

        if (!_holder || (_holder.position - hatch.Position).sqrMagnitude > 0.01f)
        {
            Clear();
            Build(hatch, root);
        }

        bool open = hatch.Progress < 0.5f;
        _open = Mathf.MoveTowards(_open, open ? 1f : 0f, Time.deltaTime * (open ? 1.5f : 3f));
        _haze = Mathf.MoveTowards(_haze, open ? 1f : 0f, Time.deltaTime * (open ? 0.8f : 0.5f));
        if (_lid)
        {
            _lid.localRotation = _lidRest * Quaternion.Euler(100f * _open, 0f, 0f);
        }

        Smoke(camera);
    }

    internal void Clear()
    {
        if (_holder)
        {
            Object.Destroy(_holder.gameObject);
        }

        _holder = null;
        _lid = null;
        _puffs.Clear();
        _open = 0f;
        _haze = 0f;
    }

    private void Build(DbtObjectState hatch, Transform root)
    {
        var holder = new GameObject("DeadByTubbiesHatch");
        holder.transform.SetParent(root, false);
        holder.transform.position = hatch.Position;
        holder.transform.rotation = Quaternion.Euler(0f, hatch.Yaw, 0f);
        _holder = holder.transform;

        GameObject model = DbtModels.Spawn("hatch", _holder);
        Transform center = DbtModels.Node(model, "EscapeCenter");
        Vector3 middle = center ? _holder.InverseTransformPoint(center.position) : Vector3.zero;
        middle.y = 0f;
        _lid = DbtModels.Node(model, "HatchLid");
        _lidRest = _lid ? _lid.localRotation : Quaternion.identity;
        if (!model)
        {
            Ring(middle);
        }

        if (!_void)
        {
            _void = new Material(Shader.Find("Unlit/Color")) { color = Color.black };
            _void.hideFlags |= HideFlags.DontUnloadUnusedAsset;
        }

        GameObject hole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.Destroy(hole.GetComponent<Collider>());
        hole.name = "Void";
        hole.transform.SetParent(_holder, false);
        hole.transform.localPosition = middle + Vector3.up * 0.02f;
        hole.transform.localScale = new Vector3(0.92f, 0.01f, 0.92f);
        hole.GetComponent<Renderer>().sharedMaterial = _void;

        if (!_smoke)
        {
            _smoke = SmokeMaterial();
        }

        var smoke = new GameObject("Smoke").transform;
        smoke.SetParent(_holder, false);
        smoke.localPosition = middle;
        var random = new System.Random(hatch.Position.GetHashCode());
        for (int index = 0; index < Puffs; index++)
        {
            GameObject puff = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(puff.GetComponent<Collider>());
            puff.transform.SetParent(smoke, false);
            Renderer renderer = puff.GetComponent<Renderer>();
            renderer.sharedMaterial = _smoke;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _puffs.Add((puff.transform, renderer, (float)random.NextDouble()));
        }
    }

    private void Ring(Vector3 middle)
    {
        Color metal = new(0.16f, 0.15f, 0.14f);
        foreach ((Vector3 position, Vector3 scale) in new[]
                 {
                     (new Vector3(0f, 0.04f, 0.56f), new Vector3(1.24f, 0.08f, 0.12f)),
                     (new Vector3(0f, 0.04f, -0.56f), new Vector3(1.24f, 0.08f, 0.12f)),
                     (new Vector3(0.56f, 0.04f, 0f), new Vector3(0.12f, 0.08f, 1f)),
                     (new Vector3(-0.56f, 0.04f, 0f), new Vector3(0.12f, 0.08f, 1f))
                 })
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(_holder, false);
            part.transform.localPosition = middle + position;
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().material = new Material(Shader.Find("Standard")) { color = metal };
        }
    }

    private void Smoke(Camera camera)
    {
        _tint ??= new MaterialPropertyBlock();
        Vector3 eye = camera ? camera.transform.position : _holder.position + Vector3.up * 2f;
        float clock = Time.time / PuffLife;
        foreach ((Transform puff, Renderer renderer, float seed) in _puffs)
        {
            if (!puff)
            {
                continue;
            }

            float age = Mathf.Repeat(clock + seed, 1f);
            float cycle = Mathf.Floor(clock + seed);
            float angle = seed * 97.13f + cycle * 13.7f;
            float spread = 0.32f * (1f + age);
            puff.localPosition = new Vector3(Mathf.Sin(angle * 1.7f) * spread, 0.05f + age * 1.9f, Mathf.Cos(angle * 2.3f) * spread);
            float size = 0.6f + age * 1.1f;
            puff.localScale = new Vector3(size, size, size);
            Vector3 facing = puff.position - eye;
            if (facing.sqrMagnitude > 0.001f)
            {
                puff.rotation = Quaternion.LookRotation(facing);
            }

            float alpha = Mathf.Clamp01(age / 0.12f) * (1f - age) * _haze;
            renderer.enabled = alpha > 0.005f;
            _tint.SetColor("_TintColor", new Color(0f, 0f, 0f, alpha * 0.55f));
            renderer.SetPropertyBlock(_tint);
        }
    }

    private static Material SmokeMaterial()
    {
        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.hideFlags |= HideFlags.DontUnloadUnusedAsset;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = new Vector2(x + 0.5f - size / 2f, y + 0.5f - size / 2f).magnitude / (size / 2f);
                float alpha = Mathf.Clamp01(1f - distance);
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha * alpha));
            }
        }

        texture.Apply();
        Shader shader = Shader.Find("Legacy Shaders/Particles/Alpha Blended") ?? Shader.Find("Particles/Alpha Blended") ?? Shader.Find("Sprites/Default");
        var material = new Material(shader) { mainTexture = texture };
        material.hideFlags |= HideFlags.DontUnloadUnusedAsset;
        return material;
    }
}
