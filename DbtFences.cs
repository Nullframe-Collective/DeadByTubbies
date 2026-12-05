using Il2Cpp;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace DeadByTubbies;

internal static class DbtFences
{
    private const float Rise = 3f;
    private const float Sink = 0.5f;
    private const float Thick = 0.4f;
    private const float MaxArea = 2500f;
    private const float Bridged = 0.25f;
    private const int IgnoreRaycast = 2;
    private static GameObject _root;
    private static float _nextTry;

    internal static void Update()
    {
        if (_root || Time.time < _nextTry)
        {
            return;
        }

        _nextTry = Time.time + 2f;
        var zones = new List<Bounds>();
        foreach (Object found in Object.FindObjectsOfType(Il2CppType.Of<KillZone>()))
        {
            KillZone zone = found.TryCast<KillZone>();
            Collider collider = zone ? zone.GetComponent<Collider>() : null;
            if (collider && collider.enabled && collider.isTrigger && collider.gameObject.activeInHierarchy)
            {
                zones.Add(collider.bounds);
            }
        }

        if (zones.Count == 0)
        {
            return;
        }

        _root = new GameObject("DeadByTubbiesFences");
        int fenced = 0;
        foreach (Bounds bounds in zones.Where(bounds => bounds.size.x * bounds.size.z <= MaxArea && !Bridge(bounds)))
        {
            Fence(bounds);
            fenced++;
        }

        MelonLoader.MelonLogger.Msg("Dead By Tubbies fenced " + fenced + " of " + zones.Count + " kill zones");
    }

    private static bool Bridge(Bounds bounds)
    {
        int total = 0;
        int above = 0;
        for (float x = bounds.min.x + 0.5f; x < bounds.max.x - 0.5f; x += 1.5f)
        {
            for (float z = bounds.min.z + 0.5f; z < bounds.max.z - 0.5f; z += 1.5f)
            {
                total++;
                if (NavMesh.SamplePosition(new Vector3(x, bounds.max.y + 1.8f, z), out NavMeshHit hit, 1.5f, NavMesh.AllAreas) &&
                    hit.position.y > bounds.max.y + 0.2f && Mathf.Abs(hit.position.x - x) < 0.8f && Mathf.Abs(hit.position.z - z) < 0.8f)
                {
                    above++;
                }
            }
        }

        return total > 0 && above > total * Bridged;
    }

    private static void Fence(Bounds bounds)
    {
        float bottom = bounds.min.y - Sink;
        float top = bounds.max.y + Rise;
        float height = top - bottom;
        float y = (top + bottom) * 0.5f;
        Wall(new Vector3(bounds.center.x, y, bounds.min.z - Thick * 0.5f), new Vector3(bounds.size.x + Thick * 2f, height, Thick));
        Wall(new Vector3(bounds.center.x, y, bounds.max.z + Thick * 0.5f), new Vector3(bounds.size.x + Thick * 2f, height, Thick));
        Wall(new Vector3(bounds.min.x - Thick * 0.5f, y, bounds.center.z), new Vector3(Thick, height, bounds.size.z));
        Wall(new Vector3(bounds.max.x + Thick * 0.5f, y, bounds.center.z), new Vector3(Thick, height, bounds.size.z));
    }

    private static void Wall(Vector3 center, Vector3 size)
    {
        var wall = new GameObject("Fence") { layer = IgnoreRaycast };
        wall.transform.SetParent(_root.transform, false);
        wall.transform.position = center;
        BoxCollider box = wall.AddComponent<BoxCollider>();
        box.size = size;
    }

    internal static void Clear()
    {
        if (_root)
        {
            Object.Destroy(_root);
        }

        _root = null;
        _nextTry = 0f;
    }
}
